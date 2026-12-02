using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class RateAgreementTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("esti-rate-agreement-").FullName;

    [Fact]
    [Trait("Data", "LocalCatalogue")]
    public void QuarterlyRateCsvAndFrozenAgreementsRetainTheCatalogueAndScope()
    {
        var card = new RateCard(Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"), Path.Combine(folder, "rates"));
        var source = card.Rows(RateCard.BundledVersion);
        Assert.Equal(1969, source.Count);
        Assert.Equal(154, source.Count(row => row.Get("row_type") == "note"));
        Assert.Equal(20, card.Chapters.Count);
        var work = Assert.Single(source, row => row.File == "Works1.csv" && row.Code == "1.4.1");
        Assert.Contains(work.Parents, text => text.Contains("Earth work excavation by manual means for drains", StringComparison.Ordinal));

        var csv = Path.Combine(folder, "rates.csv");
        card.Export(RateCard.BundledVersion, csv);
        var edited = File.ReadAllText(csv).Replace("\"186.00\"", "\"186.25\"", StringComparison.Ordinal);
        File.WriteAllText(csv, edited);
        Assert.Throws<ArgumentException>(() => card.Review("2026-27-Q4", RateCard.BundledVersion, csv));
        var review = card.Review("2026-Q2", RateCard.BundledVersion, csv);
        Assert.True(review.ChangedRows > 0);
        card.Create(review);
        var updated = Assert.Single(card.Rows(review.Name), row => row.Id == work.Id);
        Assert.Equal("186.25", updated.Get("rate_inr"));
        Assert.Equal("186.00", work.Get("rate_inr"));
        Assert.Throws<InvalidOperationException>(() => card.Create(review));

        var workbook = new SqliteProjectWorkbook();
        var path = Path.Combine(folder, "site.esti");
        var project = workbook.Create(path, new("P1", "Site", "", ""));
        var line = new AgreementWork(work.Id, work.Code, work.Description, work.Get("unit"), work.File,
            work.Parents, 186.25m, null);
        var draft = new AgreementSchedule("Builder", review.Name, 0, [line]);
        var saved = workbook.SaveAgreement(path, project.Id, draft, false);
        Assert.Throws<InvalidOperationException>(() => workbook.SaveAgreement(path, project.Id, draft, true));
        var frozen = workbook.SaveAgreement(path, project.Id, saved with { Works = [line with { OverrideRate = 180m }] }, true);
        Assert.Equal("2026-Q2-C01-A", frozen.FrozenVersion);
        Assert.Throws<InvalidOperationException>(() => workbook.SaveAgreement(path, project.Id, frozen, false));
        var next = workbook.SaveAgreement(path, project.Id, draft with { Contractor = "Other builder" }, true);
        Assert.Equal("2026-Q2-C02-A", next.FrozenVersion);
        Assert.Throws<InvalidDataException>(() => workbook.ReadAgreements(path, "wrong project"));
        var reopen = Assert.Single(workbook.ReadAgreements(path, project.Id), row => row.Contractor == "Builder");
        Assert.Equal(180m, Assert.Single(reopen.Works).Rate);
        Assert.Equal("180", Assert.Single(card.Rows(reopen), row => row.Id == work.Id).Get("rate_inr"));
        Assert.Equal("186.25", Assert.Single(card.Rows(review.Name), row => row.Id == work.Id).Get("rate_inr"));

        // An agreement travels with its project. A different installation can still inspect
        // frozen work items without the separate custom main-version file.
        var otherInstall = new RateCard(Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"), Path.Combine(folder, "empty"));
        Assert.False(otherInstall.HasVersion(reopen.BaseVersion));
        var portableWork = Assert.Single(otherInstall.Rows(reopen, allowMissingBase: true));
        Assert.Equal("180", portableWork.Get("rate_inr"));
        Assert.Equal(work.Description, portableWork.Description);
        Assert.Throws<DirectoryNotFoundException>(() => otherInstall.Rows(reopen));
    }

    [Fact]
    public void ContractorRevisionsKeepTheirCodeAndPreserveFrozenRates()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(folder, "synthetic.esti");
        var project = store.Create(path, new("", "Synthetic site", "", ""));
        var line = new AgreementWork("test-item", "1", "Synthetic work", "each", "Synthetic source", [], 10m, 9m);
        var original = store.SaveAgreement(path, project.Id, new("Synthetic contractor", "2026-Q1", 0, [line]), true);
        Assert.Equal("2026-Q1-C01-A", original.FrozenVersion);
        var draft = store.SaveAgreement(path, project.Id, original, freeze: false, beginRevision: true);
        Assert.Null(draft.FrozenVersion);
        Assert.Equal("2026-Q1-C01-A", Assert.Single(draft.FrozenVersions()).FrozenVersion);
        Assert.Throws<InvalidOperationException>(() => store.SaveAgreement(path, project.Id, original, true));
        var edited = store.SaveAgreement(path, project.Id, draft with { Works = [line with { OverrideRate = 8m }] }, true);
        Assert.Equal("2026-Q1-C01-B", edited.FrozenVersion);
        var versions = Assert.Single(store.ReadAgreements(path, project.Id)).FrozenVersions().ToArray();
        Assert.Equal(new[] { 9m, 8m }, versions.Select(version => Assert.Single(version.Works).Rate!.Value));
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}
