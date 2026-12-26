using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using Esti.Application;
using Esti.Domain;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>
/// The database ARTO CAD makes beside its drawings and both applications read and write while they are open (ADR 0053).
/// Each shared thing is one row, so that edits to different things never overwrite one another.
/// </summary>
public static class DrawingDatabase
{
    public const int ApplicationId = 0x4152544F;
    public const int Version = 1;

    public static SqliteConnection Connect(string path)
    {
        if (!File.Exists(path)) throw new InvalidDataException($"The drawing database is not at {path}.");
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = Path.GetFullPath(path), Mode = SqliteOpenMode.ReadWrite, Pooling = false, DefaultTimeout = 3 }.ToString());
        try
        {
            db.Open();
            if (db.ExecuteScalar<int>("PRAGMA application_id") != ApplicationId)
                throw new InvalidDataException("That is not an ARTO CAD drawing database.");
            if (db.ExecuteScalar<int>("PRAGMA user_version") != Version)
                throw new InvalidDataException("That drawing database was made by a newer version of ARTO CAD.");
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    /// <summary>Goes up with every change either application makes.</summary>
    public static long Revision(string path)
    {
        using var db = Connect(path);
        return db.ExecuteScalar<long>("SELECT value FROM revision");
    }

    /// <summary>Every row, keyed "section/key".</summary>
    public static Dictionary<string, string> Read(SqliteConnection db, SqliteTransaction transaction)
    {
        if (db.ExecuteScalar<long>("SELECT COALESCE(SUM(length(payload)),0) FROM item", transaction: transaction) > 8 * 1024 * 1024)
            throw new InvalidDataException("The drawing database is too large to read.");
        return db.Query<(string Section, string Key, string Payload)>("SELECT section, key, payload FROM item", transaction: transaction)
            .ToDictionary(row => row.Section + "/" + row.Key, row => row.Payload, StringComparer.Ordinal);
    }

    public static void Put(SqliteConnection db, SqliteTransaction transaction, string id, string? payload)
    {
        var cut = id.IndexOf('/', StringComparison.Ordinal);
        var row = new { section = id[..cut], key = id[(cut + 1)..], payload };
        db.Execute(payload is null ? "DELETE FROM item WHERE section=@section AND key=@key"
            : "INSERT INTO item VALUES (@section,@key,@payload) ON CONFLICT(section,key) DO UPDATE SET payload=excluded.payload",
            row, transaction);
    }
}

/// <summary>
/// Puts a project and the database's rows together. What one side changed since the last sync is taken by the other;
/// where nothing was synced before, ARTO's own words win. Building levels belong to ARTO once it has them.
/// </summary>
public static class DrawingSync
{
    private static readonly JsonSerializerOptions Options = new()
    { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public sealed record Takeoff(Guid DrawingId, string Drawing, string Hash, IReadOnlyList<CadTakeoffRow> Rows);

    /// <param name="Writes">Rows to write to the database; null takes a row out.</param>
    /// <param name="Base">What both sides now agree on.</param>
    public sealed record Merged(ProjectDetails Details, DrawingStandards Standards, IReadOnlyList<Takeoff> Takeoffs,
        IReadOnlyDictionary<string, string?> Writes, IReadOnlyDictionary<string, string> Base);

    private sealed record Row(string Mark, string Unit, decimal Quantity, string Source, string Geometry, string? Inputs, string? Basis);
    private sealed record Sheet(Guid DrawingId, string Drawing, IReadOnlyList<Row> Rows);
    private sealed record Level(string Name, decimal Elevation);

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, Options);
    private static T From<T>(string payload) => JsonSerializer.Deserialize<T>(payload, Options)
        ?? throw new InvalidDataException("A row of the drawing database is empty.");

    // The same value written by either application compares equal.
    private static string? Canonical(string id, string? payload)
    {
        if (payload is null) return null;
        return id[..id.IndexOf('/', StringComparison.Ordinal)] switch
        {
            "project" => Json(From<string>(payload)),
            "level" => Json(Tidy(From<Level>(payload))),
            "height" => Json(Tidy(From<decimal>(payload))),
            "wall" => Json(Tidy(From<StandardWall>(payload))),
            "type" => Json(Tidy(From<StandardType>(payload))),
            "spec" => Json(Tidy(From<CodeSpecification>(payload))),
            _ => payload
        };
    }

