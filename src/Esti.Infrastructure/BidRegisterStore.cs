using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>One tender a builder is pricing: where its latest file is, and how far it has gone.</summary>
public sealed record BidRegisterEntry(string TenderId, string Project, string Estimate, int Revision, string IssuedBy,
    string DueDate, string Status, decimal Amount, string Path, DateTimeOffset UpdatedAt)
{
    public static readonly string[] Statuses = ["Received", "Draft", "Submitted", "Won", "Lost"];

    /// <summary>The project code the tender came with, the builder's own code, and the last bid version saved.</summary>
    public string ProjectCode { get; init; } = "";
    public string OwnCode { get; init; } = "";
    public int BidVersion { get; init; }
}

/// <summary>The builder's list of tenders, one entry per tender. It points at tender and bid files and holds no rates.</summary>
public sealed class BidRegisterStore(string path)
{
    public IReadOnlyList<BidRegisterEntry> Read()
    {
        if (!File.Exists(path)) return [];
        var entries = JsonData.Read<BidRegisterEntry[]>(path, "bid register");
        return entries.All(entry => entry is { TenderId: not null, Status: not null, DueDate: not null, OwnCode: not null })
            ? entries : throw new InvalidDataException($"The bid register file is damaged and was left as it is: {path}");
    }

    /// <summary>
    /// Adds or replaces the tender's entry. A null status keeps the recorded one, so reopening a submitted or decided bid
    /// does not move it back.
    /// </summary>
    public void Record(BidRegisterEntry entry, string? status)
    {
        if (status is not null && !BidRegisterEntry.Statuses.Contains(status))
            throw new ArgumentException("Choose a bid status from the list.");
        var entries = Read().ToList();
        var index = entries.FindIndex(item => item.TenderId == entry.TenderId);
        var saved = entry with { Status = status ?? (index < 0 ? "Received" : entries[index].Status), UpdatedAt = DateTimeOffset.UtcNow };
        // The builder's code and the submitted version are only known to the register, so a plain re-save keeps them.
        if (index >= 0) saved = saved with { OwnCode = saved.OwnCode.Length > 0 ? saved.OwnCode : entries[index].OwnCode,
            BidVersion = Math.Max(saved.BidVersion, entries[index].BidVersion) };
        if (index < 0) entries.Add(saved); else entries[index] = saved;
        Write(entries);
    }

    public void SetOwnCode(string tenderId, string code) =>
        Write(Read().Select(item => item.TenderId == tenderId ? item with { OwnCode = code.Trim() } : item).ToList());

    public void Remove(string tenderId) => Write(Read().Where(item => item.TenderId != tenderId).ToList());

    private void Write(IReadOnlyList<BidRegisterEntry> entries)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(entries));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
