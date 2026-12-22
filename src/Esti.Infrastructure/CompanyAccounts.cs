using System.Security.Cryptography;
using Dapper;

namespace Esti.Infrastructure;

/// <summary>A person who may open a company. Only a salted PBKDF2 hash of the password is kept.</summary>
public sealed record CompanyUser(string Name, bool Administrator, string Salt, string Hash, int Iterations)
{
    public CompanyUser() : this("", false, "", "", 0) { }
}

/// <summary>
/// The sign-in of one company, kept in its database. A company with no users opens without sign-in. This controls who may
/// use the company in ESTI; it does not encrypt the files.
/// </summary>
public sealed class CompanyAccounts(string companyFolder)
{
    public const int MinimumPassword = 8;
    public const int MaximumUsers = 200;
    private const int Iterations = 600_000;

    private readonly CompanyDatabase database = new(companyFolder);

    public bool Required => Users().Count > 0;

    public IReadOnlyList<CompanyUser> Users() => database.Read<IReadOnlyList<CompanyUser>>(db => db.Query<CompanyUser>(
        "SELECT name AS Name, administrator AS Administrator, salt AS Salt, hash AS Hash, iterations AS Iterations FROM user ORDER BY rowid")
        .ToArray(), []);

    public CompanyUser? SignIn(string name, string password)
    {
        var user = Find(Users(), name);
        return user is not null && CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(user.Hash),
            Derive(password, Convert.FromBase64String(user.Salt), user.Iterations)) ? user : null;
    }

    /// <summary>Adds a user. The first one must be an administrator, and turns sign-in on.</summary>
    public void Add(string name, string password, bool administrator)
    {
        var users = Users().ToList();
        name = name.Trim();
        if (name.Length is 0 or > 80) throw new ArgumentException("Enter a user name of up to 80 characters.");
        if (Find(users, name) is not null) throw new ArgumentException("That user name is already used.");
        if (users.Count >= MaximumUsers) throw new ArgumentException($"Keep up to {MaximumUsers} users.");
        users.Add(Create(name, password, administrator || users.Count == 0));
        Write(users);
    }

    public void SetPassword(string name, string password)
    {
        var users = Users().ToList();
        var user = Find(users, name) ?? throw new InvalidOperationException("That user no longer exists.");
        users[users.IndexOf(user)] = Create(user.Name, password, user.Administrator);
        Write(users);
    }

    public void Remove(string name)
    {
        var users = Users().ToList();
        var user = Find(users, name) ?? throw new InvalidOperationException("That user no longer exists.");
        if (user.Administrator && users.Count(item => item.Administrator) == 1)
            throw new InvalidOperationException("Keep at least one administrator, or turn sign-in off.");
        users.Remove(user);
        Write(users);
    }

    public void TurnOff() => database.Write((db, transaction) => db.Execute("DELETE FROM user", transaction: transaction));

    private static CompanyUser? Find(IEnumerable<CompanyUser> users, string name) =>
        users.FirstOrDefault(user => user.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);

    private static CompanyUser Create(string name, string password, bool administrator)
    {
        if (password.Length is < MinimumPassword or > 200)
            throw new ArgumentException($"Use a password of at least {MinimumPassword} characters.");
        var salt = RandomNumberGenerator.GetBytes(16);
        return new(name, administrator, Convert.ToBase64String(salt), Convert.ToBase64String(Derive(password, salt, Iterations)), Iterations);
    }

    private void Write(IReadOnlyList<CompanyUser> users) => database.Write((db, transaction) =>
    {
        db.Execute("DELETE FROM user", transaction: transaction);
        db.Execute("INSERT INTO user VALUES(@Name, @Administrator, @Salt, @Hash, @Iterations)", users, transaction);
    });
}
