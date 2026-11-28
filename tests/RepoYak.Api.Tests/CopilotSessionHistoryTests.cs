using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using A2A;
using GitHub.Copilot;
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

    private CopilotAgentService Agent(SharedCopilotRuntime runtime, bool persistent = true, SqliteTaskStore? history = null)
    {
        var agent = new CopilotAgentService(new RepositoryKnowledge(Workspace),
            new ConfigurationBuilder().Build(), NullLogger<CopilotAgentService>.Instance, "agent", State, runtime);
        if (persistent) agent.AttachHistory(history ?? History);
        return agent;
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
        public bool FailCreate;
        public bool FailResume;
        public string? SentTaskId;
        public Func<string, Task>? BeforeSend;

        public FakeSdk() { _listener.Start(); _serve = ServeAsync(); }
        public SharedCopilotRuntime Runtime() => new(NullLogger<SharedCopilotRuntime>.Instance,
            () => new CopilotClient(new CopilotClientOptions
            {
                Connection = RuntimeConnection.ForUri($"127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}")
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
                while (!_stop.IsCancellationRequested && await ReadAsync() is { } bytes)
                {
                    using var json = JsonDocument.Parse(bytes);
                    var request = json.RootElement;
                    var method = request.GetProperty("method").GetString();
                    if (!request.TryGetProperty("id", out var id)) continue;
                    object result = new { protocolVersion = 3 };
                    var parameters = request.TryGetProperty("params", out var p) ? p : default;
                    if (method == "ping") result = new { message = "pong", protocolVersion = 3 };
                    else if (method is "session.create" or "session.resume")
                    {
                        var sessionId = parameters.GetProperty("sessionId").GetString()!;
                        if (!parameters.TryGetProperty("requestExtensions", out var extensions)
                            || extensions.ValueKind != JsonValueKind.False)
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
                    else if (method == "session.sendAndWait")
                    {
                        var sessionId = parameters.GetProperty("sessionId").GetString()!;
                        var prompt = parameters.GetProperty("prompt").GetString()!;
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
