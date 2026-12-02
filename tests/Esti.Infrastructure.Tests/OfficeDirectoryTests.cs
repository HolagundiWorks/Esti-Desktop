using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class OfficeDirectoryTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-office-").FullName;
    private string OfficeFile => Path.Combine(directory, "office.json");

    [Fact]
    public void LegacyOfficeFileLoadsWithEmptyNewFields()
    {
        File.WriteAllText(OfficeFile, """
            {"Company":{"Name":"Synthetic Office","Contact":"","Email":"a@example.com","Phone":"","Address":"","Reference":"","Registration":""},
             "Engineers":["A. Engineer"],"Clients":[],
             "Contractors":[{"Name":"Synthetic Builders","Contact":"B","Email":"","Phone":"","Address":"","Reference":"","Registration":"R-1"}]}
            """);
        var profile = new OfficeDirectory(OfficeFile).Read();
        Assert.Equal("Synthetic Office", profile.Company.Name);
        Assert.Equal("", profile.Company.Gstin);
        Assert.Equal("", profile.Contractors[0].RegistrationValidUntil);
        Assert.Equal("R-1", profile.Contractors[0].Registration);
    }

    [Fact]
    public void NewFieldsRoundTrip()
    {
        var store = new OfficeDirectory(OfficeFile);
        var contractor = new OfficeContact("Synthetic Builders") with
        {
            Designation = "Partner", Gstin = "29ABCDE1234F1Z5", Pan = "ABCDE1234F", RegistrationClass = "Class I",
            RegisteredWith = "Synthetic PWD", RegistrationValidUntil = "2027-03-31"
        };
        var company = new OfficeContact("Synthetic Office") with { LegalName = "Synthetic Office LLP", Branch = "North", Website = "www.example.com" };
        store.Save(new OfficeProfile(company.Validated(), [], [], [contractor.Validated()]));
        var read = store.Read();
        Assert.Equal(company, read.Company);
        Assert.Equal(contractor, read.Contractors[0]);
    }

    [Fact]
    public void ValidationNormalisesIdentifiers()
    {
        var value = new OfficeContact(" Synthetic ") { Gstin = " 29abcde1234f1z5 ", Pan = "abcde1234f" }.Validated();
        Assert.Equal("Synthetic", value.Name);
        Assert.Equal("29ABCDE1234F1Z5", value.Gstin);
        Assert.Equal("ABCDE1234F", value.Pan);
    }

    [Theory]
    [InlineData("29ABCDE1234F1Z", "", "", "")]
    [InlineData("", "ABCD1234F", "", "")]
    [InlineData("29ABCDE1234F1Z5", "ZZZZZ9999Z", "", "")]
    [InlineData("", "", "not a site", "")]
    [InlineData("", "", "", "31-03-2027")]
    public void ValidationRejectsMalformedValues(string gstin, string pan, string website, string validUntil)
    {
        var value = new OfficeContact("Synthetic") { Gstin = gstin, Pan = pan, Website = website, RegistrationValidUntil = validUntil };
        Assert.Throws<ArgumentException>(() => value.Validated());
    }

    [Fact]
    public void LogoImportCopiesImagesAndRejectsOtherFiles()
    {
        var store = new OfficeDirectory(OfficeFile);
        var source = Path.Combine(directory, "logo.png");
        File.WriteAllBytes(source, [0x89, 0x50, 0x4E, 0x47]);
        var name = store.ImportLogo(source);
        Assert.Equal(".png", Path.GetExtension(name));
        Assert.True(File.Exists(store.LogoPath(name)));
        Assert.Null(store.LogoPath("..\\office.json"));

        var text = Path.Combine(directory, "logo.txt");
        File.WriteAllText(text, "x");
        Assert.Throws<ArgumentException>(() => store.ImportLogo(text));
        Assert.Throws<ArgumentException>(() => new OfficeContact("Synthetic") { Logo = "..\\x.png" }.Validated());
    }

    [Fact]
    public void EngineersWithoutProfilesExposeTheirNames()
    {
        File.WriteAllText(OfficeFile, """{"Company":{"Name":"Office"},"Engineers":["A. Engineer","B. Checker"],"Clients":[],"Contractors":[]}""");
        var profile = new OfficeDirectory(OfficeFile).Read();
        Assert.Equal(["A. Engineer", "B. Checker"], profile.EngineerDetails().Select(item => item.Name));
        Assert.Equal("", profile.FindEngineer("a. engineer")!.Designation);
    }

    [Fact]
    public void EngineerProfilesRoundTripAndKeepTheNameList()
    {
        var store = new OfficeDirectory(OfficeFile);
        var engineer = new OfficeEngineer(" A. Engineer ", "Executive Engineer", "Civil", "REG-1", "BE (Civil)");
        store.Save(OfficeProfile.Empty.WithEngineers([engineer, new("B. Checker", "Assistant Engineer")]));
        var read = store.Read();
        Assert.Equal(["A. Engineer", "B. Checker"], read.Engineers);
        var found = read.FindEngineer("A. Engineer")!;
        Assert.Equal("Executive Engineer, Civil", found.Snapshot().Role());
        Assert.Equal("REG-1, BE (Civil)", found.Snapshot().Qualification());
        Assert.Throws<ArgumentException>(() => read.WithEngineers([new("X"), new("x")]));
        Assert.Throws<ArgumentException>(() => read.WithEngineers([new(" ")]));
    }

    [Fact]
    public void RateBasisListsTheEditionsAnEstimateUses()
    {
        static WorkDefinition Resource(string id, long version, string catalogue, string edition) =>
            new(id, version, "Work", "m", catalogue, edition, "Synthetic", "Synthetic", "2026-01-01T00:00:00Z");
        var draft = new DraftEstimate(1, [
            new DraftItem("1", "P", "C", "A", "count", "r1", 1, []),
            new DraftItem("2", "P", "C", "B", "count", "r2", 2, []),
            new DraftItem("3", "P", "C", "C", "count", null, null, [])]);
        var basis = EstimateExport.RateBasisOf(draft, [Resource("r1", 1, "SOR", "2026-Q1"), Resource("r2", 1, "SOR", "2025"),
            Resource("r2", 2, "SOR", "2026-Q1"), Resource("r3", 1, "Other", "1")]);
        Assert.Equal("SOR 2026-Q1", basis);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
