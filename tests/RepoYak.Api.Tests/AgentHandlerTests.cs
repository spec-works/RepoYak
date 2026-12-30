using A2A;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text;
using System.Text.Json;
using Microsoft.Copilot;

namespace RepoYak.Api.Tests;

public sealed class AgentHandlerTests
{
    [Theory]
    [InlineData("/help")]
    [InlineData(" \r\n\t/compact")]
    [InlineData("/unknown-command arguments")]
    [InlineData("/new-session extra")]
    public async Task SlashWorkRequestsAreRejectedBeforeCallingTheRuntime(string text)
    {
        var runtime = new FakeRuntime();
        var exception = await Assert.ThrowsAsync<A2AException>(() => ExecuteAsync(runtime, text));
        Assert.Contains("slash commands", exception.Message);
        Assert.Null(runtime.LastTaskId);
        Assert.Equal(0, runtime.Resets);
    }

    [Theory]
    [InlineData("Explain /compact without running it.")]
    [InlineData("Read /tmp/example.txt.")]
    public async Task SlashReferencesInPlainLanguageAreStillOrdinaryWork(string text)
    {
        var runtime = new FakeRuntime();
        await ExecuteAsync(runtime, text);
        Assert.Equal("test-task", runtime.LastTaskId);
        Assert.Equal(0, runtime.Resets);
    }

