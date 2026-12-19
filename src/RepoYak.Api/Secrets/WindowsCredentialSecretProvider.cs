using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace RepoYak.Api;

public sealed class WindowsCredentialSecretProvider : ISecretProvider
{
    private const string Prefix = "RepoYak.Secret:";
    private const int CredTypeGeneric = 1;
    private const int PersistLocalMachine = 2;

    public ValueTask<string?> GetAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!CredRead(Target(reference), CredTypeGeneric, 0, out var pointer))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == 1168) return ValueTask.FromResult<string?>(null);
            throw new Win32Exception(error, "Windows Credential Manager could not read the secret.");
        }
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            if (credential.CredentialBlobSize == 0) return ValueTask.FromResult<string?>("");
            var bytes = new byte[credential.CredentialBlobSize];
            Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
            try
            {
                return ValueTask.FromResult<string?>(Encoding.UTF8.GetString(bytes));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(bytes);
            }
        }
        finally
        {
            CredFree(pointer);
        }
    }

    public ValueTask SetAsync(SecretReference reference, string value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var bytes = Encoding.UTF8.GetBytes(value);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var credential = new Credential
            {
                Type = CredTypeGeneric,
                TargetName = Target(reference),
                CredentialBlobSize = (uint)bytes.Length,
                CredentialBlob = blob,
                Persist = PersistLocalMachine,
                UserName = "RepoYak"
            };
            if (!CredWrite(ref credential, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows Credential Manager could not save the secret.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            Marshal.FreeHGlobal(blob);
        }
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> DeleteAsync(SecretReference reference, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (CredDelete(Target(reference), CredTypeGeneric, 0)) return ValueTask.FromResult(true);
        var error = Marshal.GetLastWin32Error();
        if (error == 1168) return ValueTask.FromResult(false);
        throw new Win32Exception(error, "Windows Credential Manager could not delete the secret.");
    }

    public ValueTask<IReadOnlyList<SecretReference>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!CredEnumerate(Prefix + "*", 0, out var count, out var credentials))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == 1168) return ValueTask.FromResult<IReadOnlyList<SecretReference>>([]);
            throw new Win32Exception(error, "Windows Credential Manager could not list secrets.");
        }
        try
        {
            var result = new List<SecretReference>();
            for (var index = 0; index < count; index++)
            {
                var pointer = Marshal.ReadIntPtr(credentials, index * IntPtr.Size);
                var target = Marshal.PtrToStructure<Credential>(pointer).TargetName;
                if (target?.StartsWith(Prefix, StringComparison.Ordinal) == true)
                    result.Add(SecretReference.Parse(target[Prefix.Length..]));
            }
            return ValueTask.FromResult<IReadOnlyList<SecretReference>>(
                result.OrderBy(reference => reference.Value, StringComparer.Ordinal).ToArray());
        }
        finally
        {
            CredFree(credentials);
        }
    }

    private static string Target(SecretReference reference) => Prefix + reference.Value;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref Credential credential, int flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredEnumerate(string? filter, int flags, out int count, out IntPtr credentials);
    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}
