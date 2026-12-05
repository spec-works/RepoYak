using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace RepoYak.Api;

public sealed record DailySessionDay(string Day, HistoryInterval Interval);
public sealed record MemorySource(string Reference, string TaskId, string? SessionKey, string Kind,
    string Role, DateTimeOffset? ObservedUtc, string Text);
public sealed record MemoryFact(string Kind, string Text, string[] Sources);
public sealed record DailyEvidence(HistoryInterval Interval, string Hash, List<MemorySource> Sources, bool Incomplete)
{
    [System.Text.Json.Serialization.JsonIgnore] public string? Watermark { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public string? ExcludedTask { get; init; }
}
public sealed class MemoryEvidenceChangedException() : Exception("Memory evidence changed before its version could be committed.");
public sealed record DailyMemory(string Day, int Version, HistoryInterval Interval, string SourceHash,
    List<MemorySource> Sources, List<MemoryFact> Facts, bool Incomplete, string Status, DateTimeOffset CreatedUtc,
    DateTimeOffset? RetryAfterUtc);

public sealed partial class SqliteTaskStore
{
    private static string DailyTaskFilter => $"""
        t.owner=$owner AND ($excluded IS NULL OR t.id<>$excluded) AND
        ({TaskActivity} OR {InInterval("t.created_utc")} OR {InInterval("t.completed_utc")})
        """;

    private static async Task<string> EvidenceWatermarkAsync(SqliteCommand command, CancellationToken token)
    {
        command.CommandText = $"SELECT count(*),coalesce(sum(revision),0),max(updated_utc) FROM tasks t WHERE {DailyTaskFilter};";
        using var reader = await command.ExecuteReaderAsync(token);
        await reader.ReadAsync(token);
        return $"{reader.GetInt64(0)}:{reader.GetInt64(1)}:{(reader.IsDBNull(2) ? "" : reader.GetString(2))}";
    }

    private static string MemoryPolicyKey(HistoryInterval interval) =>
        $"{interval.TimeZone}\0{interval.WorkdayCutoff}";

