using System.Security.Cryptography;
using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>Which office server a company folder takes its records from, and the version it holds.</summary>
public sealed record RecordsLink(string Fingerprint, string Server, string Version, DateTime Received)
{
    /// <summary>True once the server has sent its mapped items, mapper groups and link chains. Earlier servers do not.</summary>
    public bool Libraries { get; init; }
}

/// <summary>A contractor's rate list sent to the office server to publish. Seen is the latest version the sender had.</summary>
public sealed record RatePublication(string Note, ContractorRateLine[] Lines, int Seen);

/// <summary>
/// The company records an office server gives the PCs that ask for them: the profile with its engineers, clients and
/// contractors, the logos they use, contractor rate lists, the office's PWD rate versions, mapped items, saved mapper
/// groups and link chains. The server's copy is the one
/// that counts; a PC that uses it does not change its own.
/// </summary>
public sealed record OfficeRecords(OfficeProfile Profile, Dictionary<string, ContractorRateVersion[]> ContractorRates,
    Dictionary<string, RateCardReview> RateVersions, Dictionary<string, byte[]> Logos)
{
    /// <summary>Null from a server that does not send them; what is on this PC then stays.</summary>
    public MappedItem[]? MappedItems { get; init; }
    public MapperGroup[]? MapperGroups { get; init; }
    public LinkChain[]? LinkChains { get; init; }

    public const string MappedItemsFile = "mapped-items.json", MapperGroupsFile = "mapper-groups.json", LinkChainsFile = "link-chains.json";
    public const string LinkFile = "office-records.json";
    public const string KeptFolder = "records-before-server";
    private const string ProfileFile = "office.json";
    private const string RatesFile = "contractor-rates.json";
    private const string VersionsFolder = "RateCards";

    /// <summary>The records of the company in a folder, as they are sent.</summary>
    public static byte[] Read(string companyFolder)
    {
        var directory = new OfficeDirectory(Path.Combine(companyFolder, ProfileFile));
        var profile = directory.Read();
        var logos = new Dictionary<string, byte[]>();
        foreach (var name in profile.Clients.Concat(profile.Contractors).Prepend(profile.Company).Select(item => item.Logo))
            if (directory.LogoPath(name) is { } file) logos[name] = File.ReadAllBytes(file);
        var versions = new Dictionary<string, RateCardReview>();
        var folder = Path.Combine(companyFolder, VersionsFolder);
        if (Directory.Exists(folder))
            foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
                if (Path.GetFileNameWithoutExtension(file) is var name && RateCard.IsMainVersion(name))
                    versions[name] = JsonData.Read<RateCardReview>(file, "rate version");
        return JsonSerializer.SerializeToUtf8Bytes(new OfficeRecords(profile,
            new ContractorRateStore(Path.Combine(companyFolder, RatesFile)).All(), versions, logos)
        {
            MappedItems = [.. new MappedItemStore(Path.Combine(companyFolder, MappedItemsFile)).Read()],
            MapperGroups = [.. new MapperGroupStore(Path.Combine(companyFolder, MapperGroupsFile)).Read()],
            LinkChains = [.. new LinkChainStore(Path.Combine(companyFolder, LinkChainsFile)).Read()]
        });
    }

    public static string VersionOf(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    /// <summary>The server this company folder follows, or null when it keeps its own records.</summary>
    public static RecordsLink? Link(string companyFolder) => Path.Combine(companyFolder, LinkFile) is var path && File.Exists(path)
        ? JsonData.Read<RecordsLink>(path, "office records") : null;

    /// <summary>Stops following the server. The records received stay and can be changed here again.</summary>
    public static void Unlink(string companyFolder) => File.Delete(Path.Combine(companyFolder, LinkFile));

    /// <summary>
    /// Puts received records in place. When the folder did not follow this server before, what it held is copied aside first.
    /// Rate versions never change once made, so one that is already here is kept; those that differ are returned by name.
    /// </summary>
    public static IReadOnlyList<string> Apply(string companyFolder, byte[] content, string fingerprint, string server)
    {
        // The folder that is being shared holds the originals.
        if (File.Exists(Path.Combine(companyFolder, OfficeCertificate.FileName)))
            throw new InvalidOperationException("This company is shared from this PC, so it already holds the original records.");
        var records = Checked(content);
        var before = Link(companyFolder);
        var libraries = records is { MappedItems: not null, MapperGroups: not null, LinkChains: not null };
        var known = before?.Fingerprint == fingerprint;
        // A PC that already followed this server may have made its own mapped items before the server sent any.
        string[] replaced = [.. known ? [] : new[] { ProfileFile, RatesFile },
            .. libraries && !(known && before!.Libraries) ? new[] { MappedItemsFile, MapperGroupsFile, LinkChainsFile } : []];
        SetAside(companyFolder, replaced);

        // The profile goes last but one and the link last, so an interrupted update is seen as not received and runs again.
        foreach (var (name, bytes) in records.Logos)
        {
            var logo = Path.Combine(companyFolder, "logos", name);
            if (!File.Exists(logo) || !File.ReadAllBytes(logo).AsSpan().SequenceEqual(bytes)) Write(logo, bytes);
        }
        var different = new List<string>();
        foreach (var (name, version) in records.RateVersions)
        {
            var file = Path.Combine(companyFolder, VersionsFolder, name + ".json");
            var bytes = JsonSerializer.SerializeToUtf8Bytes(version);
            if (!File.Exists(file)) Write(file, bytes);
            else if (!JsonSerializer.SerializeToUtf8Bytes(JsonData.Read<RateCardReview>(file, "rate version")).AsSpan().SequenceEqual(bytes))
                different.Add(name);
        }
        Write(Path.Combine(companyFolder, RatesFile), JsonSerializer.SerializeToUtf8Bytes(records.ContractorRates));
        if (libraries)
        {
            Write(Path.Combine(companyFolder, MappedItemsFile), JsonSerializer.SerializeToUtf8Bytes(records.MappedItems));
            Write(Path.Combine(companyFolder, MapperGroupsFile), JsonSerializer.SerializeToUtf8Bytes(records.MapperGroups));
            Write(Path.Combine(companyFolder, LinkChainsFile), JsonSerializer.SerializeToUtf8Bytes(records.LinkChains));
        }
        new OfficeDirectory(Path.Combine(companyFolder, ProfileFile)).Save(records.Profile);
        Write(Path.Combine(companyFolder, LinkFile),
            JsonSerializer.SerializeToUtf8Bytes(new RecordsLink(fingerprint, server, VersionOf(content), DateTime.Now) { Libraries = libraries }));
        return different;
    }

    private static OfficeRecords Checked(byte[] content)
    {
        const string invalid = "The company records from the server are not valid, so nothing was changed.";
        OfficeRecords? records;
        try { records = JsonSerializer.Deserialize<OfficeRecords>(content); }
        catch (JsonException error) { throw new InvalidDataException(invalid, error); }
        if (records is not { ContractorRates: not null, RateVersions: not null, Logos: not null }) throw new InvalidDataException(invalid);
        try
        {
            OfficeDirectory.Check(records.Profile);
            foreach (var version in records.ContractorRates.Values.SelectMany(versions => versions))
                ContractorRateVersion.Validate(version.Lines);
            foreach (var chain in records.LinkChains ?? []) LinkChain.Checked(chain);
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or NullReferenceException)
        {
            throw new InvalidDataException(invalid, error);
        }
        if (records.MappedItems?.Any(item => item is not { Id: not null, Name: not null, Graph.Nodes: not null, Graph.Wires: not null }) == true
            || records.MapperGroups?.Any(group => group is not { Name: not null, Nodes: not null, Wires: not null }) == true)
            throw new InvalidDataException(invalid);
        // The names become file names here.
        if (records.Logos.Any(logo => !OfficeDirectory.IsLogoFileName(logo.Key) || logo.Value is null || logo.Value.Length > OfficeDirectory.MaxLogoBytes)
            || records.RateVersions.Any(version => !RateCard.IsMainVersion(version.Key) || version.Value?.Overrides is null))
            throw new InvalidDataException(invalid);
        return records;
    }

    private static void SetAside(string companyFolder, IEnumerable<string> names)
    {
        var kept = Path.Combine(companyFolder, KeptFolder, $"{DateTime.Now:yyyy-MM-dd HHmmssfff}");
        foreach (var name in names)
        {
            var file = Path.Combine(companyFolder, name);
            if (!File.Exists(file)) continue;
            Directory.CreateDirectory(kept);
            File.Copy(file, Path.Combine(kept, name));
        }
    }

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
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
}
