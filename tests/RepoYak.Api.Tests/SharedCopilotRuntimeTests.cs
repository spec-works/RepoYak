using System.Runtime.InteropServices;

namespace RepoYak.Api.Tests;

public sealed class SharedCopilotRuntimeTests
{
    [Fact]
    public void ResolvesBundledRuntimeDespiteAmbientOverrides()
    {
        var root = Path.Combine(Path.GetTempPath(), "RepoYakBundledRuntime-" + Guid.NewGuid().ToString("N"));
        var executable = OperatingSystem.IsWindows() ? "copilot.exe" : "copilot";
        var runtime = Path.Combine(root, "runtimes", RuntimeInformation.RuntimeIdentifier, "native", executable);
        Directory.CreateDirectory(Path.GetDirectoryName(runtime)!);
        File.WriteAllText(runtime, "bundled");
        var cliPath = Environment.GetEnvironmentVariable("COPILOT_CLI_PATH");
        var transport = Environment.GetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", "unrelated-desktop-copilot.exe");
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", "inprocess");
            Assert.Equal(Path.GetFullPath(runtime),
                SharedCopilotRuntime.ResolveBundledRuntimePath(Path.Combine(root, "repoyak.exe"), root));
        }
        finally
        {
            Environment.SetEnvironmentVariable("COPILOT_CLI_PATH", cliPath);
            Environment.SetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION", transport);
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MissingBundledRuntimeFailsClosed()
    {
        var root = Path.Combine(Path.GetTempPath(), "RepoYakMissingRuntime-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var exception = Assert.Throws<FileNotFoundException>(() =>
                SharedCopilotRuntime.ResolveBundledRuntimePath(Path.Combine(root, "repoyak.exe"), root));
            Assert.Contains("bundled Copilot runtime is missing", exception.Message);
            Assert.Contains(RuntimeInformation.RuntimeIdentifier, exception.Message);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