    [Theory]
    [InlineData("runtime", "runtime I/O failure")]
    [InlineData("timeout", "timed out")]
    [InlineData("cancellation", "runtime canceled")]
    [InlineData("unexpected", "failed unexpectedly")]
    public async Task RuntimeErrorsProduceFailedTasksWithoutExposingExceptionDetails(string failure, string explanation)
    {
        Exception exception = failure switch
        {
            "runtime" => new IOException("Model unavailable; private diagnostic details."),
            "timeout" => new TimeoutException("Private timeout details."),
            "cancellation" => new OperationCanceledException("Private cancellation details."),
            _ => new InvalidOperationException("Private diagnostic details.")
        };
        var events = await ExecuteAsync(new FakeRuntime { Failure = exception }, "Do work.");
        var status = Assert.IsType<TaskStatusUpdateEvent>(events.Last().StatusUpdate);
        Assert.Equal(TaskState.Failed, status.Status.State);
        var message = status.Status.Message!.Parts[0].Text!;
        Assert.Contains(explanation, message);
        Assert.Contains("Task ID: test-task", message);
        Assert.DoesNotContain("details", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(events, item => item.ArtifactUpdate is not null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProtocolMismatchReportsVersionsAndRecoveryWithoutPrivateDetails(bool wrapped)
    {
        Exception failure = new InvalidOperationException(
            "SDK protocol version mismatch: SDK supports versions 3-3, but server reports version 4. Private diagnostic details.");
        if (wrapped) failure = new IOException("Private wrapper details.", failure);
        var events = await ExecuteAsync(new FakeRuntime { Failure = failure }, "Do work.");
        var status = Assert.IsType<TaskStatusUpdateEvent>(events.Last().StatusUpdate);
        var message = status.Status.Message!.Parts[0].Text!;
        Assert.Equal(TaskState.Failed, status.Status.State);
        Assert.Contains("SDK supports protocol 3-3", message);
        Assert.Contains("runtime reports protocol 4", message);
        Assert.Contains("matching bundled runtime", message);
        Assert.Contains("Task ID: test-task", message);
        Assert.DoesNotContain("Private", message);
        Assert.DoesNotContain(events, item => item.ArtifactUpdate is not null);
    }

    [Fact]
    public async Task UnrecognizedProtocolDiagnosticDoesNotExposeItsMessage()
    {
        var events = await ExecuteAsync(new FakeRuntime { Failure = new InvalidOperationException(
            "SDK protocol version mismatch: SDK supports versions secret-secret, but server reports version private.") }, "Do work.");
        var message = events.Last().StatusUpdate!.Status.Message!.Parts[0].Text!;
        Assert.Contains("failed unexpectedly", message);
        Assert.DoesNotContain("secret", message);
        Assert.DoesNotContain("private", message);
    }

    [Fact]
    public async Task MissingBundledRuntimeReportsRecoveryWithoutExposingItsPath()
    {
        var events = await ExecuteAsync(new FakeRuntime { Failure = new InvalidOperationException(
            "Copilot runtime wrapper not found at 'C:\\private\\copilot-runtime.exe'.") }, "Do work.");
        var message = events.Last().StatusUpdate!.Status.Message!.Parts[0].Text!;
        Assert.Contains("runtime is missing or incomplete", message);
        Assert.Contains("entire publish directory", message);
        Assert.Contains("Task ID: test-task", message);
        Assert.DoesNotContain("private", message);
    }

    [Fact]
    public async Task CallerCancellationPropagatesWithoutReportingAnExecutionFailure()
    {
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ExecuteAsync(new FakeRuntime
            {
                CancelOnAsk = cancellation,
                Failure = new OperationCanceledException(cancellation.Token)
            },
                "Do work.", cancellation.Token));
    }

    [Fact]
    public async Task MissingPersonaProducesFailedTaskWithAnExplicitExplanation()
    {
        var events = await ExecuteAsync(new FakeRuntime { MissingPersona = true }, "Do work.");
        var status = Assert.IsType<TaskStatusUpdateEvent>(events.Last().StatusUpdate);
        Assert.Equal(TaskState.Failed, status.Status.State);
        Assert.Contains("Unable to select custom agent 'missing'", status.Status.Message!.Parts[0].Text);
        Assert.DoesNotContain(events, item => item.ArtifactUpdate is not null);
    }

    [Fact]
    public async Task AssistantUpdatesEmitWorkingStatusMessagesBeforeFinalArtifact()
    {
        var runtime = new FakeRuntime { Progress = ["Inspecting documents.", "Comparing findings."] };
        var events = await ExecuteAsync(runtime, "Review the documents.");
        Assert.Equal(6, events.Count);
        Assert.Equal("Inspecting documents.", Assert.IsType<TaskStatusUpdateEvent>(events[2].StatusUpdate).Status.Message!.Parts[0].Text);
        Assert.Equal("Comparing findings.", Assert.IsType<TaskStatusUpdateEvent>(events[3].StatusUpdate).Status.Message!.Parts[0].Text);
        Assert.All(events.Skip(2).Take(2), item =>
        {
            var status = Assert.IsType<TaskStatusUpdateEvent>(item.StatusUpdate);
            Assert.Equal(TaskState.Working, status.Status.State);
            Assert.Equal("test-task", status.Status.Message!.TaskId);
            Assert.Equal("caller-context", status.ContextId);
        });
        Assert.NotNull(events[4].ArtifactUpdate);
        Assert.Equal(TaskState.Completed, events[5].StatusUpdate!.Status.State);
    }

    [Fact]
    public async Task WorkMessage_EmitsTaskLifecycleAndResultArtifact()
    {
        var runtime = new FakeRuntime();
        var events = await ExecuteAsync(runtime, "Explain the architecture.");

        Assert.Equal(TaskState.Submitted, Assert.IsType<AgentTask>(events[0].Task).Status.State);
        Assert.Equal(TaskState.Working, Assert.IsType<TaskStatusUpdateEvent>(events[1].StatusUpdate).Status.State);
        var artifact = Assert.IsType<TaskArtifactUpdateEvent>(events[2].ArtifactUpdate).Artifact;
        Assert.Equal("Result", artifact.Name);
        Assert.Equal("Delivered result", artifact.Parts[0].Text);
        Assert.Equal(TaskState.Completed, Assert.IsType<TaskStatusUpdateEvent>(events[3].StatusUpdate).Status.State);
        Assert.Equal("test-task", runtime.LastTaskId);
        Assert.Equal(0, runtime.Resets);
    }

    [Fact]
    public async Task AtifSupportAddsASchemaTaggedTaskScopedArtifact()
    {
        var runtime = new FakeRuntime();
        var events = await ExecuteAsync(runtime, "Do this task only.", acceptedModes: ["text/plain", AtifTrajectory.MediaType.ToUpperInvariant()]);
        var artifacts = events.Where(item => item.ArtifactUpdate is not null).Select(item => item.ArtifactUpdate!.Artifact).ToArray();
        Assert.Equal(2, artifacts.Length);
        Assert.Equal("Delivered result", artifacts[0].Parts[0].Text);
        var part = artifacts[1].Parts.Single();
        Assert.Equal(AtifTrajectory.MediaType, part.MediaType);
        var data = part.Data!.Value;
        Assert.Equal("ATIF-v1.8", data.GetProperty("schema_version").GetString());
        Assert.Equal("test-task", data.GetProperty("trajectory_id").GetString());
        Assert.Equal("Do this task only.", data.GetProperty("steps")[0].GetProperty("message").GetString());
        Assert.Equal("Delivered result", data.GetProperty("steps")[1].GetProperty("message").GetString());
        Assert.True(runtime.TraceRequested);
        Assert.Equal(TaskState.Completed, events.Last().StatusUpdate!.Status.State);
    }

    [Fact]
    public async Task AtifOnlyOmitsThePlainTextArtifactAndCorrelatesParallelTools()
    {
        var now = DateTimeOffset.UtcNow;
        var runtime = new FakeRuntime
        {
            Trace =
            [
                new(AgentTraceKind.TurnStarted, now, "turn"),
                new(AgentTraceKind.ToolStarted, now, "turn", ToolCallId: "native-first", ToolName: "read"),
                new(AgentTraceKind.ToolStarted, now, "turn", ToolCallId: "native-second", ToolName: "search"),
                new(AgentTraceKind.ToolCompleted, now, "turn", ToolCallId: "native-second", Success: false),
                new(AgentTraceKind.ToolCompleted, now, "turn", ToolCallId: "native-first", Success: true),
                new(AgentTraceKind.Message, now, "turn", "Delivered result")
            ]
        };
        var events = await ExecuteAsync(runtime, "Begin.", acceptedModes: [AtifTrajectory.MediaType]);
        var artifact = Assert.Single(events, item => item.ArtifactUpdate is not null).ArtifactUpdate!.Artifact;
        var data = artifact.Parts.Single().Data!.Value;
        var steps = data.GetProperty("steps");
        Assert.Equal(2, steps.GetArrayLength());
        var calls = steps[1].GetProperty("tool_calls");
        var results = steps[1].GetProperty("observation").GetProperty("results");
        Assert.Equal(2, calls.GetArrayLength());
        for (var index = 0; index < 2; index++)
        {
            Assert.Equal(calls[index].GetProperty("tool_call_id").GetString(), results[index].GetProperty("source_call_id").GetString());
            Assert.Empty(calls[index].GetProperty("arguments").EnumerateObject());
            Assert.True(calls[index].GetProperty("extra").GetProperty("arguments_redacted").GetBoolean());
        }
        Assert.True(results[0].GetProperty("extra").GetProperty("success").GetBoolean());
        Assert.False(results[1].GetProperty("extra").GetProperty("success").GetBoolean());
        Assert.False(data.GetProperty("extra").GetProperty("incomplete").GetBoolean());
        Assert.DoesNotContain("native-first", data.GetRawText());
    }

    [Fact]
    public async Task FailureStillReturnsAPartialTrajectoryWithoutPrivateDiagnostics()
    {
        var events = await ExecuteAsync(new FakeRuntime { Failure = new IOException("private diagnostic") },
            "Begin.", acceptedModes: [AtifTrajectory.MediaType]);
        var data = Assert.Single(events, item => item.ArtifactUpdate is not null).ArtifactUpdate!.Artifact.Parts.Single().Data!.Value;
        Assert.Equal("failed", data.GetProperty("extra").GetProperty("task_outcome").GetString());
        Assert.True(data.GetProperty("extra").GetProperty("incomplete").GetBoolean());
        Assert.DoesNotContain("private diagnostic", data.GetRawText());
        Assert.Equal(TaskState.Failed, events.Last().StatusUpdate!.Status.State);
    }

    [Fact]
    public async Task NoAtifCapabilityLeavesTraceCaptureDisabled()
    {
        var runtime = new FakeRuntime();
        var events = await ExecuteAsync(runtime, "Begin.", acceptedModes: ["application/json"]);
        Assert.False(runtime.TraceRequested);
        Assert.Equal("Delivered result", Assert.Single(events, item => item.ArtifactUpdate is not null).ArtifactUpdate!.Artifact.Parts[0].Text);
    }

    [Fact]
    public void AtifPublicTextRedactsCommonCredentialsAndBoundsLargeTraces()
    {
        var trace = new AtifTrajectory("bounded-task");
        trace.AddMessage("user", "password=private-password api_key=private-key Bearer private-bearer ghp_abcdefghijklmnopqrstuvwxyz");
        for (var index = 0; index < 400; index++)
        {
            trace.Record(new(AgentTraceKind.ToolStarted, DateTimeOffset.UtcNow, $"turn-{index}", ToolCallId: $"native-{index}", ToolName: "read"));
            trace.Record(new(AgentTraceKind.Message, DateTimeOffset.UtcNow, $"turn-{index}", new string('x', 8192)));
        }
        var data = trace.Finish("canceled").Data!.Value;
        var json = data.GetRawText();
        Assert.DoesNotContain("private-password", json);
        Assert.DoesNotContain("private-key", json);
        Assert.DoesNotContain("private-bearer", json);
        Assert.DoesNotContain("ghp_abcdefghijklmnopqrstuvwxyz", json);
        Assert.True(data.GetProperty("extra").GetProperty("truncated").GetBoolean());
        Assert.True(data.GetProperty("extra").GetProperty("incomplete").GetBoolean());
        Assert.InRange(Encoding.UTF8.GetByteCount(json), 1, 512 * 1024);
        var ids = data.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("step_id").GetInt32()).ToArray();
        Assert.Equal(Enumerable.Range(1, ids.Length), ids);
    }

    [Fact]
    public void SdkTraceProjectionExcludesReasoningToolPayloadsAndSubagentMessages()
    {
        var now = DateTimeOffset.UtcNow;
        var trace = new AtifTrajectory("task");
        trace.AddMessage("user", "Begin.");
#pragma warning disable MCPSDK001
        SessionEvent[] events =
        [
            new ToolExecutionStartEvent { Data = new() { ToolCallId = "call", ToolName = "read", TurnId = "turn", Arguments = JsonSerializer.SerializeToElement(new { password = "private-tool-argument" }) } },
            new ToolExecutionCompleteEvent { Data = new() { ToolCallId = "call", TurnId = "turn", Success = true, Result = new() { Content = "private-tool-output" } } },
            new AssistantMessageEvent { Data = new() { MessageId = "public", TurnId = "turn", Content = "Public answer", ReasoningText = "private-reasoning", EncryptedContent = "private-ciphertext" } },
            new AssistantTurnStartEvent { Data = new() { TurnId = "child", ParentToolCallId = "call" } },
            new AssistantMessageEvent { Data = new() { MessageId = "child", TurnId = "child", Content = "private-subagent-message" } },
            new AssistantMessageEvent { Data = new() { MessageId = "analysis", TurnId = "turn", Content = "private-analysis-message", Phase = "analysis" } }
        ];
#pragma warning restore MCPSDK001
        var childTurns = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in events)
        {
            if (AgentTraceEvent.FromSdkEvent(item, now, childTurns) is { } projected) trace.Record(projected);
        }
        var json = trace.Finish("completed").Data!.Value.GetRawText();
        Assert.Contains("Public answer", json);
        Assert.Contains("function_name", json);
        Assert.DoesNotContain("private-", json);
    }

#pragma warning disable MCPSDK001
    [Fact]
    public void PermissionPolicyUsesManagedApprovalCapabilities()
    {
        var ordinary = new PermissionInvocation
        {
            SessionId = "ordinary",
            ApprovalPolicy = new PermissionApprovalPolicy
            {
                HostAutoApprovalAllowed = true,
                CanAcceptAssistedApproval = false
            }
        };
        var assisted = new PermissionInvocation
        {
            SessionId = "managed",
            ManagedSettingsEnabled = true,
            ApprovalPolicy = new PermissionApprovalPolicy
            {
                HostAutoApprovalAllowed = false,
                CanAcceptAssistedApproval = true
            }
        };
        var denied = new PermissionInvocation
        {
            SessionId = "managed-denied",
            ManagedSettingsEnabled = true,
            ApprovalPolicy = new PermissionApprovalPolicy
            {
                HostAutoApprovalAllowed = false,
                CanAcceptAssistedApproval = false
            }
        };

        Assert.IsType<Microsoft.Copilot.Rpc.PermissionDecisionApproveOnce>(
            CopilotAgentService.ResolvePermission(ordinary, maintenanceSuppressed: false));
        var assistedDecision = Assert.IsType<Microsoft.Copilot.Rpc.PermissionDecisionApproveOnce>(
            CopilotAgentService.ResolvePermission(assisted, maintenanceSuppressed: false));
        Assert.NotNull(assistedDecision.DecisionContext);
        Assert.IsType<Microsoft.Copilot.Rpc.PermissionDecisionUserNotAvailable>(
            CopilotAgentService.ResolvePermission(denied, maintenanceSuppressed: false));
        Assert.IsType<Microsoft.Copilot.Rpc.PermissionDecisionReject>(
            CopilotAgentService.ResolvePermission(ordinary, maintenanceSuppressed: true));
    }
#pragma warning restore MCPSDK001

