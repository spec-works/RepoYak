using Microsoft.Copilot;
using System.Runtime.InteropServices;

namespace RepoYak.Api;

public sealed class SharedCopilotRuntime(ILogger<SharedCopilotRuntime> logger,
    Func<CopilotClient>? clientFactory = null) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CopilotClient? _client;
    private bool _disposed;

    public async Task<CopilotClient> GetClientAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_client is not null)
            {
                return _client;
            }
            var client = clientFactory?.Invoke() ?? CreateClient();
            try
            {
                await client.StartAsync();
                cancellationToken.ThrowIfCancellationRequested();
                _client = client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
            logger.LogInformation("Started the host's shared Copilot runtime");
            return client;
        }
        finally
        {
            _gate.Release();
        }
    }

    private CopilotClient CreateClient()
    {
        var options = new CopilotClientOptions { Mode = CopilotClientMode.CodingAgent };
        var transport = Environment.GetEnvironmentVariable("COPILOT_SDK_DEFAULT_CONNECTION");
        var explicitRuntime = Environment.GetEnvironmentVariable("COPILOT_CLI_PATH");
        if (string.IsNullOrEmpty(explicitRuntime)
            && (string.IsNullOrEmpty(transport) || transport.Equals("stdio", StringComparison.OrdinalIgnoreCase)))
        {
            var relativePath = Path.Combine("runtimes", RuntimeInformation.RuntimeIdentifier,
                "native", OperatingSystem.IsWindows() ? "copilot.exe" : "copilot");
            // Full-content single-file extraction also relocates AppContext.BaseDirectory.
            var runtime = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory, relativePath);
            if (!File.Exists(runtime)) runtime = Path.Combine(AppContext.BaseDirectory, relativePath);
            if (File.Exists(runtime))
            {
                logger.LogInformation("Using bundled Copilot runtime {RuntimePath}", runtime);
                options.Runtime = RuntimeConnection.ForSpawnedStdio(path: runtime);
            }
        }
        options.Runtime ??= transport?.Equals("inprocess", StringComparison.OrdinalIgnoreCase) == true
            ? RuntimeConnection.ForInProcess()
            : RuntimeConnection.ForSpawnedStdio(path: explicitRuntime);
        return new CopilotClient(options);
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_client is not null)
            {
                await _client.DisposeAsync();
                _client = null;
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
