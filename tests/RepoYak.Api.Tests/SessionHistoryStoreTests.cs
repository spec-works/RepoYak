using System.Text.Json;
using A2A;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api.Tests;

public sealed class SessionHistoryStoreTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "RepoYakSessions-" + Guid.NewGuid().ToString("N"));
    private string Database => Path.Combine(_root, "history.db");
    private SqliteTaskStore Store => new(Database, "owner");

    public async Task InitializeAsync()
    {
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "owner", "host", new("agent", _root), CancellationToken.None);
    }
    public Task DisposeAsync() { Directory.Delete(_root, true); return Task.CompletedTask; }

    private async Task ExecuteSqlAsync(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static AgentTask Snapshot(string id = "task") => new()
    {
        Id = id, ContextId = "caller-context",
        Status = new A2A.TaskStatus { State = TaskState.Working, Timestamp = DateTimeOffset.UtcNow },
        History = [new Message { MessageId = "request", Role = Role.User, Parts = [Part.FromText("Begin")] }]
    };

    private async Task<SessionHistoryRecord> CreateActiveAsync(string sdkId = "sdk-session")
    {
        var prepared = await Store.PrepareSessionAsync(sdkId, "first-task");
        await Store.ActivateSessionAsync(prepared.Key);
        return (await Store.GetActiveSessionAsync())!;
    }

    [Fact]
    public async Task VersionOneMigrationRetainsTasksWithoutInventingSessionsOrBindings()
    {
        var snapshot = Snapshot();
        snapshot.Status.State = TaskState.Completed;
        await Store.SaveTaskAsync(snapshot.Id, snapshot);
        await ExecuteSqlAsync("DROP TABLE session_messages; DROP TABLE task_sessions; DROP TABLE sessions; PRAGMA user_version=1;");
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        Assert.Equal(TaskState.Completed, (await Store.GetTaskAsync(snapshot.Id))!.Status.State);
        Assert.Empty(await Store.ListSessionsAsync());
        Assert.Empty(await Store.GetTaskSessionsAsync(snapshot.Id));
    }

    [Fact]
    public async Task LegacyImportIsScopedIdempotentAndKeepsUnknownDatesAndCoverage()
    {
        await Store.ImportLegacySessionAsync("legacy");
        await Store.ImportLegacySessionAsync("legacy");
        var legacy = Assert.Single(await Store.ListSessionsAsync());
        Assert.Null(legacy.StartedUtc);
        Assert.Null(legacy.LastActivityUtc);
        Assert.Equal("unknown", legacy.Availability);
        Assert.Equal("public-task-projection-only", legacy.Coverage);
        await Store.RecordSessionResumeAsync(legacy.Key, true);
        await Store.RecordSessionResumeAsync(legacy.Key, false);
        var unavailable = (await Store.GetActiveSessionAsync())!;
        Assert.Equal("legacy", unavailable.SdkSessionId);
        Assert.Equal("unavailable", unavailable.Availability);
        Assert.NotNull(unavailable.LastResumedUtc);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "other", "host", new("other", _root), CancellationToken.None);
        var other = new SqliteTaskStore(Database, "other");
        await other.ImportLegacySessionAsync("legacy");
        Assert.NotEqual(legacy.Key, (await other.GetActiveSessionAsync())!.Key);
        Assert.Empty(await other.GetSessionMessagesAsync(legacy.Key));
    }

    [Fact]
    public async Task CrashAbandonsPreparationWithoutLosingThePreviousSessionOrPretendingExecutionEnded()
    {
        var active = await CreateActiveAsync();
        var task = Snapshot();
        await Store.SaveTaskAsync(task.Id, task);
        var segment = await Store.BindTaskSessionAsync(task.Id, active.Key);
        var prepared = await Store.PrepareSessionAsync("next", "explicit-new-session");
        Assert.Equal(active.Key, (await Store.GetActiveSessionAsync())!.Key);
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        Assert.Equal(active.Key, (await Store.GetActiveSessionAsync())!.Key);
        var abandoned = (await Store.ListSessionsAsync()).Single(s => s.Key == prepared.Key);
        Assert.Equal("abandoned", abandoned.State);
        Assert.Equal("host-interrupted-during-preparation", abandoned.Reason);
        var interrupted = Assert.Single(await Store.GetTaskSessionsAsync(task.Id));
        Assert.Equal(segment, interrupted.SegmentId);
        Assert.Null(interrupted.EndedUtc);
        Assert.Equal("host-interrupted-outcome-unknown", interrupted.Outcome);
        Assert.Equal(TaskState.Failed, (await Store.GetTaskAsync(task.Id))!.Status.State);
    }

    [Fact]
    public async Task ActivationIsAtomicAndStalePreparedSessionsCannotReplaceANewerSelection()
    {
        var active = await CreateActiveAsync();
        var first = await Store.PrepareSessionAsync("first", "explicit-new-session");
        var stale = await Store.PrepareSessionAsync("stale", "explicit-new-session");
        await Store.ActivateSessionAsync(first.Key);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store.ActivateSessionAsync(stale.Key));
        var records = await Store.ListSessionsAsync();
        var closed = records.Single(s => s.Key == active.Key);
        Assert.Equal("closed", closed.State);
        Assert.NotNull(closed.ClosedUtc);
        Assert.Equal(active.Key, records.Single(s => s.Key == first.Key).PreviousKey);
        Assert.Equal(first.Key, (await Store.GetActiveSessionAsync())!.Key);
    }

    [Fact]
    public async Task FailedActivationRollsBackThePreviousClosureAndFailsClosed()
    {
        var active = await CreateActiveAsync();
        var store = Store;
        var prepared = await store.PrepareSessionAsync("next", "explicit-new-session");
        await ExecuteSqlAsync("""
            CREATE TRIGGER reject_activation BEFORE UPDATE ON sessions WHEN NEW.sdk_id='next' AND NEW.state='active'
                BEGIN SELECT RAISE(ABORT,'synthetic write failure'); END;
            """);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ActivateSessionAsync(prepared.Key));
        Assert.Throws<InvalidOperationException>(store.EnsureAvailable);
        await ExecuteSqlAsync("DROP TRIGGER reject_activation;");
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        Assert.Equal(active.Key, (await Store.GetActiveSessionAsync())!.Key);
    }

    [Fact]
    public async Task MultipleExecutionSegmentsRetainOriginalMessageProvenance()
    {
        var first = await CreateActiveAsync();
        var task = Snapshot();
        await Store.SaveTaskAsync(task.Id, task);
        var segment = await Store.BindTaskSessionAsync(task.Id, first.Key);
        await Store.EndTaskSessionAsync(segment, "runtime-turn-returned");
        var next = await Store.PrepareSessionAsync("next", "explicit-new-session");
        await Store.ActivateSessionAsync(next.Key);
        await Store.BindTaskSessionAsync(task.Id, next.Key);
        task.History!.Add(new Message { MessageId = "later", Role = Role.User, Parts = [Part.FromText("Later")] });
        await Store.SaveTaskAsync(task.Id, task);
        Assert.Equal("Begin", Assert.Single(await Store.GetSessionMessagesAsync(first.Key)).Message.Parts[0].Text);
        Assert.Equal("Later", Assert.Single(await Store.GetSessionMessagesAsync(next.Key)).Message.Parts[0].Text);
        Assert.Equal(2, (await Store.GetTaskSessionsAsync(task.Id)).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublicMessagesAreProjectedAtomicallyAndSanitizedWhetherBindingOrSnapshotArrivesFirst(bool bindFirst)
    {
        var active = await CreateActiveAsync();
        var store = Store;
        var task = Snapshot();
        task.Status.State = TaskState.AuthRequired;
        task.Status.Message = new Message
        {
            MessageId = "sign-in", Role = Role.Agent,
            Parts = [Part.FromText("Sign in: https://provider.example/private"),
                Part.FromData(JsonSerializer.SerializeToElement(new
                {
                    kind = "local_mcp_oauth", serverName = "calendar", authorizationUrl = "https://provider.example/private",
                    accessToken = "never-archive"
                }))]
        };
        if (!bindFirst) await store.SaveTaskAsync(task.Id, task);
        var segment = await store.BindTaskSessionAsync(task.Id, active.Key);
        await store.SaveTaskAsync(task.Id, task);
        await store.SaveTaskAsync(task.Id, task);
        var messages = await store.GetSessionMessagesAsync(active.Key);
        Assert.Equal(2, messages.Count);
        Assert.True((await store.GetActiveSessionAsync())!.LastActivityUtc >= messages.Max(message => message.ObservedUtc));
        Assert.DoesNotContain("https://provider.example/private", JsonSerializer.Serialize(messages));
        Assert.DoesNotContain("never-archive", JsonSerializer.Serialize(messages));
        Assert.Equal(task.ContextId, (await store.GetTaskAsync(task.Id))!.ContextId);
        await store.EndTaskSessionAsync(segment, "runtime-turn-returned");
        Assert.NotNull(Assert.Single(await store.GetTaskSessionsAsync(task.Id)).EndedUtc);
        var replacement = await store.PrepareSessionAsync("replacement", "explicit-new-session");
        await store.ActivateSessionAsync(replacement.Key);
        Assert.Empty(await store.GetSessionMessagesAsync(replacement.Key));
        await store.DeleteTaskAsync(task.Id);
        Assert.Empty(await store.GetTaskSessionsAsync(task.Id));
        Assert.Empty(await store.GetSessionMessagesAsync(active.Key));
        Assert.Equal(2, (await store.ListSessionsAsync()).Count);
    }
}
