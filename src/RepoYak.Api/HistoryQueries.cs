using System.Globalization;
using System.Text.Json;
using A2A;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api;

public sealed record HistoryPage<T>(HistoryInterval Interval, string Coverage, List<T> Items, int? NextOffset,
    bool PaginationLimited = false);
public sealed record HistoryTaskMatch(string TaskId, string State, DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc, DateTimeOffset? TerminalObservedUtc, string? SessionKey, string Excerpt);
public sealed record HistoryText(string TaskId, string? SessionKey, string SourceKind, string MessageId,
    string Role, DateTimeOffset? ObservedUtc, string Text, bool Truncated);
public sealed record HistoryRead(string Coverage, string Reference, HistoryTaskMatch? Task,
    SessionHistoryRecord? Session, List<HistoryText> Messages, int? NextOffset, bool PaginationLimited = false);
public sealed record HistoryCounts(HistoryInterval Interval, string Coverage, long CreatedTasks,
    long TasksWithActivity, Dictionary<string, long> TerminalTasksByState, long SessionsWithActivity, long PublicMessages,
    string TerminalTimeBasis = "first durable terminal observation, not inferred SDK completion");

public sealed partial class SqliteTaskStore
{
    private const string RecallCoverage = "sanitized-public-task-history-only; no full SDK transcript or pre-upgrade backfill";

    // Observations use canonical UTC "O" text; lexical comparison preserves submillisecond boundaries.
    private static string InInterval(string column) =>
        $"({column}>=$from AND {column}<$to)";

    private static string TextMatch(string json) => $"""
        EXISTS(SELECT 1 FROM (
            SELECT value FROM json_each({json},'$.parts')
            UNION ALL SELECT value FROM json_each({json},'$.status.message.parts')
            UNION ALL SELECT p.value FROM json_each({json},'$.history') m, json_each(m.value,'$.parts') p
            UNION ALL SELECT p.value FROM json_each({json},'$.artifacts') a, json_each(a.value,'$.parts') p
        ) p WHERE json_type(p.value,'$.text')='text'
            AND instr(lower(json_extract(p.value,'$.text')),lower($text))>0)
        """;

    private static void QueryParameters(SqliteCommand command, string owner, HistoryInterval interval)
    {
        command.Parameters.AddWithValue("$owner", owner);
        command.Parameters.AddWithValue("$from", interval.StartUtc.ToUniversalTime().ToString("O"));
        command.Parameters.AddWithValue("$to", interval.EndUtc.ToUniversalTime().ToString("O"));
    }

    private static string TaskActivity => $"""
        (EXISTS(SELECT 1 FROM task_transitions tt WHERE tt.owner=t.owner AND tt.task_id=t.id
            AND {InInterval("tt.observed_utc")})
        OR EXISTS(SELECT 1 FROM task_sessions ts WHERE ts.owner=t.owner AND ts.task_id=t.id
            AND ({InInterval("ts.started_utc")} OR {InInterval("ts.ended_utc")}))
        OR EXISTS(SELECT 1 FROM session_messages sm WHERE sm.owner=t.owner AND sm.task_id=t.id
            AND {InInterval("sm.observed_utc")}))
        """;

    private static string SessionActivity => $"""
        ({InInterval("s.started_utc")} OR {InInterval("s.closed_utc")}
        OR {InInterval("s.last_activity_utc")} OR {InInterval("s.last_resumed_utc")}
        OR EXISTS(SELECT 1 FROM task_sessions ts WHERE ts.owner=s.owner AND ts.session_key=s.session_key
            AND ({InInterval("ts.started_utc")} OR {InInterval("ts.ended_utc")}))
        OR EXISTS(SELECT 1 FROM session_messages sm WHERE sm.owner=s.owner AND sm.session_key=s.session_key
            AND {InInterval("sm.observed_utc")}))
        """;

    private static void RecallPage(int limit, int offset, int maximum = 20)
    {
        if (limit < 1 || limit > maximum || offset < 0 || offset > 10000)
            throw new ArgumentException($"limit must be 1-{maximum}; offset must be 0-10000.");
    }

