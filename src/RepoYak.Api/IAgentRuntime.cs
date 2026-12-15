namespace RepoYak.Api;

public interface IAgentRuntime
{
    Task<string> AskAsync(string taskId, string question, CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? reportProgress = null,
        Func<AgentInputRequest, CancellationToken, Task<AgentInputResponse>>? requestInput = null,
        Func<AgentAuthenticationRequest, CancellationToken, Task>? requestAuthentication = null,
        Action<AgentTraceEvent>? reportTrace = null);
    Task StartNewSessionAsync(CancellationToken cancellationToken);
}

public static class AgentWorkRequests
{
    public static void Validate(string text)
    {
        if (text.TrimStart().StartsWith('/'))
            throw new ArgumentException("Copilot slash commands are not accepted as work requests. Send a plain-language request instead.");
    }
}
