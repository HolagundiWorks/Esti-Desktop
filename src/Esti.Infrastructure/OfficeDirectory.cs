using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Esti.Domain;

namespace Esti.Infrastructure;

public sealed partial record OfficeContact(string Name, string Contact = "", string Email = "", string Phone = "",
    string Address = "", string Reference = "", string Registration = "")
{
    // Added after the original seven fields. Older office files omit them and load with empty values.
    public string Id { get; init; } = "";
    public string Number { get; init; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public string DisplayLabel => string.IsNullOrWhiteSpace(Number) ? Name : $"{Number} · {Name}";
    public string LegalName { get; init; } = "";
    public string Branch { get; init; } = "";
    public string Designation { get; init; } = "";
    public string Website { get; init; } = "";
    public string Gstin { get; init; } = "";
    public string Pan { get; init; } = "";
    public string RegistrationClass { get; init; } = "";
    public string RegisteredWith { get; init; } = "";
    /// <summary>ISO date (yyyy-MM-dd) or empty.</summary>
    public string RegistrationValidUntil { get; init; } = "";
    /// <summary>File name of a logo stored in the office logo folder, or empty.</summary>
    public string Logo { get; init; } = "";

    public const string DateFormat = "yyyy-MM-dd";

    /// <summary>Trims text, normalises identifiers to upper case and rejects malformed values.</summary>
    public OfficeContact Validated()
    {
        var value = this with
        {
            Name = Name.Trim(), Contact = Contact?.Trim() ?? "", Email = Email?.Trim() ?? "", Phone = Phone?.Trim() ?? "",
            Address = Address?.Trim() ?? "", Reference = Reference?.Trim() ?? "", Registration = Registration?.Trim() ?? "",
            LegalName = LegalName?.Trim() ?? "", Branch = Branch?.Trim() ?? "", Designation = Designation?.Trim() ?? "",
            Website = Website?.Trim() ?? "", Gstin = Gstin?.Trim().ToUpperInvariant() ?? "", Pan = Pan?.Trim().ToUpperInvariant() ?? "",
            RegistrationClass = RegistrationClass?.Trim() ?? "", RegisteredWith = RegisteredWith?.Trim() ?? "",
            RegistrationValidUntil = RegistrationValidUntil?.Trim() ?? "", Logo = Logo?.Trim() ?? ""
        };
        if (value.Name.Length == 0) throw new ArgumentException("Enter a name.");
        if (value.Gstin.Length > 0 && !GstinPattern().IsMatch(value.Gstin))
            throw new ArgumentException("GSTIN must be 15 characters, for example 29ABCDE1234F1Z5.");
        if (value.Pan.Length > 0 && !PanPattern().IsMatch(value.Pan))
            throw new ArgumentException("PAN must be 10 characters, for example ABCDE1234F.");
        if (value.Gstin.Length > 0 && value.Pan.Length > 0 && value.Gstin[2..12] != value.Pan)
            throw new ArgumentException("The PAN does not match characters 3 to 12 of the GSTIN.");
        var address = value.Website.Contains("://") ? value.Website : $"https://{value.Website}";
        if (value.Website.Length > 0 && !(Uri.TryCreate(address, UriKind.Absolute, out var site)
                && site.Scheme is "http" or "https" && site.Host.Contains('.')))
            throw new ArgumentException("Enter the website as a web address, for example www.example.com.");
        if (value.RegistrationValidUntil.Length > 0 && !DateOnly.TryParseExact(value.RegistrationValidUntil, DateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ArgumentException("The registration validity date is invalid.");
        if (value.Logo.Length > 0 && !OfficeDirectory.IsLogoFileName(value.Logo))
            throw new ArgumentException("The logo reference is invalid.");
        return value;
    }

    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinPattern();

    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")]
    private static partial Regex PanPattern();
}

/// <summary>A preparing or checking engineer in the company profile.</summary>
public sealed record OfficeEngineer(string Name, string Designation = "", string Discipline = "", string Registration = "",
    string Credentials = "")
{
    public OfficeEngineer Validated()
    {
        var value = new OfficeEngineer(Name?.Trim() ?? "", Designation?.Trim() ?? "", Discipline?.Trim() ?? "",
            Registration?.Trim() ?? "", Credentials?.Trim() ?? "");
        if (value.Name.Length == 0) throw new ArgumentException("Enter the engineer's name.");
        return value;
    }

    public ProjectPerson Snapshot() => new(Name, Designation, Discipline, Registration, Credentials);
}

public sealed record OfficeProfile(OfficeContact Company, string[] Engineers, OfficeContact[] Clients,
    OfficeContact[] Contractors)
{
    public static OfficeProfile Empty { get; } = new(new(""), [], [], []);

    /// <summary>Details for the names in <see cref="Engineers"/>. Older office files omit it.</summary>
    public OfficeEngineer[] EngineerProfiles { get; init; } = [];

    /// <summary>Every engineer in <see cref="Engineers"/> order, with details where recorded.</summary>
    public IReadOnlyList<OfficeEngineer> EngineerDetails() => Engineers
        .Select(name => EngineerProfiles.FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? new(name))
        .ToArray();

    public OfficeEngineer? FindEngineer(string? name) => string.IsNullOrWhiteSpace(name) ? null
        : EngineerDetails().FirstOrDefault(item => item.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Replaces the engineer list, keeping <see cref="Engineers"/> as the name list older versions read.</summary>
    public OfficeProfile WithEngineers(IEnumerable<OfficeEngineer> engineers)
    {
        var list = engineers.Select(item => item.Validated()).ToArray();
        if (list.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
            throw new ArgumentException("An engineer with this name already exists.");
        return this with { Engineers = list.Select(item => item.Name).ToArray(), EngineerProfiles = list };
    }
}

public sealed class OfficeDirectory(string? path = null)
{
    public const long MaxLogoBytes = 2 * 1024 * 1024;
    private static readonly string[] LogoExtensions = [".png", ".jpg", ".jpeg"];

    public OfficeProfile Read()
    {
        if (path is null || !File.Exists(path)) return OfficeProfile.Empty;
        OfficeProfile? profile = JsonData.Read<OfficeProfile>(path, "office directory");
        if (profile is not null && profile.EngineerProfiles is null) profile = profile with { EngineerProfiles = [] };
        Check(profile);
        return profile!;
    }

    internal static void Check(OfficeProfile? profile)
    {
        if (profile?.Company?.Name is null || profile.EngineerProfiles is null ||
            profile.Engineers is null || profile.Engineers.Any(string.IsNullOrWhiteSpace) ||
            profile.EngineerProfiles.Any(item => string.IsNullOrWhiteSpace(item?.Name)) ||
            !ValidContacts(profile.Clients) || !ValidContacts(profile.Contractors))
            throw new InvalidDataException("The office directory contains invalid or missing records.");
    }

    private static bool ValidContacts(OfficeContact[]? contacts) =>
        contacts is not null && contacts.All(contact => !string.IsNullOrWhiteSpace(contact?.Name));

    public void Save(OfficeProfile value)
        => WithWriteLock(() => Write(value));

    public void Update(Func<OfficeProfile, OfficeProfile> change)
        => WithWriteLock(() => Write(change(Read())));

    private void WithWriteLock(Action action)
    {
        if (path is null) throw new InvalidOperationException("Office storage is unavailable.");
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
        using var mutex = new Mutex(false, $"EstiOffice-{key}");
        try
        {
            if (!mutex.WaitOne(TimeSpan.FromSeconds(5))) throw new IOException("The office directory is busy. Try saving again.");
        }
        catch (AbandonedMutexException) { }
        try { action(); }
        finally { mutex.ReleaseMutex(); }
    }

    private void Write(OfficeProfile value)
    {
        if (path is null) throw new InvalidOperationException("Office storage is unavailable.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private string LogoFolder => Path.Combine(Path.GetDirectoryName(path ?? throw new InvalidOperationException("Office storage is unavailable."))!, "logos");

    internal static bool IsLogoFileName(string name) =>
        name == Path.GetFileName(name) && LogoExtensions.Contains(Path.GetExtension(name).ToLowerInvariant());

    /// <summary>Copies a PNG or JPEG into the office logo folder and returns the stored file name.</summary>
    public string ImportLogo(string source)
    {
        var extension = Path.GetExtension(source).ToLowerInvariant();
        if (!LogoExtensions.Contains(extension)) throw new ArgumentException("Choose a PNG or JPEG logo.");
        var size = new FileInfo(source).Length;
        if (size == 0 || size > MaxLogoBytes) throw new ArgumentException("The logo must be a non-empty image of at most 2 MB.");
        Directory.CreateDirectory(LogoFolder);
        var name = $"{Guid.NewGuid():N}{extension}";
        File.Copy(source, Path.Combine(LogoFolder, name));
        return name;
    }

    /// <summary>Copies an office record into a project snapshot, embedding its logo so the project stays self-contained.</summary>
    public ProjectPartyDetails Snapshot(OfficeContact contact)
    {
        var logo = LogoPath(contact.Logo);
        return new ProjectPartyDetails(contact.Address ?? "", contact.Contact ?? "", contact.Email ?? "", contact.Phone ?? "",
            contact.Reference ?? "", contact.Registration ?? "")
        {
            DirectoryId = contact.Id, DirectoryNumber = contact.Number,
            LegalName = contact.LegalName, Branch = contact.Branch, Designation = contact.Designation, Website = contact.Website,
            Gstin = contact.Gstin, Pan = contact.Pan, RegistrationClass = contact.RegistrationClass,
            RegisteredWith = contact.RegisteredWith, RegistrationValidUntil = contact.RegistrationValidUntil,
            LogoData = logo is null ? "" : Convert.ToBase64String(File.ReadAllBytes(logo)),
            LogoFormat = logo is null ? "" : Path.GetExtension(logo).ToLowerInvariant() == ".png" ? "png" : "jpeg"
        };
    }

    /// <summary>Full path of a stored logo, or null when none is set or the file is missing.</summary>
    public string? LogoPath(string? name)
    {
        if (path is null || string.IsNullOrEmpty(name) || !IsLogoFileName(name)) return null;
        var file = Path.Combine(LogoFolder, name);
        return File.Exists(file) ? file : null;
    }
}
