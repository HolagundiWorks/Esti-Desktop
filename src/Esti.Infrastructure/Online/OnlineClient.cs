using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Esti.Infrastructure;

/// <summary>What the online database answers: its last change, which store it is, and the records.</summary>
public sealed record OnlineAnswer(long Since, string Store, SiteRecord[] Records);

/// <summary>Someone who takes part online, and the projects they reach.</summary>
public sealed record OnlinePerson(string Name, string Email, bool Office, string[] Projects);

/// <summary>The database understood a request and would not do it. Asking again gives the same answer.</summary>
public sealed class OnlineRefusedException(string message) : InvalidOperationException(message);

/// <summary>The sign-in was not accepted or has ended.</summary>
public sealed class OnlineSignInException(string message) : InvalidOperationException(message);

/// <summary>
/// Calls the functions of site-sync.sql in the office's own Supabase project, signed in as its office user. It holds the
/// publishable key only; what a caller may do is decided in the database.
/// </summary>
public sealed class OnlineClient : IDisposable
{
    private const int LargestAnswer = 64 << 20;
    private static readonly TimeSpan Early = TimeSpan.FromMinutes(2);
    private readonly HttpClient http;
    private readonly Action<string> keep;
    private string refresh;
    private string access = "";
    private DateTime until;
    private string? name;

    private sealed record Session([property: JsonPropertyName("access_token")] string? Access,
        [property: JsonPropertyName("refresh_token")] string? Refresh, [property: JsonPropertyName("expires_in")] int Seconds);

    private sealed record Me(string Name, bool Office);

