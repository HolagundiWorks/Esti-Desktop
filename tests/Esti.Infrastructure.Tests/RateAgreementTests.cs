using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class RateAgreementTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("esti-rate-agreement-").FullName;

    [Fact]
    public void ScopedEstimateRequiresFrozenCurrentSpecificationsAndPinsTheirWork()
    {
        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(folder, "frozen-scope.esti");
        var project = store.Create(path, new("SYN", "Test scope", "", ""));
        var estimate = new EstimateDetails("Works", EstimateType.Detailed, "");
        Assert.Throws<InvalidOperationException>(() => store.CreateEstimateFromSpecifications(path, project, estimate));
        var existing = store.CreateEstimate(path, project.Id, new("Earlier estimate", EstimateType.Detailed, ""));
        var priced = new WorkDefinition("catalogue-1", 1, "Work heading\nFloor finish", "m²", "Works", "2026-Q1",
            "Synthetic SOR", "Test fixture", "") { Code = "FL", Currency = "INR", Rate = "12.50" };
        var floor = new ProjectSpecification("floor-source", "FL", "Floor finish", "m2", "Synthetic SOR", "Finishes",
            ["Work heading"]) { CatalogueWork = priced };
        var excavation = new ProjectSpecification("exc-source", "EX", "Excavate foundations", "m³", "Engineer",
            "Earthworks", []);
        var when = DateTimeOffset.UtcNow;
        Project WithScope(params ProjectSpecification[] items) => project with { Details = project.Details with
            { Profile = project.Details.Profile with { Specifications = items, SpecificationsFrozenAt = when } } };
        Assert.Throws<ArgumentException>(() => store.Save(path, WithScope()));
        Assert.Throws<ArgumentException>(() => store.Save(path, WithScope(floor, floor)));
        Assert.Throws<ArgumentException>(() => store.Save(path, WithScope(excavation with { Unit = "unsupported" })));
        var saved = store.Save(path, WithScope(floor, excavation));
        Assert.Equal(when, store.Open(path).Details.Profile.SpecificationsFrozenAt);
        Assert.Throws<InvalidOperationException>(() => store.CreateEstimateFromSpecifications(path, project, estimate));
        Assert.Throws<InvalidOperationException>(() => store.Save(path, saved with { Details = saved.Details with
            { Profile = saved.Details.Profile with { Specifications = [floor] } } }));
        var reloaded = store.Open(path);
        saved = store.Save(path, reloaded with { Details = reloaded.Details with { Location = "Test location" } });
        var created = store.CreateEstimateFromSpecifications(path, saved, estimate);
        var draft = store.ReadDraft(path, saved.Id, created.Id);
        Assert.Collection(draft.Items, item =>
        {
            Assert.Equal("floor", item.Template);
            Assert.Equal(priced.Id, item.ResourceId);
            Assert.Empty(item.Rows);
        }, item =>
        {
            Assert.Equal("excavation", item.Template);
            Assert.NotNull(item.ResourceId);
            Assert.Empty(item.Rows);
        });
        Assert.Empty(store.ReadDraft(path, saved.Id, existing.Id).Items);
        Assert.Equal(2, store.OpenReadOnly(path).Resources.Count);
        store.CreateEstimateFromSpecifications(path, saved, new("Second estimate", EstimateType.Detailed, ""));
        Assert.Equal(2, store.OpenReadOnly(path).Resources.Count);
    }

    [Fact]
    public void ProjectSpecificationsBrandPinsAndContractorQuotesPersistSeparately()
    {
        var store = new SqliteProjectWorkbook();
        var workbook = Path.Combine(folder, "scope.esti");
        var project = store.Create(workbook, new("SYN", "Synthetic scope", "", ""));
        var library = new SqliteResourceLibrary(Path.Combine(folder, "catalogue.sqlite"));
        var custom = library.Publish(new WorkDefinition("", 0, "Test work", "m²", "Custom works", "Test", "Engineer", "Synthetic", "") { Code = "CUS-1" });
        var specification = new ProjectSpecification($"custom:{custom.Id}:1", custom.Code, custom.Name, custom.Unit,
            custom.Source, custom.Edition, ["Shared context"]);
        store.Save(workbook, project with { Details = project.Details with { Profile = new() { Specifications = [specification] } } });
        var recovered = Assert.Single(store.Open(workbook).Details.Profile.Specifications!);
        Assert.Equal(specification.SourceId, recovered.SourceId);
        Assert.Equal(specification.ParentSpecifications, recovered.ParentSpecifications);
        var material = library.Publish(new WorkDefinition("", 0, "Aggregate", "m³", "Materials", "Example Brand", "Supplier", "Synthetic", "")
            { Code = "MAT-1", Currency = "INR", Rate = "12.50" });
        store.PinResource(workbook, project.Id, material);
        Assert.Equal(material, Assert.Single(store.OpenReadOnly(workbook).Resources));
        var brandedWork = library.Publish(new WorkDefinition("", 0, "Window installation", RateCard.BillingUnit("m2"),
            "Branded works", "Example Brand", "Supplier · catalogue row", "Synthetic", "")
            { Code = "BWK-1", Currency = "INR", Rate = "15.50" });
        store.PinResource(workbook, project.Id, brandedWork);
        var estimate = new DraftEstimate(0, [new DraftItem("item", "", "", brandedWork.Name, "area", brandedWork.Id, brandedWork.Version,
            [new MeasurementRow("row", "", false, "1", "2", "", "", "", "")])]);
        Assert.Equal(31m, EstimatePricing.Calculate(estimate, store.OpenReadOnly(workbook).Resources).Total);
        var work = new AgreementWork(recovered.SourceId, recovered.Code, recovered.Specification, recovered.Unit, recovered.Source,
            recovered.ParentSpecifications, null, null);
        var csv = Path.Combine(folder, "quote.csv");
        ContractorQuoteCsv.Export(csv, project.Id, "Builder", [work]);
        var blank = File.ReadAllText(csv).TrimEnd();
        Assert.EndsWith(",\"\"", blank);
        File.WriteAllText(csv, blank[..^2] + "\"25.50\"");
        Assert.Throws<InvalidDataException>(() => ContractorQuoteCsv.Read(csv, project.Id, "Other builder", [work]));
        var rates = ContractorQuoteCsv.Read(csv, project.Id, "Builder", [work]);
        var saved = store.SaveAgreement(workbook, project.Id, new("Builder", RateCard.BundledVersion, 0,
            [work with { OverrideRate = rates[work.SourceId] }]), freeze: true);
        Assert.Equal(25.50m, Assert.Single(saved.Works).Rate);
        Assert.Empty(Assert.Single(library.List(), item => item.Code == "CUS-1").Rate);
    }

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