    [Fact]
    public async Task ExplicitNewSession_ReturnsMessageWithoutTask()
    {
        var runtime = new FakeRuntime();
        var events = await ExecuteAsync(runtime, "/new-session");

        Assert.Single(events);
        Assert.NotNull(events[0].Message);
        Assert.Null(runtime.LastTaskId);
        Assert.Equal(1, runtime.Resets);
    }

    [Fact]
    public async Task EmptyMessage_ReturnsMessageWithoutInvokingRuntime()
    {
        var runtime = new FakeRuntime();
        var events = await ExecuteAsync(runtime, " ");

        Assert.Single(events);
        Assert.NotNull(events[0].Message);
        Assert.Null(runtime.LastTaskId);
        Assert.Equal(0, runtime.Resets);
    }

    private static async Task<List<StreamResponse>> ExecuteAsync(FakeRuntime runtime, string text,
        CancellationToken cancellationToken = default, string[]? acceptedModes = null)
    {
        var queue = new AgentEventQueue(10);
        var context = new RequestContext
        {
            Message = new Message { MessageId = "request", Parts = [Part.FromText(text)] },
            TaskId = "test-task",
            ContextId = "caller-context",
            StreamingResponse = false,
            Configuration = new SendMessageConfiguration { AcceptedOutputModes = acceptedModes?.ToList() }
        };
        await new RepositoryAgentHandler(runtime, NullLogger<RepositoryAgentHandler>.Instance)
            .ExecuteAsync(context, queue, cancellationToken);
        queue.Complete();
        var events = new List<StreamResponse>();
        await foreach (var item in queue)
        {
            events.Add(item);
        }
        return events;
    }

