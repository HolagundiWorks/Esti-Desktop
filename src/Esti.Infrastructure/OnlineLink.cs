using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Esti.Infrastructure;

/// <summary>A document waiting online. Party is the contractor's sign-in email, whichever side sent it.</summary>
public sealed record OnlineDocument(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("party")] string Party,
    [property: JsonPropertyName("from_office")] bool FromOffice,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("sent_at")] DateTimeOffset SentAt);

/// <summary>
/// Passes documents between the office and its contractors through a Supabase project, over its web API. Each side signs
/// in with its own user, and the database's row security lets a contractor see only their own documents.
/// </summary>
public sealed partial class OnlineLink
{
    public const int MaximumFile = 20 * 1024 * 1024;
    private const string Table = "rest/v1/esti_exchange";

    private readonly HttpClient http;
    private readonly Uri address;
    private readonly string key;
    private readonly string email;
    private readonly string password;
    private string? token;
    private DateTime signedIn;

    public OnlineLink(HttpClient http, string url, string key, string email, string password)
    {
        if (!Uri.TryCreate(url.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var parsed)
            || parsed.Scheme != Uri.UriSchemeHttps && !(parsed.Scheme == Uri.UriSchemeHttp && parsed.IsLoopback))
            throw new ArgumentException("Enter the project's web address, starting with https://.");
        this.key = key.Trim();
        if (this.key.Length == 0) throw new ArgumentException("Enter the project's publishable key.");
        // A secret key passes over row security, so a contractor holding it would see every other contractor's documents.
        if (IsSecretKey(this.key))
            throw new ArgumentException("That is a secret key. Use the publishable (anon) key, and keep the secret key out of ESTI.");
        this.http = http;
        address = parsed;
        this.email = Email(email);
        this.password = password.Length > 0 ? password : throw new ArgumentException("Enter the online password.");
    }

    /// <summary>True after sign-in when the database marks this user as the office.</summary>
    public bool IsOffice { get; private set; }