    private static string? NormalizeState(string? state)
    {
        if (state is null) return null;
        return Enum.TryParse<TaskState>(state, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed.ToString() : throw new ArgumentException("Unknown taskState.");
    }

    public Task<HistoryPage<SessionHistoryRecord>> FindHistorySessionsAsync(HistoryInterval interval,
        int limit = 20, int offset = 0, CancellationToken cancellationToken = default)
    {
        interval.Validate();
        RecallPage(limit, offset);
        return RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT {SessionColumns} FROM sessions s WHERE owner=$owner AND {SessionActivity}
                ORDER BY ordinal DESC LIMIT $limit OFFSET $offset;
                """;
            QueryParameters(command, owner, interval);
            command.Parameters.AddWithValue("$limit", limit + 1);
            command.Parameters.AddWithValue("$offset", offset);
            var items = new List<SessionHistoryRecord>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken)) items.Add(ReadSession(reader));
            var more = items.Count > limit;
            if (more) items.RemoveAt(limit);
            return new HistoryPage<SessionHistoryRecord>(interval, RecallCoverage, items,
                more && offset + limit <= 10000 ? offset + limit : null, more && offset + limit > 10000);
        }, cancellationToken);
    }

    public Task<HistoryPage<HistoryTaskMatch>> SearchHistoryAsync(HistoryInterval interval, string? text = null,
        string? taskState = null, string dateField = "activity", int limit = 10, int offset = 0,
        CancellationToken cancellationToken = default)
    {
        interval.Validate();
        RecallPage(limit, offset, 10);
        if (text is { Length: > 200 }) throw new ArgumentException("text must contain at most 200 characters.");
        taskState = NormalizeState(taskState);
        var dateFilter = dateField switch
        {
            "activity" => TaskActivity,
            "created" => InInterval("t.created_utc"),
            "terminal" => InInterval("t.completed_utc"),
            _ => throw new ArgumentException("dateField must be activity, created, or terminal.")
        };
        return RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT t.id,t.state,t.created_utc,t.updated_utc,t.completed_utc,
                    (SELECT session_key FROM task_sessions ts WHERE ts.owner=t.owner AND ts.task_id=t.id
                        ORDER BY started_utc DESC,segment_id DESC LIMIT 1),t.snapshot,
                    (SELECT sm.message FROM session_messages sm WHERE sm.owner=t.owner AND sm.task_id=t.id
                        AND $text IS NOT NULL AND {TextMatch("sm.message")}
                        ORDER BY observed_utc,source_kind,message_id LIMIT 1)
                FROM tasks t WHERE t.owner=$owner AND {dateFilter}
                    AND ($state IS NULL OR t.state=$state)
                    AND ($text IS NULL OR {TextMatch("t.snapshot")}
                        OR EXISTS(SELECT 1 FROM session_messages sm WHERE sm.owner=t.owner AND sm.task_id=t.id
                            AND {TextMatch("sm.message")}))
                ORDER BY t.updated_utc DESC,t.id LIMIT $limit OFFSET $offset;
                """;
            QueryParameters(command, owner, interval);
            command.Parameters.AddWithValue("$state", (object?)taskState ?? DBNull.Value);
            command.Parameters.AddWithValue("$text", string.IsNullOrEmpty(text) ? DBNull.Value : text);
            command.Parameters.AddWithValue("$limit", limit + 1);
            command.Parameters.AddWithValue("$offset", offset);
            var items = new List<HistoryTaskMatch>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var task = Deserialize(reader.GetString(6));
                var excerpt = TaskTexts(task, text).Select(x => x.Text)
                    .FirstOrDefault(value => text is null || value.Contains(text, StringComparison.OrdinalIgnoreCase)) ?? "";
                if (excerpt.Length == 0 && !reader.IsDBNull(7))
                {
                    var message = JsonSerializer.Deserialize<Message>(reader.GetString(7), A2AJsonUtilities.DefaultOptions)!;
                    excerpt = Clip(string.Join("\n", message.Parts.Select(part => part.Text).Where(value => value is not null)),
                        text).Text;
                }
                items.Add(TaskMatch(reader, Clip(excerpt).Text));
            }
            var more = items.Count > limit;
            if (more) items.RemoveAt(limit);
            return new HistoryPage<HistoryTaskMatch>(interval, RecallCoverage, items,
                more && offset + limit <= 10000 ? offset + limit : null, more && offset + limit > 10000);
        }, cancellationToken);
    }

    private static HistoryTaskMatch TaskMatch(SqliteDataReader reader, string excerpt = "") =>
        new(reader.GetString(0), reader.GetString(1), ParseUtc(reader.GetString(2)), ParseUtc(reader.GetString(3)),
            reader.IsDBNull(4) ? null : ParseUtc(reader.GetString(4)),
            reader.IsDBNull(5) ? null : reader.GetString(5), excerpt);

    private static DateTimeOffset ParseUtc(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture);
    private static (string Text, bool Truncated) Clip(string value, string? query = null)
    {
        if (value.Length <= 1200) return (value, false);
        var match = query is null ? 0 : value.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        var start = Math.Clamp(match - 200, 0, value.Length - 1200);
        return (value.Substring(start, 1200), true);
    }

    private static IEnumerable<HistoryText> TaskTexts(AgentTask task, string? query = null)
    {
        var messages = (task.History ?? []).Concat(task.Status.Message is { } status ? [status] : [])
            .DistinctBy(message => message.MessageId);
        foreach (var message in messages)
        {
            var clipped = Clip(string.Join("\n", message.Parts.Select(part => part.Text).Where(text => text is not null)), query);
            yield return new(task.Id, null, "task-message", message.MessageId, message.Role.ToString(),
                null, clipped.Text, clipped.Truncated);
        }
        foreach (var artifact in task.Artifacts ?? [])
        {
            var clipped = Clip(string.Join("\n", artifact.Parts.Select(part => part.Text).Where(text => text is not null)), query);
            yield return new(task.Id, null, "task-artifact", artifact.ArtifactId, "Agent",
                null, clipped.Text, clipped.Truncated);
        }
    }

    public Task<HistoryRead> ReadHistoryAsync(string reference, string kind = "session", int limit = 10,
        int offset = 0, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        if (reference.Length > 256) throw new ArgumentException("History reference is too long.");
        RecallPage(limit, offset, 10);
        if (kind is not ("session" or "task")) throw new ArgumentException("kind must be session or task.");
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$ref", reference);
            SessionHistoryRecord? session = null;
            HistoryTaskMatch? task = null;
            List<HistoryText>? fallback = null;
            if (kind == "session")
            {
                command.CommandText = $"SELECT {SessionColumns} FROM sessions WHERE owner=$owner AND session_key=$ref;";
                using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken)) session = ReadSession(reader);
            }
            else
            {
                command.CommandText = """
                    SELECT id,state,created_utc,updated_utc,completed_utc,
                        (SELECT session_key FROM task_sessions ts WHERE ts.owner=t.owner AND ts.task_id=t.id
                            ORDER BY started_utc DESC,segment_id DESC LIMIT 1),snapshot
                    FROM tasks t WHERE owner=$owner AND id=$ref;
                    """;
                using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    task = TaskMatch(reader);
                    // Read sanitized disk history, never the live cache containing pending sign-in links.
                    fallback = TaskTexts(Deserialize(reader.GetString(6))).ToList();
                }
            }
            if (session is null && task is null)
                return new HistoryRead(RecallCoverage, reference, null, null, [], null);
            command.CommandText = $"""
                SELECT task_id,session_key,source_kind,message_id,observed_utc,message
                FROM session_messages WHERE owner=$owner AND {(kind == "session" ? "session_key" : "task_id")}=$ref
                ORDER BY observed_utc,task_id,source_kind,message_id LIMIT $limit OFFSET $offset;
                """;
            command.Parameters.AddWithValue("$limit", limit + 1);
            command.Parameters.AddWithValue("$offset", offset);
            var items = new List<HistoryText>();
            using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var message = JsonSerializer.Deserialize<Message>(reader.GetString(5), A2AJsonUtilities.DefaultOptions)!;
                    var clipped = Clip(string.Join("\n", message.Parts.Select(part => part.Text).Where(text => text is not null)));
                    items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                        message.Role.ToString(), ParseUtc(reader.GetString(4)), clipped.Text, clipped.Truncated));
                }
            }
            // Unbound legacy tasks have no session projection; their sanitized snapshots remain readable.
            if (task is { SessionKey: null } && fallback is not null)
                items = fallback.Skip(offset).Take(limit + 1).ToList();
            var more = items.Count > limit;
            if (more) items.RemoveAt(limit);
            transaction.Commit();
            return new HistoryRead(RecallCoverage, reference, task, session, items,
                more && offset + limit <= 10000 ? offset + limit : null, more && offset + limit > 10000);
        }, cancellationToken);
    }

    public Task<HistoryCounts> CountHistoryAsync(HistoryInterval interval, CancellationToken cancellationToken = default)
    {
        interval.Validate();
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            QueryParameters(command, owner, interval);
            async Task<long> Count(string sql)
            {
                command.CommandText = sql;
                return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
            }
            var created = await Count($"SELECT count(*) FROM tasks t WHERE owner=$owner AND {InInterval("t.created_utc")};");
            var active = await Count($"SELECT count(*) FROM tasks t WHERE owner=$owner AND {TaskActivity};");
            var sessions = await Count($"SELECT count(*) FROM sessions s WHERE owner=$owner AND {SessionActivity};");
            var messages = await Count($"SELECT count(*) FROM session_messages WHERE owner=$owner AND {InInterval("observed_utc")};");
            command.CommandText = $"SELECT state,count(*) FROM tasks WHERE owner=$owner AND {InInterval("completed_utc")} GROUP BY state;";
            var terminal = new Dictionary<string, long>();
            using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                while (await reader.ReadAsync(cancellationToken)) terminal.Add(reader.GetString(0), reader.GetInt64(1));
            transaction.Commit();
            return new HistoryCounts(interval, RecallCoverage, created, active, terminal, sessions, messages);
        }, cancellationToken);
    }
}
