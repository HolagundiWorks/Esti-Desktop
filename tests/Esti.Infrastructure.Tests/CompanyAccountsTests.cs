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
        Assert.Throws<ArgumentException>(() => accounts.Add("Owner", "short", UserRole.Viewer));
        accounts.Add("Owner", "synthetic-pass-1", UserRole.Viewer);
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
        accounts.Add("Owner", "synthetic-pass-1", UserRole.Administrator);
        accounts.Add("Clerk", "synthetic-pass-2", UserRole.Estimator);
        accounts.SetRole("Clerk", UserRole.Manager);
        Assert.Equal(UserRole.Manager, accounts.SignIn("Clerk", "synthetic-pass-2")!.Role);
        Assert.Throws<InvalidOperationException>(() => accounts.SetRole("Owner", UserRole.Viewer));
        Assert.Throws<ArgumentException>(() => accounts.Add("clerk", "synthetic-pass-3", UserRole.Viewer));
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