    // 230 and 230.0 are one size.
    private static decimal Tidy(decimal value) => value / 1.0000000000000000000000000000m;
    private static Level Tidy(Level l) => l with { Elevation = Tidy(l.Elevation) };
    private static StandardWall Tidy(StandardWall w) => w with
    { Material = w.Material ?? "", Core = Tidy(w.Core), Finish = Tidy(w.Finish), Height = Tidy(w.Height), Spec = w.Spec ?? "" };
    private static StandardType Tidy(StandardType t) => t with
    { Kind = t.Kind ?? "", Width = Tidy(t.Width), Height = Tidy(t.Height), Sill = Tidy(t.Sill), Spec = t.Spec ?? "" };
    private static CodeSpecification Tidy(CodeSpecification s) => s with
    { Description = s.Description ?? "", Material = s.Material ?? "", Finish = s.Finish ?? "", Make = s.Make ?? "" };

    public static Merged Merge(ProjectDetails details, IReadOnlyDictionary<string, string> rows)
    {
        try { return Combine(details, rows); }
        catch (Exception error) when (error is JsonException or ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException("The drawing database holds something ARTO cannot read. " + error.Message, error);
        }
    }

    private static Merged Combine(ProjectDetails details, IReadOnlyDictionary<string, string> rows)
    {
        var profile = details.Profile;
        var link = profile.Sync ?? throw new InvalidOperationException("Link a drawing database first.");
        var last = link.Base ?? new Dictionary<string, string>();
        var held = link.Standards ?? DrawingStandards.Empty;
        var party = profile.CompanyDirectoryDetails ?? new ProjectPartyDetails("", "", "", "", "", "");
        var setup = profile.BuildingSetup;
        var building = setup?.Buildings.FirstOrDefault(b => b.Levels.Count > 0);

        // What ARTO itself holds, as rows.
        var mine = new Dictionary<string, string>(StringComparer.Ordinal);
        void Field(string key, string value) { if (!string.IsNullOrWhiteSpace(value)) mine["project/" + key] = Json(value.Trim()); }
        Field("project.name", details.Name);
        Field("project.number", details.Number);
        Field("project.location", details.Location);
        Field("client.name", details.Client);
        Field("client.address", profile.ClientAddress);
        Field("project.system", profile.UnitSystem);
        // The one thing that cannot be taken from the other side.
        if (profile.UnitSystem.Length > 0 && rows.TryGetValue("project/project.system", out var drawn) && From<string>(drawn) != profile.UnitSystem)
            throw new ArgumentException($"This project is {profile.UnitSystem} and the drawing database is {From<string>(drawn)}.");
        Field("firm.name", profile.Company);
        Field("firm.address", profile.CompanyAddress);
        Field("firm.phone", party.Phone);
        Field("firm.email", party.Email);
        Field("firm.website", party.Website);
        Field("firm.registration", party.Registration);
        var heights = new Dictionary<string, decimal>(held.Heights, StringComparer.Ordinal);
        if (setup?.DefaultLintelHeight is { } lintel) heights["lintel"] = lintel * 1000;
        if (setup?.DefaultSlabThickness is { } slab) heights["slab"] = slab * 1000;
        foreach (var (key, value) in heights) mine["height/" + key] = Json(Tidy(value));
        foreach (var wall in held.Walls) mine["wall/" + wall.Code] = Json(Tidy(wall));
        foreach (var (group, types) in held.Types)
            foreach (var type in types) mine[$"type/{group}/{type.Code}"] = Json(Tidy(type));
        foreach (var spec in held.Specifications) mine["spec/" + spec.Code] = Json(Tidy(spec));
        if (building is not null)
        {
            var resolved = building.Resolve(setup!.Datum);
            foreach (var level in building.Levels.Where(l => !l.IsDatumMarker))
                mine["level/" + level.Name] = Json(Tidy(new Level(level.Name, resolved[level.Id] - setup.Datum)));
        }

        // Only what ARTO and ARTO Draft both keep. The drawing tree and its issues belong to ARTO Sheets; merged here
        // they would be taken for rows ARTO had removed, and deleted.
        static bool Kept(string id) => id[..id.IndexOf('/', StringComparison.Ordinal)] is "project" or "level" or "height"
            or "wall" or "type" or "spec";
        var theirs = rows.Where(r => Kept(r.Key))
            .ToDictionary(r => r.Key, r => Canonical(r.Key, r.Value)!, StringComparer.Ordinal);
        var agreed = new Dictionary<string, string>(StringComparer.Ordinal);
        var writes = new Dictionary<string, string?>(StringComparer.Ordinal);
        // In a settled order, so that an unchanged project is written the same way each time.
        foreach (var id in mine.Keys.Union(theirs.Keys).Union(last.Keys.Where(Kept)).Order(StringComparer.Ordinal).ToList())
        {
            var (own, other, before) = (mine.GetValueOrDefault(id), theirs.GetValueOrDefault(id), last.GetValueOrDefault(id));
            string? result;
            if (id.StartsWith("level/", StringComparison.Ordinal))
                result = building is null ? other : own ?? (before is null ? other : null);
            else if (own == other) result = own;
            else if (before is null) result = own ?? other;
            else result = other != before ? other : own;
            // A project always has a name.
            if (id == "project/project.name" && result is null) result = own;
            if (result is not null) agreed[id] = result;
            if (result != other) writes[id] = result;
        }

        IEnumerable<string> Section(string name) => agreed.Where(r => r.Key.StartsWith(name + "/", StringComparison.Ordinal))
            .OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => r.Value);
        string Said(string key, string own) => agreed.TryGetValue("project/" + key, out var payload) ? From<string>(payload) : "";
        var standards = new DrawingStandards(
            agreed.Where(r => r.Key.StartsWith("height/", StringComparison.Ordinal)).OrderBy(r => r.Key, StringComparer.Ordinal).ToDictionary(r => r.Key[7..], r => From<decimal>(r.Value)),
            Section("wall").Select(From<StandardWall>).ToList(),
            agreed.Where(r => r.Key.StartsWith("type/", StringComparison.Ordinal) && r.Key.Split('/').Length == 3)
                .OrderBy(r => r.Key, StringComparer.Ordinal).GroupBy(r => r.Key.Split('/')[1])
                .ToDictionary(g => g.Key, g => (IReadOnlyList<StandardType>)g.Select(r => From<StandardType>(r.Value)).ToList()),
            Section("spec").Select(From<CodeSpecification>).ToList()).Validated();

