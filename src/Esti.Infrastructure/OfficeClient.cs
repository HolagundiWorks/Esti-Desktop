using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>
/// A signed-in connection to an office server. The server is recognised by its certificate fingerprint, which the person
/// confirms once; no password is sent to a server with any other.
/// </summary>
public sealed class OfficeClient
{
    private readonly string host;
    private readonly int port;
    private string token = "";

    private OfficeClient(string host, int port, string fingerprint) =>
        (this.host, this.port, Fingerprint) = (host, port, fingerprint);

    public string Fingerprint { get; }
    public string Address => $"{host}:{port}";
    public string User { get; private set; } = "";
    public UserRole Role { get; private set; }

    /// <summary>The fingerprint of the server at an address. Nothing but the TLS greeting is sent.</summary>
    public static async Task<string> ReadFingerprint(string host, int port, CancellationToken cancel = default)
    {
        var seen = "";
        await Connect(host, port, found =>
        {
            seen = found;
            return true;
        }, _ => Task.CompletedTask, cancel);
        return seen;
    }

    public static async Task<OfficeClient> SignIn(string host, int port, string fingerprint, string user, string password,
        CancellationToken cancel = default)
    {
        var client = new OfficeClient(host.Trim(), port, fingerprint);
        var (reply, _) = await client.Send(new("signin", user.Trim(), password), null, cancel);
        (client.token, client.User, client.Role) = (reply.Token, reply.User, Enum.Parse<UserRole>(reply.Role));
        return client;
    }

    public async Task<IReadOnlyList<OfficeProject>> Projects(CancellationToken cancel = default) =>
        (await Send(new("list"), null, cancel)).Reply.Projects ?? [];

    public async Task<byte[]> Read(string name, CancellationToken cancel = default) =>
        (await Send(new("read", Name: name), null, cancel)).File;

    public async Task<byte[]> TakeOut(string name, CancellationToken cancel = default) =>
        (await Send(new("takeout", Name: name), null, cancel)).File;

    public Task Return(string name, byte[] file, CancellationToken cancel = default) => Send(new("return", Name: name), file, cancel);

    public Task Release(string name, CancellationToken cancel = default) => Send(new("release", Name: name), null, cancel);

    public Task Add(string name, byte[] file, CancellationToken cancel = default) => Send(new("add", Name: name), file, cancel);

    /// <summary>The server's company records, or null when they are still the version held here.</summary>
    public async Task<byte[]?> Records(string held, CancellationToken cancel = default)
    {
        var (reply, file) = await Send(new("records", Version: held), null, cancel);
        return reply.Version == held ? null : file;
    }

    /// <summary>Publishes a contractor's next rate list version on the server and returns its number.</summary>
    public async Task<int> PublishRates(string contractorId, RatePublication rates, CancellationToken cancel = default) =>
        int.Parse((await Send(new("publish-rates", Name: contractorId), JsonSerializer.SerializeToUtf8Bytes(rates), cancel)).Reply.Version,
            System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>A project's site records as the server has them.</summary>
    public async Task<IReadOnlyList<SiteRecord>> SiteRecords(string project, CancellationToken cancel = default) =>
        (await ExchangeSite(new(0, []), cancel)).Records.Where(record => record.Project == project && !record.Deleted)
            .OrderByDescending(record => record.Changed).ToArray();

    public async Task<SiteExchange> ExchangeSite(SiteExchange sent, CancellationToken cancel = default) =>
        SiteJson.Read<SiteExchange>(Encoding.UTF8.GetString((await Send(new("site-sync"),
            JsonSerializer.SerializeToUtf8Bytes(sent), cancel)).File), "reply of the office server");

    public async Task<SiteRecord> SaveSite(SiteRecord record, CancellationToken cancel = default) =>
        SiteJson.Read<SiteRecord>(Encoding.UTF8.GetString((await Send(new("site-save"),
            JsonSerializer.SerializeToUtf8Bytes(record), cancel)).File), "reply of the office server");

    public async Task<SiteProject[]> SiteProjects(CancellationToken cancel = default) =>
        SiteJson.Read<SiteProject[]>(Encoding.UTF8.GetString((await Send(new("site-projects"), null, cancel)).File), "reply of the office server");

    private async Task<(OfficeReply Reply, byte[] File)> Send(OfficeRequest request, byte[]? file, CancellationToken cancel)
    {
        (OfficeReply, byte[]) result = default;
        await Connect(host, port, found => found == Fingerprint, async stream =>
        {
            await OfficeWire.Write(stream, request with { Token = token }, file, cancel);
            var (reply, length) = await OfficeWire.ReadMessage<OfficeReply>(stream, cancel);
            if (reply.Error.Length > 0) throw new InvalidOperationException(reply.Error);
            result = (reply, await OfficeWire.ReadFile(stream, length, cancel));
        }, cancel);
        return result;
    }

    private static async Task Connect(string host, int port, Func<string, bool> trusted, Func<SslStream, Task> use,
        CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(host)) throw new ArgumentException("Enter the server's address.");
        if (port is < 1 or > 65535) throw new ArgumentException("Enter a port from 1 to 65535.");
        using var connection = new TcpClient();
        try
        {
            using (var patience = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                patience.CancelAfter(TimeSpan.FromSeconds(10));
                await connection.ConnectAsync(host.Trim(), port, patience.Token);
            }
            await using var secure = new SslStream(connection.GetStream());
            await secure.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "Esti Admin",
                RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                    certificate is not null && trusted(OfficeCertificate.Fingerprint(certificate))
            }, cancel);
            await use(secure);
        }
        catch (AuthenticationException)
        {
            throw new InvalidOperationException("The server is not the one you confirmed before. Check the fingerprint on the main PC.");
        }
        catch (Exception error) when (error is SocketException or IOException
            || error is OperationCanceledException && !cancel.IsCancellationRequested)
        {
            throw new InvalidOperationException($"No answer from {host}:{port}. Check that the company is open with sharing on there, and that "
                + "Windows Firewall on that PC allows it.");
        }
    }
}
