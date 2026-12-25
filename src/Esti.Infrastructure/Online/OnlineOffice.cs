using System.Text;
using System.Text.Json;
using Esti.Application;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>The office's Supabase project. The key is the publishable one, which gives nothing without a sign-in.</summary>
public sealed record OnlineLink(string Address, string Key, string Email);

/// <summary>
/// Keeps a company's site records and its online projects in step with the office's own Supabase project (ADR 0048). It runs in
/// ARTO Admin. Everything else reads and writes site.sqlite as it does without it.
/// </summary>
public sealed class OnlineOffice : IDisposable
{
    public const string FileName = "online.json";
    public const string SessionFile = "online-session.dat";
    private const int MostAtOnce = 200;
    private const int LargestAtOnce = 2 << 20;

    private readonly CompanyWorkspace company;
    private readonly IProjectWorkbook workbook;
    private readonly SiteRecords records;
    private readonly OnlineClient client;
    private readonly SemaphoreSlim one = new(1, 1);
    // What was last published, so a project is sent again only when it, or who reaches it, changed.
    private readonly Dictionary<string, string> published = [];
    private readonly Dictionary<string, (string Path, DateTime Changed, SiteProject Project)> read = [];

    public OnlineLink Link { get; }
    public DateTime? LastSync { get; private set; }

    private OnlineOffice(CompanyWorkspace company, IProjectWorkbook workbook, OnlineLink link, string refresh, HttpMessageHandler? handler)
    {
        (this.company, this.workbook, Link) = (company, workbook, link);
        records = new(company.Folder);
        client = new(link.Address, link.Key, refresh, token => ProtectedFile.Replace(SessionPath(company.Folder), Encoding.UTF8.GetBytes(token)), handler);
    }

    public void Dispose() => client.Dispose();

    private static string LinkPath(string folder) => Path.Combine(folder, FileName);
    private static string SessionPath(string folder) => Path.Combine(folder, SessionFile);

    /// <summary>The project this company syncs with, or null when the online sync is off.</summary>
    public static OnlineLink? Read(string companyFolder) => LinkPath(companyFolder) is var path && File.Exists(path)
        ? JsonData.Read<OnlineLink>(path, "online sync") : null;

    /// <summary>Goes on with the kept sign-in. A company restored from a backup has none and signs in again.</summary>
    public static OnlineOffice? Resume(CompanyWorkspace company, IProjectWorkbook workbook, HttpMessageHandler? handler = null)
    {
        if (Read(company.Folder) is not { } link || !File.Exists(SessionPath(company.Folder))) return null;
        var token = ProtectedFile.ReadOrCreate(SessionPath(company.Folder), () => [], "The online sign-in was made by another Windows user. Sign in again.");
        return new(company, workbook, link, Encoding.UTF8.GetString(token), handler);
    }

    /// <summary>Signs in as the office user. The first sign-in turns the online sync on; it puts no project online.</summary>
    public static async Task<OnlineOffice> Connect(CompanyWorkspace company, IProjectWorkbook workbook, string address, string key, string email,
        string password, HttpMessageHandler? handler = null)
    {
        if (OfficeRecords.Link(company.Folder) is { } followed)
            throw new InvalidOperationException($"This company takes its records from {followed.Server}, so the online sync belongs there.");
        if (string.IsNullOrWhiteSpace(email) || password.Length == 0) throw new ArgumentException("Enter the office user's email and password.");
        var link = new OnlineLink(OnlineClient.CheckedAddress(address).ToString().TrimEnd('/'), OnlineClient.CheckedKey(key), email.Trim());
        if (Read(company.Folder) is { } now && now.Address != link.Address)
            throw new InvalidOperationException("This company syncs with another Supabase project. Stop that first.");
        var office = new OnlineOffice(company, workbook, link, "", handler);
        try
        {
            await office.client.SignIn(link.Email, password);
            File.WriteAllText(LinkPath(company.Folder) + ".tmp", JsonSerializer.Serialize(link));
            File.Move(LinkPath(company.Folder) + ".tmp", LinkPath(company.Folder), overwrite: true);
            return office;
        }
        catch
        {
            office.Dispose();
            if (Read(company.Folder) is null) File.Delete(SessionPath(company.Folder));
            throw;
        }
    }

    /// <summary>Turns the online sync off here. What is on Supabase stays there, and so does everyone's access to it.</summary>
    public static void Stop(string companyFolder)
    {
        new SiteRecords(companyFolder).ForgetOnline();
        File.Delete(SessionPath(companyFolder));
        File.Delete(LinkPath(companyFolder));
    }

    /// <summary>Takes in what changed online, sends projects that changed, then sends what waits here.</summary>
    public Task Sync() => Alone(async () =>
    {
        // Before anything is sent, so another database or an earlier copy of this one is noticed first.
        if (!records.Receive(await client.Sync(records.OnlineSince()), []))
        {
            published.Clear();
            records.Receive(await client.Sync(0), []);
        }
        var reach = await PublishChanged();
        await SendWaiting(reach);
        LastSync = DateTime.Now;
    });

    public Task<OnlinePerson[]> People() => Alone(client.People);

    /// <summary>Lets a company user take part, by the email they have under Authentication in Supabase.</summary>
    public Task AddPerson(string user, string email) => Alone(() => client.AddPerson(email, user));

    public Task RemovePerson(string user) => Alone(async () =>
    {
        await client.RemovePerson(user);
        foreach (var (id, people) in records.OnlineProjects())
            if (people.Contains(user, StringComparer.OrdinalIgnoreCase))
                records.SetOnline(id, [.. people.Where(name => !name.Equals(user, StringComparison.OrdinalIgnoreCase))]);
    });

