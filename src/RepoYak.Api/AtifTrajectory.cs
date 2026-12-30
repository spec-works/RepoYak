using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using A2A;
using Microsoft.Copilot;

namespace RepoYak.Api;

public enum AgentTraceKind { TurnStarted, Message, ToolStarted, ToolCompleted }

public sealed record AgentTraceEvent(AgentTraceKind Kind, DateTimeOffset Timestamp,
    string? TurnId = null, string? Message = null, string? ToolCallId = null,
    string? ToolName = null, bool? Success = null)
{
    public static AgentTraceEvent? FromSdkEvent(
        SessionEvent item, DateTimeOffset observedAt, ISet<string>? childTurns = null)
    {
        if (item is AssistantTurnStartEvent parentTurn && parentTurn.Data.ParentToolCallId is not null)
        {
            if (parentTurn.Data.TurnId is not null) childTurns?.Add(parentTurn.Data.TurnId);
            return null;
        }
        return item switch
        {
            AssistantTurnStartEvent turn => new(AgentTraceKind.TurnStarted, observedAt, turn.Data.TurnId),
            AssistantMessageEvent message when childTurns?.Contains(message.Data.TurnId ?? "") != true
                && !string.Equals(message.Data.Phase, "analysis", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(message.Data.Phase, "reasoning", StringComparison.OrdinalIgnoreCase)
                => new(AgentTraceKind.Message, observedAt, message.Data.TurnId, message.Data.Content),
            ToolExecutionStartEvent tool when childTurns?.Contains(tool.Data.TurnId ?? "") != true =>
                new(AgentTraceKind.ToolStarted, observedAt, tool.Data.TurnId,
                    ToolCallId: tool.Data.ToolCallId, ToolName: tool.Data.ToolName),
            ToolExecutionCompleteEvent tool when childTurns?.Contains(tool.Data.TurnId ?? "") != true =>
                new(AgentTraceKind.ToolCompleted, observedAt, tool.Data.TurnId,
                    ToolCallId: tool.Data.ToolCallId, Success: tool.Data.Success),
            _ => null
        };
    }
}

public sealed class AtifTrajectory(string taskId)
{
    public const string MediaType = "application/vnd.atif+json";
    private const int MaxSteps = 128;
    private const int MaxCalls = 256;
    private const int MaxText = 32768;
    private readonly object _gate = new();
    private readonly List<Step> _steps = [];
    private readonly Dictionary<string, Step> _turns = [];
    private readonly Dictionary<string, Call> _calls = [];
    private Step? _currentTurn;
    private int _textLength;
    private bool _truncated;
    private bool _missingEvents;
    private bool _finished;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly Regex Credentials = new(
        """((?:access[_-]?token|refresh[_-]?token|api[_-]?key|password|secret|authorization|cookie)\s*["']?\s*(?::|=|\bis\b)\s*["']?)[^\s"',;&<>]+""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Tokens = new(
        @"\b(?:gh[pousr]_[A-Za-z0-9_]{10,}|github_pat_[A-Za-z0-9_]{10,}|eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+)|\bBearer\s+[^\s""',;<>]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static bool IsAccepted(SendMessageConfiguration? configuration) =>
        configuration?.AcceptedOutputModes?.Any(mode => string.Equals(mode, MediaType, StringComparison.OrdinalIgnoreCase)) == true;

    public void AddMessage(string source, string message)
    {
        lock (_gate)
        {
            if (_finished) return;
            AddStep(source, DateTimeOffset.UtcNow, message);
        }
    }

    public void Record(AgentTraceEvent item)
    {
        lock (_gate)
        {
            if (_finished) return;
            if (item.Kind == AgentTraceKind.ToolCompleted)
            {
                if (item.ToolCallId is not null && _calls.TryGetValue(item.ToolCallId, out var call))
                    call.Success = item.Success;
                else _missingEvents = true;
                return;
            }
            var step = GetTurn(item.TurnId, item.Timestamp);
            if (step is null) return;
            if (item.Kind == AgentTraceKind.Message && !string.IsNullOrEmpty(item.Message))
            {
                var text = SafeText(item.Message, 4096);
                step.Message += (step.Message.Length == 0 ? "" : "\n\n") + text;
            }
            if (item.Kind == AgentTraceKind.ToolStarted && item.ToolCallId is not null)
            {
                if (_calls.ContainsKey(item.ToolCallId)) return;
                if (_calls.Count >= MaxCalls || item.ToolCallId.Length > 512)
                {
                    _truncated = true;
                    return;
                }
                var call = new Call($"call-{_calls.Count + 1}", SafeText(item.ToolName ?? "unknown", 128));
                _calls[item.ToolCallId] = call;
                step.Calls.Add(call);
            }
        }
    }

    public Part Finish(string outcome, string? finalMessage = null)
    {
        lock (_gate)
        {
            if (!_finished && finalMessage is not null)
            {
                var sanitized = Redact(finalMessage[..Math.Min(finalMessage.Length, 4096)]);
                if (!_steps.Any(step => step.Source == "agent" && step.Message == sanitized))
                    AddStep("agent", DateTimeOffset.UtcNow, finalMessage);
            }
            _finished = true;
            return new Part
            {
                MediaType = MediaType,
                Data = JsonSerializer.SerializeToElement(new
                {
                    schemaVersion = "ATIF-v1.8",
                    trajectoryId = taskId,
                    agent = new
                    {
                        name = "RepoYak",
                        version = typeof(AtifTrajectory).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                            ?? typeof(AtifTrajectory).Assembly.GetName().Version!.ToString()
                    },
                    steps = _steps.Select((step, index) => new
                    {
                        stepId = index + 1,
                        step.Source,
                        step.Timestamp,
                        step.Message,
                        toolCalls = step.Calls.Count == 0 ? null : step.Calls.Select(call => new
                        {
                            toolCallId = call.Id,
                            functionName = call.Name,
                            arguments = new Dictionary<string, object>(),
                            extra = new { argumentsRedacted = true }
                        }).ToArray(),
                        observation = step.Calls.Count == 0 ? null : new
                        {
                            results = step.Calls.Select(call => new
                            {
                                sourceCallId = call.Id,
                                content = "Raw tool output omitted by public-task export policy.",
                                extra = new { call.Success, executionStatus = call.Success is true ? "succeeded" : call.Success is false ? "failed" : "unfinished", outputRedacted = true }
                            }).ToArray()
                        }
                    }).ToArray(),
                    notes = "Task-scoped observable projection, not a complete SDK transcript. Tool arguments and raw results, injected context, reasoning, authentication details, subagent internals and prior-session history are omitted. Common credential patterns in public text are redacted. Timestamps are host observation times; unknown metrics and inference counts are omitted.",
                    finalMetrics = new { totalSteps = _steps.Count },
                    extra = new
                    {
                        taskId,
                        taskOutcome = outcome,
                        captureProfile = "public-task-v1",
                        truncated = _truncated,
                        incomplete = _missingEvents || _calls.Values.Any(call => call.Success is null) || outcome != "completed"
                    }
                }, JsonOptions)
            };
        }
    }

    private Step? GetTurn(string? id, DateTimeOffset timestamp)
    {
        if (id is not null && _turns.TryGetValue(id, out var existing)) return existing;
        if (id is null && _currentTurn is not null) return _currentTurn;
        if (id?.Length > 512) { _truncated = true; return null; }
        var step = AddStep("agent", timestamp, "");
        if (step is not null)
        {
            if (id is not null) _turns[id] = step;
            _currentTurn = step;
        }
        return step;
    }

    private Step? AddStep(string source, DateTimeOffset timestamp, string message)
    {
        if (_steps.Count >= MaxSteps) { _truncated = true; return null; }
        var step = new Step(source, timestamp.ToString("O"), SafeText(message, 4096));
        _steps.Add(step);
        return step;
    }

    private string SafeText(string text, int limit)
    {
        var length = Math.Min(text.Length, Math.Min(limit, MaxText - _textLength));
        if (length < text.Length) _truncated = true;
        var sanitized = Redact(text[..length]);
        _textLength += length;
        return sanitized;
    }

    private static string Redact(string text) => Credentials.Replace(Tokens.Replace(text, "[REDACTED]"), "$1[REDACTED]");

    private sealed class Step(string source, string timestamp, string message)
    {
        public string Source { get; } = source;
        public string Timestamp { get; } = timestamp;
        public string Message { get; set; } = message;
        public List<Call> Calls { get; } = [];
    }

    private sealed class Call(string id, string name)
    {
        public string Id { get; } = id;
        public string Name { get; } = name;
        public bool? Success { get; set; }
    }
}
