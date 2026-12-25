using System.Security.Cryptography;
using Dapper;

namespace Esti.Infrastructure;

/// <summary>A person who may open a company. Only a salted PBKDF2 hash of the password is kept.</summary>
public sealed record CompanyUser(string Name, UserRole Role, string Salt, string Hash, int Iterations)
{
    public CompanyUser() : this("", UserRole.Viewer, "", "", 0) { }
    public bool Administrator => Role == UserRole.Administrator;
}

/// <summary>
/// The sign-in of one company, kept in its database. A company with no users opens without sign-in. This controls who may
/// use the company in ARTO; it does not encrypt the files.
/// </summary>
public sealed class CompanyAccounts(string companyFolder)
{
    public const int MinimumPassword = 8;
    public const int MaximumUsers = 200;
    private const int Iterations = 600_000;

    private readonly CompanyDatabase database = new(companyFolder);

    public bool Required => Users().Count > 0;

    public IReadOnlyList<CompanyUser> Users() => database.Read<IReadOnlyList<CompanyUser>>(db => db.Query<CompanyUser>(
        "SELECT name AS Name, role AS Role, salt AS Salt, hash AS Hash, iterations AS Iterations FROM user ORDER BY rowid")
        .ToArray(), []);

    public CompanyUser? SignIn(string name, string password)
    {
        var user = Find(Users(), name);
        // An unknown name takes as long as a wrong password, so the time does not tell which names exist.
        if (user is null)
        {
            Derive(password, new byte[16], Iterations);
            return null;
        }
        return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(user.Hash),
            Derive(password, Convert.FromBase64String(user.Salt), user.Iterations)) ? user : null;
    }

    /// <summary>Adds a user. The first one must be an administrator, and turns sign-in on.</summary>
    public void Add(string name, string password, UserRole role)
    {
        var users = Users().ToList();
        name = name.Trim();
        if (name.Length is 0 or > 80) throw new ArgumentException("Enter a user name of up to 80 characters.");
        if (Find(users, name) is not null) throw new ArgumentException("That user name is already used.");
        if (users.Count >= MaximumUsers) throw new ArgumentException($"Keep up to {MaximumUsers} users.");
        users.Add(Create(name, password, users.Count == 0 ? UserRole.Administrator : role));
        Write(users);
    }

    public void SetPassword(string name, string password)
    {
        var users = Users().ToList();
        var user = Find(users, name) ?? throw new InvalidOperationException("That user no longer exists.");
        users[users.IndexOf(user)] = Create(user.Name, password, user.Role);
        Write(users);
    }

    public void SetRole(string name, UserRole role)
    {
        var users = Users().ToList();
        var user = Find(users, name) ?? throw new InvalidOperationException("That user no longer exists.");
        if (role != UserRole.Administrator) KeepAnAdministrator(users, user);
        users[users.IndexOf(user)] = user with { Role = role };
        Write(users);
    }

    public void Remove(string name)
    {
        var users = Users().ToList();
        var user = Find(users, name) ?? throw new InvalidOperationException("That user no longer exists.");
        KeepAnAdministrator(users, user);
        new ProjectAccess(companyFolder).Forget(user.Name);
        users.Remove(user);
        Write(users);
    }

    public void TurnOff()
    {
        new ProjectAccess(companyFolder).Forget();
        database.Write((db, transaction) => db.Execute("DELETE FROM user", transaction: transaction));
    }

    private static void KeepAnAdministrator(IEnumerable<CompanyUser> users, CompanyUser leaving)
    {
        if (leaving.Administrator && users.Count(item => item.Administrator) == 1)
            throw new InvalidOperationException("Keep at least one administrator, or turn sign-in off.");
    }

    private static CompanyUser? Find(IEnumerable<CompanyUser> users, string name) =>
        users.FirstOrDefault(user => user.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);

    private static CompanyUser Create(string name, string password, UserRole role)
    {
        if (password.Length is < MinimumPassword or > 200)
            throw new ArgumentException($"Use a password of at least {MinimumPassword} characters.");
        var salt = RandomNumberGenerator.GetBytes(16);
        return new(name, role, Convert.ToBase64String(salt), Convert.ToBase64String(Derive(password, salt, Iterations)), Iterations);
    }

    private void Write(IReadOnlyList<CompanyUser> users) => database.Write((db, transaction) =>
    {
        db.Execute("DELETE FROM user", transaction: transaction);
        db.Execute("INSERT INTO user VALUES(@Name, @Role, @Salt, @Hash, @Iterations)",
            users.Select(user => new { user.Name, Role = user.Role.ToString(), user.Salt, user.Hash, user.Iterations }), transaction);
    });
}