    public async Task SignIn()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "auth/v1/token?grant_type=password"))
            { Content = JsonContent.Create(new { email, password }) };
        using var reply = await Send(request);
        var root = reply.RootElement;
        token = root.GetProperty("access_token").GetString();
        signedIn = DateTime.UtcNow;
        IsOffice = root.TryGetProperty("user", out var user) && user.TryGetProperty("app_metadata", out var data)
            && data.TryGetProperty("esti_office", out var office) && office.ValueKind == JsonValueKind.True;
    }

    public async Task<IReadOnlyList<OnlineDocument>> Documents()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(address, $"{Table}?select=id,party,from_office,name,sent_at&order=sent_at.desc&limit=200"));
        using var reply = await Send(request);
        try { return reply.RootElement.Deserialize<OnlineDocument[]>() ?? []; }
        catch (JsonException error) { throw new InvalidOperationException("The online database answered in an unexpected form. Run the current setup script.", error); }
    }

    /// <param name="contractor">The contractor the office writes to. A contractor always writes as themselves.</param>
    public async Task Upload(string? contractor, string name, byte[] content)
    {
        if (content.Length == 0 || content.Length > MaximumFile) throw new ArgumentException("Send a file of up to 20 MB.");
        if (name.Length is 0 or > 200) throw new ArgumentException("The file name is too long to send.");
        var party = IsOffice ? Email(contractor ?? "") : email;
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, Table))
        {
            Content = JsonContent.Create(new { party, from_office = IsOffice, name, content = Convert.ToBase64String(content) })
        };
        request.Headers.Add("Prefer", "return=minimal");
        using var reply = await Send(request);
    }

    public async Task<byte[]> Download(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"{Table}?select=content&id=eq.{id}"));
        using var reply = await Send(request);
        if (reply.RootElement.GetArrayLength() == 0) throw new InvalidOperationException("That document is no longer online.");
        var content = reply.RootElement[0].GetProperty("content").GetString() ?? "";
        try { return Convert.FromBase64String(content); }
        catch (FormatException error) { throw new InvalidDataException("That document is damaged.", error); }
    }

    public async Task Remove(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(address, $"{Table}?id=eq.{id}"));
        using var reply = await Send(request);
    }

    private async Task<JsonDocument> Send(HttpRequestMessage request)
    {
        if (token is not null && DateTime.UtcNow - signedIn > TimeSpan.FromMinutes(45))
        {
            token = null;
            await SignIn();
        }
        request.Headers.Add("apikey", key);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await http.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(response.StatusCode == HttpStatusCode.NotFound
                    ? "The online database is not set up. Run the setup script in it first."
                    : $"The online database refused the request: {Reason(body, response.StatusCode)}");
            return JsonDocument.Parse(body.Length == 0 ? "[]" : body);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException("The online database could not be reached. Check the address and the internet connection.", error);
        }
        catch (JsonException error) { throw new InvalidOperationException("That address does not answer as a Supabase project.", error); }
    }

    private static string Reason(string body, HttpStatusCode status)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            foreach (var name in new[] { "error_description", "msg", "message" })
                if (json.RootElement.TryGetProperty(name, out var value) && value.GetString() is { Length: > 0 } text) return text;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException) { }
        return $"error {(int)status}.";
    }

    private static bool IsSecretKey(string key)
    {
        if (key.StartsWith("sb_secret_", StringComparison.OrdinalIgnoreCase)) return true;
        // The older keys are tokens whose middle part names the role.
        var parts = key.Split('.');
        if (parts.Length != 3) return false;
        var middle = parts[1].Replace('-', '+').Replace('_', '/');
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(middle.PadRight((middle.Length + 3) / 4 * 4, '=')))
                .Contains("service_role", StringComparison.Ordinal);
        }
        catch (FormatException) { return false; }
    }

    private static string Email(string value)
    {
        var email = value.Trim().ToLowerInvariant();
        return EmailPattern().IsMatch(email) ? email : throw new ArgumentException("Enter a valid email address.");
    }

    // Nothing that could end the quoted text in the setup script.
    [GeneratedRegex(@"^[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}$")]
    private static partial Regex EmailPattern();

    /// <summary>The script the office runs once in its Supabase SQL editor.</summary>
    public static string SetupScript(string officeEmail) => $$"""
        -- ESTI online link. Run once in the Supabase SQL editor.
        -- First: turn off new user sign-ups, and create the office user {{Email(officeEmail)}} under Authentication, Users.
        -- Create one user there for each contractor, with their email address.

        create table if not exists public.esti_exchange (
            id uuid primary key default gen_random_uuid(),
            party text not null,
            from_office boolean not null,
            name text not null check (length(name) between 1 and 200),
            content text not null check (length(content) <= 28000000),
            sent_at timestamptz not null default now()
        );

        alter table public.esti_exchange enable row level security;
        revoke all on public.esti_exchange from anon, authenticated;
        grant select, insert, delete on public.esti_exchange to authenticated;

        drop policy if exists esti_read on public.esti_exchange;
        create policy esti_read on public.esti_exchange for select to authenticated using (
            coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true' or party = lower(auth.jwt() ->> 'email'));

        drop policy if exists esti_send on public.esti_exchange;
        create policy esti_send on public.esti_exchange for insert to authenticated with check (
            from_office = (coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true')
            and (from_office or party = lower(auth.jwt() ->> 'email')));

        drop policy if exists esti_remove on public.esti_exchange;
        create policy esti_remove on public.esti_exchange for delete to authenticated using (
            coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true');

        create table if not exists public.esti_remote (
            id uuid primary key,
            party text not null,
            action text not null check (action in ('projects', 'checkout', 'checkin', 'release')),
            project text not null default '',
            computer text not null default '',
            content text not null default '' check (length(content) <= 28000000),
            status text not null default 'pending' check (status in ('pending', 'working', 'done', 'refused')),
            message text not null default '',
            created_at timestamptz not null default now()
        );

        alter table public.esti_remote enable row level security;
        revoke all on public.esti_remote from anon, authenticated;
        grant select, insert, update, delete on public.esti_remote to authenticated;

        drop policy if exists esti_remote_read on public.esti_remote;
        create policy esti_remote_read on public.esti_remote for select to authenticated using (
            coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true' or party = lower(auth.jwt() ->> 'email'));

        drop policy if exists esti_remote_ask on public.esti_remote;
        create policy esti_remote_ask on public.esti_remote for insert to authenticated with check (
            party = lower(auth.jwt() ->> 'email') and status = 'pending');

        -- Only the office answers.
        drop policy if exists esti_remote_answer on public.esti_remote;
        create policy esti_remote_answer on public.esti_remote for update to authenticated using (
            coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true');

        drop policy if exists esti_remote_remove on public.esti_remote;
        create policy esti_remote_remove on public.esti_remote for delete to authenticated using (
            coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true' or party = lower(auth.jwt() ->> 'email'));

        -- Marks the office user. Only the database can set this.
        update auth.users set raw_app_meta_data = coalesce(raw_app_meta_data, '{}'::jsonb) || '{"esti_office": true}'
            where lower(email) = '{{Email(officeEmail)}}';

        """;
}