        // Without building levels of its own ARTO takes the drawing's floors.
        static bool View(string name) => name.Contains("Section", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Elevation", StringComparison.OrdinalIgnoreCase);
        if (building is null)
        {
            var floors = Section("level").Select(From<Level>).Where(l => !string.IsNullOrWhiteSpace(l.Name) && !View(l.Name))
                .DistinctBy(l => l.Name, StringComparer.OrdinalIgnoreCase).OrderBy(l => l.Elevation).ToList();
            if (floors.Count is > 0 and <= 200)
                setup = (setup ?? new BuildingSetup(0, [])) with
                {
                    Buildings = [new BuildingLevels(Guid.NewGuid().ToString("N"), "Building",
                        floors.Select(l => new BuildingLevel(Guid.NewGuid().ToString("N"), l.Name, l.Elevation, null)).ToList())]
                };
        }
        if (setup is not null)
        {
            if (standards.Heights.GetValueOrDefault("lintel") is > 0 and var head) setup = setup with { DefaultLintelHeight = head / 1000 };
            if (standards.Heights.GetValueOrDefault("slab") is > 0 and var thick) setup = setup with { DefaultSlabThickness = thick / 1000 };
        }

        var filled = party with
        {
            Phone = Said("firm.phone", party.Phone), Email = Said("firm.email", party.Email),
            Website = Said("firm.website", party.Website), Registration = Said("firm.registration", party.Registration)
        };
        var hasParty = profile.CompanyDirectoryDetails is not null
            || new[] { filled.Phone, filled.Email, filled.Website, filled.Registration }.Any(value => value.Length > 0);
        var merged = (details with
        {
            Name = Said("project.name", details.Name),
            Number = Said("project.number", details.Number),
            Location = Said("project.location", details.Location),
            Client = Said("client.name", details.Client),
            Profile = profile with
            {
                ClientAddress = Said("client.address", profile.ClientAddress),
                UnitSystem = Said("project.system", profile.UnitSystem),
                Company = Said("firm.name", profile.Company),
                CompanyAddress = Said("firm.address", profile.CompanyAddress),
                CompanyDirectoryDetails = hasParty ? filled : null,
                BuildingSetup = setup,
                Sync = link with { Standards = standards, Base = agreed }
            }
        }).Validated();

        var takeoffs = new List<Takeoff>();
        foreach (var (id, payload) in rows.Where(r => r.Key.StartsWith("takeoff/", StringComparison.Ordinal)).OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var sheet = From<Sheet>(payload);
            if (sheet.DrawingId == Guid.Empty || string.IsNullOrWhiteSpace(sheet.Drawing) || sheet.Rows is not { Count: <= 5_000 } || takeoffs.Count >= 500)
                throw new InvalidDataException($"The quantities of {id} are incomplete.");
            takeoffs.Add(new(sheet.DrawingId, sheet.Drawing, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant(),
                sheet.Rows.Select(row => new CadTakeoffRow(row.Mark, "", row.Mark, "ARTO CAD takeoff", row.Unit, row.Quantity, row.Source,
                    row.Geometry, "", row.Inputs ?? "", string.IsNullOrWhiteSpace(row.Basis) ? "ARTO CAD" : row.Basis)).ToList()));
        }
        return new(merged, standards, takeoffs, writes, agreed);
    }
}
