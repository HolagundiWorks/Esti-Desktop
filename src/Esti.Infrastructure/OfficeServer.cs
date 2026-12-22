using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Esti.Infrastructure;

/// <summary>
/// Serves the company's projects to the ESTI apps on the office network while the DB Manager runs. A user
/// checks a project out, works on their copy and checks it in. Traffic is encrypted, and clients check the server's code.
/// </summary>
public sealed class OfficeServer : IDisposable
{
    public const int DefaultPort = 47600;
    public const string CertificateFile = "office-server.pfx";
    public const string BackupFolder = "Office backups";

    private readonly CompanyWorkspace company;
    private readonly CompanyAccounts accounts;
    private readonly CompanyDatabase database;
    private readonly SqliteProjectWorkbook workbook = new();
    // One change to the check-outs at a time, so two users cannot take the same project.
    private readonly SemaphoreSlim changes = new(1);
    private readonly SemaphoreSlim connections = new(8);
    private readonly CancellationTokenSource stopping = new();
    private TcpListener? listener;
    private X509Certificate2? certificate;
    private int failures;

    public OfficeServer(CompanyWorkspace company)
    {
        this.company = company;
        accounts = new(company.Folder);
        database = new(company.Folder);
    }

    public int Port { get; private set; }

    /// <summary>The code a client compares to be sure it reached this server.</summary>
    public string Code { get; private set; } = "";

    public void Start(IPAddress address, int port)
    {
        if (!accounts.Required) throw new InvalidOperationException("Turn sign-in on before sharing the company.");
        certificate = LoadCertificate(Path.Combine(company.Folder, CertificateFile));
        Code = CodeFor(certificate);
        listener = new TcpListener(address, port);
        listener.Start();
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Accept(listener);
    }

    public static string CodeFor(X509Certificate certificate) => string.Join("-",
        Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()))[..20].Chunk(4).Select(part => new string(part)));

    private static X509Certificate2 LoadCertificate(string path)
    {
        if (!File.Exists(path))
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest("CN=ESTI office server", key, HashAlgorithmName.SHA256);
            using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
            File.WriteAllBytes(path, made.Export(X509ContentType.Pkcs12));
        }
        return X509CertificateLoader.LoadPkcs12FromFile(path, null);
    }

    private async Task Accept(TcpListener listening)
    {
        while (!stopping.IsCancellationRequested)
        {
            try
            {
                var client = await listening.AcceptTcpClientAsync(stopping.Token);
                await connections.WaitAsync(stopping.Token);
                _ = Task.Run(async () =>
                {
                    try { await Serve(client); }
                    finally { connections.Release(); }
                });
            }
            catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException or SocketException) { return; }
        }
    }

    // A connection carries one request. Whatever goes wrong with one client must not stop the server.
    private async Task Serve(TcpClient client)
    {
        using (client)
        using (var time = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token))
        {
            time.CancelAfter(TimeSpan.FromMinutes(5));
            try
            {
                await using var stream = new SslStream(client.GetStream());
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, time.Token);
                var request = await OfficeProtocol.Receive<OfficeRequest>(stream, 16 * 1024, time.Token);
                try { await Answer(stream, request, time.Token); }
                catch (Exception error) when (error is InvalidOperationException or ArgumentException or InvalidDataException
                    or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
                {
                    await OfficeProtocol.Send(stream, new OfficeResponse(error.Message, [], 0), null, time.Token);
                }
            }
            catch (Exception error) when (error is IOException or AuthenticationException or OperationCanceledException
                or InvalidDataException or System.Text.Json.JsonException or SocketException) { }
        }
    }

    private async Task Answer(Stream stream, OfficeRequest request, CancellationToken cancel)
    {
        // Each wrong password slows the next attempts.
        if (failures > 0) await Task.Delay(TimeSpan.FromSeconds(Math.Min(failures, 10)), cancel);
        var user = accounts.SignIn(request.User ?? "", request.Password ?? "");
        if (user is null)
        {
            Interlocked.Increment(ref failures);
            throw new InvalidOperationException("The user name or password is not correct.");
        }
        failures = 0;

        // The file is read before the lock is taken, so a slow client does not hold up the others.
        var upload = request.Command == "checkin" ? await OfficeProtocol.ReceiveFile(stream, request.Length, cancel) : null;
        byte[]? download = null;
        IReadOnlyList<OfficeProject> list = [];
        await changes.WaitAsync(cancel);
        try
        {
            var projects = Projects();
            string Path_() => projects.TryGetValue(request.Project ?? "", out var found) ? found.File
                : throw new InvalidOperationException("That project is not on this server.");
            void RequireHolder()
            {
                if (database.Checkout(request.Project!) is not { } held || !held.User.Equals(user.Name, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("You do not have this project checked out.");
            }
            switch (request.Command)
            {
                case "projects":
                    var held = database.Checkouts().ToDictionary(item => item.ProjectId);
                    list = projects.Values.Select(item => new OfficeProject(item.Id, item.Number, item.Name,
                        held.GetValueOrDefault(item.Id)?.User ?? "", held.GetValueOrDefault(item.Id)?.Computer ?? ""))
                        .OrderBy(item => item.Number, StringComparer.OrdinalIgnoreCase).ToArray();
                    break;
                case "checkout":
                    var source = Path_();
                    download = await File.ReadAllBytesAsync(source, cancel);
                    if (download.Length > OfficeProtocol.MaximumFile) throw new InvalidDataException("A project file must be under 256 MiB.");
                    database.Take(request.Project!, user.Name, request.Computer ?? "");
                    database.Log(user.Name, "Checked out", projects[request.Project!].Name);
                    break;
                case "checkin":
                    var target = Path_();
                    RequireHolder();
                    Replace(target, request.Project!, upload!);
                    database.Release(request.Project!);
                    database.Log(user.Name, "Checked in", projects[request.Project!].Name);
                    break;
                case "release":
                    var path = Path_();
                    var holder = database.Checkout(request.Project!);
                    // An administrator can free a project whose holder cannot check it in.
                    if (!user.Administrator) RequireHolder();
                    database.Release(request.Project!);
                    database.Log(user.Name, "Released without changes", $"{Path.GetFileNameWithoutExtension(path)} (was {holder?.User})");
                    break;
                default:
                    throw new InvalidOperationException("This server does not know that request. Update ESTI on both PCs.");
            }
        }
        finally { changes.Release(); }
        await OfficeProtocol.Send(stream, new OfficeResponse("", list, download?.Length ?? 0), download, cancel);
    }

    private sealed record Held(string Id, string Number, string Name, string File);

    // Projects are named by their identity, never by a path a client sends.
    private Dictionary<string, Held> Projects()
    {
        var found = new Dictionary<string, Held>(StringComparer.Ordinal);
        foreach (var file in company.Projects())
        {
            try
            {
                var project = workbook.OpenReadOnly(file).Project;
                found.TryAdd(project.Id, new(project.Id, project.Details.Number, project.Details.Name, file));
            }
            // A missing or damaged project is left out; the office PC reports it.
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
                or Microsoft.Data.Sqlite.SqliteException) { }
        }
        return found;
    }

    private void Replace(string target, string projectId, byte[] content)
    {
        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            if (workbook.OpenReadOnly(temporary).Project.Id != projectId)
                throw new InvalidDataException("The file sent is a different project.");
            var backups = Path.Combine(company.Folder, BackupFolder);
            Directory.CreateDirectory(backups);
            File.Copy(target, Path.Combine(backups,
                $"{projectId}.{DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.esti"));
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public void Dispose()
    {
        stopping.Cancel();
        listener?.Stop();
        certificate?.Dispose();
    }
}
