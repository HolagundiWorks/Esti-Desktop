using System.Security.Cryptography;
using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

public static class DefinitionExchange
{
    private const int Limit = 16 * 1024 * 1024;
    private sealed record Envelope(int Format, string Kind, byte[] Payload, string Hash);

    public static void ExportAssembly(string file, AssemblyGraph graph)
    {
        AssemblyCalculator.Evaluate(graph);
        Write(file,"assembly",graph);
    }

    public static AssemblyGraph ImportAssembly(string file)
    {
        var graph = Read<AssemblyGraph>(file,"assembly");
        AssemblyCalculator.Evaluate(graph);
        return graph;
    }

    public static void ExportResources(string file, IReadOnlyList<WorkDefinition> resources)
    {
        ValidateResources(resources);
        Write(file,"resources",resources);
    }

    public static IReadOnlyList<WorkDefinition> ImportResources(string file)
    {
        var resources = Read<WorkDefinition[]>(file,"resources");
        ValidateResources(resources);
        return resources;
    }

    internal static void ValidateResources(IReadOnlyList<WorkDefinition> resources)
    {
        if (resources.Count is < 1 or > 10_000 || resources.Any(r => r is null ||
            string.IsNullOrWhiteSpace(r.Id) || r.Version < 1 || string.IsNullOrWhiteSpace(r.Name) ||
            string.IsNullOrWhiteSpace(r.Source) || string.IsNullOrWhiteSpace(r.Rights) ||
            r.Unit is null || r.Catalogue is null || r.Edition is null || r.CreatedUtc is null ||
            r.Code is null || r.Currency is null || r.Rate is null || r.OriginalRate is null || r.OriginalUnit is null ||
            r.Rate.Length > 0 && !decimal.TryParse(r.Rate,System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,out _)) ||
            resources.Select(r => (r.Id,r.Version)).Distinct().Count() != resources.Count)
            throw new InvalidDataException("Use up to 10,000 unique resource versions with source and rights metadata.");
    }

    private static void Write<T>(string file, string kind, T value)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        var envelope = new Envelope(1,kind,bytes,Convert.ToHexString(SHA256.HashData(bytes)));
        var serialized = JsonSerializer.SerializeToUtf8Bytes(envelope);
        if (serialized.Length > Limit) throw new InvalidDataException("Exchange packages are limited to 16 MiB.");
        var path = Path.GetFullPath(file);
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".esti-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporary,serialized);
            File.Move(temporary,path);
        }
        finally { File.Delete(temporary); }
    }

    private static T Read<T>(string file, string kind)
    {
        using var input = File.OpenRead(file);
        if (input.Length is <= 0 or > Limit) throw new InvalidDataException("Exchange packages are limited to 16 MiB.");
        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope>(input);
            if (envelope is not { Format: 1, Payload: { Length: > 0 } payload } || envelope.Kind != kind ||
                Convert.ToHexString(SHA256.HashData(payload)) != envelope.Hash)
                throw new InvalidDataException("Exchange manifest or SHA-256 hash is invalid.");
            return JsonSerializer.Deserialize<T>(payload) ?? throw new InvalidDataException("Exchange payload is missing.");
        }
        catch (JsonException error) { throw new InvalidDataException("Exchange data is malformed.",error); }
    }
}
