using Esti.Domain;

namespace Esti.Application;

/// <summary>The draft after a pushed drawing is applied, with the marks that differ from before.</summary>
public sealed record CadPushChanges(IReadOnlyList<DraftItem> Items, IReadOnlyList<string> Added,
    IReadOnlyList<string> Changed, IReadOnlyList<string> Removed)
{
    // Only rows the CAD kit created carry a geometry hash in their notes; rows typed in ESTI are never touched.
    private static bool FromDrawing(MeasurementRow row) => row.Notes.Contains(" · Geometry SHA-256 ", StringComparison.Ordinal);

    private static string Geometry(MeasurementRow row)
    {
        var start = row.Notes.IndexOf(" · Geometry SHA-256 ", StringComparison.Ordinal);
        var end = start < 0 ? -1 : row.Notes.IndexOf(" · Parent ", start, StringComparison.Ordinal);
        return end < 0 ? "" : row.Notes[start..end];
    }

    /// <summary>
    /// Matches by CAD mark. A matched item keeps its work item and pricing; its row takes the drawing's quantity and evidence.
    /// A mark whose unit changed is replaced, and a CAD row whose mark left the drawing is removed.
    /// </summary>
    public static CadPushChanges Merge(IReadOnlyList<DraftItem> current, IReadOnlyList<DraftItem> incoming)
    {
        var pending = incoming.ToDictionary(item => item.Rows[0].Description, StringComparer.OrdinalIgnoreCase);
        var items = new List<DraftItem>();
        var changed = new List<string>();
        var removed = new List<string>();
        var replaced = new List<string>();
        foreach (var item in current)
        {
            var rows = new List<MeasurementRow>();
            var description = item.Description;
            var dropped = false;
            foreach (var row in item.Rows)
            {
                if (!FromDrawing(row)) { rows.Add(row); continue; }
                if (!pending.TryGetValue(row.Description, out var next) || next.Template != item.Template)
                {
                    dropped = true;
                    (next is null ? removed : replaced).Add(row.Description);
                    continue;
                }
                pending.Remove(row.Description);
                var update = next.Rows[0];
                if (row.Count != update.Count || row.A != update.A || Geometry(row) != Geometry(update)
                    || item.Description != next.Description)
                    changed.Add(row.Description);
                rows.Add(row with { Count = update.Count, A = update.A, Notes = update.Notes });
                description = next.Description;
            }
            if (dropped && rows.Count == 0) continue;
            items.Add(item with { Description = description, Rows = rows });
        }
        var added = pending.Keys.Where(mark => !replaced.Contains(mark, StringComparer.OrdinalIgnoreCase)).ToArray();
        items.AddRange(pending.Values);
        return new(items, added, changed.Concat(replaced).ToArray(), removed);
    }
}
