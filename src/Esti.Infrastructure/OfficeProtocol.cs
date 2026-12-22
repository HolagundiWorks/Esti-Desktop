using System.Buffers.Binary;
using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>A project on the office server, and who holds it, if anyone.</summary>
public sealed record OfficeProject(string Id, string Number, string Name, string HeldBy, string HeldOn);

internal sealed record OfficeRequest(string User, string Password, string Command, string Project, string Computer, int Length);

internal sealed record OfficeResponse(string Error, IReadOnlyList<OfficeProject> Projects, int Length);

/// <summary>Messages between the office server and its clients: a length, a JSON header, then any file the header announces.</summary>
internal static class OfficeProtocol
{
    public const int MaximumFile = 256 * 1024 * 1024;
    private const int MaximumHeader = 1024 * 1024;

    public static async Task Send<T>(Stream stream, T header, byte[]? file, CancellationToken cancel)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(header);
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, json.Length);
        await stream.WriteAsync(length, cancel);
        await stream.WriteAsync(json, cancel);
        if (file is not null) await stream.WriteAsync(file, cancel);
        await stream.FlushAsync(cancel);
    }

    public static async Task<T> Receive<T>(Stream stream, int limit, CancellationToken cancel) where T : class
    {
        var length = new byte[4];
        await stream.ReadExactlyAsync(length, cancel);
        var size = BinaryPrimitives.ReadInt32BigEndian(length);
        if (size <= 0 || size > Math.Min(limit, MaximumHeader)) throw new InvalidDataException("Invalid office server message.");
        var json = new byte[size];
        await stream.ReadExactlyAsync(json, cancel);
        return JsonSerializer.Deserialize<T>(json) ?? throw new InvalidDataException("Empty office server message.");
    }

    public static async Task<byte[]> ReceiveFile(Stream stream, int length, CancellationToken cancel)
    {
        if (length <= 0 || length > MaximumFile) throw new InvalidDataException("A project file must be under 256 MiB.");
        var file = new byte[length];
        await stream.ReadExactlyAsync(file, cancel);
        return file;
    }
}
