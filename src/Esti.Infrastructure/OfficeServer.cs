using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Esti.Application;
using Microsoft.Data.Sqlite;

namespace Esti.Infrastructure;

/// <summary>
/// Serves a company's projects to the office network. A user signs in, takes a project out to edit and sends it back; one
/// person holds a project at a time. A returned project replaces the server's copy only if that copy has not changed since.
/// </summary>
public sealed class OfficeServer : IDisposable
{
    public const int DefaultPort = 47510;
    private const string TakenFile = "checkouts.json";
    private static readonly TimeSpan SessionLife = TimeSpan.FromHours(12);
    // A PC that has not signed in gets little time and few connections, so it cannot keep others out.
    private static readonly TimeSpan Greeting = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan LockOut = TimeSpan.FromMinutes(1);
    private const int ConnectionsPerAddress = 4;
    private const int Guesses = 5;

    private sealed record Taken(string User, DateTime When, string Version);
    private sealed record Session(string User, string Hash, DateTime Expires);

    private readonly CompanyWorkspace company;
    private readonly IProjectWorkbook workbook;
    private readonly X509Certificate2 certificate;
    private readonly TcpListener listener;
    private readonly CancellationTokenSource stopping = new();
    private readonly SemaphoreSlim changes = new(1);
    private readonly SemaphoreSlim connections = new(16);
    // Project files are held whole in memory, so only a few move at once; the others wait their turn.
    private readonly SemaphoreSlim transfers = new(3);
    private readonly OfficeLog activity;
    private readonly ConcurrentDictionary<string, Session> sessions = new();
    private readonly ConcurrentDictionary<string, (int Count, DateTime Since)> failures = new();
    private readonly ConcurrentDictionary<string, int> open = new();
    private readonly Action<string, Exception>? log;

