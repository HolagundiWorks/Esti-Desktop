using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MeasuredElementTests
{
    private static BuildingSetup Buildings(decimal height = 3m) =>
        new(0, [new("house", "House", [new("base", "Base", -1m, null), new("upper", "Upper", height, "base")])]);

    private static MeasuredElement Wall =>
        new("wall", "Wall 1", MeasuredElementKind.MasonryWall, "house", "base", "upper", 5m, .23m, null, 1, 1.89m, "Fixture A");

    [Fact]
    public void FamilySuggestionsUseParentWorkDescriptionsAndCompatibleUnits()
    {
        var slab = new ProjectSpecification("m30", "M30", "M30 grade", "m³", "Fixture", "Concrete", ["RCC for slabs"]);
        Assert.True(FamilySpecificationCatalogue.IsRelated("slabs", slab));
        Assert.False(FamilySpecificationCatalogue.IsRelated("masonry", slab));
        Assert.False(FamilySpecificationCatalogue.IsRelated("slabs", slab with { Unit = "litre" }));
        Assert.True(FamilySpecificationCatalogue.IsCompatible("slabs", "m³"));
    }

    [Fact]
    public void BimCrosswalkUsesSourceItemAndKeepsSteelRolesDistinct()
    {
        var rebar = new ProjectSpecification("bar", "11.32", "Reinforcement", "kg", "WORKS3.pdf · p. 60", "Steel", []);
        var formwork = new ProjectSpecification("form", "11.54", "Aluminium formwork", "m2", "WORKS3.pdf · p. 70", "Steel", []);
        Assert.Equal("Reinforcement", BimSorCrosswalk.Find(rebar)?.Activity);
        Assert.Equal("Aluminium formwork", BimSorCrosswalk.Find(formwork)?.Activity);
        Assert.Null(BimSorCrosswalk.Find(formwork with { Source = "Custom office catalogue" }));
        Assert.True(FamilySpecificationCatalogue.IsRelated("foundations", formwork));
        Assert.False(FamilySpecificationCatalogue.IsRelated("fabrication", formwork));
        var anomaly = new ProjectSpecification("brick", "6.4", "Foundation masonry", "m2", "WORKS3.pdf · p. 3", "Masonry", []);
        Assert.Contains("area unit", BimSorCrosswalk.Find(anomaly)?.Review);
        Assert.Equal("m2", anomaly.Unit);
    }

    [Fact]
    public void BimCatalogueUpgradePreservesExistingAssignments()
    {
        var families = new[] { new ElementFamily("slabs", "Slabs", "Structure") };
        var current = new ElementCatalogue(1, "esti-elements", 1, "Fixture", "Apache-2.0", families);
        var target = current with { Version = 2, Families = [.. families, new("roofing", "Roofs", "Envelope")] };
        var setup = new ElementSetup(current.Id, 1, [new("slabs", true, "m20")])
            { SpecificationOverrides = [new("slabs", "house", "upper", "m30")] };
        var upgraded = setup.Upgrade(current, target);
        Assert.Equal(2, upgraded.CatalogueVersion);
        Assert.Equal(setup.Families, upgraded.Families);
        Assert.Equal(setup.SpecificationOverrides, upgraded.SpecificationOverrides);
        Assert.Throws<InvalidOperationException>(() => setup.Upgrade(current, target with { Families = [target.Families[1]] }));
    }

    [Fact]
    public void SlabShortlistPersistsAndLevelsCanUseDifferentGrades()
    {
        var family = new FamilySelection("slabs", true, "m20")
            { AllowedSpecificationSourceIds = ["m20", "m30"] };
        var setup = new ElementSetup("fixture", 1, [family])
            { SpecificationOverrides = [new("slabs", "house", "upper", "m30")] };
        var slab = new MeasuredElement("slab", "RCC slab", MeasuredElementKind.RectangularSlab,
            "house", "base", null, 5m, 4m, .15m, 2, 0, "Synthetic slab plan");
        ProjectSpecification Concrete(string id, string code, string rate) =>
            new(id, code, $"RCC {code}", "m³", "Fixture", "Concrete", [])
            {
                CatalogueWork = new(id, 1, $"RCC {code}", "m³", "Fixture", "1", "Test", "Test", "")
                    { Code = code, Currency = "INR", Rate = rate }
            };
        var temp = Directory.CreateTempSubdirectory("esti-slab-spec-");
        try
        {
            var path = Path.Combine(temp.FullName, "slab.esti");
            var store = new SqliteProjectWorkbook();
            store.Create(path, new("SLAB", "Synthetic slab", "", "")
                { Profile = new() { BuildingSetup = Buildings(), ElementSetup = setup,
                    MeasuredElements = [slab, slab with { Id = "upper-slab", BaseLevelId = "upper" }],
                    Specifications = [Concrete("m20", "M20", "100"), Concrete("m30", "M30", "150")] } });
            var owner = store.Open(path);
            var profile = owner.Details.Profile;
            var saved = Assert.Single(profile.ElementSetup!.Families);
            Assert.Equal(new[] { "m20", "m30" }, saved.AllowedSpecificationSourceIds);
            Assert.False(saved.AllowsSpecification("unrelated"));
            var storedSlab = profile.MeasuredElements![0];
            var lower = MeasuredElementQuantities.Calculate(storedSlab, profile.BuildingSetup, profile.ElementSetup);
            var upper = MeasuredElementQuantities.Calculate(storedSlab with { BaseLevelId = "upper" },
                profile.BuildingSetup, profile.ElementSetup);
            Assert.Equal("slab:slab-concrete", lower.ActivityId);
            Assert.Equal(6m, lower.Net);
            Assert.Equal(new EffectiveFamilySpecification("m20", SpecificationScope.Project), lower.Specification);
            Assert.Equal(new EffectiveFamilySpecification("m30", SpecificationScope.Level), upper.Specification);
            Assert.Null(profile.SpecificationsFrozenAt);
            Assert.True(ElementEstimateDraft.HasMeasuredScope(profile));
            Assert.False(ElementEstimateDraft.HasMeasuredScope(profile with { ElementSetup = setup with { Families = [] } }));
            var estimate = store.CreateEstimateFromElements(path, owner, new("Building estimate", EstimateType.Detailed, ""));
            var draft = store.ReadDraft(path, owner.Id, estimate.Id);
            Assert.Collection(draft.Items,
                item =>
                {
                    Assert.Equal(("House", "Base", "m20"), (item.Package, item.Chapter, item.ResourceId));
                    Assert.Equal("slab", item.Template);
                    var row = Assert.Single(item.Rows);
                    Assert.Equal(("2", "5", "4", "0.15"), (row.Count, row.A, row.B, row.C));
                    Assert.Contains("Specification scope Project", item.Rows[0].Notes);
                },
                item =>
                {
                    Assert.Equal(("House", "Upper", "m30"), (item.Package, item.Chapter, item.ResourceId));
                    Assert.Contains("Specification scope Level", item.Rows[0].Notes);
                });
            Assert.Equal(1500m, EstimatePricing.Calculate(draft, store.OpenReadOnly(path).Resources).Total);
            var changed = ElementEstimateDraft.Build(owner, [new("slab:slab-concrete", null, null, "Approved specification")
                { SpecificationSourceId = "m30" }]);
            Assert.Equal("m30", Assert.Single(changed.Resources).Id);
            Assert.Contains("Activity specification override M30", changed.Items[0].Rows[0].Notes);
            Assert.Equal(1800m, EstimatePricing.Calculate(new(0, changed.Items), changed.Resources).Total);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    [Fact]
    public void ElementTypeAndInstanceOverrideLevelSpecification()
    {
        var type = new MeasuredElementType("type", "Wall type", MeasuredElementKind.MasonryWall, .23m, null, null)
            { SpecificationOverride = new("type-spec") };
        var setup = new ElementSetup("fixture", 1, [new("masonry", true, "project-spec")])
            { SpecificationOverrides = [new("masonry", "house", "base", "level-spec")] };
        var wall = Wall with { TypeId = type.Id };
        Assert.Equal(new EffectiveFamilySpecification("type-spec", SpecificationScope.ElementType),
            MeasuredElementQuantities.Calculate(wall, Buildings(), setup, [type]).Specification);
        Assert.Equal(new EffectiveFamilySpecification(null, SpecificationScope.ElementInstance),
            MeasuredElementQuantities.Calculate(wall with { SpecificationOverride = new(null) }, Buildings(), setup, [type]).Specification);
        Assert.Equal(new EffectiveFamilySpecification("level-spec", SpecificationScope.Level),
            MeasuredElementQuantities.Calculate(wall, Buildings(), setup, [type with { SpecificationOverride = null }]).Specification);
    }

    [Fact]
    public void WallUsesCurrentLevelHeightAndMatchesGoldenFixture()
    {
        var config = new ElementSetup("fixture", 1, [new("masonry", true, "manual-source")]);
        var first = MeasuredElementQuantities.Calculate(Wall, Buildings(), config);
        Assert.Equal(3.45m, first.Gross);
        Assert.Equal(.4347m, first.Deductions);
        Assert.Equal(3.0153m, first.Net);
        Assert.Equal("manual-source", first.Specification?.SourceId);
        Assert.Equal("Fixture A", first.MeasurementSource);
        Assert.Contains(first.Steps, step => step.Id == "height" && step.Value == 3m);
        var revised = MeasuredElementQuantities.Calculate(Wall, Buildings(4m), config);
        Assert.Equal(first.ActivityId, revised.ActivityId);
        Assert.Equal(4.1653m, revised.Net);
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Wall with { OpeningArea = 15.01m }, Buildings(), config));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Wall, Buildings(0), config));
    }

    [Fact]
    public void ReviewedQuantityAndCompositeCoveragePreservePhysicalQuantity()
    {
        var work = new WorkDefinition("fixture", 1, "Wall", "m³", "Fixture", "1", "Test", "Test", "")
            { Rate = "100", Currency = "INR", Code = "W1" };
        var spec = new ProjectSpecification("wall-spec", "W1", "Wall", "m³", "Fixture", "Wall", []) { CatalogueWork = work };
        var wall = Wall with { Finishes = [new(WallFace.A, FinishLayer.Plaster, FinishAreaBasis.DeductAllMeasuredOpenings, "finish", "Fixture")] };
        var profile = new ProjectProfile { BuildingSetup = Buildings(), Specifications = [spec], MeasuredElements = [wall],
            ElementSetup = new("fixture", 1, [new("masonry", true, spec.SourceId)]) };
        var owner = new Project("P", new ProjectDetails("P", "Fixture", "", "") { Profile = profile }, 1);
        const string geometry = "wall:wall-masonry";
        const string finish = "wall:finish:A:Plaster";
        var generated = ElementEstimateDraft.Build(owner,
            [new(geometry, 2.5m, null, "Agreement clause 1"), new(finish, null, geometry, "Included by clause 1")]);
        var estimate = EstimatePricing.Calculate(new DraftEstimate(0, generated.Items), generated.Resources);
        Assert.Equal(250m, estimate.Total);
        Assert.Equal(13.11m, estimate.Lines[1].Quantity);
        Assert.Equal(0m, estimate.Lines[1].Amount);
        Assert.Contains("Geometric quantity 3.0153", Assert.Single(generated.Items[0].Rows).Notes);
        Assert.Throws<ArgumentException>(() => ElementEstimateDraft.Build(owner,
            [new(geometry, null, finish, "Clause"), new(finish, null, geometry, "Clause")]));
        var incomplete = EstimatePricing.Calculate(new DraftEstimate(0, generated.Items), []);
        Assert.Null(incomplete.Lines[1].Amount);
        Assert.False(incomplete.CanApprove);
    }

    [Fact]
    public void DrawingRevisionBlocksNewElementDraftUntilRelinked()
    {
        var root = Directory.CreateTempSubdirectory("esti-direct-drawing-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var file = Path.Combine(root.FullName, "fixture.dxf");
            File.WriteAllText(file, "0\nSECTION\n2\nENTITIES\n0\nLINE\n10\n0\n20\n0\n11\n5\n21\n0\n0\nENDSEC\n0\nEOF\n");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Fixture", "", ""));
            var drawing = workbook.AddDrawing(path, owner.Id, "A1", "Fixture", file);
            var evidence = new DrawingEvidence(drawing.Id, drawing.Hash, 0, "Length", "m", 1, [new(0, 0), new(5, 0)]);
            var wall = Wall with { LengthEvidence = evidence };
            var profile = owner.Details.Profile with { BuildingSetup = Buildings(), MeasuredElements = [wall],
                ElementSetup = new("fixture", 1, [new("masonry", true, null)]) };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var details = new EstimateDetails("Linked estimate", EstimateType.Detailed, "");
            var estimate = workbook.CreateEstimateFromElements(path, saved, details);
            Assert.Equal(drawing.Id, Assert.Single(workbook.ReadDraft(path, saved.Id, estimate.Id).Items).SourceDrawing!.DrawingId);
            File.WriteAllText(file, File.ReadAllText(file).Replace("11\n5", "11\n6", StringComparison.Ordinal));
            workbook.AddDrawing(path, owner.Id, "A1", "New fixture", file);
            Assert.Throws<InvalidOperationException>(() => workbook.CreateEstimateFromElements(path, saved, details));
            Assert.Single(workbook.OpenReadOnly(path).Estimates);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void RoomFinishDraftUsesNetAreaAndDoesNotDuplicateSurface()
    {
        var finish = new RoomFinish("room", "Room 1", "house", "base", RoomFinishSurface.Floor, 15m, 1m, "fixture", "Room schedule");
        var profile = new ProjectProfile { BuildingSetup = Buildings(), RoomFinishes = [finish],
            ElementSetup = new("fixture", 1, [new("finishes", true, null)]) };
        var details = new ProjectDetails("P", "Fixture", "", "") { Profile = profile };
        var draft = ElementEstimateDraft.Build(new Project("P", details.Validated(), 1));
        Assert.Equal(14m, MeasurementCalculator.Calculate(Assert.Single(draft.Items)).Net);
        Assert.Throws<ArgumentException>(() => RoomFinish.Validate([finish, finish with { Id = "duplicate" }], Buildings()));
    }

    [Fact]
    public void RoomFinishLayersAreBilledSeparatelyOverTheSameNetArea()
    {
        var finish = new RoomFinish("room", "Room 1", "house", "base", RoomFinishSurface.Floor, 15m, 1m, "tile", "Room schedule")
            { Layers = [new("screed", "Screed", "bed"), new("wp", "Waterproofing", "seal")] };
        var profile = new ProjectProfile { BuildingSetup = Buildings(), RoomFinishes = [finish],
            ElementSetup = new("fixture", 1, [new("finishes", true, null)]) };
        var details = new ProjectDetails("P", "Fixture", "", "") { Profile = profile };
        var draft = ElementEstimateDraft.Build(new Project("P", details.Validated(), 1));
        Assert.Equal(3, draft.Items.Length);
        Assert.All(draft.Items, item => Assert.Equal(14m, MeasurementCalculator.Calculate(item).Net));
        Assert.Equal(3, draft.Items.Select(item => item.ElementActivityId).Distinct().Count());
        Assert.Throws<ArgumentException>(() => RoomFinish.Validate(
            [finish with { Layers = [new("a", "Screed", "bed"), new("b", "screed ", "bed")] }], Buildings()));
        Assert.Throws<ArgumentException>(() => RoomFinish.Validate([finish with { Layers = [new("a", "Screed", "")] }], Buildings()));
    }

    [Fact]
    public void RevealsCoverJambsAndHeadAndTheSillOnlyOnRequest()
    {
        var door = new WallOpening("D1", "Door", 1m, 0m, .9m, 2.1m, "Fixture opening");
        var finish = new WallFinish(WallFace.A, FinishLayer.Plaster, FinishAreaBasis.GrossFace, "finish", "Fixture")
            { RevealDepthMetres = .23m };
        var wall = Wall with { OpeningArea = 0, WallOpenings = [door], Finishes = [finish] };
        decimal Reveals(MeasuredElement host) => Assert.Single(WallFinishQuantities.Calculate(host,
            MeasuredElementQuantities.Calculate(host, Buildings(), null))).Reveals;
        Assert.Equal(1.173m, Reveals(wall));
        Assert.Equal(1.38m, Reveals(wall with { Finishes = [finish with { RevealsIncludeSill = true }] }));
        Assert.Throws<ArgumentException>(() => WallFinishQuantities.Validate(wall with { Finishes = [finish with { RevealDepthMetres = .3m }] }));
        Assert.Throws<ArgumentException>(() => WallFinishQuantities.Validate(wall with { WallOpenings = null }));
    }
    [Fact]
    public void WallFinishUsesItsOwnDeductionBasisAndRejectsDuplicateLayer()
    {
        var plaster = new WallFinish(WallFace.A, FinishLayer.Plaster, FinishAreaBasis.DeductAllMeasuredOpenings, "finish", "Fixture");
        var paint = new WallFinish(WallFace.B, FinishLayer.Paint, FinishAreaBasis.GrossFace, "paint", "Fixture");
        var wall = Wall with { Finishes = [plaster, paint] };
        var areas = WallFinishQuantities.Calculate(wall, MeasuredElementQuantities.Calculate(wall, Buildings(), null));
        Assert.Equal(13.11m, areas[0].Net);
        Assert.Equal(15m, areas[1].Net);
        Assert.Throws<ArgumentException>(() => WallFinishQuantities.Validate(wall with { Finishes = [plaster, plaster] }));
    }

    [Theory]
    [InlineData(MeasuredElementKind.StairWaist, "m³", "0.9")]
    [InlineData(MeasuredElementKind.FabricatedMember, "kg", "24")]
    [InlineData(MeasuredElementKind.GlazingPanel, "m²", "6")]
    [InlineData(MeasuredElementKind.AcpPanel, "m²", "6")]
    [InlineData(MeasuredElementKind.StairLanding, "m³", "0.9")]
    [InlineData(MeasuredElementKind.StairTreads, "m²", "6")]
    [InlineData(MeasuredElementKind.StairRisers, "m²", "6")]
    public void AdditionalElementKindsUseTheMeasuredBasis(MeasuredElementKind kind, string unit, string total)
    {
        var item = new MeasuredElement("item", "Fixture", kind, "house", "base", null, 3m, 1m,
            kind is MeasuredElementKind.StairWaist or MeasuredElementKind.StairLanding ? .15m : null, 2, 0, "Measured fixture")
            { ApprovedUnitMass = kind == MeasuredElementKind.FabricatedMember ? 4m : null };
        var result = MeasuredElementQuantities.Calculate(item, Buildings(), null);
        Assert.Equal(unit, result.Unit);
        Assert.Equal(decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), result.Net);
    }

    [Fact]
    public void MeasuredDraftPinsExactRatesAndDoesNotChangeWhenGeometryChanges()
    {
        var root = Directory.CreateTempSubdirectory("esti-element-draft-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var work = new WorkDefinition("fixture-rate", 1, "Masonry", "m³", "Fixture", "1", "Synthetic", "Test", "")
                { Rate = "100", Currency = "INR", Code = "F1" };
            var spec = new ProjectSpecification("masonry-ref", "F1", "Masonry", "m³", "Fixture", "Wall", []) { CatalogueWork = work };
            var setup = new ElementSetup("fixture", 1, [new("masonry", true, spec.SourceId)]);
            var profile = owner.Details.Profile with { BuildingSetup = Buildings(), ElementSetup = setup,
                MeasuredElements = [Wall], Specifications = [spec] };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var estimate = workbook.CreateEstimateFromElements(path, saved, new("Measured draft", EstimateType.Detailed, ""));
            var draft = workbook.ReadDraft(path, saved.Id, estimate.Id);
            var item = Assert.Single(draft.Items);
            Assert.Equal(work.Id, item.ResourceId);
            Assert.Contains("wall:wall-masonry", Assert.Single(item.Rows).Notes);
            Assert.Equal(3.0153m, MeasurementCalculator.Calculate(item).Net);
            Assert.Equal(work, Assert.Single(workbook.OpenReadOnly(path).Resources));
            var approval = workbook.Approve(path, saved.Id, estimate.Id, draft.Version, "Fixture approver");
            Assert.Equal(301.53m, approval.Pricing.Total);
            workbook.Save(path, saved with { Details = saved.Details with { Profile = profile with { BuildingSetup = Buildings(4m) } } });
            Assert.Equal(3.0153m, MeasurementCalculator.Calculate(Assert.Single(workbook.ReadDraft(path, saved.Id, estimate.Id).Items)).Net);
            Assert.Equal(301.53m, Assert.Single(workbook.ReadApprovals(path, saved.Id, estimate.Id)).Pricing.Total);
            Assert.Throws<InvalidOperationException>(() => workbook.CreateEstimateFromElements(path, saved, estimate.Details));
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void PositionedOpeningsReplaceAggregateAndRecalculateOneWallActivity()
    {
        var door = new WallOpening("D1", "Door", 1m, 0m, .9m, 2.1m, "Fixture opening");
        var wall = Wall with { OpeningArea = 0, WallOpenings = [door] };
        var result = MeasuredElementQuantities.Calculate(wall, Buildings(), null);
        Assert.Equal(3.0153m, result.Net);
        Assert.Equal(.4347m, result.Deductions);
        var touching = door with { Id = "D2", Mark = "Door two", OffsetMetres = 1.9m };
        Assert.Equal(.8694m, MeasuredElementQuantities.Calculate(wall with { WallOpenings = [door, touching] }, Buildings(), null).Deductions);
        var overlapping = touching with { OffsetMetres = 1.89m };
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(wall with
            { WallOpenings = [door, overlapping] }, Buildings(), null));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(wall, Buildings(2m), null));
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(wall with { OpeningArea = 1m }, Buildings(), null));
        var removed = MeasuredElementQuantities.Calculate(wall with { WallOpenings = [] }, Buildings(), null);
        Assert.Equal(result.ActivityId, removed.ActivityId);
        Assert.Equal(3.45m, removed.Net);
    }

    [Fact]
    public void WorkbookReopensWallOpeningScheduleAndRejectsDuplicateMarks()
    {
        var root = Directory.CreateTempSubdirectory("esti-wall-opening-");
        try
        {
            var path = Path.Combine(root.FullName, "opening.esti");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var door = new WallOpening("D1", "Door", 1m, 0m, .9m, 2.1m, "Fixture opening");
            var wall = Wall with { OpeningArea = 0, WallOpenings = [door] };
            var profile = owner.Details.Profile with { BuildingSetup = Buildings(), MeasuredElements = [wall] };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var stored = workbook.Open(path).Details.Profile;
            var reopened = Assert.Single(stored.MeasuredElements!);
            Assert.Equal(door, Assert.Single(reopened.WallOpenings!));
            Assert.Equal(3.0153m, MeasuredElementQuantities.Calculate(reopened, stored.BuildingSetup, null).Net);
            var duplicate = wall with { WallOpenings = [door, door with { Id = "D2" }] };
            Assert.Throws<ArgumentException>(() => workbook.Save(path, saved with { Details = saved.Details with
                { Profile = profile with { MeasuredElements = [duplicate] } } }));
            Assert.Equal(saved.Version, workbook.Open(path).Version);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void SavedStructuralTypeAppliesToMatchingMembersWithIndependentLengths()
    {
        var root = Directory.CreateTempSubdirectory("esti-structural-type-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var owner = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var type = new MeasuredElementType("T1", "Section A", MeasuredElementKind.RectangularBeam, .23m, .45m, null);
            var beam = new MeasuredElement("E1", "Beam A", type.Kind, "house", "base", null, 5m, type.Breadth, type.Depth, 1, 0,
                "Approved fixture") { TypeId = type.Id };
            var second = beam with { Id = "E2", Length = 3m, Count = 2 };
            var profile = owner.Details.Profile with
                { BuildingSetup = Buildings(), MeasuredElementTypes = [type], MeasuredElements = [beam, second] };
            var saved = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile } });
            var reopened = workbook.Open(path).Details.Profile;
            Assert.Equal(type, Assert.Single(reopened.MeasuredElementTypes!));
            var results = reopened.MeasuredElements!.Select(item => MeasuredElementQuantities.Calculate(item, reopened.BuildingSetup, null)).ToArray();
            Assert.Equal(.5175m, results[0].Net);
            Assert.Equal(.621m, results[1].Net);
            Assert.NotEqual(results[0].ActivityId, results[1].ActivityId);
            var column = beam with { Kind = MeasuredElementKind.RectangularColumn, Length = 3m, TypeId = null };
            Assert.Equal(.3105m, MeasuredElementQuantities.Calculate(column, reopened.BuildingSetup, null).Net);
            var mismatched = profile with { MeasuredElements = [beam with { BreadthOrThickness = .30m }] };
            Assert.Throws<ArgumentException>(() => workbook.Save(path, saved with { Details = saved.Details with { Profile = mismatched } }));
            Assert.Equal(saved.Version, workbook.Open(path).Version);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void RectangularFootingRoundTripsAsMeasuredInput()
    {
        var root = Directory.CreateTempSubdirectory("esti-measured-element-");
        try
        {
            var path = Path.Combine(root.FullName, "fixture.esti");
            var workbook = new SqliteProjectWorkbook();
            var legacy = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            Assert.Null(legacy.Details.Profile.MeasuredElements);
            var footing = new MeasuredElement("footing", "Pad", MeasuredElementKind.RectangularFooting,
                "house", "base", null, 2m, 1.5m, .4m, 3, 0, "Fixture B");
            workbook.Save(path, legacy with { Details = legacy.Details with
                { Profile = legacy.Details.Profile with { BuildingSetup = Buildings(), MeasuredElements = [footing] } } });
            var stored = workbook.Open(path).Details.Profile;
            Assert.Equal(footing, Assert.Single(stored.MeasuredElements!));
            var result = MeasuredElementQuantities.Calculate(footing, stored.BuildingSetup, stored.ElementSetup);
            Assert.Equal(3.6m, result.Net);
            Assert.Equal(0, result.Deductions);
            Assert.Equal("footing:footing-concrete", result.ActivityId);
            Assert.Empty(workbook.OpenReadOnly(path).Estimates);
        }
        finally { root.Delete(recursive: true); }
    }

    [Fact]
    public void CustomScopeMeasurementRoundTripsWithItsOwnFamilyAndSpecification()
    {
        var root = Directory.CreateTempSubdirectory("esti-custom-scope-");
        try
        {
            var path = Path.Combine(root.FullName, "scope.esti");
            var workbook = new SqliteProjectWorkbook();
            var project = workbook.Create(path, new ProjectDetails("P", "Synthetic project", "", ""));
            var custom = new CustomScopeItem("custom-item-screen", "Screen", MeasuredElementKind.AcpPanel);
            var setup = new ElementSetup("fixture", 1, [new(custom.Id, true, "screen-spec")]) { CustomItems = [custom] };
            var element = new MeasuredElement("panel", "Panel 1", custom.Geometry, "house", "base", null,
                3m, 2m, null, 2, 0, "Synthetic dimensions") { CustomScopeItemId = custom.Id };
            var profile = project.Details.Profile with { BuildingSetup = Buildings(), ElementSetup = setup, MeasuredElements = [element] };
            workbook.Save(path, project with { Details = project.Details with { Profile = profile } });
            var stored = workbook.Open(path).Details.Profile;
            Assert.Equal(custom, Assert.Single(stored.ElementSetup!.CustomItems!));
            var saved = Assert.Single(stored.MeasuredElements!);
            Assert.Equal(custom.Id, saved.FamilyId);
            var quantity = MeasuredElementQuantities.Calculate(saved, stored.BuildingSetup, stored.ElementSetup);
            Assert.Equal("panel:custom-area", quantity.ActivityId);
            Assert.Equal(12m, quantity.Net);
            Assert.Equal("screen-spec", quantity.Specification?.SourceId);
        }
        finally { root.Delete(recursive: true); }
    }

    [Theory]
    [InlineData(AreaPlane.LengthBreadth, "Length", "Breadth")]
    [InlineData(AreaPlane.LengthHeight, "Length", "Height")]
    [InlineData(AreaPlane.BreadthHeight, "Breadth", "Height")]
    public void AreaOrientationRecordsBothAxesAndSupportsSquareFootBilling(AreaPlane orientation, string first, string second)
    {
        var element = new MeasuredElement("wall", "Area wall", MeasuredElementKind.AreaWall,
            "house", "base", null, 2m, 3m, null, 1, 0, "Measured rectangular face") { AreaPlane = orientation };
        var quantity = MeasuredElementQuantities.Calculate(element, Buildings(), null);
        Assert.Equal(6m, quantity.Net);
        Assert.Equal(first, quantity.Steps[0].Name);
        Assert.Equal(second, quantity.Steps[1].Name);
        Assert.Equal(6m / .09290304m, MeasurementCalculator.ConvertQuantity(quantity.Net, quantity.Unit, "sqft"));
        var setup = new ElementSetup("fixture", 1, [new("masonry", true, null)]);
        var profile = new ProjectProfile { BuildingSetup = Buildings(), ElementSetup = setup, MeasuredElements = [element] };
        var project = new Project("fixture", new("P", "Demo", "", "") { Profile = profile }, 1);
        var draftItem = Assert.Single(ElementEstimateDraft.Build(project).Items);
        var draftRow = Assert.Single(draftItem.Rows);
        Assert.Equal(("1", "2", "3", ""), (draftRow.Count, draftRow.A, draftRow.B, draftRow.C));
        Assert.Equal(first, MeasurementTemplate.Find(draftItem.Template).Fields[0].Label.Replace("Width", "Breadth"));
        Assert.Equal(second, MeasurementTemplate.Find(draftItem.Template).Fields[1].Label.Replace("Width", "Breadth"));
        Assert.Equal(6m, MeasurementCalculator.Calculate(draftItem).Net);
        Assert.True(MeasurementCalculator.Compatible("cum", MeasurementTemplate.Find("volume")));
        Assert.False(MeasurementCalculator.Compatible("sqft", MeasurementTemplate.Find("volume")));
    }

    [Theory]
    [InlineData(MeasuredElementKind.FoundationExcavation, "pit:foundation-excavation", "m³", 3)]
    [InlineData(MeasuredElementKind.FoundationBlinding, "pit:foundation-blinding", "m³", 3)]
    [InlineData(MeasuredElementKind.EarthworkExcavation, "pit:earthwork-excavation", "m³", 3)]
    [InlineData(MeasuredElementKind.FoundationFormwork, "pit:foundation-formwork", "m²", 12)]
    [InlineData(MeasuredElementKind.FoundationBackfill, "pit:foundation-backfill", "m³", 3)]
    [InlineData(MeasuredElementKind.FoundationDisposal, "pit:foundation-disposal", "m³", 3)]
    [InlineData(MeasuredElementKind.AreaWall, "pit:wall-area", "m²", 12)]
    public void SeparatelyMeasuredActivitiesUseIndependentDimensionsAndExplicitSpecifications(
        MeasuredElementKind kind, string activityId, string unit, int quantity)
    {
        var element = new MeasuredElement("pit", "Foundation activity", kind,
            "house", "base", null, 3m, 2m, unit == "m²" ? null : .25m, 2, 0, "Independent measured detail");
        var configuration = new ElementSetup("fixture", 1, [new(element.FamilyId, true, "rcc")]);
        var result = MeasuredElementQuantities.Calculate(element, Buildings(), configuration);
        Assert.Equal(activityId, result.ActivityId);
        Assert.Equal(unit, result.Unit);
        Assert.Equal((decimal)quantity, result.Net);
        Assert.Null(result.Specification);
        Assert.Equal("rcc", configuration.ResolveSpecification(element.FamilyId, "house", "base").SourceId);
        var explicitResult = MeasuredElementQuantities.Calculate(element with { SpecificationOverride = new("chosen") },
            Buildings(), configuration);
        Assert.Equal(new EffectiveFamilySpecification("chosen", SpecificationScope.ElementInstance), explicitResult.Specification);
        Assert.Throws<ArgumentException>(() =>
            MeasuredElementQuantities.Calculate(element with { FootingThickness = 0 }, Buildings(), configuration));
    }
}
