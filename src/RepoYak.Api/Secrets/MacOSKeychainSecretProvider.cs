using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RepoYak.Api;

public sealed class MacOSKeychainSecretProvider : ISecretProvider
{
    private const string Service = "RepoYak Secret Store";
    private const string IndexAccount = "RepoYak Secret Index";
    private const int ErrItemNotFound = -25300;

    public ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        return ValueTask.FromResult<string?>(ReadValue(reference.Value));
    }

    public ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        ArgumentNullException.ThrowIfNull(value);
        var references = ReadIndex();
        references.Add(reference.Value);
        WriteValue(IndexAccount, JsonSerializer.Serialize(references.OrderBy(value => value, StringComparer.Ordinal)));
        WriteValue(reference.Value, value);
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        if (!DeleteValue(reference.Value)) return ValueTask.FromResult(false);
        var references = ReadIndex();
        if (references.Remove(reference.Value))
        {
            if (references.Count == 0) DeleteValue(IndexAccount);
            else WriteValue(IndexAccount, JsonSerializer.Serialize(
                references.OrderBy(value => value, StringComparer.Ordinal)));
        }
        return ValueTask.FromResult(true);
    }

    public ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException();
        var existing = ReadIndex()
            .Select(SecretReference.Parse)
            .Where(reference => ValueExists(reference.Value))
            .OrderBy(reference => reference.Value, StringComparer.Ordinal)
            .ToArray();
        return ValueTask.FromResult<IReadOnlyList<SecretReference>>(existing);
    }

    private static HashSet<string> ReadIndex()
    {
        var value = ReadValue(IndexAccount);
        if (value is null) return new HashSet<string>(StringComparer.Ordinal);
        var references = JsonSerializer.Deserialize<string[]>(value)
            ?? throw new InvalidDataException("The RepoYak secret index is invalid.");
        return new HashSet<string>(references, StringComparer.Ordinal);
    }

    private static string? ReadValue(string account)
    {
        var accountBytes = Utf8(account);
        var serviceBytes = Utf8(Service);
        var status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)serviceBytes.Length, serviceBytes,
            (uint)accountBytes.Length, accountBytes, out var length, out var data, out var item);
        if (status == ErrItemNotFound) return null;
        if (status != 0) throw CreateError(status, "read");
        try
        {
            if (length == 0 || data == IntPtr.Zero) return "";
            var bytes = new byte[length];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            try { return Encoding.UTF8.GetString(bytes); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        finally
        {
            if (data != IntPtr.Zero) SecKeychainItemFreeContent(IntPtr.Zero, data);
            if (item != IntPtr.Zero) Release(item);
        }
    }

    private static bool ValueExists(string account)
    {
        var accountBytes = Utf8(account);
        var serviceBytes = Utf8(Service);
        var status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)serviceBytes.Length, serviceBytes,
            (uint)accountBytes.Length, accountBytes, out _, out var data, out var item);
        if (data != IntPtr.Zero) SecKeychainItemFreeContent(IntPtr.Zero, data);
        if (item != IntPtr.Zero) Release(item);
        if (status == ErrItemNotFound) return false;
        if (status != 0) throw CreateError(status, "list");
        return true;
    }

    private static void WriteValue(string account, string value)
    {
        var accountBytes = Utf8(account);
        var serviceBytes = Utf8(Service);
        var valueBytes = Utf8(value);
        var item = IntPtr.Zero;
        var data = IntPtr.Zero;
        try
        {
            var status = SecKeychainAddGenericPassword(IntPtr.Zero, (uint)serviceBytes.Length, serviceBytes,
                (uint)accountBytes.Length, accountBytes, (uint)valueBytes.Length, valueBytes, out item);
            if (status == -25299)
            {
                status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)serviceBytes.Length, serviceBytes,
                    (uint)accountBytes.Length, accountBytes, out _, out data, out item);
                if (status == 0)
                    status = SecKeychainItemModifyAttributesAndData(
                        item, IntPtr.Zero, (uint)valueBytes.Length, valueBytes);
            }
            if (status != 0) throw CreateError(status, "save");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(valueBytes);
            if (data != IntPtr.Zero) SecKeychainItemFreeContent(IntPtr.Zero, data);
            if (item != IntPtr.Zero) Release(item);
        }
    }

    private static bool DeleteValue(string account)
    {
        var accountBytes = Utf8(account);
        var serviceBytes = Utf8(Service);
        var status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)serviceBytes.Length, serviceBytes,
            (uint)accountBytes.Length, accountBytes, out _, out var data, out var item);
        if (data != IntPtr.Zero) SecKeychainItemFreeContent(IntPtr.Zero, data);
        if (status == ErrItemNotFound) return false;
        if (status != 0) throw CreateError(status, "find for deletion");
        try
        {
            status = SecKeychainItemDelete(item);
            if (status != 0) throw CreateError(status, "delete");
            return true;
        }
        finally
        {
            if (item != IntPtr.Zero) Release(item);
        }
    }

    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);

    private static Win32Exception CreateError(int status, string action) =>
        new(status, $"macOS Keychain could not {action} the secret (OSStatus {status}).");

    private static void Release(IntPtr value) => CoreFoundationRelease(value);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainAddGenericPassword(IntPtr keychain, uint serviceLength, byte[] service,
        uint accountLength, byte[] account, uint passwordLength, byte[] password, out IntPtr item);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainFindGenericPassword(IntPtr keychain, uint serviceLength, byte[] service,
        uint accountLength, byte[] account, out uint passwordLength, out IntPtr password, out IntPtr item);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainItemModifyAttributesAndData(IntPtr item, IntPtr attributes,
        uint length, byte[] data);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainItemDelete(IntPtr item);

    [DllImport("/System/Library/Frameworks/Security.framework/Security")]
    private static extern int SecKeychainItemFreeContent(IntPtr attributes, IntPtr data);

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", EntryPoint = "CFRelease")]
    private static extern void CoreFoundationRelease(IntPtr value);
}
