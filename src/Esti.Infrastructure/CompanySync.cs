using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>The company records as kept in the database: the profile and the logo files it names.</summary>
public sealed record SharedOffice(OfficeProfile Profile, Dictionary<string, string> Logos);

public sealed record CompanySyncResult(OfficeProfile Records, bool Received, bool Sent, bool Unsent, string[] Conflicts);

/// <summary>Syncs company records between this PC and the database, keeping what was last agreed for each database.</summary>
public sealed class CompanySync(string folder, OfficeDirectory office)
{
    private sealed record Agreed(int Revision, OfficeProfile Profile);

    private string StateFile => Path.Combine(folder, "company-sync.json");
    private string LogoFolder => Path.Combine(folder, "logos");

    /// <summary>True once this PC has synced with that database.</summary>
    public bool HasSynced(string database) => State().ContainsKey(database);

    public async Task<CompanySyncResult> Run(OnlineLink link, string database)
    {
        var state = State();
        var local = office.Read();
        var remote = await link.ReadCompany();
        SharedOffice? shared = null;
        if (remote is { } row)
        {
            shared = JsonSerializer.Deserialize<SharedOffice>(row.Content) is { Profile.Company: not null } read
                ? read : throw new InvalidDataException("The shared company records are damaged.");
        }
        var (merged, conflicts) = OfficeMerge.Merge(state.GetValueOrDefault(database)?.Profile, local,
            shared?.Profile ?? OfficeProfile.Empty);

        var received = !Same(merged, local);
        if (received)
        {
            var file = Path.Combine(folder, "office.json");
            if (File.Exists(file)) File.Copy(file, Path.Combine(folder, "office.before-sync.json"), overwrite: true);
            office.Update(current => Same(current, local) ? merged
                : throw new InvalidOperationException("The company records changed during the sync. Sync again."));
        }
        foreach (var (name, data) in shared?.Logos ?? [])
        {
            if (!OfficeDirectory.IsLogoFileName(name) || office.LogoPath(name) is not null) continue;
            Directory.CreateDirectory(LogoFolder);
            await File.WriteAllBytesAsync(Path.Combine(LogoFolder, name), Convert.FromBase64String(data));
        }

        var differs = !Same(merged, shared?.Profile ?? OfficeProfile.Empty);
        var sent = differs && link.CanManage;
        var revision = remote?.Revision ?? 0;
        if (sent)
        {
            var logos = new Dictionary<string, string>();
            foreach (var contact in merged.Clients.Concat(merged.Contractors).Prepend(merged.Company))
                if (office.LogoPath(contact.Logo) is { } path) logos[contact.Logo] = Convert.ToBase64String(await File.ReadAllBytesAsync(path));
            await link.WriteCompany(JsonSerializer.Serialize(new SharedOffice(merged, logos)), revision);
            revision++;
        }
        // Changes that could not be sent stay marked as this PC's own.
        state[database] = new(revision, differs && !sent ? shared?.Profile ?? OfficeProfile.Empty : merged);
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(StateFile, JsonSerializer.Serialize(state));
        return new(merged, received, sent, differs && !sent, conflicts);
    }

    private static bool Same(OfficeProfile first, OfficeProfile second) =>
        JsonSerializer.Serialize(first.WithEngineers(first.EngineerDetails()))
            == JsonSerializer.Serialize(second.WithEngineers(second.EngineerDetails()));

    private Dictionary<string, Agreed> State()
    {
        try
        {
            return File.Exists(StateFile)
                ? JsonSerializer.Deserialize<Dictionary<string, Agreed>>(File.ReadAllText(StateFile)) ?? [] : [];
        }
        // Without it the next sync treats every difference as new, which keeps both sides' records.
        catch (JsonException) { return []; }
    }
}
