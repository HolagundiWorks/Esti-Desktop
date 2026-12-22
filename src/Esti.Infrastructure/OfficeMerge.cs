namespace Esti.Infrastructure;

/// <summary>
/// Combines this PC's company records with the shared ones. A change made on one side since the last sync is taken; where
/// both changed the same record differently, the shared one is kept and the record is named as a conflict.
/// </summary>
public static class OfficeMerge
{
    public static (OfficeProfile Result, string[] Conflicts) Merge(OfficeProfile? last, OfficeProfile local, OfficeProfile shared)
    {
        var conflicts = new List<string>();
        var before = last ?? OfficeProfile.Empty;
        var company = Pick(before.Company, local.Company, shared.Company, "company profile", conflicts)!;
        var engineers = List(before.EngineerDetails(), local.EngineerDetails(), shared.EngineerDetails(),
            item => item.Name, item => item.Name, conflicts);
        var clients = List(before.Clients, local.Clients, shared.Clients, Key, item => item.Name, conflicts);
        var contractors = List(before.Contractors, local.Contractors, shared.Contractors, Key, item => item.Name, conflicts);
        var result = new OfficeProfile(company, [], clients, contractors).WithEngineers(engineers);
        return (result, [.. conflicts]);
    }

    private static string Key(OfficeContact contact) => contact.Id is { Length: > 0 } id ? id : contact.Name;

    private static T? Pick<T>(T? before, T? local, T? shared, string name, List<string> conflicts) where T : class
    {
        if (Equals(local, shared)) return local;
        if (Equals(local, before)) return shared;
        if (Equals(shared, before)) return local;
        conflicts.Add(name);
        return shared ?? local;
    }

    private static T[] List<T>(IEnumerable<T> before, IEnumerable<T> local, IEnumerable<T> shared, Func<T, string> key,
        Func<T, string> name, List<string> conflicts) where T : class
    {
        static Dictionary<string, T> Index(IEnumerable<T> items, Func<T, string> key)
        {
            var found = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items) found.TryAdd(key(item), item);
            return found;
        }
        var (was, mine, theirs) = (Index(before, key), Index(local, key), Index(shared, key));
        var result = new List<T>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Shared records first, so that they win where two PCs entered the same name separately.
        foreach (var id in theirs.Keys.Concat(mine.Keys.Where(id => !theirs.ContainsKey(id))))
        {
            var chosen = Pick(was.GetValueOrDefault(id), mine.GetValueOrDefault(id), theirs.GetValueOrDefault(id),
                name(theirs.GetValueOrDefault(id) ?? mine[id]), conflicts);
            if (chosen is null) continue;
            if (names.Add(name(chosen))) result.Add(chosen);
            else conflicts.Add(name(chosen));
        }
        return [.. result];
    }
}
