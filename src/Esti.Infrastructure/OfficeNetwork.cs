using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>What a PC asks of the office server. A new connection carries one request.</summary>
public sealed record OfficeRequest(string Command, string User = "", string Password = "", string Token = "", string Name = "",
    string Version = "");

public sealed record OfficeReply(string Error = "", string Token = "", string User = "", string Role = "",
    OfficeProject[]? Projects = null, string Version = "");

/// <summary>A project held by the office server, and who has taken it out to edit.</summary>
public sealed record OfficeProject(string Name, long Size, DateTime Changed, string TakenBy);

/// <summary>
/// The wire format: the length of a JSON message, the length of the file that follows it, then both. It runs inside TLS.
/// </summary>
internal static class OfficeWire
{
    internal const int MaximumMessage = 1 << 20;
    internal const int MaximumFile = 512 << 20;

    internal static async Task Write<T>(Stream stream, T message, byte[]? file, CancellationToken cancel)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message);
        var header = new byte[8];
        BinaryPrimitives.WriteInt32BigEndian(header, json.Length);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), file?.Length ?? 0);
        await stream.WriteAsync(header, cancel);
        await stream.WriteAsync(json, cancel);
        if (file is not null) await stream.WriteAsync(file, cancel);
        await stream.FlushAsync(cancel);
    }

    internal static async Task<(T Message, int FileLength)> ReadMessage<T>(Stream stream, CancellationToken cancel)
    {
        var header = new byte[8];
        await stream.ReadExactlyAsync(header, cancel);
        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        var file = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));
        if (length is <= 0 or > MaximumMessage || file is < 0 or > MaximumFile)
            throw new InvalidDataException("The message from the other PC is not valid.");
        var json = new byte[length];
        await stream.ReadExactlyAsync(json, cancel);
        return (JsonSerializer.Deserialize<T>(json) ?? throw new InvalidDataException("The message from the other PC is empty."), file);
    }

    internal static async Task<byte[]> ReadFile(Stream stream, int length, CancellationToken cancel)
    {
        var file = new byte[length];
        await stream.ReadExactlyAsync(file, cancel);
        return file;
    }
}

/// <summary>
/// The certificate that identifies one office server, kept in the company folder and made on first use. Its private key is
/// protected for the Windows user who runs the server.
/// </summary>
public static class OfficeCertificate
{
    public const string FileName = "server-certificate.dat";
    /// <summary>The unprotected file earlier versions wrote.</summary>
    public const string UnprotectedFileName = "server-certificate.pfx";

    public static X509Certificate2 Load(string companyFolder)
    {
        var path = Path.Combine(companyFolder, FileName);
        var old = Path.Combine(companyFolder, UnprotectedFileName);
        // The same certificate is kept, so PCs that confirmed it need not confirm again.
        if (!File.Exists(path) && File.Exists(old)) ProtectedFile.Create(path, File.ReadAllBytes(old));
        var certificate = X509CertificateLoader.LoadPkcs12(ProtectedFile.ReadOrCreate(path, Make,
            "The office server certificate belongs to another Windows user or PC and cannot be opened here. To make a new one, "
                + "delete the file; each PC then confirms the new fingerprint."), null);
        File.Delete(old);
        return certificate;
    }

    private static byte[] Make()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        // Part of the protocol; not a product name shown to anyone.
        var request = new CertificateRequest("CN=Esti Admin", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
        return made.Export(X509ContentType.Pkcs12);
    }

    /// <summary>The SHA-256 of the certificate, in groups that two people can read to each other.</summary>
    public static string Fingerprint(X509Certificate certificate) =>
        string.Join(' ', Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData())).Chunk(4).Select(group => new string(group)));

    /// <summary>The IPv4 addresses other PCs on the network can reach this one at.</summary>
    public static IReadOnlyList<string> LocalAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
        .Select(address => address.Address)
        .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address)
            && !address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
        .Select(address => address.ToString()).Distinct().ToArray();
}
