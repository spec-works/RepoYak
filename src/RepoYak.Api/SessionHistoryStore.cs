using System.Globalization;
using System.Text.Json;
using A2A;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api;

public sealed record SessionHistoryRecord(string Key, string SdkSessionId, int Ordinal, string? PreviousKey,
    string State, string Availability, string Reason, DateTimeOffset? StartedUtc, DateTimeOffset? ClosedUtc,
    DateTimeOffset? LastActivityUtc, DateTimeOffset? LastResumedUtc, string Coverage);
public sealed record TaskSessionRecord(string SegmentId, string TaskId, string SessionKey,
    DateTimeOffset StartedUtc, DateTimeOffset? EndedUtc, string? Outcome);
public sealed record SessionHistoryMessage(string TaskId, string SourceKind, DateTimeOffset ObservedUtc, Message Message);

public sealed partial class SqliteTaskStore
{
    private const string SessionColumns = """
        session_key,sdk_id,ordinal,previous_key,state,availability,reason,started_utc,closed_utc,
        last_activity_utc,last_resumed_utc,coverage
        """;

    private static async Task InitializeSessionsAsync(SqliteConnection connection, SqliteTransaction transaction,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS sessions (
                owner TEXT NOT NULL REFERENCES history_agents(owner), session_key TEXT NOT NULL,
                sdk_id TEXT NOT NULL, ordinal INTEGER NOT NULL, previous_key TEXT,
                state TEXT NOT NULL, availability TEXT NOT NULL, reason TEXT NOT NULL,
                started_utc TEXT, closed_utc TEXT, last_activity_utc TEXT, last_resumed_utc TEXT,
                coverage TEXT NOT NULL, PRIMARY KEY(owner,session_key),
                UNIQUE(owner,sdk_id), UNIQUE(owner,ordinal),
                FOREIGN KEY(owner,previous_key) REFERENCES sessions(owner,session_key)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS active_session ON sessions(owner) WHERE state='active';
            CREATE TABLE IF NOT EXISTS task_sessions (
                owner TEXT NOT NULL, segment_id TEXT NOT NULL, task_id TEXT NOT NULL,
                session_key TEXT NOT NULL, started_utc TEXT NOT NULL, ended_utc TEXT, outcome TEXT,
                PRIMARY KEY(owner,segment_id),
                FOREIGN KEY(owner,session_key) REFERENCES sessions(owner,session_key)
            );
            CREATE INDEX IF NOT EXISTS task_session_lookup ON task_sessions(owner,task_id,started_utc);
            CREATE TABLE IF NOT EXISTS session_messages (
                owner TEXT NOT NULL, session_key TEXT NOT NULL, task_id TEXT NOT NULL,
                source_kind TEXT NOT NULL, message_id TEXT NOT NULL, observed_utc TEXT NOT NULL, message TEXT NOT NULL,
                PRIMARY KEY(owner,task_id,source_kind,message_id),
                FOREIGN KEY(owner,session_key) REFERENCES sessions(owner,session_key)
            );
            UPDATE sessions SET state='abandoned',reason='host-interrupted-during-preparation'
                WHERE state='preparing';
            UPDATE task_sessions SET outcome='host-interrupted-outcome-unknown' WHERE outcome IS NULL;
            PRAGMA user_version=2;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static SessionHistoryRecord ReadSession(SqliteDataReader reader)
    {
        DateTimeOffset? Date(int index) => reader.IsDBNull(index) ? null
            : DateTimeOffset.Parse(reader.GetString(index), CultureInfo.InvariantCulture);
        return new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2),
            reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4), reader.GetString(5),
            reader.GetString(6), Date(7), Date(8), Date(9), Date(10), reader.GetString(11));
    }

    private static async Task<SessionHistoryRecord?> ReadActiveAsync(SqliteConnection connection,
        SqliteTransaction? transaction, string owner, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SessionColumns} FROM sessions WHERE owner=$owner AND state='active';";
        command.Parameters.AddWithValue("$owner", owner);
        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadSession(reader) : null;
    }

    public Task<SessionHistoryRecord?> GetActiveSessionAsync(CancellationToken cancellationToken = default) =>
        RunAsync(connection => ReadActiveAsync(connection, null, owner, cancellationToken), cancellationToken);

    private static async Task<string?> ReadPredecessorAsync(SqliteConnection connection,
        SqliteTransaction transaction, string owner, CancellationToken token)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT session_key FROM sessions WHERE owner=$owner AND state IN ('active','closed')
            ORDER BY ordinal DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$owner", owner);
        return await command.ExecuteScalarAsync(token) as string;
    }

    public Task RetireSessionAsync(string key, CancellationToken token = default) =>
        RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE sessions SET state='closed',closed_utc=$now
                WHERE owner=$owner AND session_key=$key AND state='active';
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$key", key);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            if (await command.ExecuteNonQueryAsync(token) != 1)
                throw new InvalidOperationException("Cannot retire an inactive session.");
            return true;
        }, token);

    public Task<List<SessionHistoryRecord>> ListSessionsAsync(int limit = 100, int offset = 0,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(limit, offset);
        return RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT {SessionColumns} FROM sessions WHERE owner=$owner ORDER BY ordinal LIMIT $limit OFFSET $offset;";
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$limit", limit);
            command.Parameters.AddWithValue("$offset", offset);
            var sessions = new List<SessionHistoryRecord>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken)) sessions.Add(ReadSession(reader));
            return sessions;
        }, cancellationToken);
    }

    public Task<SessionHistoryRecord> PrepareSessionAsync(string sdkId, string reason,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sdkId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            var previous = await ReadPredecessorAsync(connection, transaction, owner, cancellationToken);
            var prepared = await InsertSessionAsync(connection, transaction, sdkId, previous,
                "preparing", reason, null, cancellationToken);
            transaction.Commit();
            return prepared;
        }, cancellationToken);
    }

    private async Task<SessionHistoryRecord> InsertSessionAsync(SqliteConnection connection,
        SqliteTransaction transaction, string sdkId, string? previous, string state, string reason,
        DateTimeOffset? started, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(MAX(ordinal),0)+1 FROM sessions WHERE owner=$owner;";
        command.Parameters.AddWithValue("$owner", owner);
        var ordinal = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        var session = new SessionHistoryRecord(Guid.NewGuid().ToString("N"), sdkId, ordinal, previous,
            state, "unknown", reason, started, null, null, null, "public-task-projection-only");
        command.CommandText = """
            INSERT INTO sessions(owner,session_key,sdk_id,ordinal,previous_key,state,availability,reason,
                started_utc,coverage) VALUES($owner,$key,$sdk,$ordinal,$previous,$state,'unknown',$reason,$started,$coverage);
            """;
        command.Parameters.AddWithValue("$key", session.Key);
        command.Parameters.AddWithValue("$sdk", sdkId);
        command.Parameters.AddWithValue("$ordinal", ordinal);
        command.Parameters.AddWithValue("$previous", (object?)previous ?? DBNull.Value);
        command.Parameters.AddWithValue("$state", state);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$started", (object?)started?.ToString("O") ?? DBNull.Value);
        command.Parameters.AddWithValue("$coverage", session.Coverage);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return session;
    }

    public Task ImportLegacySessionAsync(string sdkId, bool replaceActive = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sdkId);
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            var active = await ReadActiveAsync(connection, transaction, owner, cancellationToken);
            if (active?.SdkSessionId == sdkId || (active is not null && !replaceActive)) return false;
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT count(*) FROM sessions WHERE owner=$owner AND sdk_id=$sdk;";
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$sdk", sdkId);
            if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) != 0)
                throw new InvalidOperationException("The session pointer references an already archived conversation.");
            await CloseActiveAsync(connection, transaction, owner, cancellationToken);
            await InsertSessionAsync(connection, transaction, sdkId, active?.Key, "active", "legacy-pointer-import",
                null, cancellationToken);
            transaction.Commit();
            return true;
        }, cancellationToken);
    }

    public Task ActivateSessionAsync(string key, CancellationToken cancellationToken = default, DailySessionDay? day = null) =>
        RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT previous_key FROM sessions WHERE owner=$owner AND session_key=$key AND state='preparing';";
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$key", key);
            var predecessor = await command.ExecuteScalarAsync(cancellationToken);
            if (predecessor is null) throw new InvalidOperationException("Session is not awaiting activation.");
            var previous = await ReadPredecessorAsync(connection, transaction, owner, cancellationToken);
            if ((predecessor is DBNull ? null : (string)predecessor) != previous)
                throw new InvalidOperationException("The active session changed during preparation.");
            await CloseActiveAsync(connection, transaction, owner, cancellationToken);
            command.CommandText = """
                UPDATE sessions SET state='active',availability='available',started_utc=$now
                    WHERE owner=$owner AND session_key=$key;
                """;
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            if (day is not null)
            {
                command.CommandText = """
                    INSERT INTO session_days(owner,session_key,day,policy,interval) VALUES($owner,$key,$day,$policy,$interval);
                    """;
                command.Parameters.AddWithValue("$day", day.Day);
                command.Parameters.AddWithValue("$policy", MemoryPolicyKey(day.Interval));
                command.Parameters.AddWithValue("$interval", JsonSerializer.Serialize(day.Interval));
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            transaction.Commit();
            return true;
        }, cancellationToken);

    private static async Task CloseActiveAsync(SqliteConnection connection, SqliteTransaction transaction,
        string owner, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE sessions SET state='closed',closed_utc=$now WHERE owner=$owner AND state='active';";
        command.Parameters.AddWithValue("$owner", owner);
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task RecordSessionResumeAsync(string key, bool available, CancellationToken cancellationToken = default) =>
        RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE sessions SET availability=$availability,
                    last_resumed_utc=CASE WHEN $availability='available' THEN $now ELSE last_resumed_utc END
                WHERE owner=$owner AND session_key=$key AND state='active';
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$key", key);
            command.Parameters.AddWithValue("$availability", available ? "available" : "unavailable");
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
                throw new InvalidOperationException("Cannot resume an inactive session.");
            return true;
        }, cancellationToken);

    public Task AbandonSessionAsync(string key, CancellationToken cancellationToken = default) =>
        RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE sessions SET state='abandoned',reason='session-preparation-failed'
                    WHERE owner=$owner AND session_key=$key AND state='preparing';
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$key", key);
            await command.ExecuteNonQueryAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<string> BindTaskSessionAsync(string taskId, string sessionKey,
        CancellationToken cancellationToken = default) =>
        RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            var active = await ReadActiveAsync(connection, transaction, owner, cancellationToken);
            if (active?.Key != sessionKey || active.Availability != "available")
                throw new InvalidOperationException("Task execution must bind to the selected available session.");
            var segment = Guid.NewGuid().ToString("N");
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            // The producer can select a session before the A2A consumer persists its first queued snapshot.
            command.CommandText = """
                INSERT INTO task_sessions(owner,segment_id,task_id,session_key,started_utc)
                    VALUES($owner,$segment,$task,$session,$now);
                UPDATE sessions SET last_activity_utc=$now WHERE owner=$owner AND session_key=$session;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$segment", segment);
            command.Parameters.AddWithValue("$task", taskId);
            command.Parameters.AddWithValue("$session", sessionKey);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            command.CommandText = "SELECT snapshot FROM tasks WHERE owner=$owner AND id=$task;";
            if (await command.ExecuteScalarAsync(cancellationToken) is string snapshot)
                await ProjectSessionMessagesAsync(connection, transaction, owner, Deserialize(snapshot), cancellationToken);
            transaction.Commit();
            return segment;
        }, cancellationToken);

    public Task EndTaskSessionAsync(string segmentId, string outcome, CancellationToken cancellationToken = default) =>
        RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE sessions SET last_activity_utc=$now WHERE owner=$owner AND session_key=(
                    SELECT session_key FROM task_sessions WHERE owner=$owner AND segment_id=$segment AND outcome IS NULL);
                UPDATE task_sessions SET ended_utc=$now,outcome=$outcome
                    WHERE owner=$owner AND segment_id=$segment AND outcome IS NULL;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$segment", segmentId);
            command.Parameters.AddWithValue("$outcome", outcome);
            command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            transaction.Commit();
            return true;
        }, cancellationToken);

    public Task<List<TaskSessionRecord>> GetTaskSessionsAsync(string taskId, CancellationToken cancellationToken = default) =>
        RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT segment_id,task_id,session_key,started_utc,ended_utc,outcome FROM task_sessions
                    WHERE owner=$owner AND task_id=$task ORDER BY started_utc,segment_id LIMIT 100;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$task", taskId);
            var segments = new List<TaskSessionRecord>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                segments.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                    DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
                    reader.IsDBNull(4) ? null : DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
                    reader.IsDBNull(5) ? null : reader.GetString(5)));
            return segments;
        }, cancellationToken);

    private static async Task ProjectSessionMessagesAsync(SqliteConnection connection, SqliteTransaction transaction,
        string owner, AgentTask task, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT session_key FROM task_sessions WHERE owner=$owner AND task_id=$task
                ORDER BY started_utc DESC,segment_id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$owner", owner);
        command.Parameters.AddWithValue("$task", task.Id);
        if (await command.ExecuteScalarAsync(cancellationToken) is not string key) return;
        var messages = (task.History ?? []).Concat(task.Status.Message is { } status ? [status] : [])
            .Select(message => (Kind: "task-message", Message: message))
            .Concat((task.Artifacts ?? []).Select(artifact => (Kind: "task-artifact", Message: new Message
            {
                MessageId = artifact.ArtifactId, TaskId = task.Id, ContextId = task.ContextId,
                Role = Role.Agent, Parts = artifact.Parts
            })));
        foreach (var (kind, message) in messages)
        {
            using var write = connection.CreateCommand();
            write.Transaction = transaction;
            write.CommandText = """
                INSERT INTO session_messages(owner,session_key,task_id,source_kind,message_id,observed_utc,message)
                    VALUES($owner,$session,$task,$kind,$id,$now,$message)
                ON CONFLICT(owner,task_id,source_kind,message_id) DO UPDATE SET message=$message;
                """;
            write.Parameters.AddWithValue("$owner", owner);
            write.Parameters.AddWithValue("$session", key);
            write.Parameters.AddWithValue("$task", task.Id);
            write.Parameters.AddWithValue("$kind", kind);
            write.Parameters.AddWithValue("$id", message.MessageId);
            write.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
            write.Parameters.AddWithValue("$message", JsonSerializer.Serialize(message, A2AJsonUtilities.DefaultOptions));
            await write.ExecuteNonQueryAsync(cancellationToken);
        }
        command.CommandText = "UPDATE sessions SET last_activity_utc=$now WHERE owner=$owner AND session_key=$session;";
        command.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$session", key);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task<List<SessionHistoryMessage>> GetSessionMessagesAsync(string sessionKey, int limit = 50, int offset = 0,
        CancellationToken cancellationToken = default)
    {
        ValidatePage(limit, offset);
        return RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT task_id,source_kind,observed_utc,message FROM session_messages WHERE owner=$owner AND session_key=$session
                    ORDER BY observed_utc,task_id,source_kind,message_id LIMIT $limit OFFSET $offset;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$session", sessionKey);
            command.Parameters.AddWithValue("$limit", limit);
            command.Parameters.AddWithValue("$offset", offset);
            var messages = new List<SessionHistoryMessage>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                messages.Add(new(reader.GetString(0), reader.GetString(1),
                    DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture),
                    JsonSerializer.Deserialize<Message>(reader.GetString(3), A2AJsonUtilities.DefaultOptions)!));
            return messages;
        }, cancellationToken);
    }

    private static void ValidatePage(int limit, int offset)
    {
        if (limit is < 1 or > 100 || offset < 0) throw new ArgumentOutOfRangeException(nameof(limit));
    }
}
