using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CompanyAccountsTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-users-").FullName;

    [Fact]
    public void TheFirstUserTurnsSignInOnAndOnlyTheRightPasswordOpens()
    {
        var accounts = new CompanyAccounts(directory);
        Assert.False(accounts.Required);
        Assert.Throws<ArgumentException>(() => accounts.Add("Owner", "short", false));
        accounts.Add("Owner", "synthetic-pass-1", false);
        Assert.True(accounts.Required);
        Assert.True(accounts.SignIn("owner", "synthetic-pass-1")!.Administrator);
        Assert.Null(accounts.SignIn("Owner", "synthetic-pass-2"));
        Assert.Null(accounts.SignIn("Nobody", "synthetic-pass-1"));
        Assert.DoesNotContain("synthetic-pass-1", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(directory, CompanyDatabase.FileName))));
    }

    [Fact]
    public void UsersCanBeChangedButTheLastAdministratorStays()
    {
        var accounts = new CompanyAccounts(directory);
        accounts.Add("Owner", "synthetic-pass-1", true);
        accounts.Add("Clerk", "synthetic-pass-2", false);
        Assert.Throws<ArgumentException>(() => accounts.Add("clerk", "synthetic-pass-3", false));
        Assert.Throws<InvalidOperationException>(() => accounts.Remove("Owner"));
        accounts.SetPassword("Clerk", "synthetic-pass-4");
        Assert.NotNull(accounts.SignIn("Clerk", "synthetic-pass-4"));
        accounts.Remove("Clerk");
        accounts.TurnOff();
        Assert.False(accounts.Required);
    }

    [Fact]
    public void ADamagedUserListDoesNotOpenTheCompany()
    {
        File.WriteAllText(Path.Combine(directory, CompanyDatabase.FileName), new string('x', 4096));
        Assert.Throws<InvalidDataException>(() => new CompanyAccounts(directory).Users());
    }

    public void Dispose() => Directory.Delete(directory, true);
}