    private static async Task InitializeMemoriesAsync(SqliteConnection connection, SqliteTransaction transaction,
        CancellationToken token)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS session_days (
                owner TEXT NOT NULL, session_key TEXT NOT NULL, day TEXT NOT NULL, policy TEXT NOT NULL,
                interval TEXT NOT NULL, PRIMARY KEY(owner,session_key),
                FOREIGN KEY(owner,session_key) REFERENCES sessions(owner,session_key)
            );
            CREATE TABLE IF NOT EXISTS daily_memories (
                owner TEXT NOT NULL REFERENCES history_agents(owner), day TEXT NOT NULL, policy TEXT NOT NULL,
                version INTEGER NOT NULL, source_hash TEXT NOT NULL, sources TEXT NOT NULL, record TEXT NOT NULL,
                PRIMARY KEY(owner,day,policy,version)
            );
            PRAGMA user_version=3;
            """;
        await command.ExecuteNonQueryAsync(token);
    }

    public Task<DailySessionDay?> GetSessionDayAsync(string key, CancellationToken token = default) =>
        RunAsync<DailySessionDay?>(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT day,interval FROM session_days WHERE owner=$owner AND session_key=$key;";
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$key", key);
            using var reader = await command.ExecuteReaderAsync(token);
            return await reader.ReadAsync(token)
                ? new(reader.GetString(0), JsonSerializer.Deserialize<HistoryInterval>(reader.GetString(1))!) : null;
        }, token);

    public Task<DailyEvidence> ReadDailyEvidenceAsync(HistoryInterval interval, string? excludedTask = null,
        CancellationToken token = default)
    {
        interval.Validate();
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: true);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            QueryParameters(command, owner, interval);
            command.Parameters.AddWithValue("$excluded", (object?)excludedTask ?? DBNull.Value);
            var watermark = await EvidenceWatermarkAsync(command, token);
            command.CommandText = $"""
                SELECT t.id,t.snapshot,
                    (SELECT session_key FROM task_sessions ts WHERE ts.owner=t.owner AND ts.task_id=t.id
                        ORDER BY started_utc DESC,segment_id DESC LIMIT 1)
                FROM tasks t WHERE {DailyTaskFilter} ORDER BY updated_utc DESC,id LIMIT 21;
                """;
            var tasks = new List<(A2A.AgentTask Task, string? Session)>();
            using (var reader = await command.ExecuteReaderAsync(token))
                while (await reader.ReadAsync(token))
                    tasks.Add((Deserialize(reader.GetString(1)), reader.IsDBNull(2) ? null : reader.GetString(2)));
            var incomplete = tasks.Count > 20;
            var sources = new List<MemorySource>();
            var budget = 18000;
            void Add(HistoryText text)
            {
                if (string.IsNullOrWhiteSpace(text.Text)) return;
                var reference = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{text.TaskId}\0{text.SourceKind}\0{text.MessageId}")))[..24];
                if (sources.Any(source => source.Reference == reference)) return;
                var source = new MemorySource(reference, text.TaskId, text.SessionKey, text.SourceKind,
                    text.Role, text.ObservedUtc, text.Text);
                var size = JsonSerializer.Serialize(source).Length;
                if (sources.Count >= 40 || size > budget) { incomplete = true; return; }
                sources.Add(source);
                budget -= size;
                incomplete |= text.Truncated;
            }
            foreach (var (task, session) in tasks.Take(20))
            {
                incomplete |= !IsTerminal(task.Status.State);
                Add(new(task.Id, session, "task-state", "state", "Host", null,
                    $"Durable task state: {task.Status.State}. Completion is not caller acceptance.", false));
                command.CommandText = """
                    SELECT session_key,source_kind,message_id,observed_utc,message FROM session_messages
                    WHERE owner=$owner AND task_id=$task ORDER BY observed_utc,source_kind,message_id LIMIT 11;
                    """;
                command.Parameters.AddWithValue("$task", task.Id);
                var projected = 0;
                using (var reader = await command.ExecuteReaderAsync(token))
                {
                    while (await reader.ReadAsync(token))
                    {
                        if (++projected > 10) { incomplete = true; break; }
                        var message = JsonSerializer.Deserialize<A2A.Message>(reader.GetString(4), A2A.A2AJsonUtilities.DefaultOptions)!;
                        var clipped = Clip(string.Join("\n", message.Parts.Select(part => part.Text).Where(text => text is not null)));
                        Add(new(task.Id, reader.GetString(0), reader.GetString(1), reader.GetString(2),
                            message.Role.ToString(), ParseUtc(reader.GetString(3)), clipped.Text, clipped.Truncated));
                    }
                }
                command.Parameters.RemoveAt("$task");
                // Current snapshots capture late updates; projections retain messages no longer in the snapshot.
                foreach (var text in TaskTexts(task))
                    Add(text with { SessionKey = session, SourceKind = "snapshot-" + text.SourceKind });
            }
            transaction.Commit();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(new { interval, watermark, sources, incomplete }))));
            return new DailyEvidence(interval, hash, sources, incomplete) { Watermark = watermark, ExcludedTask = excludedTask };
        }, token);
    }

    public Task<DailyMemory?> GetDailyMemoryAsync(string day, HistoryInterval interval, CancellationToken token = default) =>
        RunAsync<DailyMemory?>(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT record FROM daily_memories WHERE owner=$owner AND day=$day AND policy=$policy
                ORDER BY version DESC LIMIT 1;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$day", day);
            command.Parameters.AddWithValue("$policy", MemoryPolicyKey(interval));
            var json = await command.ExecuteScalarAsync(token);
            return json is string value ? JsonSerializer.Deserialize<DailyMemory>(value) : null;
        }, token);

    public Task<DailyMemory> SaveDailyMemoryAsync(string day, DailyEvidence evidence, List<MemoryFact> facts,
        bool succeeded, DateTimeOffset now, CancellationToken token = default)
    {
        evidence.Interval.Validate();
        if (succeeded) DailyMemoryService.ValidateFacts(facts, evidence);
        return RunAsync(async connection =>
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            QueryParameters(command, owner, evidence.Interval);
            command.Parameters.AddWithValue("$excluded", (object?)evidence.ExcludedTask ?? DBNull.Value);
            if (evidence.Watermark is not null && await EvidenceWatermarkAsync(command, token) != evidence.Watermark)
                throw new MemoryEvidenceChangedException();
            command.Parameters.AddWithValue("$day", day);
            command.Parameters.AddWithValue("$policy", MemoryPolicyKey(evidence.Interval));
            command.CommandText = """
                SELECT coalesce(max(version),0)+1 FROM daily_memories WHERE owner=$owner AND day=$day AND policy=$policy;
                """;
            var version = Convert.ToInt32(await command.ExecuteScalarAsync(token), CultureInfo.InvariantCulture);
            var memory = new DailyMemory(day, version, evidence.Interval, evidence.Hash, evidence.Sources,
                succeeded ? facts : [], evidence.Incomplete || !succeeded, succeeded ? "ready" : "failed", now,
                succeeded ? null : now.AddMinutes(15));
            command.CommandText = """
                INSERT INTO daily_memories(owner,day,policy,version,source_hash,sources,record)
                VALUES($owner,$day,$policy,$version,$hash,$sources,$record);
                """;
            command.Parameters.AddWithValue("$version", version);
            command.Parameters.AddWithValue("$hash", evidence.Hash);
            command.Parameters.AddWithValue("$sources", JsonSerializer.Serialize(evidence.Sources));
            command.Parameters.AddWithValue("$record", JsonSerializer.Serialize(memory));
            await command.ExecuteNonQueryAsync(token);
            transaction.Commit();
            return memory;
        }, token);
    }

    public Task<List<DailyMemory>> ListDailyMemoriesAsync(HistoryInterval interval, CancellationToken token = default)
    {
        interval.Validate();
        var policy = new HistoryQueryPolicy(interval.TimeZone, interval.WorkdayCutoff);
        return RunAsync(async connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT record FROM daily_memories m WHERE owner=$owner AND policy=$policy AND day>=$from AND day<=$to
                AND version=(SELECT max(version) FROM daily_memories latest
                    WHERE latest.owner=m.owner AND latest.day=m.day AND latest.policy=m.policy)
                ORDER BY day DESC LIMIT 7;
                """;
            command.Parameters.AddWithValue("$owner", owner);
            command.Parameters.AddWithValue("$policy", MemoryPolicyKey(interval));
            command.Parameters.AddWithValue("$from", policy.Workday(interval.StartUtc).ToString("yyyy-MM-dd"));
            command.Parameters.AddWithValue("$to", policy.Workday(interval.EndUtc.AddTicks(-1)).ToString("yyyy-MM-dd"));
            var records = new List<DailyMemory>();
            using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
                records.Add(JsonSerializer.Deserialize<DailyMemory>(reader.GetString(0))!);
            return records;
        }, token);
    }
}
