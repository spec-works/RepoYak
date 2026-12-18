using System.Text.Json;
using A2A;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api.Tests;

public sealed class DailyMemoryTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "RepoYakDaily-" + Guid.NewGuid().ToString("N"));
    private string Database => Path.Combine(_root, "history.db");
    private SqliteTaskStore History => new(Database, "owner");
    private readonly HistoryQueryPolicy _policy = new("UTC");
    private string Day => DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
    private HistoryInterval Interval => _policy.Resolve(Day, Day, "workday");

    public async Task InitializeAsync()
    {
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "owner", "host", new("agent", _root), CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "other", "host", new("other", _root), CancellationToken.None);
    }
    public Task DisposeAsync() { Directory.Delete(_root, true); return Task.CompletedTask; }
    private async Task Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
    private static AgentTask TaskSnapshot(string id = "task") => new()
    {
        Id = id, ContextId = "caller",
        Status = new A2A.TaskStatus { State = TaskState.Working, Timestamp = DateTimeOffset.UtcNow },
        History = [new Message { MessageId = "decision", Role = Role.User, Parts = [Part.FromText("Keep the API shape.")] }]
    };
    private static List<MemoryFact> Facts(DailyEvidence evidence) =>
        [new("decision", "Retain the API shape.", [evidence.Sources[0].Reference])];
    private static string Synthesize(string prompt)
    {
        var evidence = Evidence(prompt);
        return JsonSerializer.Serialize(Facts(evidence));
    }
    private Task Summarize(DailyMemoryService service, DateTimeOffset now,
        Func<string, CancellationToken, Task<string>> synthesize, CancellationToken token = default) =>
        service.SummarizeAsync(new(Day, Interval), now, synthesize, token);

    [Fact]
    public async Task VersionTwoMigrationRetainsActiveSessionAndAssignmentsCommitWithActivation()
    {
        var old = await History.PrepareSessionAsync("old", "first-task");
        await History.ActivateSessionAsync(old.Key);
        await Sql("DROP TABLE session_days; DROP TABLE daily_memories; PRAGMA user_version=2;");
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        Assert.Equal(old.Key, (await History.GetActiveSessionAsync())!.Key);
        Assert.Null(await History.GetSessionDayAsync(old.Key));
        var next = await History.PrepareSessionAsync("next", "daily-boundary");
        var day = new HistoryQueryPolicy("America/New_York", "04:00")
            .SessionDay(DateTimeOffset.Parse("2026-03-08T07:00:00Z"));
        await History.ActivateSessionAsync(next.Key, day: day);
        Assert.Equal("2026-03-07", (await History.GetSessionDayAsync(next.Key))!.Day);
        Assert.Equal(23, (day.Interval.EndUtc - day.Interval.StartUtc).TotalHours);
        Assert.Null(await new SqliteTaskStore(Database, "other").GetSessionDayAsync(next.Key));
    }

    [Fact]
    public async Task LateTaskUpdatesInvalidateMemoryThenRegenerateVersionAndDeletionRemovesDerivedRecords()
    {
        var task = TaskSnapshot();
        await History.SaveTaskAsync(task.Id, task);
        var evidence = await History.ReadDailyEvidenceAsync(Interval);
        var first = await History.SaveDailyMemoryAsync(Day, evidence, Facts(evidence), true, DateTimeOffset.UtcNow);
        Assert.True(first.Incomplete);
        var service = new DailyMemoryService(History, _policy, TimeProvider.System);
        Assert.Single((await service.RecallAsync(Interval, CancellationToken.None)).Memories);
        task.Status.State = TaskState.Completed;
        task.Status.Timestamp = task.Status.Timestamp!.Value.AddSeconds(1);
        task.Artifacts = [new Artifact { ArtifactId = "result", Parts = [Part.FromText("Verified the outcome.")] }];
        await History.SaveTaskAsync(task.Id, task);
        await Assert.ThrowsAsync<MemoryEvidenceChangedException>(() => History.SaveDailyMemoryAsync(
            Day, evidence, Facts(evidence), true, DateTimeOffset.UtcNow));
        var stale = await service.RecallAsync(Interval, CancellationToken.None);
        Assert.Empty(stale.Memories);
        Assert.Equal(Day, Assert.Single(stale.UnavailableDays));
        var before = await History.CountHistoryAsync(Interval);
        await Summarize(service, DateTimeOffset.UtcNow.AddDays(1),
            (prompt, _) => Task.FromResult(Synthesize(prompt)));
        var grounding = await service.GroundAsync(DateTimeOffset.UtcNow.AddDays(1), "new-task", CancellationToken.None);
        Assert.Contains("Retain the API shape", grounding);
        Assert.DoesNotContain("Verified the outcome", grounding);
        var latest = await History.GetDailyMemoryAsync(Day, Interval);
        Assert.Equal(2, latest!.Version);
        Assert.False(latest.Incomplete);
        Assert.Equal(before.TerminalTasksByState, (await History.CountHistoryAsync(Interval)).TerminalTasksByState);
        Assert.Empty(await new SqliteTaskStore(Database, "other").ListDailyMemoriesAsync(Interval));
        await History.DeleteTaskAsync(task.Id);
        Assert.Empty(await History.ListDailyMemoriesAsync(Interval));
    }

    [Fact]
    public async Task AuthSanitizationOutputBudgetsAndSourceValidationApplyBeforeSavingMemories()
    {
        var task = TaskSnapshot();
        task.Status.State = TaskState.AuthRequired;
        task.Status.Message = new Message
        {
            MessageId = "signin", Role = Role.Agent, Parts =
            [
                Part.FromText("Sign in https://provider.example/private"),
                Part.FromData(JsonSerializer.SerializeToElement(new
                {
                    kind = "local_mcp_oauth", serverName = "calendar",
                    authorizationUrl = "https://provider.example/private", accessToken = "private-token"
                }))
            ]
        };
        task.History = Enumerable.Range(0, 60).Select(i => new Message
        {
            MessageId = $"message-{i}", Role = Role.User, Parts = [Part.FromText(new string('\u00e9', 2000))]
        }).ToList();
        await History.SaveTaskAsync(task.Id, task);
        var evidence = await History.ReadDailyEvidenceAsync(Interval);
        var json = JsonSerializer.Serialize(evidence);
        Assert.True(evidence.Incomplete);
        Assert.True(evidence.Sources.Count <= 40);
        Assert.True(json.Length < 20000);
        Assert.DoesNotContain("provider.example", json);
        Assert.DoesNotContain("private-token", json);
        await Assert.ThrowsAsync<ArgumentException>(() => History.SaveDailyMemoryAsync(Day, evidence,
            [new("decision", "Unsupported claim", ["other-owner-reference"])], true, DateTimeOffset.UtcNow));
        Assert.NotNull(await History.GetTaskAsync(task.Id));
        Assert.Null(await History.GetDailyMemoryAsync(Day, Interval));
    }

    [Fact]
    public async Task FailedInferenceUsesPersistedCooldownThenRetriesWithoutLosingRawHistory()
    {
        var task = TaskSnapshot();
        await History.SaveTaskAsync(task.Id, task);
        var service = new DailyMemoryService(History, _policy, TimeProvider.System);
        var attempts = 0;
        var now = DateTimeOffset.UtcNow.AddDays(1);
        Task<string> Fail(string _, CancellationToken token) { attempts++; throw new InvalidOperationException("No inference"); }
        await Summarize(service, now, Fail);
        await Summarize(service, now, Fail);
        Assert.Equal(1, attempts);
        Assert.NotNull(await History.GetTaskAsync(task.Id));
        await Summarize(service, now.AddMinutes(16), (prompt, _) => Task.FromResult(Synthesize(prompt)));
        Assert.Equal(2, (await History.GetDailyMemoryAsync(Day, Interval))!.Version);
        Assert.Single((await service.RecallAsync(Interval, CancellationToken.None)).Memories);
    }

    [Fact]
    public async Task GroundingNeverSynthesizesMissingMemoryAndExcludesCurrentQueuedTask()
    {
        var now = DateTimeOffset.UtcNow;
        for (var ago = 1; ago <= 5; ago++)
        {
            var task = TaskSnapshot("past-" + ago);
            await History.SaveTaskAsync(task.Id, task);
            var observed = now.AddDays(-ago).ToString("O");
            await Sql($"""
                UPDATE tasks SET created_utc='{observed}',updated_utc='{observed}' WHERE id='{task.Id}';
                UPDATE task_transitions SET observed_utc='{observed}' WHERE task_id='{task.Id}';
                """);
        }
        await History.SaveTaskAsync("current", TaskSnapshot("current"));
        var queued = now.AddDays(-1).ToString("O");
        await Sql($"""
            UPDATE tasks SET created_utc='{queued}',updated_utc='{queued}' WHERE id='current';
            UPDATE task_transitions SET observed_utc='{queued}' WHERE task_id='current';
            """);
        var service = new DailyMemoryService(History, _policy, TimeProvider.System);
        var grounding = await service.GroundAsync(now, "current", CancellationToken.None);
        Assert.Contains("UnavailableDays", grounding);
        Assert.DoesNotContain("\"TaskId\":\"current\"", grounding);
        Assert.Empty(await History.ListDailyMemoriesAsync(_policy.Resolve()));
    }

    [Fact]
    public async Task UnicodeFactsRemainValidWhenStorageEscapingExceedsRawResponseBudget()
    {
        await History.SaveTaskAsync("task", TaskSnapshot());
        var service = new DailyMemoryService(History, _policy, TimeProvider.System);
        await Summarize(service, DateTimeOffset.UtcNow.AddDays(1), (prompt, _) =>
        {
            var evidence = Evidence(prompt);
            var fact = "{\"kind\":\"decision\",\"text\":\"" + new string('\u00e9', 400)
                + "\",\"sources\":[\"" + evidence.Sources[0].Reference + "\"]}";
            return Task.FromResult("[" + string.Join(",", Enumerable.Repeat(fact, 8)) + "]");
        });
        var stored = await History.GetDailyMemoryAsync(Day, Interval);
        Assert.Equal("ready", stored!.Status);
        Assert.Equal(8, stored.Facts.Count);
    }

    private static DailyEvidence Evidence(string prompt) =>
        JsonSerializer.Deserialize<DailyEvidence>(prompt[(DailyMemoryService.SynthesisInstructions.Length + 1)..])!;

    [Fact]
    public async Task OpenDayAndCanceledMaintenanceNeverSaveASummary()
    {
        await History.SaveTaskAsync("task", TaskSnapshot());
        var service = new DailyMemoryService(History, _policy, TimeProvider.System);
        var attempts = 0;
        await Summarize(service, Interval.EndUtc.AddTicks(-1), (_, _) =>
        { attempts++; return Task.FromResult("[]"); });
        Assert.Equal(0, attempts);
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Summarize(service, Interval.EndUtc, (_, _) =>
        {
            cancellation.Cancel();
            return Task.FromResult("[]");
        }, cancellation.Token));
        Assert.Null(await History.GetDailyMemoryAsync(Day, Interval));
    }
}
