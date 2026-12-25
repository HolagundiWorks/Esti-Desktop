using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>Who signed a file: the name they gave and their public key. Only the key's fingerprint identifies them.</summary>
public sealed record FileSigner(string Name, string PublicKey)
{
    /// <summary>The SHA-256 of the public key, in groups that two people can read to each other.</summary>
    public string Fingerprint() =>
        string.Join(' ', Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(PublicKey))).Chunk(4).Select(group => new string(group)));
}

/// <summary>A company's own signing key, kept protected in its folder and made on first use. Backups leave it out.</summary>
public sealed class CompanyKey
{
    public const string FileName = "signing-key.dat";
    private readonly byte[] key;

    private CompanyKey(byte[] key, string name, string folder)
    {
        this.key = key;
        Folder = folder;
        using var signing = Open();
        Signer = new(name, Convert.ToBase64String(signing.ExportSubjectPublicKeyInfo()));
    }

    public FileSigner Signer { get; }

    internal string Folder { get; }

    public static CompanyKey Load(string companyFolder, string companyName)
    {
        var key = ProtectedFile.ReadOrCreate(Path.Combine(companyFolder, FileName), () =>
        {
            using var made = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return made.ExportPkcs8PrivateKey();
        }, "This company's signing key belongs to another Windows user or PC and cannot be opened here. To sign with a new key, "
            + "delete the file; the companies you send files to will be asked to trust it.");
        return new(key, companyName.Trim().Length > 0 ? companyName.Trim() : "Unnamed company", companyFolder);
    }

    internal byte[] Sign(byte[] data)
    {
        using var signing = Open();
        return signing.SignData(data, HashAlgorithmName.SHA256);
    }

    private ECDsa Open()
    {
        var signing = ECDsa.Create();
        signing.ImportPkcs8PrivateKey(key, out _);
        return signing;
    }
}

/// <summary>
/// The envelope of a signed ESTI file: the file's content, who signed it and the signature over both. A file without the
/// envelope is an older, unsigned one.
/// </summary>
internal static class SignedFile
{
    private const string Format = "esti-signed-1";

    private sealed record Envelope(string Format, string Signer, string PublicKey, string Content, string Signature);

    internal static void Write(string path, byte[] content, CompanyKey? key)
    {
        var bytes = key is null ? content : JsonSerializer.SerializeToUtf8Bytes(new Envelope(Format, key.Signer.Name,
            key.Signer.PublicKey, Convert.ToBase64String(content), Convert.ToBase64String(key.Sign(Signed(key.Signer.Name, content)))));
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    /// <summary>The content of a file and who signed it, or no signer for an unsigned one. A changed file is refused.</summary>
    internal static (byte[] Content, FileSigner? Signer) Read(string path)
    {
        // Base 64 makes a signed file a third larger than its content.
        if (new FileInfo(path).Length > TenderFiles.MaximumBytes * 3 / 2) throw new InvalidDataException("The file exceeds 16 MiB.");
        var bytes = File.ReadAllBytes(path);
        Envelope? envelope;
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var signed = document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("Format", out var format)
                && format.ValueKind == JsonValueKind.String && format.GetString() == Format;
            if (!signed) return (Sized(bytes), null);
            envelope = document.Deserialize<Envelope>();
        }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable ARTO file, or it has been damaged.", error); }

        const string changed = "Not opened: the file was changed or damaged after it was signed. Ask the sender again.";
        try
        {
            if (envelope is not { Signer: not null, PublicKey: not null, Content: not null, Signature: not null })
                throw new InvalidDataException(changed);
            var content = Convert.FromBase64String(envelope.Content);
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(envelope.PublicKey), out _);
            if (!key.VerifyData(Signed(envelope.Signer, content), Convert.FromBase64String(envelope.Signature), HashAlgorithmName.SHA256))
                throw new InvalidDataException(changed);
            return (Sized(content), new(envelope.Signer, envelope.PublicKey));
        }
        catch (Exception error) when (error is FormatException or CryptographicException) { throw new InvalidDataException(changed, error); }
    }

    private static byte[] Sized(byte[] content) =>
        content.Length <= TenderFiles.MaximumBytes ? content : throw new InvalidDataException("The file exceeds 16 MiB.");

    // The name is signed with the content, so neither can be changed or moved into the other.
    private static byte[] Signed(string name, byte[] content)
    {
        var signer = Encoding.UTF8.GetBytes(name);
        var data = new byte[4 + signer.Length + content.Length];
        BinaryPrimitives.WriteInt32BigEndian(data, signer.Length);
        signer.CopyTo(data, 4);
        content.CopyTo(data, 4 + signer.Length);
        return data;
    }
}

public enum SignerTrust { Trusted, Unknown, ChangedKey }

/// <summary>The signers this company has confirmed, asked once for each.</summary>
public sealed class TrustedSigners(string companyFolder)
{
    public const string FileName = "trusted-signers.json";
    private string ListPath => Path.Combine(companyFolder, FileName);

    public SignerTrust Check(FileSigner signer)
    {
        var list = Read();
        if (list.Any(item => item.PublicKey == signer.PublicKey)) return SignerTrust.Trusted;
        // A familiar name with an unfamiliar key is a new PC, or someone else using that name.
        return list.Any(item => item.Name.Equals(signer.Name, StringComparison.OrdinalIgnoreCase)) ? SignerTrust.ChangedKey : SignerTrust.Unknown;
    }

    public void Trust(FileSigner signer)
    {
        var list = Read().Where(item => item.PublicKey != signer.PublicKey).Append(signer).ToArray();
        Directory.CreateDirectory(companyFolder);
        var temporary = $"{ListPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(list));
            File.Move(temporary, ListPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private FileSigner[] Read()
    {
        if (!File.Exists(ListPath)) return [];
        var list = JsonData.Read<FileSigner[]>(ListPath, "trusted signer list");
        return list is not null && list.All(item => item is { Name: not null, PublicKey: not null })
            ? list : throw new InvalidDataException($"The trusted signer list file is damaged and was left as it is: {ListPath}");
    }
}
