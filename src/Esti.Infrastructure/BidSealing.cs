using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Esti.Infrastructure;

/// <summary>
/// Encrypts a bid so that only the office that issued the tender can read it. The office's public key travels in its signed
/// tender; each bid is encrypted with a fresh key agreed with it (ECDH P-256, HKDF-SHA256, AES-256-GCM). The private key is
/// kept apart from the signing key, protected the same way and left out of backups.
/// </summary>
internal static class BidSealing
{
    internal const string KeyFileName = "bid-key.dat";
    private const int NonceBytes = 12, TagBytes = 16;
    private static readonly byte[] Magic = "ESTIBID1"u8.ToArray();

    private const string CannotOpenKey = "This company's key for opening bids belongs to another Windows user or PC and cannot be opened "
        + "here. Open the bid on the PC that exported the tender. To start again, delete the file, export the tender again and ask "
        + "bidders to submit again.";
    private const string WrongKey = "This bid is encrypted for another key, so it cannot be opened here. The tender it answers was "
        + "exported by another company, PC or Windows user, or before this company's key was replaced. Open it where that tender "
        + "was exported, or export the tender again and ask the bidder to open it and submit again.";
    private const string Changed = "Not opened: the encrypted bid was changed or damaged. Ask the bidder to submit it again.";
    private const string BadRecipient = "The issuer's encryption key in this tender is damaged. Ask the issuer to export the tender "
        + "again and open it before submitting.";

    internal static bool IsSealed(ReadOnlySpan<byte> content) => content.StartsWith(Magic);

    /// <summary>The public key a company puts in its tenders, making the key pair on first use.</summary>
    internal static string PublicKey(string companyFolder)
    {
        using var key = Open(ProtectedFile.ReadOrCreate(Path.Combine(companyFolder, KeyFileName), () =>
        {
            using var made = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
            return made.ExportPkcs8PrivateKey();
        }, CannotOpenKey));
        return Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    }

    /// <summary>Encrypts for <paramref name="recipient"/>. Only the named sender's signature can accompany the result.</summary>
    internal static byte[] Seal(byte[] content, string recipient, FileSigner sender)
    {
        using var office = ECDiffieHellman.Create();
        byte[] officeKey;
        try
        {
            officeKey = Convert.FromBase64String(recipient);
            office.ImportSubjectPublicKeyInfo(officeKey, out _);
            if (office.KeySize != 256) throw new InvalidDataException(BadRecipient);
        }
        catch (Exception error) when (error is FormatException or CryptographicException) { throw new InvalidDataException(BadRecipient, error); }

        using var once = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var onceKey = once.ExportSubjectPublicKeyInfo();
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var tag = new byte[TagBytes];
        var encrypted = new byte[content.Length];
        var key = Agree(once, office.PublicKey, onceKey, officeKey);
        try
        {
            using var cipher = new AesGcm(key, TagBytes);
            cipher.Encrypt(nonce, content, encrypted, tag, Bound(sender, officeKey, onceKey));
        }
        finally { CryptographicOperations.ZeroMemory(key); }

        using var output = new MemoryStream();
        output.Write(Magic);
        WritePart(output, officeKey);
        WritePart(output, onceKey);
        output.Write(nonce);
        output.Write(tag);
        output.Write(encrypted);
        return output.ToArray();
    }

    /// <summary>Decrypts with this company's key. The key is never made here: a missing one means the bid is not for it.</summary>
    internal static byte[] Unseal(byte[] content, string companyFolder, FileSigner sender)
    {
        var position = Magic.Length;
        var officeKey = ReadPart(content, ref position);
        var onceKey = ReadPart(content, ref position);
        if (content.Length - position < NonceBytes + TagBytes) throw new InvalidDataException(Changed);

        var path = Path.Combine(companyFolder, KeyFileName);
        if (!File.Exists(path)) throw new InvalidDataException(WrongKey);
        using var own = Open(ProtectedFile.ReadOrCreate(path, () => throw new InvalidDataException(WrongKey), CannotOpenKey));
        if (!own.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(officeKey)) throw new InvalidDataException(WrongKey);

        var encrypted = content.AsSpan(position + NonceBytes + TagBytes);
        var plain = new byte[encrypted.Length];
        try
        {
            using var once = ECDiffieHellman.Create();
            once.ImportSubjectPublicKeyInfo(onceKey, out _);
            var key = Agree(own, once.PublicKey, onceKey, officeKey);
            try
            {
                using var cipher = new AesGcm(key, TagBytes);
                cipher.Decrypt(content.AsSpan(position, NonceBytes), encrypted, content.AsSpan(position + NonceBytes, TagBytes), plain,
                    Bound(sender, officeKey, onceKey));
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        catch (CryptographicException error) { throw new InvalidDataException(Changed, error); }
        return plain;
    }

    private static ECDiffieHellman Open(byte[] privateKey)
    {
        var key = ECDiffieHellman.Create();
        key.ImportPkcs8PrivateKey(privateKey, out _);
        return key;
    }

    private static byte[] Agree(ECDiffieHellman own, ECDiffieHellmanPublicKey other, byte[] onceKey, byte[] officeKey)
    {
        var secret = own.DeriveRawSecretAgreement(other);
        try { return HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, info: Joined(Magic, onceKey, officeKey)); }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    // Binding the sender's signing key stops someone else putting their own signature on another bidder's encrypted bid.
    private static byte[] Bound(FileSigner sender, byte[] officeKey, byte[] onceKey) =>
        Joined(Magic, Encoding.UTF8.GetBytes(sender.PublicKey), officeKey, onceKey);

    private static byte[] Joined(params byte[][] parts)
    {
        using var output = new MemoryStream();
        foreach (var part in parts) WritePart(output, part);
        return output.ToArray();
    }

    private static void WritePart(Stream output, byte[] part)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, part.Length);
        output.Write(length);
        output.Write(part);
    }

    private static byte[] ReadPart(byte[] content, ref int position)
    {
        if (content.Length - position < 4) throw new InvalidDataException(Changed);
        var length = BinaryPrimitives.ReadInt32BigEndian(content.AsSpan(position));
        position += 4;
        if (length < 0 || length > content.Length - position) throw new InvalidDataException(Changed);
        position += length;
        return content[(position - length)..position];
    }
}
