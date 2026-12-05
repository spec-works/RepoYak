using System.Text.Json;
using A2A;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;

namespace RepoYak.Api.Tests;

public sealed class HistoryQueriesTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "RepoYakRecall-" + Guid.NewGuid().ToString("N"));
    private string Database => Path.Combine(_root, "history.db");
    private SqliteTaskStore Store => new(Database, "owner");
    private static HistoryInterval Day => new HistoryQueryPolicy("UTC").Resolve("2026-11-29", "2026-11-29");

    public async Task InitializeAsync()
    {
        await SqliteTaskStore.InitializeAsync(Database, CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "owner", "host", new("agent", _root), CancellationToken.None);
        await SqliteTaskStore.RegisterOwnerAsync(Database, "other", "host", new("other", _root), CancellationToken.None);
    }

    public Task DisposeAsync() { Directory.Delete(_root, true); return Task.CompletedTask; }

    private async Task Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static AgentTask Snapshot(string id, string text = "Recall migration decision") => new()
    {
        Id = id, ContextId = "caller",
        Status = new A2A.TaskStatus { State = TaskState.Working, Timestamp = DateTimeOffset.Parse("2026-11-29T01:00:00Z") },
        History = [new Message { MessageId = id + "-request", Role = Role.User, Parts = [Part.FromText(text)] }]
    };

    private async Task<string> Active(SqliteTaskStore? store = null, string sdk = "sdk")
    {
        store ??= Store;
        var record = await store.PrepareSessionAsync(sdk, "first-task");
        await store.ActivateSessionAsync(record.Key);
        return record.Key;
    }

    private async Task DateEverything()
    {
        await Execute("""
            UPDATE tasks SET created_utc='2026-11-29T01:00:00.0000000+00:00',updated_utc='2026-11-29T02:00:00.0000000+00:00',
                completed_utc=CASE WHEN completed_utc IS NOT NULL THEN '2026-11-29T02:00:00.0000000+00:00' END;
            UPDATE task_transitions SET observed_utc='2026-11-29T01:00:00.0000000+00:00';
            UPDATE sessions SET started_utc='2026-11-29T00:00:00.0000000+00:00',
                closed_utc=NULL,last_activity_utc=NULL,last_resumed_utc=NULL;
            UPDATE task_sessions SET started_utc='2026-11-29T01:00:00.0000000+00:00',ended_utc=NULL;
            UPDATE session_messages SET observed_utc='2026-11-29T01:00:00.0000000+00:00';
            """);
    }

    [Fact]
    public async Task SearchReadAndCountsAreOwnerScopedAndWorkAfterRotationWithoutResumingSessions()
    {
        var store = Store;
        var session = await Active(store);
        var task = Snapshot("task");
        await store.SaveTaskAsync(task.Id, task);
        await store.BindTaskSessionAsync(task.Id, session);
        task.Status.State = TaskState.Completed;
        task.Artifacts = [new Artifact { ArtifactId = "result", Parts = [Part.FromText("Migration approved")] }];
        await store.SaveTaskAsync(task.Id, task);
        var next = await Active(store, "next");
        await store.BindTaskSessionAsync(task.Id, next);
        var other = new SqliteTaskStore(Database, "other");
        var otherSession = await Active(other, "sdk");
        await other.SaveTaskAsync("private", Snapshot("private", "Private migration decision"));
        await other.BindTaskSessionAsync("private", otherSession);
        await DateEverything();
        await Execute("""
            UPDATE task_sessions SET started_utc='2026-11-29T02:00:00.0000000+00:00'
            WHERE session_key IN (SELECT session_key FROM sessions WHERE sdk_id='next');
            """);

        var match = Assert.Single((await store.SearchHistoryAsync(Day, "migration", "completed")).Items);
        Assert.Equal("task", match.TaskId);
        Assert.Equal(next, match.SessionKey);
        Assert.Equal("Completed", match.State);
        var read = await store.ReadHistoryAsync(session);
        Assert.Equal(2, read.Messages.Count);
        Assert.All(read.Messages, message => Assert.Equal(session, message.SessionKey));
        Assert.Contains(read.Messages, message => message.SourceKind == "task-artifact" && message.MessageId == "result");
        var readPage = await store.ReadHistoryAsync(session, limit: 1);
        var readNext = await store.ReadHistoryAsync(session, limit: 1, offset: readPage.NextOffset!.Value);
        Assert.NotEqual(readPage.Messages[0].MessageId, readNext.Messages[0].MessageId);
        Assert.Null(readNext.NextOffset);
        var counts = await store.CountHistoryAsync(Day);
        Assert.Equal(1, counts.CreatedTasks);
        Assert.Equal(1, counts.TasksWithActivity);
        Assert.Equal(1, counts.TerminalTasksByState["Completed"]);
        Assert.Equal(2, counts.PublicMessages);
        Assert.Equal(next, (await store.GetActiveSessionAsync())!.Key);
        Assert.Null((await other.ReadHistoryAsync(session)).Session);
        Assert.Null((await other.ReadHistoryAsync("task", "task")).Task);
        Assert.Empty((await store.ReadHistoryAsync(otherSession)).Messages);
    }

    [Fact]
    public async Task DateQueriesUseHalfOpenActualActivityAndObservedTerminalTimesNotSessionLifetimes()
    {
        var session = await Active();
        var task = Snapshot("overnight");
        await Store.SaveTaskAsync(task.Id, task);
        await Store.BindTaskSessionAsync(task.Id, session);
        task.Status.State = TaskState.Completed;
        await Store.SaveTaskAsync(task.Id, task);
        await DateEverything();
        await Execute("""
            UPDATE tasks SET created_utc='2026-11-28T23:00:00.0000000+00:00',completed_utc='2026-11-30T00:00:00.0000000+00:00';
            UPDATE task_transitions SET observed_utc='2026-11-28T23:00:00.0000000+00:00';
            UPDATE sessions SET started_utc='2026-11-28T23:00:00.0000000+00:00';
            UPDATE task_sessions SET started_utc='2026-11-28T23:30:00.0000000+00:00',ended_utc='2026-11-29T00:00:00.0000000+00:00';
            UPDATE session_messages SET observed_utc='2026-11-29T00:00:00.0000000+00:00';
            """);
        Assert.Single((await Store.SearchHistoryAsync(Day)).Items);
        Assert.Empty((await Store.SearchHistoryAsync(Day, dateField: "created")).Items);
        Assert.Empty((await Store.SearchHistoryAsync(Day, dateField: "terminal")).Items);
        Assert.Single((await Store.FindHistorySessionsAsync(Day)).Items);
        var counts = await Store.CountHistoryAsync(Day);
        Assert.Equal(0, counts.CreatedTasks);
        Assert.Empty(counts.TerminalTasksByState);
        Assert.Equal(1, counts.TasksWithActivity);
        await Execute("""
            UPDATE task_sessions SET ended_utc=NULL;
            UPDATE session_messages SET observed_utc='2026-11-30T00:00:00.0000000+00:00';
            """);
        Assert.Empty((await Store.FindHistorySessionsAsync(Day)).Items);
        await Execute("UPDATE sessions SET last_activity_utc='2026-11-29T23:00:00.0000000+00:00';");
        Assert.Single((await Store.FindHistorySessionsAsync(Day)).Items);
    }

    [Fact]
    public async Task RecallReadsOnlySanitizedDiskTextWhileSignInLinksRemainLive()
    {
        var store = Store;
        var session = await Active(store);
        var task = Snapshot("auth");
        task.Status.State = TaskState.AuthRequired;
        task.Status.Message = new Message
        {
            MessageId = "signin", Role = Role.Agent, Parts =
            [
                Part.FromText("Open https://provider.example/secret-link"),
                Part.FromData(JsonSerializer.SerializeToElement(new
                {
                    kind = "local_mcp_oauth", serverName = "calendar",
                    authorizationUrl = "https://provider.example/secret-link", accessToken = "private-token"
                }))
            ]
        };
        await store.SaveTaskAsync(task.Id, task);
        await store.BindTaskSessionAsync(task.Id, session);
        await DateEverything();
        Assert.Contains("secret-link", JsonSerializer.Serialize(await store.GetTaskAsync(task.Id)));
        var read = JsonSerializer.Serialize(await store.ReadHistoryAsync(task.Id, "task"));
        Assert.DoesNotContain("secret-link", read);
        Assert.DoesNotContain("private-token", read);
        Assert.Empty((await store.SearchHistoryAsync(Day, "secret-link")).Items);
        Assert.Empty((await store.SearchHistoryAsync(Day, "private-token")).Items);
    }

    [Fact]
    public async Task PagingAndExcerptsAreBoundedAndUnboundLegacyTasksRemainReadable()
    {
        await Store.SaveTaskAsync("a", Snapshot("a", new string('x', 2000) + "needle"));
        await Store.SaveTaskAsync("b", Snapshot("b"));
        await DateEverything();
        var first = await Store.SearchHistoryAsync(Day, limit: 1);
        var second = await Store.SearchHistoryAsync(Day, limit: 1, offset: first.NextOffset!.Value);
        Assert.NotEqual(first.Items[0].TaskId, second.Items[0].TaskId);
        Assert.Null(second.NextOffset);
        var match = Assert.Single((await Store.SearchHistoryAsync(Day, "needle")).Items);
        Assert.Contains("needle", match.Excerpt);
        Assert.True(match.Excerpt.Length <= 1200);
        var read = await Store.ReadHistoryAsync("a", "task");
        Assert.Null(read.Task!.SessionKey);
        Assert.Null(read.Messages[0].ObservedUtc);
        Assert.True(read.Messages[0].Truncated);
        Assert.Equal(1200, read.Messages[0].Text.Length);
        await Store.ImportLegacySessionAsync("undated");
        Assert.Empty((await Store.FindHistorySessionsAsync(Day)).Items);
        await Assert.ThrowsAsync<ArgumentException>(() => Store.SearchHistoryAsync(Day, limit: 11));
        await Assert.ThrowsAsync<ArgumentException>(() => Store.SearchHistoryAsync(Day, new string('x', 201)));
        await Assert.ThrowsAsync<ArgumentException>(() => Store.SearchHistoryAsync(Day, taskState: "invalid"));
        await Assert.ThrowsAsync<ArgumentException>(() => Store.ReadHistoryAsync("a", limit: 11));
        Assert.Empty((await Store.SearchHistoryAsync(Day, "' OR 1=1 --")).Items);
        await Assert.ThrowsAsync<ArgumentException>(() => Store.CountHistoryAsync(Day with { EndUtc = Day.StartUtc }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.SearchHistoryAsync(Day,
            cancellationToken: new CancellationToken(true)));
        Assert.Equal(2, (await Store.CountHistoryAsync(Day)).CreatedTasks);
    }

    [Fact]
    public async Task ToolsExecuteRecallWithoutOwnerOrSqlArgumentsAndDoNotAdvanceHistory()
    {
        await Store.SaveTaskAsync("task", Snapshot("task"));
        await DateEverything();
        var tools = new SessionHistoryTools(Store, new HistoryQueryPolicy("UTC")).Create();
        var search = Assert.Single(tools, tool => tool.Name == "search_history");
        Assert.DoesNotContain("owner", search.JsonSchema.ToString());
        Assert.DoesNotContain("sql", search.JsonSchema.ToString());
        var result = await search.InvokeAsync(new AIFunctionArguments
        {
            ["fromDate"] = "2026-11-29", ["toDate"] = "2026-11-29", ["text"] = "migration"
        });
        var page = Assert.IsType<JsonElement>(result).Deserialize<HistoryPage<HistoryTaskMatch>>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal("task", Assert.Single(page.Items).TaskId);
        var before = await Store.CountHistoryAsync(Day);
        await tools.Single(tool => tool.Name == "read_history").InvokeAsync(new AIFunctionArguments
        {
            ["reference"] = "task", ["kind"] = "task"
        });
        var after = await Store.CountHistoryAsync(Day);
        Assert.Equal(before.CreatedTasks, after.CreatedTasks);
        Assert.Equal(before.PublicMessages, after.PublicMessages);
        foreach (var name in new[] { "history_statistics", "list_history_sessions" })
        {
            Assert.IsType<JsonElement>(await tools.Single(tool => tool.Name == name).InvokeAsync(new AIFunctionArguments
            {
                ["fromDate"] = "2026-11-29", ["toDate"] = "2026-11-29"
            }));
        }
    }

    [Fact]
    public async Task ChangingQueryPolicyChangesSelectionWithoutRewritingHistory()
    {
        await Store.SaveTaskAsync("task", Snapshot("task"));
        await DateEverything();
        var workday = new HistoryQueryPolicy("UTC", "04:00").Resolve("2026-11-29", "2026-11-29", "workday");
        Assert.Single((await Store.SearchHistoryAsync(Day)).Items);
        Assert.Empty((await Store.SearchHistoryAsync(workday)).Items);
        Assert.Single((await Store.SearchHistoryAsync(Day)).Items);
    }

    [Fact]
    public async Task SearchIncludesRetainedPublicProjectionButNeverNestedNonTextData()
    {
        var store = Store;
        var session = await Active(store);
        var task = Snapshot("task");
        task.History![0].Parts.Add(Part.FromData(JsonSerializer.SerializeToElement(new { text = "data-only-token" })));
        task.Status.Message = new Message
        {
            MessageId = "first-status", Role = Role.Agent, Parts = [Part.FromText("Original approval decision")]
        };
        await store.SaveTaskAsync(task.Id, task);
        await store.BindTaskSessionAsync(task.Id, session);
        task.Status.Message = new Message
        {
            MessageId = "later-status", Role = Role.Agent, Parts = [Part.FromText("Other progress")]
        };
        await store.SaveTaskAsync(task.Id, task);
        await DateEverything();
        var match = Assert.Single((await store.SearchHistoryAsync(Day, "Original approval")).Items);
        Assert.Contains("Original approval", match.Excerpt);
        Assert.Empty((await store.SearchHistoryAsync(Day, "data-only-token")).Items);
    }

    [Fact]
    public async Task DateBoundariesRetainSubmillisecondPrecisionAndNormalizeQueryOffsets()
    {
        await Store.SaveTaskAsync("task", Snapshot("task"));
        await DateEverything();
        await Execute("UPDATE tasks SET created_utc='2026-11-28T23:59:59.9999999+00:00';");
        Assert.Empty((await Store.SearchHistoryAsync(Day, dateField: "created")).Items);
        await Execute("UPDATE tasks SET created_utc='2026-11-29T23:59:59.9999999+00:00';");
        var offsetInterval = Day with
        {
            StartUtc = Day.StartUtc.ToOffset(TimeSpan.FromHours(-5)),
            EndUtc = Day.EndUtc.ToOffset(TimeSpan.FromHours(-5))
        };
        Assert.Single((await Store.SearchHistoryAsync(offsetInterval, dateField: "created")).Items);
        await Execute("UPDATE tasks SET created_utc='2026-11-30T00:00:00.0000000+00:00';");
        Assert.Empty((await Store.SearchHistoryAsync(Day, dateField: "created")).Items);
    }

    [Fact]
    public async Task OffsetBudgetReportsPartialCoverageInsteadOfAnUnusableNextPage()
    {
        await Store.SaveTaskAsync("seed", Snapshot("seed"));
        await DateEverything();
        await Execute("""
            WITH RECURSIVE n(x) AS (SELECT 0 UNION ALL SELECT x+1 FROM n WHERE x<10011)
            INSERT INTO tasks(owner,id,context_id,state,created_utc,updated_utc,completed_utc,status_ticks,revision,snapshot)
            SELECT owner,'page-' || printf('%05d',x),context_id,state,created_utc,updated_utc,completed_utc,status_ticks,
                revision,json_set(snapshot,'$.id','page-' || printf('%05d',x))
            FROM tasks,n WHERE id='seed';
            """);
        var page = await Store.SearchHistoryAsync(Day, dateField: "created", limit: 10, offset: 10000);
        Assert.Equal(10, page.Items.Count);
        Assert.Null(page.NextOffset);
        Assert.True(page.PaginationLimited);
    }
}