    public OfficeServer(CompanyWorkspace company, IProjectWorkbook workbook, IPAddress address, int port,
        Action<string, Exception>? log = null)
    {
        if (!new CompanyAccounts(company.Folder).Required)
            throw new InvalidOperationException("Turn sign-in on first. Other PCs sign in with a company user.");
        (this.company, this.workbook, this.log) = (company, workbook, log);
        activity = new(company.Folder);
        certificate = OfficeCertificate.Load(company.Folder);
        listener = new TcpListener(address, port);
        try { listener.Start(); }
        catch (SocketException error) { throw new InvalidOperationException($"Port {port} cannot be used: {error.Message}"); }
        _ = Accept();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public string Fingerprint => OfficeCertificate.Fingerprint(certificate);

    public void Dispose()
    {
        stopping.Cancel();
        listener.Stop();
        certificate.Dispose();
    }

    private async Task Accept()
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(stopping.Token);
                var address = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "";
                if (open.AddOrUpdate(address, 1, (_, count) => count + 1) > ConnectionsPerAddress || !connections.Wait(0))
                {
                    open.AddOrUpdate(address, 0, (_, count) => count - 1);
                    client.Dispose();
                    continue;
                }
                _ = Serve(client, address);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                if (stopping.IsCancellationRequested) return;
                log?.Invoke("office server", error);
            }
        }
    }

    private async Task Serve(TcpClient client, string from)
    {
        var moving = false;
        try
        {
            using var connection = client;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token);
            limit.CancelAfter(Greeting);
            await using var secure = new SslStream(connection.GetStream());
            await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, limit.Token);
            var (request, length) = await OfficeWire.ReadMessage<OfficeRequest>(secure, limit.Token);
            OfficeReply reply;
            byte[]? file = null;
            try
            {
                if (request.Command == "signin")
                {
                    if (length != 0) throw new InvalidDataException("Sign in before sending a file.");
                    reply = SignIn(request, from);
                }
                else
                {
                    var user = User(request.Token);
                    // Only now is there time for a large file.
                    limit.CancelAfter(TimeSpan.FromMinutes(5));
                    if (length > 0 || request.Command is "read" or "takeout" or "records")
                    {
                        await transfers.WaitAsync(limit.Token);
                        moving = true;
                    }
                    // A file is read only from someone who has signed in.
                    var sent = length == 0 ? null : await OfficeWire.ReadFile(secure, length, limit.Token);
                    await changes.WaitAsync(limit.Token);
                    try { (reply, file) = Handle(user, request, sent, from); }
                    finally { changes.Release(); }
                }
            }
            catch (Exception error) when (error is InvalidOperationException or InvalidDataException or ArgumentException)
            {
                // A message may name a file; where the company is kept stays on this PC.
                reply = new(error.Message.Replace(company.Folder + Path.DirectorySeparatorChar, "", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException or JsonException)
            {
                log?.Invoke("office server", error);
                reply = new("The office server could not do that. See its log.");
            }
            await OfficeWire.Write(secure, reply, file, limit.Token);
            await secure.ShutdownAsync();
        }
        // A broken or unfriendly connection ends here; the server goes on.
        catch (Exception error) { if (!stopping.IsCancellationRequested) log?.Invoke("office connection", error); }
        finally
        {
            if (moving) transfers.Release();
            open.AddOrUpdate(from, 0, (_, count) => count - 1);
            connections.Release();
        }
    }

    private OfficeReply SignIn(OfficeRequest request, string from)
    {
        // Every try counts before the password is checked, so tries made side by side cannot get round the limit.
        // Counted for the PC and for the name, so neither many names nor many PCs help.
        var now = DateTime.UtcNow;
        string[] keys = ["from " + from, "name " + request.User.Trim().ToUpperInvariant()];
        var tries = keys.Max(key => failures.AddOrUpdate(key, (1, now),
            (_, held) => now - held.Since > LockOut ? (1, now) : (held.Count + 1, held.Since)).Count);
        if (tries > Guesses) return new("Too many sign-in attempts. Wait a minute and try again.");
        var user = new CompanyAccounts(company.Folder).SignIn(request.User, request.Password);
        if (user is null)
        {
            // The typed name is not logged: a password is sometimes typed into it by mistake.
            log?.Invoke("office sign-in", new InvalidOperationException($"Failed sign-in from {from}."));
            Record("", "Failed sign-in", "", from);
            return new("The user name or password is not correct.");
        }
        foreach (var key in keys) failures.TryRemove(key, out _);
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        sessions[token] = new(user.Name, user.Hash, now + SessionLife);
        Record(user.Name, "Signed in", "", from);
        return new(Token: token, User: user.Name, Role: user.Role.ToString());
    }

    // Written after the action. A log that cannot be written is reported on this PC and does not undo the work.
    private void Record(string user, string action, string project, string from)
    {
        try { activity.Add(user, action, project, from); }
        catch (Exception error) when (error is SqliteException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log?.Invoke("office log", error);
        }
    }

    // Looked up each time, so removing a user or changing a password ends their sessions.
    private CompanyUser User(string token) =>
        sessions.TryGetValue(token, out var session) && session.Expires > DateTime.UtcNow
        && new CompanyAccounts(company.Folder).Users().FirstOrDefault(user => user.Name == session.User && user.Hash == session.Hash) is { } found
            ? found : throw new InvalidOperationException("The sign-in has ended. Connect again.");

    private (OfficeReply, byte[]?) Handle(CompanyUser user, OfficeRequest request, byte[]? sent, string from)
    {
        if (request.Command == "records")
        {
            var records = OfficeRecords.Read(company.Folder);
            var version = OfficeRecords.VersionOf(records);
            if (version == request.Version) return (new(Version: version), null);
            Record(user.Name, "Received company records", "", from);
            return (new(Version: version), records);
        }
        if (request.Command == "publish-rates") return (PublishRates(user, request, sent, from), null);
        var taken = ReadTaken();
        var every = Projects();
        var projects = Allowed(user, every);
        var name = request.Name;
        void Done(string action) => Record(user.Name, action, name, from);
        string Held() => projects.TryGetValue(name, out var path) ? path
            : throw new InvalidOperationException("That project is no longer on the server.");
        void Estimator()
        {
            if (user.Role < UserRole.Estimator) throw new InvalidOperationException("A viewer can only read projects.");
        }
        void Mine()
        {
            if (!taken.TryGetValue(name, out var holder) || holder.User != user.Name)
                throw new InvalidOperationException("You have not taken this project out.");
        }

        switch (request.Command)
        {
            case "list":
                return (new(Projects: projects.Select(item => new FileInfo(item.Value) is var info
                    ? new OfficeProject(item.Key, info.Length, info.LastWriteTime,
                        taken.TryGetValue(item.Key, out var holder) ? holder.User : "")
                    : null!).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray()), null);
            case "read":
                var read = CompanyBackup.ReadWhole(Held());
                Done("Opened read only");
                return (new(), read);
            case "takeout":
                Estimator();
                var source = Held();
                if (taken.TryGetValue(name, out var other) && other.User != user.Name)
                    throw new InvalidOperationException($"{other.User} has this project out.");
                var bytes = CompanyBackup.ReadWhole(source);
                taken[name] = new(user.Name, DateTime.Now, Version(source));
                WriteTaken(taken);
                Done("Took out");
                return (new(), bytes);
            case "return":
                Estimator();
                Mine();
                var target = Held();
                if (Version(target) != taken[name].Version)
                    throw new InvalidOperationException("The project changed on the server after you took it out, so it was not replaced. "
                        + "Keep your copy and compare the two.");
                Replace(target, sent, existing: true);
                taken.Remove(name);
                WriteTaken(taken);
                Done("Sent back");
                return (new(), null);
            case "release":
                if (every.ContainsKey(name)) Held();
                if (!taken.TryGetValue(name, out var held)) return (new(), null);
                if (held.User != user.Name && !user.Administrator)
                    throw new InvalidOperationException($"Only {held.User} or an administrator can release this project.");
                taken.Remove(name);
                WriteTaken(taken);
                Done(held.User == user.Name ? "Released" : $"Released for {held.User}");
                return (new(), null);
            case "add":
                Estimator();
                if (name.Length is 0 or > 120 || Path.GetFileName(name) != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new ArgumentException("That project name cannot be used as a file name.");
                if (every.ContainsKey(name)) throw new InvalidOperationException("The server already has a project with that name.");
                var added = Path.Combine(company.ProjectsFolder, name + ".esti");
                if (File.Exists(added)) throw new InvalidOperationException("The server already has a file with that name.");
                Replace(added, sent, existing: false);
                company.Add(added);
                Done("Added");
                return (new(), null);
            case "site-projects":
                Estimator();
                return (new(), JsonSerializer.SerializeToUtf8Bytes(SiteProjectList(projects.Values)));
            case "site-sync":
                Estimator();
                if (sent is null) throw new InvalidDataException("No site records arrived.");
                var exchange = SiteJson.Read<SiteExchange>(Encoding.UTF8.GetString(sent), "message from the site");
                var exchanged = new SiteRecords(company.Folder).Exchange(exchange, user.Name, ProjectIds(projects.Values));
                if (exchange.Records.Length > 0) Done(exchange.Records.Length == 1 ? "Sent a site record" : $"Sent {exchange.Records.Length} site records");
                return (new(), JsonSerializer.SerializeToUtf8Bytes(exchanged));
            case "site-save":
                Estimator();
                if (sent is null) throw new InvalidDataException("No site record arrived.");
                var record = SiteJson.Read<SiteRecord>(Encoding.UTF8.GetString(sent), "site record");
                var saved = new SiteRecords(company.Folder).Save(record, user.Name, ProjectIds(projects.Values));
                Done("Answered a site record");
                return (new(), JsonSerializer.SerializeToUtf8Bytes(saved));
            default:
                throw new InvalidOperationException("The server does not know that request. Update the app on the main PC.");
        }
    }

    // A project the user may not reach is left out, so it looks as if it were not there.
    private Dictionary<string, string> Allowed(CompanyUser user, Dictionary<string, string> projects)
    {
        if (user.Administrator) return projects;
        var access = new ProjectAccess(company.Folder).Read();
        if (access.Count == 0) return projects;
        return new(projects.Where(item =>
        {
            try { return ProjectAccess.Allows(access, workbook.OpenReadOnly(item.Value).Project.Id, user); }
            // Its identity cannot be read, so whether it is limited is not known.
            catch (Exception error) when (error is SqliteException or IOException or InvalidDataException or JsonException
                or InvalidOperationException or UnauthorizedAccessException)
            {
                log?.Invoke("office server", error);
                return false;
            }
        }), StringComparer.OrdinalIgnoreCase);
    }

    private OfficeReply PublishRates(CompanyUser user, OfficeRequest request, byte[]? sent, string from)
    {
        if (user.Role < UserRole.Estimator) throw new InvalidOperationException("A viewer cannot publish rates.");
        RatePublication? rates;
        try { rates = sent is null ? null : JsonSerializer.Deserialize<RatePublication>(sent); }
        catch (JsonException error) { throw new InvalidDataException("The rate list sent is not valid.", error); }
        if (rates?.Lines is null || rates.Lines.Any(line => line is null)) throw new InvalidDataException("The rate list sent is not valid.");
        // The company's own list, used by ESTI-Builder, belongs to no contractor record.
        var whose = request.Name == ContractorRateStore.OwnRates ? "the company"
            : new OfficeDirectory(Path.Combine(company.Folder, "office.json")).Read().Contractors
                .FirstOrDefault(item => item.Id.Length > 0 && item.Id == request.Name)?.Name
                ?? throw new InvalidOperationException("That contractor is no longer on the server.");
        var published = new ContractorRateStore(Path.Combine(company.Folder, "contractor-rates.json"))
            .Publish(request.Name, rates.Note ?? "", rates.Lines, rates.Seen);
        Record(user.Name, $"Published rates v{published.Number} for {whose}", "", from);
        return new(Version: published.Number.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    // One project that cannot be read does not keep the others from the site.
    private SiteProject[] SiteProjectList(IEnumerable<string> paths) => Each(paths, path => SiteProjects.Read(workbook, path)).ToArray();

    private HashSet<string> ProjectIds(IEnumerable<string> paths) => Each(paths, path => workbook.OpenReadOnly(path).Project.Id).ToHashSet();

    private IEnumerable<T> Each<T>(IEnumerable<string> paths, Func<string, T> read)
    {
        foreach (var path in paths)
        {
            T found;
            try { found = read(path); }
            catch (Exception error) when (error is SqliteException or InvalidDataException or JsonException or InvalidOperationException
                or ArgumentException or IOException)
            {
                log?.Invoke("site projects", error);
                continue;
            }
            yield return found;
        }
    }

    // Project files by name; two with the same name are told apart by a number.
    private Dictionary<string, string> Projects()
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in company.Projects().Where(File.Exists))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var key = name;
            for (var number = 2; found.ContainsKey(key); number++) key = $"{name} [{number}]";
            found[key] = path;
        }
        return found;
    }

    private static string Version(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>Checks a received file is the project it should be, keeps the old one, then puts it in place.</summary>
    private void Replace(string target, byte[]? sent, bool existing)
    {
        if (sent is null) throw new InvalidDataException("No project file arrived.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var arriving = target + ".arriving";
        try
        {
            File.WriteAllBytes(arriving, sent);
            string id;
            try { id = workbook.OpenReadOnly(arriving).Project.Id; }
            catch (Exception error) when (error is SqliteException or InvalidDataException or JsonException or InvalidOperationException)
            {
                log?.Invoke("office server", error);
                throw new InvalidDataException("The file sent is not an ARTO project.");
            }
            if (existing)
            {
                if (workbook.OpenReadOnly(target).Project.Id != id)
                    throw new InvalidDataException("The file sent is a different project.");
                var backups = Path.Combine(company.Folder, "server-backups");
                Directory.CreateDirectory(backups);
                CompanyBackup.Copy(target, Path.Combine(backups,
                    $"{Path.GetFileNameWithoutExtension(target)} {DateTime.Now:yyyy-MM-dd HHmmssfff}.esti"));
            }
            File.Move(arriving, target, overwrite: existing);
        }
        finally
        {
            if (File.Exists(arriving)) File.Delete(arriving);
        }
    }

    private Dictionary<string, Taken> ReadTaken()
    {
        var path = Path.Combine(company.Folder, TakenFile);
        var found = File.Exists(path) ? JsonData.Read<Dictionary<string, Taken>>(path, "list of projects taken out") : null;
        return new(found ?? [], StringComparer.OrdinalIgnoreCase);
    }

    private void WriteTaken(Dictionary<string, Taken> taken)
    {
        var path = Path.Combine(company.Folder, TakenFile);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(taken));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
