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
        var runtime = ResolveBundledRuntimePath();
        logger.LogInformation("Using bundled Copilot runtime {RuntimePath}", runtime);
        return new CopilotClient(new CopilotClientOptions
        {
            Mode = CopilotClientMode.CodingAgent,
            Runtime = RuntimeConnection.ForSpawnedStdio(path: runtime)
        });
    }

    internal static string ResolveBundledRuntimePath(
        string? processPath = null, string? baseDirectory = null)
    {
        var relativePath = Path.Combine("runtimes", RuntimeInformation.RuntimeIdentifier,
            "native", OperatingSystem.IsWindows() ? "copilot.exe" : "copilot");
        var roots = new[]
        {
            Path.GetDirectoryName(processPath ?? Environment.ProcessPath) ?? baseDirectory ?? AppContext.BaseDirectory,
            baseDirectory ?? AppContext.BaseDirectory
        };
        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var runtime = Path.Combine(root, relativePath);
            if (File.Exists(runtime))
            {
                return Path.GetFullPath(runtime);
            }
        }
        throw new FileNotFoundException(
            $"The bundled Copilot runtime is missing from this RepoYak installation for "
            + $"{RuntimeInformation.RuntimeIdentifier}. Restore the complete package and retry.",
            relativePath);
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