    /// <param name="refresh">The token kept from the last session.</param>
    /// <param name="keep">Stores each new token. One works once, so a new one has to be stored before it is used.</param>
    public OnlineClient(string address, string key, string refresh, Action<string> keep, HttpMessageHandler? handler = null)
    {
        // Redirects are not followed, so the key and tokens go to this address only.
        http = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false }, disposeHandler: handler is null)
        {
            BaseAddress = CheckedAddress(address), Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = LargestAnswer
        };
        http.DefaultRequestHeaders.Add("apikey", CheckedKey(key));
        this.refresh = refresh;
        this.keep = keep;
    }

    public void Dispose() => http.Dispose();

    /// <summary>The project's address as it is kept. Only an encrypted one, except to this PC itself.</summary>
    public static Uri CheckedAddress(string address)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var found) || found.UserInfo.Length > 0
            || found.Scheme != Uri.UriSchemeHttps && !(found.Scheme == Uri.UriSchemeHttp && found.IsLoopback))
            throw new ArgumentException("Enter the project's address as Supabase shows it. It starts with https://");
        return new Uri(found.GetLeftPart(UriPartial.Authority) + "/");
    }

    /// <summary>The publishable key. The secret one passes every access rule, so it is turned away.</summary>
    public static string CheckedKey(string key)
    {
        key = key.Trim();
        if (key.StartsWith("sb_secret_", StringComparison.Ordinal) || RoleOf(key) == "service_role")
            throw new ArgumentException("That is the secret key, which must never leave Supabase. Enter the publishable key.");
        if (!key.StartsWith("sb_publishable_", StringComparison.Ordinal) && RoleOf(key) != "anon" || key.Any(letter => letter is <= ' ' or > '~'))
            throw new ArgumentException("Enter the project's publishable key. It starts with sb_publishable_");
        return key;
    }

    // An older project's keys are signed tokens that name their role.
    private static string? RoleOf(string key)
    {
        if (key.Split('.') is not [_, var body, _]) return null;
        try
        {
            body = body.Replace('-', '+').Replace('_', '/');
            return JsonNode.Parse(Convert.FromBase64String(body.PadRight((body.Length + 3) / 4 * 4, '=')))?["role"]?.GetValue<string>();
        }
        catch (Exception error) when (error is FormatException or JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>Signs in with the office user's email and password. The password is not kept.</summary>
    public async Task SignIn(string email, string password)
    {
        await Start("password", new JsonObject { ["email"] = email.Trim(), ["password"] = password });
        name = null;
        await OfficeName();
    }

    /// <summary>The name the office has online. Any other user is turned away.</summary>
    public async Task<string> OfficeName()
    {
        if (name is not null) return name;
        return await IsOffice() ? name! : throw new OnlineSignInException(
            "That user is not the office user. Run arto.make_office for it in Supabase, as the setup steps say.");
    }

    /// <summary>Whether this user is still the office, which tells a refused record from a refused office.</summary>
    public async Task<bool> IsOffice()
    {
        try
        {
            var me = await Call<Me>("arto_me", new());
            name = me.Office ? me.Name : null;
        }
        catch (OnlineRefusedException) { name = null; }
        return name is not null;
    }

    /// <summary>Everything changed since then, and what became of the records sent on for one person.</summary>
    /// <param name="sender">Whose changes the records are.</param>
    public Task<OnlineAnswer> Sync(long since, IEnumerable<SiteRecord>? records = null, string? sender = null)
    {
        var request = new JsonObject { ["Since"] = since, ["Records"] = JsonSerializer.SerializeToNode(records ?? []) };
        if (sender is not null) request["For"] = sender;
        return Call<OnlineAnswer>("arto_sync", new() { ["request"] = request });
    }

    /// <summary>A status, a reply, a lock or a deletion made in the office.</summary>
    public Task<SiteRecord[]> Save(SiteRecord record) => Call<SiteRecord[]>("arto_office_save",
        new() { ["request"] = new JsonObject { ["Records"] = JsonSerializer.SerializeToNode(new[] { record }) } });

    /// <summary>Puts a project online for exactly these people.</summary>
    public Task Publish(SiteProject project, IEnumerable<string> people) => Post("arto_office_publish",
        new() { ["content"] = JsonSerializer.SerializeToNode(project), ["people"] = JsonSerializer.SerializeToNode(people) });

    public Task Withdraw(string project) => Post("arto_office_withdraw", new() { ["project_id"] = project });
    public Task AddPerson(string email, string name) => Post("arto_office_person", new() { ["email"] = email.Trim(), ["name"] = name });
    public Task RemovePerson(string name) => Post("arto_office_remove_person", new() { ["name"] = name });
    public Task<OnlinePerson[]> People() => Call<OnlinePerson[]>("arto_office_people", new());

    private async Task<T> Call<T>(string function, JsonObject arguments) where T : class =>
        SiteJson.Read<T>(await Post(function, arguments), "answer from Supabase");

    private async Task<string> Post(string function, JsonObject arguments)
    {
        if (DateTime.UtcNow > until) await Renew();
        var (status, text) = await Send($"rest/v1/rpc/{function}", arguments, access);
        if (status == HttpStatusCode.Unauthorized)
        {
            await Renew();
            (status, text) = await Send($"rest/v1/rpc/{function}", arguments, access);
        }
        if ((int)status is >= 200 and < 300) return text;
        var (code, message) = Problem(text);
        if (code == "PGRST202") throw new InvalidOperationException("The setup script has not been run in this Supabase project, or it is an older one.");
        // Raised by the script itself, or a value the database cannot hold.
        if (code is "P0001" or "42501" || code.Length == 5 && (code.StartsWith("22", StringComparison.Ordinal) || code.StartsWith("23", StringComparison.Ordinal)))
            throw new OnlineRefusedException(message);
        throw Failed(status, message);
    }

    private Task Renew() => refresh.Length > 0 ? Start("refresh_token", new JsonObject { ["refresh_token"] = refresh })
        : throw new OnlineSignInException("Sign in to the online sync again.");

    private async Task Start(string way, JsonObject with)
    {
        var (status, text) = await Send($"auth/v1/token?grant_type={way}", with, null);
        if (status is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new OnlineSignInException(way == "password" ? $"Supabase did not accept the sign-in: {Problem(text).Message}"
                : "The online sign-in has ended. Sign in again.");
        if (status != HttpStatusCode.OK) throw Failed(status, Problem(text).Message);
        var session = SiteJson.Read<Session>(text, "answer from Supabase");
        if (session.Access is not { Length: > 0 } || session.Refresh is not { Length: > 0 }) throw new InvalidDataException("The answer from Supabase is damaged.");
        (access, refresh, until) = (session.Access, session.Refresh, DateTime.UtcNow.AddSeconds(session.Seconds) - Early);
        keep(refresh);
    }

    private async Task<(HttpStatusCode, string)> Send(string path, JsonObject content, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
            { Content = new StringContent(content.ToJsonString(), Encoding.UTF8, "application/json") };
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var reply = await http.SendAsync(request);
            return (reply.StatusCode, await reply.Content.ReadAsStringAsync());
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            throw new IOException("Supabase cannot be reached. Check the internet connection.", error);
        }
    }

    private static IOException Failed(HttpStatusCode status, string message) =>
        new($"Supabase answered with an error ({(int)status}). {message}".TrimEnd());

    // The database, its web API and its sign-in each name these differently.
    private static (string Code, string Message) Problem(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject problem) return ("", "");
            string Text(params string[] names) => names.Select(name => problem[name]).OfType<JsonValue>()
                .Select(value => value.ToString()).FirstOrDefault(value => value.Length > 0) ?? "";
            return (Text("code"), Text("message", "msg", "error_description", "error"));
        }
        catch (JsonException) { return ("", ""); }
    }
}
