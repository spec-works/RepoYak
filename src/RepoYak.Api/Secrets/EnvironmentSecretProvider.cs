namespace RepoYak.Api;

public sealed class EnvironmentSecretProvider : ISecretProvider
{
    public static string VariableName(SecretReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        var builder = new System.Text.StringBuilder("REPOYAK_SECRET_");
        foreach (var character in reference.Value["secret://".Length..].ToUpperInvariant())
        {
            builder.Append(character switch
            {
                '/' => "_",
                '-' => "_DASH_",
                '.' => "_DOT_",
                '_' => "_UNDERSCORE_",
                '~' => "_TILDE_",
                _ => character
            });
        }
        return builder.ToString();
    }

    public ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Environment.GetEnvironmentVariable(VariableName(reference)));
    }

    public ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Environment secrets are read-only.");

    public ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Environment secrets are read-only.");

    public ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<IReadOnlyList<SecretReference>>([]);
}
