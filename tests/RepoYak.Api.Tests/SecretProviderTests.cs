namespace RepoYak.Api.Tests;

public sealed class SecretProviderTests
{
    [Theory]
    [InlineData("secret://mcp/github")]
    [InlineData("secret://service/api_key")]
    [InlineData("secret://service/nested/token")]
    public void ReferencesAreCanonical(string value) =>
        Assert.Equal(value, SecretReference.Parse(value).Value);

    [Theory]
    [InlineData("https://mcp/github")]
    [InlineData("secret:///missing-host")]
    [InlineData("secret://mcp/token?query")]
    [InlineData("secret://mcp/token#fragment")]
    [InlineData("secret://mcp/UPPER")]
    [InlineData("secret://mcp/double//slash")]
    [InlineData("secret://mcp/trailing/")]
    [InlineData("secret://mcp/escaped%2fslash")]
    [InlineData("secret://mcp/a/../b")]
    public void InvalidReferencesAreRejected(string value) =>
        Assert.Throws<ArgumentException>(() => SecretReference.Parse(value));

    [Fact]
    public void EnvironmentProviderUsesDeterministicOpaqueVariableName()
    {
        var reference = SecretReference.Parse("secret://mcp/github/token");
        Assert.Equal("REPOYAK_SECRET_MCP_GITHUB_TOKEN", EnvironmentSecretProvider.VariableName(reference));
    }

    [Fact]
    public void EnvironmentProviderNamesDoNotAliasPunctuation()
    {
        var names = new[]
        {
            "secret://mcp/api-key",
            "secret://mcp/api_key",
            "secret://mcp/api.key",
            "secret://mcp/api~key"
        }.Select(value => EnvironmentSecretProvider.VariableName(SecretReference.Parse(value)));
        Assert.Equal(4, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task CommandsNeverExposeSecretValues()
    {
        var provider = new FakeSecretProvider();
        var output = new StringWriter();
        var error = new StringWriter();
        var exit = await SecretCommands.RunAsync(
            ["secret", "set", "secret://mcp/github"], provider, new StringReader(""),
            output, error, () => "super-secret-token");
        Assert.Equal(0, exit);
        Assert.Equal("super-secret-token", provider.Values["secret://mcp/github"]);
        Assert.DoesNotContain("super-secret-token", output.ToString());
        Assert.DoesNotContain("super-secret-token", error.ToString());

        exit = await SecretCommands.RunAsync(["secret", "list"], provider, TextReader.Null,
            output, error, () => throw new InvalidOperationException());
        Assert.Equal(0, exit);
        Assert.Contains("[\"secret://mcp/github\"]", output.ToString());
        Assert.DoesNotContain("super-secret-token", output.ToString());
    }

    [Fact]
    public async Task CommandsRedactProviderErrors()
    {
        var provider = new FakeSecretProvider
        {
            SetException = "Could not store super-secret-token"
        };
        var error = new StringWriter();
        var exit = await SecretCommands.RunAsync(
            ["secret", "set", "secret://mcp/github"], provider, TextReader.Null,
            TextWriter.Null, error, () => "super-secret-token");
        Assert.Equal(1, exit);
        Assert.DoesNotContain("super-secret-token", error.ToString());
        Assert.Contains("[REDACTED]", error.ToString());
    }

    [Fact]
    public async Task CompositeProviderResolvesSecureThenEnvironmentReferences()
    {
        var secure = new FakeSecretProvider();
        var environment = new FakeSecretProvider
        {
            Values = { ["secret://environment/token"] = "environment-value" }
        };
        var provider = new CompositeSecretProvider([secure, environment], secure);
        secure.Values["secret://secure/token"] = "secure-value";
        Assert.Equal("secure-value", await provider.GetAsync(SecretReference.Parse("secret://secure/token")));
        Assert.Equal("environment-value",
            await provider.GetAsync(SecretReference.Parse("secret://environment/token")));
        Assert.Null(await provider.GetAsync(SecretReference.Parse("secret://missing/token")));
    }

    [Fact]
    public async Task NativeStoreRoundTripsWhenExplicitlyEnabled()
    {
        if (Environment.GetEnvironmentVariable("REPOYAK_TEST_NATIVE_SECRETS") != "1") return;

        var provider = CompositeSecretProvider.CreateDefault();
        var reference = SecretReference.Parse($"secret://repoyak/test-{Guid.NewGuid():N}");
        try
        {
            await provider.SetAsync(reference, "native-store-test");
            Assert.Equal("native-store-test", await provider.GetAsync(reference));
            Assert.Contains(reference.Value, (await provider.ListAsync()).Select(item => item.Value));
        }
        finally
        {
            await provider.DeleteAsync(reference);
        }
    }

    private sealed class FakeSecretProvider : ISecretProvider
    {
        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
        public string? SetException { get; init; }
        public ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Values.GetValueOrDefault(reference.Value));
        public ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default)
        {
            if (SetException is not null) throw new IOException(SetException);
            Values[reference.Value] = value;
            return ValueTask.CompletedTask;
        }
        public ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Values.Remove(reference.Value));
        public ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IReadOnlyList<SecretReference>>(
                Values.Keys.Select(SecretReference.Parse).OrderBy(reference => reference.Value).ToArray());
    }
}
