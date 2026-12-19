using System.Text.RegularExpressions;

namespace RepoYak.Api;

public sealed record SecretReference
{
    private static readonly Regex Segment = new(
        @"\A[a-z0-9](?:[a-z0-9._~-]*[a-z0-9])?\z",
        RegexOptions.CultureInvariant);

    private SecretReference(string value) => Value = value;
    public string Value { get; }

    public static SecretReference Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !uri.Scheme.Equals("secret", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException("A secret reference must use secret://host/path with no query or fragment.", nameof(value));
        }
        const string prefix = "secret://";
        var authorityEnd = value.IndexOf('/', prefix.Length);
        var rawAuthority = authorityEnd < 0 ? value[prefix.Length..] : value[prefix.Length..authorityEnd];
        var rawPath = authorityEnd < 0 ? "" : value[authorityEnd..];
        if (!value.StartsWith(prefix, StringComparison.Ordinal)
            || !rawAuthority.Equals(uri.Host, StringComparison.OrdinalIgnoreCase)
            || rawPath.EndsWith("/", StringComparison.Ordinal)
            || rawPath.Contains("//", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "A secret reference must be canonical: secret://host/path, with no empty path segments.",
                nameof(value));
        }
        var host = uri.Host.ToLowerInvariant();
        var segments = rawPath.Length == 0 ? [] : rawPath[1..].Split('/');
        if (!segments.All(segment => Segment.IsMatch(segment)))
        {
            throw new ArgumentException("Secret reference segments may contain lowercase letters, digits, '.', '_', '~' and '-'.", nameof(value));
        }
        var canonical = "secret://" + host + (segments.Length == 0
            ? ""
            : "/" + string.Join('/', segments));
        return new SecretReference(canonical);
    }

    public override string ToString() => Value;
}
