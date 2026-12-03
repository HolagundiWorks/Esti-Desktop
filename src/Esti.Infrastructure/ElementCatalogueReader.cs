using System.Text.Json;
using System.Text.Json.Serialization;
using Esti.Domain;

namespace Esti.Infrastructure;

public static class ElementCatalogueReader
{
    private const int MaxBytes = 64 * 1024;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    public static ElementCatalogue Read(string path)
    {
        using var file = File.OpenRead(path);
        var payload = new byte[MaxBytes + 1];
        var length = file.ReadAtLeast(payload, payload.Length, false);
        if (length > MaxBytes) throw new InvalidDataException("Element catalogue exceeds 64 KiB.");
        return (JsonSerializer.Deserialize<ElementCatalogue>(payload.AsSpan(0, length), Options)
            ?? throw new InvalidDataException("Element catalogue is empty.")).Validated();
    }
}