    private sealed class FakeRuntime : IAgentRuntime
    {
        public string? LastTaskId { get; private set; }
        public int Resets { get; private set; }
        public string[] Progress { get; init; } = [];
        public bool MissingPersona { get; init; }
        public Exception? Failure { get; init; }
        public CancellationTokenSource? CancelOnAsk { get; init; }
        public AgentTraceEvent[] Trace { get; init; } = [];
        public bool TraceRequested { get; private set; }

        public async Task<string> AskAsync(string taskId, string question, CancellationToken cancellationToken,
            Func<string, CancellationToken, Task>? reportProgress = null,
            Func<AgentInputRequest, CancellationToken, Task<AgentInputResponse>>? requestInput = null,
            Func<AgentAuthenticationRequest, CancellationToken, Task>? requestAuthentication = null,
            Action<AgentTraceEvent>? reportTrace = null)
        {
            LastTaskId = taskId;
            TraceRequested = reportTrace is not null;
            foreach (var item in Trace) reportTrace?.Invoke(item);
            CancelOnAsk?.Cancel();
            if (Failure is not null)
            {
                throw Failure;
            }
            if (MissingPersona)
            {
                throw new PersonaSelectionException("missing", new IOException("Missing agent"));
            }
            foreach (var text in Progress)
            {
                await reportProgress!(text, cancellationToken);
            }
            return "Delivered result";
        }

        public Task StartNewSessionAsync(CancellationToken cancellationToken)
        {
            Resets++;
            return Task.CompletedTask;
        }
    }
}
