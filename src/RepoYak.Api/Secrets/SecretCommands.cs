using System.Text.Json;

namespace RepoYak.Api;

public static class SecretCommands
{
    private const int MaxSecretCharacters = 1_000_000;

    public static async Task<int> RunAsync(string[] args, ISecretProvider provider,
        TextReader input, TextWriter output, TextWriter error,
        Func<string> readHidden, CancellationToken cancellationToken = default)
    {
        string? submittedValue = null;
        try
        {
            if (args is ["secret", "set", var rawReference])
            {
                var reference = SecretReference.Parse(rawReference);
                submittedValue = readHidden();
                Validate(submittedValue);
                await provider.SetAsync(reference, submittedValue, cancellationToken);
                output.WriteLine($"Stored {reference}.");
                return 0;
            }
            if (args is ["secret", "set", var stdinReference, "--stdin"])
            {
                var reference = SecretReference.Parse(stdinReference);
                submittedValue = await input.ReadToEndAsync(cancellationToken);
                submittedValue = submittedValue.EndsWith("\r\n", StringComparison.Ordinal) ? submittedValue[..^2]
                    : submittedValue.EndsWith('\n') ? submittedValue[..^1] : submittedValue;
                Validate(submittedValue);
                await provider.SetAsync(reference, submittedValue, cancellationToken);
                output.WriteLine($"Stored {reference}.");
                return 0;
            }
            if (args is ["secret", "list"])
            {
                var references = await provider.ListAsync(cancellationToken);
                await output.WriteLineAsync(JsonSerializer.Serialize(
                    references.Select(reference => reference.Value).ToArray()));
                return 0;
            }
            if (args is ["secret", "delete", var deleteReference])
            {
                var reference = SecretReference.Parse(deleteReference);
                var deleted = await provider.DeleteAsync(reference, cancellationToken);
                output.WriteLine(deleted ? $"Deleted {reference}." : $"Secret {reference} was not present.");
                return 0;
            }
            throw new ArgumentException(
                "Usage: repoyak secret set <secret://reference> [--stdin] | secret list | secret delete <secret://reference>");
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException
            or PlatformNotSupportedException or IOException or JsonException
            or System.ComponentModel.Win32Exception)
        {
            var message = string.IsNullOrEmpty(submittedValue)
                ? exception.Message
                : exception.Message.Replace(submittedValue, "[REDACTED]", StringComparison.Ordinal);
            await error.WriteLineAsync(message);
            return 1;
        }
    }

    public static string ReadHidden()
    {
        Console.Error.Write("Enter secret (input is hidden): ");
        var value = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace && value.Length > 0)
            {
                value.Length--;
                continue;
            }
            if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
        }
        Console.Error.WriteLine();
        return value.ToString();
    }

    private static void Validate(string value)
    {
        if (string.IsNullOrEmpty(value))
            throw new ArgumentException("A secret value cannot be empty.");
        if (value.Length > MaxSecretCharacters)
            throw new ArgumentException($"A secret value cannot exceed {MaxSecretCharacters} characters.");
    }
}
