using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

namespace Esti.Infrastructure;

/// <summary>Talks to an office server. The server is trusted only when its certificate matches the code given.</summary>
public sealed class OfficeClient(string host, int port, string code, string user, string password)
{
    public async Task<IReadOnlyList<OfficeProject>> Projects() => (await Ask("projects", "")).Response.Projects;

    /// <summary>Takes the project and saves this PC's copy of it at <paramref name="destination"/>.</summary>
    public async Task CheckOut(string projectId, string destination)
    {
        if (File.Exists(destination))
            throw new InvalidOperationException($"{destination} already holds a copy. Check it in or move it first.");
        var content = (await Ask("checkout", projectId)).File
            ?? throw new InvalidDataException("The server sent no project.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        await File.WriteAllBytesAsync(destination, content);
    }

    /// <summary>Sends this PC's copy back and frees the project. The copy is removed once the server has it.</summary>
    public async Task CheckIn(string projectId, string copy)
    {
        await Ask("checkin", projectId, await File.ReadAllBytesAsync(copy));
        File.Delete(copy);
    }

    public Task Release(string projectId) => Ask("release", projectId);

    private async Task<(OfficeResponse Response, byte[]? File)> Ask(string command, string projectId, byte[]? upload = null)
    {
        using var time = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var expected = Plain(code);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host.Trim(), port, time.Token);
            await using var stream = new SslStream(client.GetStream(), false,
                (_, certificate, _, _) => certificate is not null && Plain(OfficeServer.CodeFor(certificate)) == expected);
            await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "ESTI office server" }, time.Token);
            await OfficeProtocol.Send(stream, new OfficeRequest(user, password, command, projectId, Environment.MachineName,
                upload?.Length ?? 0), upload, time.Token);
            var response = await OfficeProtocol.Receive<OfficeResponse>(stream, 1024 * 1024, time.Token);
            if (response.Error.Length > 0) throw new InvalidOperationException(response.Error);
            var file = response.Length > 0 ? await OfficeProtocol.ReceiveFile(stream, response.Length, time.Token) : null;
            return (response, file);
        }
        catch (AuthenticationException error)
        {
            throw new InvalidOperationException("The server's code does not match. Check the code shown on the office PC.", error);
        }
        catch (Exception error) when (error is SocketException or IOException or OperationCanceledException)
        {
            throw new InvalidOperationException("The office server could not be reached. Check that sharing is on and the address is right.", error);
        }
    }

    private static string Plain(string value) => new(value.Where(char.IsAsciiHexDigit).Select(char.ToUpperInvariant).ToArray());
}
