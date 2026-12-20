using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using A2A;
using Microsoft.Copilot;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api.Tests;

public sealed class CopilotSessionHistoryTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "RepoYakSessionRuntime-" + Guid.NewGuid().ToString("N"));
    private string Workspace => Path.Combine(_root, "workspace");
    private string State => Path.Combine(_root, "state");
    private string Database => Path.Combine(State, "history.db");
    private SqliteTaskStore History => new(Database, "owner");
    private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(10));
    private CancellationToken Token => _timeout.Token;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Workspace);
        await File.WriteAllTextAsync(Path.Combine(Workspace, "README.md"), "Disposable test workspace.");
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "owner", "host", new("agent", Workspace), CancellationToken.None);
    }
    public Task DisposeAsync() { _timeout.Dispose(); Directory.Delete(_root, true); return Task.CompletedTask; }

    private CopilotAgentService Agent(SharedCopilotRuntime runtime, bool persistent = true, SqliteTaskStore? history = null,
        TimeProvider? clock = null, string mode = "single", HistoryQueryPolicy? policy = null)
    {
        var agent = new CopilotAgentService(new RepositoryKnowledge(Workspace),
            new ConfigurationBuilder().Build(), NullLogger<CopilotAgentService>.Instance, "agent", State, runtime, clock: clock);
        if (persistent) agent.AttachHistory(history ?? History, policy ?? new HistoryQueryPolicy("UTC"), mode);
        return agent;
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now = now;
        private readonly List<Timer> _timers = [];
        public override DateTimeOffset GetUtcNow() => Now;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, callback, state);
            lock (_timers) _timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }
        public void Advance(TimeSpan amount)
        {
            Now += amount;
            Timer[] timers;
            lock (_timers) timers = _timers.ToArray();
            foreach (var timer in timers) timer.Fire();
        }
        private sealed class Timer(Clock clock, TimerCallback callback, object? state) : ITimer
        {
            private DateTimeOffset _due = DateTimeOffset.MaxValue;
            private TimeSpan _period;
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _due = dueTime == Timeout.InfiniteTimeSpan ? DateTimeOffset.MaxValue : clock.Now + dueTime;
                _period = period;
                return true;
            }
            public void Fire()
            {
                if (_due > clock.Now) return;
                _due = _period == Timeout.InfiniteTimeSpan ? DateTimeOffset.MaxValue : clock.Now + _period;
                callback(state);
            }
            public void Dispose() { lock (clock._timers) clock._timers.Remove(this); }
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }

    private async Task Eventually(Func<Task<bool>> condition)
    {
        while (!await condition()) await Task.Delay(10, Token);
    }

    private async Task SaveEvidence(string id)
    {
        await History.SaveTaskAsync(id, new AgentTask
        {
            Id = id, ContextId = "synthetic",
            Status = new A2A.TaskStatus { State = TaskState.Completed, Timestamp = DateTimeOffset.UtcNow },
            History = [new Message { MessageId = "decision", Role = Role.User, Parts = [Part.FromText("Retain the API shape.")] }]
        });
    }

    [Theory]
    [InlineData("/compact")]
    [InlineData("\r\n\t/new-session")]
    [InlineData("/help")]
    public async Task DirectSdkWorkRequestsRejectSlashCommandsBeforeLoadingOrRotatingSessions(string question)
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        await using var agent = Agent(runtime, mode: "daily");
        await agent.StartAsync(Token);
        await Assert.ThrowsAsync<ArgumentException>(() => agent.AskAsync("blocked", question, Token));
        Assert.Empty(sdk.Created);
        Assert.Empty(sdk.Resumed);
        Assert.Empty(sdk.TaskPrompts);
        Assert.Empty(sdk.SynthesisPrompts);
        Assert.Null(await History.GetActiveSessionAsync(Token));
        Assert.Empty(await History.GetTaskSessionsAsync("blocked", Token));
    }

    [Fact]
    public async Task DailyModeSummarizesIdleOutgoingSessionThenRotatesAndResumesTodayAfterRestart()
    {
        await using var sdk = new FakeSdk { ProbeHooks = true };
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        string selected;
        await using (var agent = Agent(runtime, clock: clock, mode: "daily"))
        {
            await agent.StartAsync(Token);
            await agent.AskAsync("first", "Start", Token);
            await agent.AskAsync("same-day", "Continue", Token);
            Assert.Single(sdk.Created);
            await SaveEvidence("first");
            clock.Advance(TimeSpan.FromMinutes(59));
            Assert.Empty(sdk.SynthesisPrompts);
            clock.Advance(TimeSpan.FromMinutes(1));
            var day = clock.Now.AddDays(-1).ToString("yyyy-MM-dd");
            var interval = new HistoryQueryPolicy("UTC").Resolve(day, day, "workday");
            await Eventually(async () => await History.GetDailyMemoryAsync(day, interval) is not null);
            Assert.Equal(Assert.Single(sdk.Created), Assert.Single(sdk.SummarySessionIds));
            await agent.AskAsync("second", "Next day", Token);
            selected = (await History.GetActiveSessionAsync(Token))!.SdkSessionId;
            Assert.Equal(2, sdk.Created.Count);
            Assert.Single(sdk.SynthesisPrompts);
            Assert.Contains("Synthetic memory", sdk.TaskPrompts[^1]);
            Assert.Contains("first", sdk.TaskPrompts[^1]);
            Assert.Equal(clock.Now.ToString("yyyy-MM-dd"),
                (await History.GetSessionDayAsync((await History.GetActiveSessionAsync())!.Key))!.Day);
            Assert.DoesNotContain(sdk.Created, id => id.StartsWith("repoyak-memory-"));
            Assert.Equal(new string?[] { null, null, "deny", null }, sdk.ToolDecisions);
        }
        await using var restarted = Agent(runtime, clock: clock, mode: "daily");
        await restarted.StartAsync(Token);
        await restarted.AskAsync("restart", "Continue today", Token);
        Assert.Equal(selected, Assert.Single(sdk.Resumed));
        Assert.Single(sdk.SynthesisPrompts);
    }

    [Fact]
    public async Task DailyBoundaryKeepsActiveAndQueuedWorkInSameSessionUntilIdle()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var clock = new Clock(DateTimeOffset.UtcNow);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        sdk.BeforeSend = async _ =>
        {
            if (sdk.SentTaskId == "pending")
            {
                entered.SetResult();
                await release.Task.WaitAsync(Token);
            }
        };
        await using var agent = Agent(runtime, clock: clock, mode: "daily");
        await agent.StartAsync(Token);
        var pending = agent.AskAsync("pending", "Await a response", Token);
        await entered.Task.WaitAsync(Token);
        var old = (await History.GetActiveSessionAsync())!.Key;
        clock.Advance(TimeSpan.FromDays(1));
        var queued = agent.AskAsync("queued", "Tomorrow", Token);
        Assert.False(queued.IsCompleted);
        Assert.Equal(old, (await History.GetActiveSessionAsync())!.Key);
        Assert.Single(sdk.Created);
        release.SetResult();
        await Task.WhenAll(pending, queued);
        Assert.Equal(old, Assert.Single(await History.GetTaskSessionsAsync("pending")).SessionKey);
        Assert.Equal(old, Assert.Single(await History.GetTaskSessionsAsync("queued")).SessionKey);
        Assert.Empty(sdk.SynthesisPrompts);
    }

    [Fact]
    public async Task FailedIdleSynthesisRotatesWithFallbackAndNeverRetriesOnCallerTurns()
    {
        await using var sdk = new FakeSdk { FailSynthesis = true };
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        await using var agent = Agent(runtime, clock: clock, mode: "daily");
        await agent.StartAsync(Token);
        await agent.AskAsync("first", "Start", Token);
        await SaveEvidence("first");
        clock.Advance(TimeSpan.FromHours(1));
        var interval = new HistoryQueryPolicy("UTC").Resolve(now: clock.Now);
        await Eventually(async () => (await History.ListDailyMemoriesAsync(interval)).Count != 0);
        Assert.Equal("Synthetic response", await agent.AskAsync("second", "Next day", Token));
        await agent.AskAsync("third", "Continue", Token);
        Assert.Single(sdk.SynthesisPrompts);
        Assert.Equal(2, sdk.Created.Count);
        var memories = await History.ListDailyMemoriesAsync(interval);
        Assert.Equal("failed", Assert.Single(memories).Status);
        Assert.Contains("UnavailableDays", sdk.TaskPrompts[^1]);
    }

    [Fact]
    public async Task NewDayCallerNeverWaitsForMissingMemoryGeneration()
    {
        await using var sdk = new FakeSdk { FailSynthesis = true };
        await using var runtime = sdk.Runtime();
        var clock = new Clock(DateTimeOffset.UtcNow);
        await using var agent = Agent(runtime, clock: clock, mode: "daily");
        await agent.StartAsync(Token);
        await agent.AskAsync("first", "Start", Token);
        await SaveEvidence("first");
        clock.Now = clock.Now.AddDays(1);
        await agent.AskAsync("second", "Next day without idle maintenance", Token);
        Assert.Empty(sdk.SynthesisPrompts);
        Assert.Single(sdk.Created);
        Assert.Contains("UnavailableDays", sdk.TaskPrompts[^1]);
    }

    [Fact]
    public async Task IdleRetirementSurvivesRestartWithoutReimportingOldPointer()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        string previous;
        await using (var agent = Agent(runtime, clock: clock, mode: "daily"))
        {
            await agent.StartAsync(Token);
            await agent.AskAsync("first", "Start", Token);
            previous = (await History.GetActiveSessionAsync())!.Key;
            await SaveEvidence("first");
            clock.Advance(TimeSpan.FromHours(1));
            await Eventually(async () => await History.GetActiveSessionAsync() is null);
            Assert.Single(sdk.Created);
        }
        await using var restarted = Agent(runtime, clock: clock, mode: "daily");
        await restarted.StartAsync(Token);
        Assert.Null(await History.GetActiveSessionAsync());
        await restarted.AskAsync("second", "After retirement", Token);
        Assert.Empty(sdk.Resumed);
        Assert.Equal(previous, (await History.GetActiveSessionAsync())!.PreviousKey);
        Assert.Contains("Synthetic memory", sdk.TaskPrompts[^1]);
    }

    [Fact]
    public async Task IdleBeforeMidnightDoesNotSummarizeAndNewArrivalsResetTheHour()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(21), TimeSpan.Zero));
        await using var agent = Agent(runtime, clock: clock, mode: "daily");
        await agent.StartAsync(Token);
        await agent.AskAsync("first", "Start", Token);
        await SaveEvidence("first");
        clock.Advance(TimeSpan.FromHours(2));
        await agent.AskAsync("late", "Still today", Token);
        Assert.Empty(sdk.SynthesisPrompts);
        clock.Advance(TimeSpan.FromMinutes(45));
        await agent.AskAsync("later", "One more", Token);
        clock.Advance(TimeSpan.FromMinutes(59));
        await agent.AskAsync("after-midnight", "Continue without rotating", Token);
        Assert.Empty(sdk.SynthesisPrompts);
        Assert.Single(sdk.Created);
        clock.Advance(TimeSpan.FromHours(1));
        await Eventually(async () => await History.GetActiveSessionAsync() is null);
        Assert.Single(sdk.SynthesisPrompts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IncomingWorkOrShutdownAbortsIdleSummaryWithoutSavingIt(bool shutdown)
    {
        await using var sdk = new FakeSdk { PauseSynthesis = true };
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        await using var agent = Agent(runtime, clock: clock, mode: "daily");
        await agent.StartAsync(Token);
        await agent.AskAsync("first", "Start", Token);
        var previous = (await History.GetActiveSessionAsync())!.Key;
        await SaveEvidence("first");
        clock.Advance(TimeSpan.FromHours(1));
        await sdk.SynthesisStarted.Task.WaitAsync(Token);
        if (shutdown)
            await agent.StopAsync(Token);
        else
            Assert.Equal("Synthetic response", await agent.AskAsync("second", "Do not wait for maintenance", Token));
        await sdk.Aborted.Task.WaitAsync(Token);
        Assert.Equal(previous, (await History.GetActiveSessionAsync())!.Key);
        Assert.Empty(await History.ListDailyMemoriesAsync(new HistoryQueryPolicy("UTC").Resolve(now: clock.Now)));
        Assert.Single(sdk.Created);
    }

    [Fact]
    public async Task SchedulerUsesConfiguredLocalBoundaryRatherThanUtcMidnight()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var policy = new HistoryQueryPolicy("America/New_York");
        var clock = new Clock(policy.SessionDay(DateTimeOffset.UtcNow).Interval.StartUtc.AddHours(18.5));
        await using var agent = Agent(runtime, clock: clock, mode: "daily", policy: policy);
        await agent.StartAsync(Token);
        await agent.AskAsync("first", "Start", Token);
        await SaveEvidence("first");
        clock.Advance(TimeSpan.FromHours(1));
        await agent.AskAsync("still-local-yesterday", "Continue", Token);
        Assert.Empty(sdk.SynthesisPrompts);
        var end = policy.SessionDay(clock.Now).Interval.EndUtc;
        clock.Advance(end - clock.Now);
        await Eventually(async () => await History.GetActiveSessionAsync() is null);
        Assert.Single(sdk.SynthesisPrompts);
    }

    [Fact]
    public async Task RestartCanSummarizeTheSameSavedOutgoingSessionAfterIdleHour()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        string previous;
        await using (var agent = Agent(runtime, clock: clock, mode: "daily"))
        {
            await agent.StartAsync(Token);
            await agent.AskAsync("first", "Start", Token);
            await SaveEvidence("first");
            previous = (await History.GetActiveSessionAsync())!.SdkSessionId;
        }
        clock.Now += TimeSpan.FromDays(1);
        await using var restarted = Agent(runtime, clock: clock, mode: "daily");
        await restarted.StartAsync(Token);
        clock.Advance(TimeSpan.FromHours(1));
        await Eventually(async () => await History.GetActiveSessionAsync() is null);
        Assert.Equal(previous, Assert.Single(sdk.Resumed));
        Assert.Equal(previous, Assert.Single(sdk.SummarySessionIds));
        Assert.Single(sdk.Created);
    }

    [Fact]
    public async Task FailedMaintenanceResumeNeverRetiresOrReplacesTheSavedConversation()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var clock = new Clock(new DateTimeOffset(DateTime.UtcNow.Date.AddHours(23.5), TimeSpan.Zero));
        string previous;
        await using (var agent = Agent(runtime, clock: clock, mode: "daily"))
        {
            await agent.StartAsync(Token);
            await agent.AskAsync("first", "Start", Token);
            await SaveEvidence("first");
            previous = (await History.GetActiveSessionAsync())!.Key;
        }
        sdk.FailResume = true;
        clock.Now += TimeSpan.FromDays(1);
        await using var restarted = Agent(runtime, clock: clock, mode: "daily");
        await restarted.StartAsync(Token);
        clock.Advance(TimeSpan.FromHours(1));
        await Eventually(async () => (await History.GetActiveSessionAsync())?.Availability == "unavailable");
        Assert.Equal(previous, (await History.GetActiveSessionAsync())!.Key);
        Assert.Empty(sdk.SynthesisPrompts);
        Assert.Single(sdk.Created);
        await Assert.ThrowsAnyAsync<Exception>(() => restarted.AskAsync("second", "Do not replace", Token));
        Assert.Equal(previous, (await History.GetActiveSessionAsync())!.Key);
    }

    [Fact]
    public async Task TurnsDisableStandaloneExtensionsBindBeforeSubmissionAndResumeAfterRestart()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        sdk.BeforeSend = async id =>
        {
            var active = (await History.GetActiveSessionAsync())!;
            Assert.Equal(id, active.SdkSessionId);
            Assert.Single(await History.GetTaskSessionsAsync(sdk.SentTaskId!));
        };
        string sessionId;
        await using (var agent = Agent(runtime))
        {
            await agent.StartAsync(Token);
            Assert.Equal("Synthetic response", await agent.AskAsync("first", "Begin", Token));
            Assert.Equal("Synthetic response", await agent.AskAsync("second", "Continue", Token));
            sessionId = (await History.GetActiveSessionAsync())!.SdkSessionId;
            Assert.Single(sdk.Created);
        }
        await using (var restarted = Agent(runtime))
        {
            await restarted.StartAsync(Token);
            await restarted.AskAsync("third", "Continue after restart", Token);
            Assert.Equal(sessionId, Assert.Single(sdk.Resumed));
            Assert.Equal(sessionId, (await History.GetActiveSessionAsync())!.SdkSessionId);
            Assert.Single(sdk.Created);
        }
        var segments = await History.GetTaskSessionsAsync("first");
        Assert.Equal("runtime-turn-returned", Assert.Single(segments).Outcome);
        Assert.NotNull(segments[0].EndedUtc);
        Assert.Equal(2, sdk.SessionConfigurations.Count);
        foreach (var configuration in sdk.SessionConfigurations)
        {
            var names = configuration.GetProperty("tools").GetProperty("definitions").EnumerateArray()
                .Select(tool => tool.GetProperty("name").GetString()).ToArray();
            Assert.Contains("search_history", names);
            Assert.Contains("read_history", names);
            Assert.Contains("list_history_sessions", names);
            Assert.Contains("history_statistics", names);
            Assert.False(configuration.GetProperty("state").GetProperty("enableCrossSessionStore").GetBoolean());
            Assert.False(configuration.GetProperty("extensions").GetProperty("enabled").GetBoolean());
            Assert.True(configuration.GetProperty("skills").GetProperty("enabled").GetBoolean());
        }
    }

    [Fact]
    public async Task HistoryToolsAreNotAdvertisedWhenPersistenceIsDisabled()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        await using var agent = Agent(runtime, persistent: false);
        await agent.StartAsync(Token);
        await agent.StartNewSessionAsync(Token);
        var names = Assert.Single(sdk.SessionConfigurations).GetProperty("tools")
            .GetProperty("definitions").EnumerateArray()
            .Select(tool => tool.GetProperty("name").GetString()).ToArray();
        Assert.DoesNotContain("search_history", names);
        Assert.DoesNotContain("read_history", names);
        Assert.Contains("authenticate_mcp", names);
    }

    [Fact]
    public async Task FailedCreationAndFailedResumeNeverSilentlyDiscardTheSelectedConversation()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        string key;
        await using (var agent = Agent(runtime))
        {
            await agent.StartAsync(Token);
            await agent.StartNewSessionAsync(Token);
            key = (await History.GetActiveSessionAsync())!.Key;
            sdk.FailCreate = true;
            await Assert.ThrowsAnyAsync<Exception>(() => agent.StartNewSessionAsync(Token));
            Assert.Equal(key, (await History.GetActiveSessionAsync())!.Key);
            Assert.Contains(await History.ListSessionsAsync(), s => s.State == "abandoned");
        }
        sdk.FailResume = true;
        await using var resumed = Agent(runtime);
        await resumed.StartAsync(Token);
        await Assert.ThrowsAnyAsync<Exception>(() => resumed.AskAsync("failed", "Begin", Token));
        Assert.Equal(key, (await History.GetActiveSessionAsync())!.Key);
        Assert.Equal("unavailable", (await History.GetActiveSessionAsync())!.Availability);
        Assert.Empty(await History.GetTaskSessionsAsync("failed"));
        Assert.Single(sdk.Created);
    }

    [Fact]
    public async Task RotationRetainsHistoryAndTheLedgerWinsOverAnOutdatedCompatibilityPointer()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        string selected;
        await using (var agent = Agent(runtime))
        {
            await agent.StartAsync(Token);
            await agent.StartNewSessionAsync(Token);
            var previous = (await History.GetActiveSessionAsync())!;
            await agent.StartNewSessionAsync(Token);
            selected = (await History.GetActiveSessionAsync())!.SdkSessionId;
            var pointer = Directory.GetFiles(State, "active-session.txt", SearchOption.AllDirectories).Single();
            await File.WriteAllTextAsync(pointer, previous.SdkSessionId);
        }
        await using var restarted = Agent(runtime);
        await restarted.StartAsync(Token);
        await restarted.AskAsync("task", "Begin", Token);
        Assert.Equal(selected, Assert.Single(sdk.Resumed));
        Assert.Equal("closed", (await History.ListSessionsAsync())[0].State);
    }

    [Fact]
    public async Task OptOutSessionsAreImportedOnReenableWithoutRewritingTheLedgerWhileDisabled()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        await using (var initial = Agent(runtime))
        {
            await initial.StartAsync(Token);
            await initial.StartNewSessionAsync(Token);
        }
        var original = (await History.GetActiveSessionAsync())!.Key;
        string pointer;
        await using (var volatileAgent = Agent(runtime, persistent: false))
        {
            await volatileAgent.StartAsync(Token);
            await volatileAgent.StartNewSessionAsync(Token);
            Assert.Equal(original, (await History.GetActiveSessionAsync())!.Key);
            pointer = await File.ReadAllTextAsync(Directory.GetFiles(State, "active-session.txt", SearchOption.AllDirectories).Single());
        }
        await using var reenabled = Agent(runtime);
        await reenabled.StartAsync(Token);
        var imported = (await History.GetActiveSessionAsync())!;
        Assert.Equal(pointer, imported.SdkSessionId);
        Assert.Null(imported.StartedUtc);
        Assert.Equal("unknown", imported.Availability);
        Assert.Equal(original, imported.PreviousKey);
    }

    [Fact]
    public async Task A2ATurnsArchiveCallerAndResultWithTheirActualSession()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        var history = History;
        await using var agent = Agent(runtime, history: history);
        await agent.StartAsync(Token);
        await using var server = new InputAwareA2AServer(
            new RepositoryAgentHandler(agent, NullLogger<RepositoryAgentHandler>.Instance, recordRequests: true),
            history, new ChannelEventNotifier(), NullLogger<A2AServer>.Instance, new A2AServerOptions());
        var task = (await server.SendMessageAsync(new SendMessageRequest
        {
            Message = new Message { MessageId = "caller", Role = Role.User, Parts = [Part.FromText("Begin")] }
        }, Token)).Task!;
        Assert.Equal(TaskState.Completed, task.Status.State);
        var session = (await history.GetActiveSessionAsync(Token))!;
        Assert.Equal(session.Key, Assert.Single(await history.GetTaskSessionsAsync(task.Id, Token)).SessionKey);
        var projected = await history.GetSessionMessagesAsync(session.Key, cancellationToken: Token);
        Assert.Contains(projected, message => message.SourceKind == "task-message" && message.Message.MessageId == "caller");
        Assert.Contains(projected, message => message.SourceKind == "task-artifact"
            && message.Message.Parts[0].Text == "Synthetic response");
    }

    [Fact]
    public async Task QueuedWorkBindsAfterTheTurnGateAndAnExplicitRotation()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        await using var agent = Agent(runtime);
        await agent.StartAsync(Token);
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        sdk.BeforeSend = async _ =>
        {
            if (sdk.SentTaskId == "first")
            {
                reached.TrySetResult();
                await release.Task.WaitAsync(Token);
            }
        };
        var first = agent.AskAsync("first", "First", Token);
        await reached.Task.WaitAsync(Token);
        var original = (await History.GetActiveSessionAsync(Token))!.Key;
        var rotate = agent.StartNewSessionAsync(Token);
        var queued = agent.AskAsync("queued", "Queued", Token);
        Assert.Empty(await History.GetTaskSessionsAsync("queued", Token));
        release.TrySetResult();
        await Task.WhenAll(first, rotate, queued);
        var selected = (await History.GetActiveSessionAsync(Token))!.Key;
        Assert.NotEqual(original, selected);
        Assert.Equal(original, Assert.Single(await History.GetTaskSessionsAsync("first", Token)).SessionKey);
        Assert.Equal(selected, Assert.Single(await History.GetTaskSessionsAsync("queued", Token)).SessionKey);
    }

    [Fact]
    public async Task BindingStorageFailurePreventsSDKSubmission()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        await using var agent = Agent(runtime);
        await agent.StartAsync(Token);
        await agent.StartNewSessionAsync(Token);
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        await connection.OpenAsync(Token);
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER reject_binding BEFORE INSERT ON task_sessions
                BEGIN SELECT RAISE(ABORT,'synthetic storage failure'); END;
            """;
        await command.ExecuteNonQueryAsync(Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => agent.AskAsync("task", "Begin", Token));
        Assert.Null(sdk.SentTaskId);
        Assert.Empty(await History.GetTaskSessionsAsync("task", Token));
    }

    [Fact]
    public async Task FailedPointerMirroringAfterCommitDoesNotLoseTheNewSelection()
    {
        await using var sdk = new FakeSdk();
        await using var runtime = sdk.Runtime();
        string selected;
        await using (var agent = Agent(runtime))
        {
            await agent.StartAsync(Token);
            await agent.StartNewSessionAsync(Token);
            var pointer = Directory.GetFiles(State, "active-session.txt", SearchOption.AllDirectories).Single();
            var previous = await File.ReadAllTextAsync(pointer, Token);
            Directory.CreateDirectory(pointer + ".tmp");
            await agent.StartNewSessionAsync(Token);
            selected = (await History.GetActiveSessionAsync(Token))!.SdkSessionId;
            Assert.NotEqual(previous, selected);
            Assert.Equal(previous, await File.ReadAllTextAsync(pointer, Token));
            Directory.Delete(pointer + ".tmp");
        }
        await using var restarted = Agent(runtime);
        await restarted.StartAsync(Token);
        await restarted.AskAsync("task", "Begin", Token);
        Assert.Equal(selected, Assert.Single(sdk.Resumed));
    }

    private sealed class FakeSdk : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(10));
        private readonly Task _serve;
        public List<string> Created { get; } = [];
        public List<string> Resumed { get; } = [];
        public List<JsonElement> SessionConfigurations { get; } = [];
        public List<string> SynthesisPrompts { get; } = [];
        public List<string> SummarySessionIds { get; } = [];
        public List<string> TaskPrompts { get; } = [];
        public bool FailSynthesis;
        public bool PauseSynthesis;
        public bool ProbeHooks;
        public List<string?> ToolDecisions { get; } = [];
        public TaskCompletionSource SynthesisStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Aborted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool FailCreate;
        public bool FailResume;
        public string? SentTaskId;
        public Func<string, Task>? BeforeSend;

        public FakeSdk() { _listener.Start(); _serve = ServeAsync(); }
        public SharedCopilotRuntime Runtime() => new(NullLogger<SharedCopilotRuntime>.Instance,
            () => new CopilotClient(new CopilotClientOptions
            {
                Mode = CopilotClientMode.CodingAgent,
                Runtime = RuntimeConnection.ForTcp(
                    IPAddress.Loopback.ToString(),
                    ((IPEndPoint)_listener.LocalEndpoint).Port)
            }));

        private async Task ServeAsync()
        {
            try
            {
                using var tcp = await _listener.AcceptTcpClientAsync(_stop.Token);
                await using var stream = tcp.GetStream();
                async Task SendAsync(object data)
                {
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(data);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"Content-Length: {bytes.Length}\r\n\r\n"), _stop.Token);
                    await stream.WriteAsync(bytes, _stop.Token);
                }
                async Task<byte[]?> ReadAsync()
                {
                    var header = new StringBuilder();
                    var next = new byte[1];
                    while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        if (await stream.ReadAsync(next, _stop.Token) == 0) return null;
                        header.Append((char)next[0]);
                    }
                    var length = int.Parse(header.ToString().Split("\r\n").Single(
                        line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))["Content-Length:".Length..]);
                    var bytes = new byte[length];
                    await stream.ReadExactlyAsync(bytes, _stop.Token);
                    return bytes;
                }
                async Task ProbeToolAsync(string sessionId)
                {
                    if (!ProbeHooks) return;
                    await SendAsync(new
                    {
                        jsonrpc = "2.0", id = "tool-probe", method = "hooks.invoke",
                        @params = new
                        {
                            sessionId, hookType = "preToolUse",
                            input = new { sessionId, timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), workingDirectory = "",
                                toolName = "shell", toolArgs = new { command = "must not run during summary" } }
                        }
                    });
                    using var response = JsonDocument.Parse((await ReadAsync())!);
                    if (!response.RootElement.TryGetProperty("result", out var result))
                        throw new InvalidOperationException(response.RootElement.ToString());
                    ToolDecisions.Add(result.TryGetProperty("output", out var output)
                        && output.ValueKind == JsonValueKind.Object
                        && output.TryGetProperty("permissionDecision", out var decision) ? decision.GetString() : null);
                }
                while (!_stop.IsCancellationRequested && await ReadAsync() is { } bytes)
                {
                    using var json = JsonDocument.Parse(bytes);
                    var request = json.RootElement;
                    var method = request.GetProperty("method").GetString();
                    if (!request.TryGetProperty("id", out var id)) continue;
                    object result = new { protocolVersion = 4 };
                    var parameters = request.TryGetProperty("params", out var p) ? p : default;
                    if (method == "ping") result = new { message = "pong", protocolVersion = 4 };
                    else if (method is "session.create" or "session.resume")
                    {
                        SessionConfigurations.Add(parameters.Clone());
                        var sessionId = parameters.GetProperty("sessionId").GetString()!;
                        var extensionsDisabled =
                            (parameters.TryGetProperty("requestExtensions", out var extensions)
                             && extensions.ValueKind == JsonValueKind.False)
                            || (parameters.TryGetProperty("extensions", out var extensionOptions)
                                && extensionOptions.ValueKind == JsonValueKind.Object
                                && extensionOptions.TryGetProperty("enabled", out var enabled)
                                && enabled.ValueKind == JsonValueKind.False);
                        if (!extensionsDisabled)
                        {
                            await SendAsync(new
                            {
                                jsonrpc = "2.0", id, error = new
                                {
                                    code = -32000,
                                    message = "extensionSdkPath is required when standalone extensions are requested"
                                }
                            });
                            continue;
                        }
                        if ((method == "session.create" && FailCreate) || (method == "session.resume" && FailResume))
                        {
                            await SendAsync(new { jsonrpc = "2.0", id, error = new { code = -32000, message = "Synthetic SDK failure" } });
                            continue;
                        }
                        (method == "session.create" ? Created : Resumed).Add(sessionId);
                        result = new { sessionId };
                    }
                    else if (method == "session.abort") Aborted.TrySetResult();
                    else if (method == "session.sendAndWait")
                    {
                        var sessionId = parameters.GetProperty("sessionId").GetString()!;
                        var prompt = parameters.GetProperty("prompt").GetString()!;
                        if (prompt.StartsWith(DailyMemoryService.SynthesisInstructions, StringComparison.Ordinal))
                        {
                            SynthesisPrompts.Add(prompt);
                            SummarySessionIds.Add(sessionId);
                            await ProbeToolAsync(sessionId);
                            SynthesisStarted.TrySetResult();
                            if (PauseSynthesis) continue;
                            if (FailSynthesis)
                            {
                                await SendAsync(new { jsonrpc = "2.0", id, error = new { code = -32000, message = "Synthetic inference failure" } });
                                continue;
                            }
                            using var evidence = JsonDocument.Parse(prompt[(DailyMemoryService.SynthesisInstructions.Length + 1)..]);
                            var reference = evidence.RootElement.GetProperty("Sources")[0].GetProperty("Reference").GetString();
                            result = new
                            {
                                aborted = false, messageId = "memory",
                                response = new { type = "assistant.message", id = Guid.NewGuid().ToString(), timestamp = DateTimeOffset.UtcNow,
                                    data = new { content = JsonSerializer.Serialize(new[] { new { kind = "decision", text = "Synthetic memory", sources = new[] { reference } } }),
                                        messageId = "memory" } }
                            };
                            await SendAsync(new { jsonrpc = "2.0", id, result });
                            continue;
                        }
                        TaskPrompts.Add(prompt);
                        await ProbeToolAsync(sessionId);
                        SentTaskId = prompt.Split('\n')[0]["A2A task: ".Length..].Trim();
                        if (BeforeSend is not null) await BeforeSend(sessionId);
                        result = new
                        {
                            aborted = false, messageId = "sent",
                            response = new { type = "assistant.message", id = Guid.NewGuid().ToString(), timestamp = DateTimeOffset.UtcNow,
                                data = new { content = "Synthetic response", messageId = "response" } }
                        };
                    }
                    await SendAsync(new { jsonrpc = "2.0", id, result });
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Stop();
            await _serve;
            _stop.Dispose();
        }
    }
}
