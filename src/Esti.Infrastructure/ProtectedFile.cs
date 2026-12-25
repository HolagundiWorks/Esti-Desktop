using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Esti.Infrastructure;

/// <summary>
/// A private key file only the Windows user who made it can open: Windows data protection (DPAPI), with no password to keep.
/// </summary>
internal static class ProtectedFile
{
    private const int NoPrompt = 1;

    /// <summary>The protected content, made by <paramref name="make"/> when the file does not exist yet.</summary>
    internal static byte[] ReadOrCreate(string path, Func<byte[]> make, string cannotOpen)
    {
        if (!File.Exists(path)) Create(path, make());
        try { return Transform(File.ReadAllBytes(path), protect: false); }
        catch (CryptographicException error) { throw new InvalidOperationException($"{cannotOpen} The file is {path}", error); }
    }

    /// <summary>Writes a new protected file; a file another process wrote first is kept.</summary>
    internal static void Create(string path, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, Transform(content, protect: true));
            File.Move(temporary, path);
        }
        catch (IOException) when (File.Exists(path)) { }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    /// <summary>Writes a protected file in place of the one there.</summary>
    internal static void Replace(string path, byte[] content)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, Transform(content, protect: true));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static byte[] Transform(byte[] input, bool protect)
    {
        var handle = GCHandle.Alloc(input, GCHandleType.Pinned);
        var output = default(Blob);
        try
        {
            var source = new Blob { Length = input.Length, Data = handle.AddrOfPinnedObject() };
            var done = protect
                ? CryptProtectData(ref source, null, 0, 0, 0, NoPrompt, ref output)
                : CryptUnprotectData(ref source, 0, 0, 0, 0, NoPrompt, ref output);
            if (!done) throw new CryptographicException(Marshal.GetLastPInvokeError());
            var result = new byte[output.Length];
            Marshal.Copy(output.Data, result, 0, output.Length);
            return result;
        }
        finally
        {
            if (output.Data != 0) LocalFree(output.Data);
            handle.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Length;
        public nint Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob input, string? description, nint entropy, nint reserved, nint prompt, int flags, ref Blob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob input, nint description, nint entropy, nint reserved, nint prompt, int flags, ref Blob output);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}
