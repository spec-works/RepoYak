namespace RepoYak.Api.Tests;

public sealed class WindowsTrayIconServiceTests
{
    [Theory]
    [InlineData(0, "0 agents listening")]
    [InlineData(1, "1 agent listening")]
    [InlineData(2, "2 agents listening")]
    public void StatusTextUsesListeningAgentCount(int readyCount, string expected)
    {
        var agents = Enumerable.Range(0, readyCount)
            .Select(index => Agent("ready", index))
            .Append(Agent("failed", readyCount))
            .ToArray();

        Assert.Equal(expected, WindowsTrayIconService.StatusText(agents));
    }

    private static AgentRegistrationView Agent(string status, int index) =>
        new($"agent-{index}", $"D:/agents/agent-{index}", status, null,
            $"http://localhost/agents/agent-{index}", null, [], "single", "single");
}
