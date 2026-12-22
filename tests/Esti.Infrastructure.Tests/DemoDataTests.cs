using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Builds the demonstration set and pushes each kind of input past its limits.</summary>
public sealed class DemoDataTests
{
    [Fact]
    public void DemoSetIsCompleteAndReopens()
    {
        // Set ESTI_DEMO_OUTPUT to a folder to keep the files; otherwise they are built in a temporary folder.
        var keep = Environment.GetEnvironmentVariable("ESTI_DEMO_OUTPUT");
        var folder = string.IsNullOrWhiteSpace(keep) ? Directory.CreateTempSubdirectory("esti-demo-").FullName : keep;
        try
        {
            var demo = DemoData.Build(folder);
            var workbook = new SqliteProjectWorkbook();
            var project = workbook.Open(demo.Project);
            var estimate = Assert.Single(workbook.ListEstimates(demo.Project, project.Id));
            var approved = Assert.Single(workbook.ReadApprovals(demo.Project, project.Id, estimate.Id));
            Assert.Equal(MeasurementTemplate.All.Count, approved.Draft.Items.Count);
            Assert.True(approved.Pricing.Total > 0);
            var profile = project.Details.Profile;
            foreach (var element in profile.MeasuredElements!)
                Assert.True(MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, profile.ElementSetup, profile.MeasuredElementTypes).Net > 0, element.Name);
            var tender = Assert.Single(workbook.ReadTenders(demo.Project, project.Id));
            Assert.Equal(2, TenderEvaluation.Rank(tender).Count);
            Assert.Single(workbook.ReadAgreements(demo.Project, project.Id));
            Assert.Single(workbook.ReadBills(demo.Project, project.Id));
            Assert.Equal(2, new OfficeDirectory(demo.Office).Read().Contractors.Length);
            Assert.Equal(3, new ContractorRateStore(demo.Rates).Versions("builder-1").Count);
        }
        finally { if (string.IsNullOrWhiteSpace(keep)) Directory.Delete(folder, true); }
    }

    private static DraftItem Item(string template, string count = "1", string a = "1", string b = "1", string c = "1") =>
        new("i", "p", "c", "d", template, null, null, [new("r", "row", false, count, a, b, c, "", "")]);

    [Theory]
    [InlineData("1", "0.000001", true)]
    [InlineData("1", "999999999", true)]
    [InlineData("1", "0", true)]
    [InlineData("0", "1", false)]
    [InlineData("-1", "1", false)]
    [InlineData("1", "-1", false)]
    [InlineData("1", "abc", false)]
    [InlineData("1", "1,5", false)]
    [InlineData("1", "1e5", false)]
    [InlineData("1", "", false)]
    [InlineData("1", "99999999999999999999999999999999", false)]
    public void MeasurementDimensionsAcceptOnlyPlainNonnegativeNumbers(string count, string length, bool accepted) =>
        Assert.Equal(accepted, MeasurementCalculator.Calculate(Item("length", count, length)).Net is not null);

    [Fact]
    public void HugeProductsAreReportedAsIncompleteRatherThanCrashing()
    {
        var huge = "9999999999999";
        var result = MeasurementCalculator.Calculate(Item("column", huge, huge, huge, huge));
        Assert.Null(result.Net);
        Assert.NotNull(result.Diagnostic ?? result.Rows["r"].Diagnostic);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("29ABCDE1234F1Z5", true)]
    [InlineData("29abcde1234f1z5", true)]
    [InlineData("29ABCDE1234F1Z", false)]
    [InlineData("'; DROP TABLE x; --", false)]
    public void GstinIsValidated(string gstin, bool accepted)
    {
        var contact = new OfficeContact("Name") { Gstin = gstin };
        if (accepted || gstin.Length == 0) contact.Validated();
        else Assert.Throws<ArgumentException>(() => contact.Validated());
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(0)]
    public void SiteDimensionsMustBePositive(double value) =>
        Assert.Throws<ArgumentException>(() => new ProjectProperty { SiteArea = (decimal)value }.Validated());

    [Fact]
    public void RateListsRejectEmptyNegativeRepeatedAndOversizedInput()
    {
        ContractorRateLine Line(string code, decimal rate = 1) => new(code, "d", "m", rate);
        Assert.Throws<ArgumentException>(() => ContractorRateVersion.Validate([]));
        Assert.Throws<ArgumentException>(() => ContractorRateVersion.Validate([Line("a", -1)]));
        Assert.Throws<ArgumentException>(() => ContractorRateVersion.Validate([Line("a"), Line("A")]));
        Assert.Throws<ArgumentException>(() => ContractorRateVersion.Validate(
            Enumerable.Range(0, ContractorRateVersion.MaxLines + 1).Select(number => Line($"c{number}")).ToArray()));
        Assert.Equal(ContractorRateVersion.MaxLines, ContractorRateVersion.Validate(
            Enumerable.Range(0, ContractorRateVersion.MaxLines).Select(number => Line($"c{number}")).ToArray()).Count);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(99.99, false)]
    [InlineData(100.01, false)]
    [InlineData(-1, false)]
    public void TenderWeightsMustTotalOneHundred(double weight, bool accepted)
    {
        var scoring = TenderScoring.PriceOnly with { PriceWeight = (decimal)weight };
        if (accepted) scoring.Validated();
        else Assert.Throws<ArgumentException>(() => scoring.Validated());
    }
}

