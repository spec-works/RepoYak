namespace RepoYak.Api;

public interface ISecretProvider
{
    ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default);
    ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default);
    ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default);
    ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default);
}

public sealed class CompositeSecretProvider(
    IReadOnlyList<ISecretProvider> providers, ISecretProvider writable) : ISecretProvider
{
    public async ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        foreach (var provider in providers)
        {
            var value = await provider.GetAsync(reference, cancellationToken);
            if (value is not null) return value;
        }
        return null;
    }

    public ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default) =>
        writable.SetAsync(reference, value, cancellationToken);

    public ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default) =>
        writable.DeleteAsync(reference, cancellationToken);

    public async ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default)
    {
        var references = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            foreach (var reference in await provider.ListAsync(cancellationToken))
            {
                references.Add(reference.Value);
            }
        }
        return references.Select(SecretReference.Parse).OrderBy(reference => reference.Value, StringComparer.Ordinal).ToArray();
    }

    public static CompositeSecretProvider CreateDefault()
    {
        var secure = OperatingSystem.IsWindows()
            ? (ISecretProvider)new WindowsCredentialSecretProvider()
            : OperatingSystem.IsMacOS()
                ? new MacOSKeychainSecretProvider()
                : throw new PlatformNotSupportedException(
                    "RepoYak secure persistent secrets currently require Windows or macOS.");
        return new CompositeSecretProvider([secure, new EnvironmentSecretProvider()], secure);
    }
}
