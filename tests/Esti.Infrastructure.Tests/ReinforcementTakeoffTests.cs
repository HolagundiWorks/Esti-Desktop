using Esti.Domain;
using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ReinforcementTakeoffTests
{
    private static readonly ReinforcementBar Bar = new("bar-1", "B1", "Test grade", 12, "Test shape", 2m, 10, .888m);
    private static readonly ReinforcementSet Schedule = new("Synthetic BBS rev A", [Bar]);
    private static readonly MeasuredElement Beam = new("member", "Beam", MeasuredElementKind.RectangularBeam,
        "building", "base", null, 3, .23m, .45m, 1, 0, "Synthetic drawing") { Reinforcement = Schedule };

    [Fact]
    public void ApprovedSegmentsReconcileAndCannotMixWithPreliminaryAllowance()
    {
        var detailed = Bar with { ApprovedSegmentsMetres = [1m, 1.1m], ApprovedLengthAdjustmentMetres = -.1m };
        Assert.Equal(2m, ReinforcementBar.SegmentCuttingLength(detailed.ApprovedSegmentsMetres, -.1m));
        Assert.Equal(17.76m, Assert.Single(ReinforcementTakeoff.Calculate(Beam with
            { Reinforcement = Schedule with { Bars = [detailed] } })).TotalMassKg);
        Assert.Throws<ArgumentException>(() => (Schedule with
            { Bars = [detailed with { ApprovedLengthAdjustmentMetres = 0 }] }).Validated());
        var allowance = new PreliminarySteelAllowance(80m, "Synthetic feasibility memo");
        allowance.Validate(Beam with { Reinforcement = null });
        Assert.Throws<ArgumentException>(() => allowance.Validate(Beam));
    }

    [Fact]
    public void SpacingZonesGiveTheBarCountAndMustMatchTheSchedule()
    {
        SpacingZone[] zones = [new(1.2m, .1m), new(1.6m, .15m), new(1.2m, .1m)];
        Assert.Equal(36, ReinforcementBar.SpacingCount(zones));
        var stirrup = Bar with { CountPerMember = 36, ApprovedSpacingZones = zones };
        var result = Assert.Single(ReinforcementTakeoff.Calculate(Beam with { Count = 2, Reinforcement = Schedule with { Bars = [stirrup] } }));
        Assert.Equal(72L, result.TotalCount);
        Assert.Throws<ArgumentException>(() => (Schedule with { Bars = [stirrup with { CountPerMember = 35 }] }).Validated());
        Assert.Throws<ArgumentException>(() => ReinforcementBar.SpacingCount([new(1m, 0m)]));
        Assert.Throws<ArgumentException>(() => ReinforcementBar.SpacingCount([]));
    }

    [Fact]
    public void SpacingZonesSurviveSavingTheProject()
    {
        var stirrup = Bar with { CountPerMember = 36, ApprovedSpacingZones = [new(1.2m, .1m), new(1.6m, .15m), new(1.2m, .1m)] };
        var beam = Beam with { Reinforcement = Schedule with { Bars = [stirrup] } };
        var root = Directory.CreateTempSubdirectory("esti-zones-");
        try
        {
            var store = new SqliteProjectWorkbook();
            var path = Path.Combine(root.FullName, "p.esti");
            var created = store.Create(path, new("P", "Fixture", "", ""));
            store.Save(path, created with { Details = created.Details with { Profile = created.Details.Profile with { MeasuredElements = [beam] } } });
            var saved = Assert.Single(store.Open(path).Details.Profile.MeasuredElements!).Reinforcement!.Bars[0];
            Assert.Equal(stirrup.ApprovedSpacingZones, saved.ApprovedSpacingZones);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void QuantifiesApprovedBarsAndKeepsActivityKeyWhenMemberCountChanges()
    {
        var result = Assert.Single(ReinforcementTakeoff.Calculate(Beam));
        Assert.Equal(20m, result.TotalLengthMetres);
        Assert.Equal(17.76m, result.TotalMassKg);
        Assert.Equal(Schedule.ApprovedReference, result.ApprovedReference);
        var revised = Assert.Single(ReinforcementTakeoff.Calculate(Beam with { Count = 3 }));
        Assert.Equal(30L, revised.TotalCount);
        Assert.Equal(53.28m, revised.TotalMassKg);
        Assert.Equal(result.ActivityId, revised.ActivityId);
    }

    [Fact]
    public void ApprovedCsvPreservesBarIdentityAcrossRevisions()
    {
        var root = Directory.CreateTempSubdirectory("esti-bbs-import-");
        try
        {
            var path = Path.Combine(root.FullName, "schedule.csv");
            const string header = "mark,grade,diameter_mm,shape,cutting_length_m,bars_per_member,unit_mass_kg_m";
            const string row = "B1,Fixture grade,12,Fixture straight,2,10,0.888";
            File.WriteAllLines(path, [header, row]);
            var result = ApprovedReinforcementCsv.Read(path, "Synthetic rev B", Schedule);
            Assert.Equal(Bar.Id, Assert.Single(result.Bars).Id);
            Assert.Equal(17.76m, Assert.Single(ReinforcementTakeoff.Calculate(Beam with { Reinforcement = result })).TotalMassKg);
            File.WriteAllLines(path, [header, row, row]);
            Assert.Throws<ArgumentException>(() => ApprovedReinforcementCsv.Read(path, "Synthetic rev B", Schedule));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void WorkbookReopensScheduleAndRejectsInvalidUpdates()
    {
        var root = Directory.CreateTempSubdirectory("esti-rebar-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var profile = owner.Details.Profile with { MeasuredElements = [Beam] };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var restored = Assert.Single(workbook.Open(path).Details.Profile.MeasuredElements!);
            Assert.Equal(Bar, Assert.Single(restored.Reinforcement!.Bars));
            Assert.Equal(17.76m, Assert.Single(ReinforcementTakeoff.Calculate(restored)).TotalMassKg);
            var duplicate = Schedule with { Bars = [Bar, Bar with { Id = "other-id", Mark = "b1" }] };
            var invalid = profile with { MeasuredElements = [Beam with { Reinforcement = duplicate }] };
            Assert.Throws<ArgumentException>(() => workbook.Save(path, saved with { Details = saved.Details with { Profile = invalid } }));
            Assert.Equal(saved.Version, workbook.Open(path).Version);
            Assert.Throws<ArgumentException>(() => ReinforcementTakeoff.Calculate(Beam with { Kind = MeasuredElementKind.MasonryWall }));
            Assert.Throws<ArgumentException>(() => (Schedule with { Bars = [Bar with { UnitMassKgPerMetre = 0 }] }).Validated());
        }
        finally { root.Delete(recursive: true); }
    }
}
