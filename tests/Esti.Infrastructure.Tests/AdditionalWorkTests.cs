using Esti.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class AdditionalWorkTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-additional-").FullName;

    private static AdditionalWork Request(params AdditionalWorkLine[] lines) =>
        new("r1", 1, "Synthetic builder", "2026-12-22", "Extra plaster", "Client instruction", "Site note 1", lines);

    private static readonly AgreementSchedule Agreement = new("Synthetic builder", "2026-Q1", 1,
        [new("a", "P1", "Plaster", "m²", "SOR", [], 100, null) { Quantity = 50 }], "v1");

    private static AdditionalWork Approved(params AdditionalWorkLine[] lines) =>
        Request(lines).Submit().Check("Engineer", "").Decide(true, "Client", "2026-12-23", "Letter 4");

    [Fact]
    public void OnlyApprovedWorkReachesABill()
    {
        AdditionalWorkLine[] lines = [new("a", "P1", "Plaster", "m²", 10, 100), new("aw:x", "N1", "New item", "each", 2, 500)];
        var checkedOnly = Request(lines).Submit().Check("Engineer", "");
        Assert.Same(Agreement, AdditionalWork.Apply(Agreement, [checkedOnly]));
        var works = AdditionalWork.Apply(Agreement, [Approved(lines)]).Works;
        Assert.Equal(60, works[0].Quantity);
        Assert.True(works[1].Additional);
        Assert.Equal("AW-0001 · Letter 4", works[1].Reference);

        var bill = new RaBill("b", "Synthetic builder", "v1", 1, "2026-12-24",
            [new("aw:x", "count", [new("1", "Lobby", false, "2", "", "", "", "", "")])]);
        var line = BillPricing.Calculate(bill, AdditionalWork.Apply(Agreement, [Approved(lines)]), []).Single(entry => entry.SourceId == "aw:x");
        Assert.True(line.Additional);
        Assert.Equal(1000m, line.ThisAmount);
    }

    [Fact]
    public void TheOfficeCanChangeOrRefuseAndOmissionsReduceTheAgreedQuantity()
    {
        var works = AdditionalWork.Apply(Agreement, [Approved(
            new("a", "P1", "Plaster", "m²", -20, 100) { CheckedQuantity = -15 },
            new("aw:y", "N2", "Refused item", "each", 1, 10) { Refused = true })]).Works;
        Assert.Equal(35, Assert.Single(works).Quantity);
    }

    [Fact]
    public void StepsHappenInOrder()
    {
        var draft = Request(new AdditionalWorkLine("a", "P1", "Plaster", "m²", 10, 100));
        Assert.Throws<InvalidOperationException>(() => draft.Check("Engineer", ""));
        Assert.Throws<InvalidOperationException>(() => draft.Submit().Decide(true, "Client", "2026-12-23", "L1"));
        Assert.Throws<InvalidOperationException>(() => Request().Submit());
        var sent = draft.Submit();
        var decided = sent.Check("Engineer", "").Decide(false, "Client", "2026-12-23", "L1");
        Assert.Equal(decided, AdditionalWork.Receive(sent, decided, contractor: true));
        Assert.Equal(sent, AdditionalWork.Receive(null, sent, contractor: false));
        Assert.Throws<InvalidOperationException>(() => AdditionalWork.Receive(decided, sent, contractor: false));
        Assert.Throws<InvalidOperationException>(() => AdditionalWork.Receive(null, decided, contractor: true));
    }

    [Fact]
    public void TheFileAndTheProjectKeepTheRequestAndRefuseAnotherProject()
    {
        var file = Path.Combine(directory, "request.estiwork");
        var sent = Request(new AdditionalWorkLine("a", "P1", "Plaster", "m²", 10, 100) { Measurement = "Lobby" }).Submit();
        AdditionalWorkFiles.Write(file, "P-1", sent);
        var read = AdditionalWorkFiles.Read(file, "p-1");
        Assert.Equal("Lobby", read.Lines.Single().Measurement);
        Assert.Throws<InvalidDataException>(() => AdditionalWorkFiles.Read(file, "P-2"));

        var store = new SqliteProjectWorkbook();
        var path = Path.Combine(directory, "site.esti");
        var project = store.Create(path, new("P-1", "Synthetic hall", "", ""));
        store.Save(path, project with { Details = project.Details with
            { Profile = project.Details.Profile with { AdditionalWorks = [read] } } });
        var kept = Assert.Single(store.Open(path).Details.Profile.AdditionalWorks!);
        Assert.Equal(AdditionalWorkStatus.Submitted, kept.Status);
        Assert.Equal(1000m, kept.Amount);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }
}