public sealed class BidRegisterTests
{
    [Fact]
    public void KeepsOneEntryPerTenderAndRatesMatchOnCodeAndUnit()
    {
        var folder = Directory.CreateTempSubdirectory("esti-register-").FullName;
        try
        {
            var register = new BidRegisterStore(Path.Combine(folder, "bid-register.json"));
            var entry = new BidRegisterEntry("t1", "Project", "Estimate", 1, "Office", "2027-01-31", "Received", 0, "a.estitender", default);
            register.Record(entry, null);
            register.Record(entry with { Path = "a.estibid", Amount = 100 }, "Submitted");
            register.Record(entry with { Path = "a.estibid", Amount = 100 }, null);
            var saved = Assert.Single(register.Read());
            Assert.Equal(("Submitted", "a.estibid", 100m), (saved.Status, saved.Path, saved.Amount));
            Assert.Throws<ArgumentException>(() => register.Record(entry, "Maybe"));
            register.Remove("t1");
            Assert.Empty(register.Read());

            ContractorRateLine[] lines = [new("D.1", "d", "m²", 10)];
            Assert.Equal(10m, ContractorRates.Find(lines, "d.1", "M²"));
            Assert.Null(ContractorRates.Find(lines, "D.1", "m³"));
            Assert.Null(ContractorRates.Find(lines, "", "m²"));
        }
        finally { Directory.Delete(folder, true); }
    }
}

public sealed class TransmittalTests
{
    private static Transmittal Sample(int number = 1) => new($"t{number}", number, "2026-12-22", "Sent", " Demo client ", "Engineer",
        "Courier", "For approval", "Drawings", "", [new("A-101", "Ground floor plan", "B", 3)]);

    [Fact]
    public void TransmittalsAreKeptWithTheProjectAndPrinted()
    {
        var folder = Directory.CreateTempSubdirectory("esti-transmittal-").FullName;
        try
        {
            var path = Path.Combine(folder, "t.esti");
            var store = new SqliteProjectWorkbook();
            var project = store.Create(path, new ProjectDetails("N", "Synthetic", "", ""));
            store.Save(path, project with { Details = project.Details with
                { Profile = project.Details.Profile with { Transmittals = [Sample()] } } });
            var saved = Assert.Single(store.Open(path).Details.Profile.Transmittals!);
            Assert.Equal(("TR-0001", "Demo client"), (saved.Reference, saved.Party));
            foreach (var extension in new[] { ".pdf", ".xlsx" })
            {
                var report = Path.Combine(folder, "t" + extension);
                Reports.ReportWriter.Write(report, Reports.ProjectReports.Transmittal(store.Open(path).Details, saved));
                Assert.True(new FileInfo(report).Length > 1000);
            }
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void IncompleteOrDuplicateTransmittalsAreRejected()
    {
        void Rejects(params Transmittal[] entries) => Assert.Throws<ArgumentException>(() => Transmittal.Validate(entries));
        Rejects(Sample(), Sample());
        Rejects(Sample() with { Date = "22/12/2026" });
        Rejects(Sample() with { Party = " " });
        Rejects(Sample() with { Method = "Pigeon" });
        Rejects(Sample() with { Documents = [] });
        Rejects(Sample() with { Documents = [new("", "Plan", "", 0)] });
        Rejects(Sample() with { AcknowledgedDate = "2026-12-21" });
    }
}

public sealed class DocumentCodeTests
{
    [Fact]
    public void TheSharedCodeAndVersionTravelWithTenderBidAndRegister()
    {
        Assert.Equal("PRJ-1-TDR-R2", DocumentReference.For("PRJ-1", "TDR", "R2"));
        Assert.Equal("TDR-R2", DocumentReference.For("", "TDR", "R2"));

        var folder = Directory.CreateTempSubdirectory("esti-code-").FullName;
        try
        {
            var demo = DemoData.Build(folder);
            var tender = TenderFiles.ReadTender(demo.Tender);
            var project = new SqliteProjectWorkbook().Open(demo.Project);
            Assert.Equal(project.Details.Number, tender.ProjectCode);

            var path = Path.Combine(folder, "v.estibid");
            TenderFiles.WriteBid(path, tender, TenderBid.Blank(tender) with { Bidder = "B", Version = 3 });
            var (read, bid) = TenderFiles.ReadBid(path);
            Assert.Equal((tender.ProjectCode, 3), (read.ProjectCode, bid.Version));

            var register = new BidRegisterStore(Path.Combine(folder, "register.json"));
            var entry = new BidRegisterEntry("t", "P", "E", 1, "O", "", "Received", 0, path, default) { ProjectCode = "PRJ-1" };
            register.Record(entry with { BidVersion = 2 }, "Submitted");
            register.SetOwnCode("t", " SB/26/014 ");
            register.Record(entry, "Draft");
            var saved = Assert.Single(register.Read());
            Assert.Equal(("PRJ-1", "SB/26/014", 2), (saved.ProjectCode, saved.OwnCode, saved.BidVersion));
        }
        finally { Directory.Delete(folder, true); }
    }
}

public sealed class DamagedDataFileTests
{
    [Theory]
    [InlineData("{ damaged")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void ADamagedFileIsReportedByNameAndLeftAsItIs(string content)
    {
        var folder = Directory.CreateTempSubdirectory("esti-damaged-").FullName;
        try
        {
            var path = Path.Combine(folder, "data.json");
            File.WriteAllText(path, content);
            Action[] reads =
            [
                () => new BidRegisterStore(path).Read(),
                () => new ContractorRateStore(path).Versions("self"),
                () => new OfficeDirectory(path).Read()
            ];
            foreach (var read in reads)
                Assert.Contains(path, Assert.Throws<InvalidDataException>(read).Message);
            Assert.Equal(content, File.ReadAllText(path));
        }
        finally { Directory.Delete(folder, true); }
    }
}