    /// <summary>Puts a project online for these company users, or changes who reaches it.</summary>
    public Task PutOnline(string projectId, IReadOnlyList<string> people) => Alone(async () =>
    {
        var project = Find(projectId) ?? throw new InvalidOperationException("That project cannot be read.");
        var allowed = Allowed(projectId, people);
        await client.Publish(project, allowed);
        records.SetOnline(projectId, people);
        published[projectId] = Mark(project, allowed);
    });

    /// <summary>Takes a project offline. Nobody reaches it any more; its records stay on Supabase and here.</summary>
    public Task TakeOffline(string projectId) => Alone(async () =>
    {
        await client.Withdraw(projectId);
        records.SetOffline(projectId);
        published.Remove(projectId);
    });

    private async Task<Dictionary<string, string[]>> PublishChanged()
    {
        var reach = new Dictionary<string, string[]>();
        foreach (var (id, people) in records.OnlineProjects())
        {
            // Someone removed here, or kept out of the project, loses it online too.
            var allowed = reach[id] = Allowed(id, people);
            // A project that cannot be read now stays online as it was.
            if (Find(id) is not { } project || Mark(project, allowed) is var mark && published.GetValueOrDefault(id) == mark) continue;
            await client.Publish(project, allowed);
            published[id] = mark;
        }
        return reach;
    }

    private async Task SendWaiting(Dictionary<string, string[]> reach)
    {
        // What is queued meanwhile goes with the next sync, so a busy office does not keep this one going.
        var last = records.LastWaiting();
        if (last == 0) return;
        var office = await client.OfficeName();
        while (records.Waiting(most: MostAtOnce, upTo: last) is { Count: > 0 } waiting)
        {
            var first = waiting[0];
            if (first.Office)
            {
                await Settle(first, async () => records.Receive(await client.Save(first.Record), [first]));
                continue;
            }
            // Those of one person that follow each other go together. The second change to a record waits for the answer to the first.
            var sender = Sender(first);
            var together = new List<WaitingChange>();
            var ids = new HashSet<string>();
            var size = 0;
            foreach (var change in waiting)
            {
                size += change.Record.Payload.Length;
                if (change.Office || Sender(change) != sender || !ids.Add(change.Record.Id) || together.Count > 0 && size > LargestAtOnce) break;
                together.Add(change);
            }
            try
            {
                if (!await Send(together)) return;
            }
            catch (OnlineRefusedException) when (together.Count > 1)
            {
                // One bad record holds back all sent with it, so it is found by sending each alone.
                foreach (var change in together)
                    if (!await Settle(change, () => Send([change]))) return;
            }
            catch (OnlineRefusedException error) { await Refuse(first, error); }

            async Task<bool> Send(List<WaitingChange> some) =>
                records.Receive(await client.Sync(records.OnlineSince(), some.Select(change => change.Record), sender), some);
        }

        // A change by someone who does not take part online is passed on as the office's.
        string Sender(WaitingChange change) => reach.GetValueOrDefault(change.Record.Project)?
            .FirstOrDefault(name => name.Equals(change.Record.By, StringComparison.OrdinalIgnoreCase)) ?? office;
    }

    private Task Settle(WaitingChange change, Func<Task> send) => Settle(change, async () => { await send(); return true; });

    private async Task<bool> Settle(WaitingChange change, Func<Task<bool>> send)
    {
        try { return await send(); }
        catch (OnlineRefusedException error)
        {
            await Refuse(change, error);
            return true;
        }
    }

    private async Task Refuse(WaitingChange change, OnlineRefusedException error)
    {
        if (!await client.IsOffice()) throw new OnlineSignInException("This sign-in is no longer the office user's. Nothing was sent.");
        records.Refuse(change.Number, error.Message);
    }

    private string[] Allowed(string projectId, IEnumerable<string> people)
    {
        var access = new ProjectAccess(company.Folder).Read();
        return new CompanyAccounts(company.Folder).Users().Where(user => user.Role >= UserRole.Estimator
            && people.Contains(user.Name, StringComparer.OrdinalIgnoreCase) && ProjectAccess.Allows(access, projectId, user))
            .Select(user => user.Name).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string Mark(SiteProject project, string[] people) => JsonSerializer.Serialize(new { project, people });

    // Reading a project opens its file, so one that has not changed is not read again.
    private SiteProject? Find(string projectId)
    {
        if (read.TryGetValue(projectId, out var last) && File.Exists(last.Path) && File.GetLastWriteTimeUtc(last.Path) == last.Changed) return last.Project;
        foreach (var path in company.Projects().Where(File.Exists))
        {
            try
            {
                var changed = File.GetLastWriteTimeUtc(path);
                if (workbook.OpenReadOnly(path).Project.Id != projectId) continue;
                var project = SiteProjects.Read(workbook, path);
                read[projectId] = (path, changed, project);
                return project;
            }
            catch (Exception error) when (error is SqliteException or IOException or InvalidDataException or JsonException
                or InvalidOperationException or ArgumentException or UnauthorizedAccessException) { }
        }
        return null;
    }

    private Task Alone(Func<Task> action) => Alone(async () => { await action(); return true; });

    private async Task<T> Alone<T>(Func<Task<T>> action)
    {
        await one.WaitAsync();
        try { return await Task.Run(action); }
        finally { one.Release(); }
    }
}
