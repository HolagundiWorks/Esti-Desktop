using Esti.Domain;
using Esti.Application;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ProjectWorkbookTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-tests-").FullName;
    private readonly SqliteProjectWorkbook workbook = new();

    private string WorkbookPath => Path.Combine(directory, "site.esti");
    private static ProjectDetails Details => new("P-001", "School extension", "Pune", "Client");

    [Fact]
    public void ProjectZoningRetainsAuthorityDraftsWhenTheSelectedAuthorityChanges()
    {
        var project = workbook.Create(WorkbookPath, Details);
        Assert.Equal(PlanningAuthority.Hospet, workbook.Open(WorkbookPath).Details.Profile.ZoningAuthority);
        var profile = project.Details.Profile with
        {
            ZoningAuthority = PlanningAuthority.Hampi,
            Zoning = new("Residential", 12, [new(HospetSide.North, 9)], null, false, null, null),
            HampiZoning = new(new Dictionary<string, string> { ["village"] = "Anegundi", ["plotArea"] = "123.45" }),
            BbmpZoning = new(new Dictionary<string, string> { ["corporation"] = "South", ["roadWidth"] = "9" }),
            BelagaviZoning = new(new Dictionary<string, string> { ["density"] = "Moderately populated" }),
            HubballiDharwadZoning = new(new Dictionary<string, string> { ["density"] = "Zone A" })
        };
        workbook.Save(WorkbookPath, project with { Details = project.Details with { Profile = profile } });
        var saved = workbook.Open(WorkbookPath);
        Assert.Equal(PlanningAuthority.Hampi, saved.Details.Profile.ZoningAuthority);
        var changed = saved.Details.Profile with { ZoningAuthority = PlanningAuthority.BBMP };
        workbook.Save(WorkbookPath, saved with { Details = saved.Details with { Profile = changed } });
        var reopened = workbook.Open(WorkbookPath).Details.Profile;
        Assert.Equal(PlanningAuthority.BBMP, reopened.ZoningAuthority);
        Assert.Equal(12m, reopened.Zoning!.BuildingHeight);
        Assert.Equal("Anegundi", reopened.HampiZoning!.Values["village"]);
        Assert.Equal("123.45", reopened.HampiZoning.Values["plotArea"]);
        Assert.Equal("South", reopened.BbmpZoning!.Values["corporation"]);
        Assert.Equal("Moderately populated", reopened.BelagaviZoning!.Values["density"]);
        Assert.Equal("Zone A", reopened.HubballiDharwadZoning!.Values["density"]);
    }

    [Fact]
    public void ProjectSurveyAndZoningRoundTripWithoutChangingOtherDetails()
    {
        var project = workbook.Create(WorkbookPath, Details);
        Assert.Equal(new ProjectProperty(), workbook.Open(WorkbookPath).Details.Profile.Property);
        var property = new ProjectProperty
        {
            Title = " Site title ", ClientNameOnAadhaar = " Test Client ", PlotNumber = "001-A",
            AssessmentNumber = "0005", AreaOrLocality = "Test locality", SurveyNumber = "100/2",
            PidNumber = "00001", Ward = "07", Khata = "K-1", CheckBandiNorth = "Survey boundary",
            SiteArea = 295m, Depth = 20m, Width = 12m, AverageDepth = 24m, AverageWidth = 13m, DepthRunsEastWest = true
        };
        var zoning = new ProjectZoningSettings("Residential · multi-family", 12m,
            [new(HospetSide.North, 9m) { Name = " Test Main Road " }, new(HospetSide.East, 9m)], HospetSide.North,
            false, 4m, 1m);
        var profile = project.Details.Profile with { SiteAddress = "Survey address", Property = property, Zoning = zoning };
        workbook.Save(WorkbookPath, project with { Details = project.Details with { Profile = profile } });

        var saved = workbook.Open(WorkbookPath).Details;
        Assert.Equal(Details.Name, saved.Name);
        Assert.Equal("Survey address", saved.Profile.SiteAddress);
        Assert.Equal(property.Validated(), saved.Profile.Property);
        Assert.Equal(295m, saved.Profile.Property.AreaForRegulation());
        Assert.Equal((13m, 24m), saved.Profile.Property.SurveyAxes());
        Assert.Equal(HospetSide.North, saved.Profile.Zoning!.PrimaryFront);
        Assert.Equal("Test Main Road", saved.Profile.Zoning.Roads[0].Name);
        Assert.Equal(4m, saved.Profile.Zoning.ParkingBasis);
    }

    [Fact]
    public void AppearanceDefaultsToSystemAndPersistsIndependentlyOfRecentProjects()
    {
        var path = Path.Combine(directory, "preferences.sqlite");
        var preferences = new SqliteProjectHistory(path);
        Assert.Equal(SqliteProjectHistory.Appearance.System, preferences.ReadAppearance());
        preferences.SetAppearance(SqliteProjectHistory.Appearance.Dark);
        preferences.SetRememberProjects(false);
        var reopened = new SqliteProjectHistory(path);
        Assert.Equal(SqliteProjectHistory.Appearance.Dark, reopened.ReadAppearance());
        Assert.False(reopened.RememberProjects);
        reopened.SetAppearance(SqliteProjectHistory.Appearance.Light);
        Assert.Equal(SqliteProjectHistory.Appearance.Light, preferences.ReadAppearance());
        reopened.SetAppearance(SqliteProjectHistory.Appearance.System);
        Assert.Equal(SqliteProjectHistory.Appearance.System, preferences.ReadAppearance());
        Assert.Equal(SqliteProjectHistory.Density.Compact, preferences.ReadDensity());
        reopened.SetDensity(SqliteProjectHistory.Density.Standard);
        Assert.Equal(SqliteProjectHistory.Density.Standard, preferences.ReadDensity());
        foreach (var theme in new[] { SqliteProjectHistory.Appearance.White, SqliteProjectHistory.Appearance.Gray90 })
        {
            reopened.SetAppearance(theme);
            Assert.Equal(theme, preferences.ReadAppearance());
        }
        reopened.SetDensity(SqliteProjectHistory.Density.Comfortable);
        Assert.Equal(SqliteProjectHistory.Density.Comfortable, preferences.ReadDensity());
        Assert.Equal(SqliteProjectHistory.Appearance.Gray90, preferences.ReadAppearance());
    }

    [Fact]
    public void EntityNumberingIsScopedConcurrentAndUsesAnnualProjectSeries()
    {
        var path = Path.Combine(directory, "numbering.sqlite");
        var registry = new EntityNumbering(path);
        var year = new DateOnly(2026, 12, 4);
        var projectNumber = registry.Reserve(NumberedEntity.Project, year);
        Assert.Equal("PRJ-2026-0001", projectNumber);
        var project = workbook.Create(WorkbookPath, Details with { Number = projectNumber });
        registry.RecordCommitted(NumberedEntity.Project, projectNumber, project.Id);
        Assert.Equal(projectNumber, workbook.Open(WorkbookPath).Details.Number);
        Assert.Equal("PRJ-2026-0002", registry.Reserve(NumberedEntity.Project, year));
        Assert.Equal("PRJ-2027-0001", registry.Reserve(NumberedEntity.Project, year.AddYears(1)));
        var allocations = Enumerable.Range(0, 12).AsParallel()
            .Select(_ => new EntityNumbering(path).Reserve(NumberedEntity.Client, year)).ToArray();
        Assert.Equal(12, allocations.Distinct().Count());
        Assert.Contains("CLT-00001", allocations);
        Assert.Equal("CLT-00013", registry.Reserve(NumberedEntity.Client, year.AddYears(1)));
        Assert.Equal("CTR-00001", registry.Reserve(NumberedEntity.Contractor, year));
        Assert.Equal("CTR-00001", registry.Reserve(NumberedEntity.Contractor, year, "synthetic-project"));
    }

    [Fact]
    public void CreatesOpensAndUpdatesAWorkbook()
    {
        var created = workbook.Create(WorkbookPath, Details with { Name = " School extension " });
        Assert.Equal(Details, created.Details);
        Assert.Equal(created, new SqliteProjectWorkbook().Open(WorkbookPath));

        var updated = workbook.Save(WorkbookPath, created with { Details = Details with { Client = "New client" } });
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal(created.Version + 1, updated.Version);
        Assert.Equal(updated, new SqliteProjectWorkbook().Open(WorkbookPath));
    }

    [Fact]
    public void RecoveryCopiesCommittedDataAndKeepsCheckpointOnFailure()
    {
        var created = workbook.Create(WorkbookPath, Details);
        var recoveryDirectory = Path.Combine(directory, "recovery");
        var recovery = new ProjectRecovery(workbook, recoveryDirectory);
        var snapshot = recovery.Capture(WorkbookPath, created.Id);
        Assert.Equal(created, workbook.Open(snapshot));

        var updated = workbook.Save(WorkbookPath, created with { Details = Details with { Client = "Updated client" } });
        Assert.Equal(snapshot, recovery.Capture(WorkbookPath, created.Id));
        Assert.Equal(updated, workbook.Open(snapshot));

        Assert.Throws<SqliteException>(() => recovery.Capture(Path.Combine(directory, "missing.esti"), created.Id));
        Assert.Equal(updated, workbook.Open(snapshot));
        Assert.Single(Directory.GetFiles(recoveryDirectory));
    }

    [Fact]
    public void NamedDatumAndNumberedLevelsRoundTripWithLintelHeights()
    {
        var references = new ProjectDatumLevels(ProjectDatumReference.Road, 99.4m, 100m, 100.6m);
        var levels = new BuildingLevels("main", "Main", [
            new("lower", "LVL -1", -3m, null) { LevelNumber = -1 },
            new("ground", "LVL 0", 0m, null) { LevelNumber = 0 },
            new("first", "LVL 1", 3.3m, null) { LevelNumber = 1, LintelHeight = 2.2m }
        ]);
        var setup = new BuildingSetup(references.Datum, [levels]) { DatumLevels = references, DefaultLintelHeight = 2.1m };
        workbook.Create(WorkbookPath, Details with { Profile = Details.Profile with { BuildingSetup = setup } });
        var stored = Assert.IsType<BuildingSetup>(workbook.Open(WorkbookPath).Details.Profile.BuildingSetup);
        Assert.Equal(references, stored.DatumLevels);
        Assert.Equal(2.1m, stored.DefaultLintelHeight);
        var storedLevels = Assert.Single(stored.Buildings);
        Assert.Equal(2.2m, storedLevels.Levels[2].LintelHeight);
        var elevations = storedLevels.Resolve(stored.Datum);
        Assert.Equal(97m, elevations["lower"]);
        Assert.Equal(100m, elevations["ground"]);
        Assert.Equal(103.3m, elevations["first"]);
        var relocated = references with { Reference = ProjectDatumReference.Plinth };
        Assert.Equal(100.6m, storedLevels.Resolve(relocated.Datum)["ground"]);
        Assert.Throws<ArgumentException>(() => (stored with { Datum = 99m }).Validated());
        var wrongSide = storedLevels with { Levels = [storedLevels.Levels[0] with { ElevationOrOffset = 3m }, .. storedLevels.Levels.Skip(1)] };
        Assert.Throws<ArgumentException>(() => wrongSide.Resolve(stored.Datum));
        var skipped = storedLevels with { Levels = [.. storedLevels.Levels.Take(2), storedLevels.Levels[2] with { LevelNumber = 2 }] };
        Assert.Throws<ArgumentException>(() => skipped.Resolve(stored.Datum));
    }

    [Fact]
    public void FloorGenerationStartsAtPlinthAndKeepsDatumSeparateWhenNeeded()
    {
        var levels = BuildingLevels.GenerateFromPlinth(.6m, 2.1m, [(3m, 2.2m), (3.5m, 2.3m)], [(2.8m, 2m)]);
        Assert.Equal(new[] { -2.2m, 0m, .6m, 3.6m, 7.1m }, levels.Select(level => level.Offset));
        Assert.Equal(new[] { -1, 0, 1, 2, 3 }, levels.Select(level => level.Number));
        Assert.True(levels[1].IsDatumMarker);
        Assert.Equal(2.3m, levels[4].LintelHeight);
        Assert.False(Assert.Single(BuildingLevels.GenerateFromPlinth(0, 2.1m, [], [])).IsDatumMarker);
        Assert.Throws<ArgumentException>(() => BuildingLevels.GenerateFromPlinth(0, null, [(0m, null)], []));
    }

    [Fact]
    public void BuildingSetupRoundTripsAndDatumEditsResolveDependentLevels()
    {
        var legacy = workbook.Create(WorkbookPath, Details);
        Assert.Null(workbook.Open(WorkbookPath).Details.Profile.BuildingSetup);
        var building = new BuildingLevels("building", "Main", [
            new("basement", "Basement", -3m, null), new("ground", "Ground", 3m, "basement"),
            new("upper", "Upper", 3.25m, "ground")
        ]);
        var setup = new BuildingSetup(100m, [building]);
        var saved = workbook.Save(WorkbookPath, legacy with { Details = Details with
            { Profile = Details.Profile with { BuildingSetup = setup } } });
        var reopened = workbook.Open(WorkbookPath);
        Assert.Equal(saved.Version, reopened.Version);
        var stored = Assert.IsType<BuildingSetup>(reopened.Details.Profile.BuildingSetup);
        Assert.Equal(103.25m, Assert.Single(stored.Buildings).Resolve(stored.Datum)["upper"]);
        Assert.Equal(104.25m, Assert.Single(stored.Buildings).Resolve(stored.Datum + 1)["upper"]);
        var invalid = building with { Levels = [new("loop", "Loop", 0m, "loop")] };
        Assert.Throws<ArgumentException>(() => workbook.Save(WorkbookPath, reopened with { Details = Details with
            { Profile = Details.Profile with { BuildingSetup = setup with { Buildings = [invalid] } } } }));
        Assert.Equal(saved.Version, workbook.Open(WorkbookPath).Version);
    }

    [Fact]
    public void ElementSetupKeepsSpecificationWhenFamilyIsDisabled()
    {
        var legacy = workbook.Create(WorkbookPath, Details);
        var specification = new ProjectSpecification("source", "S1", "Synthetic masonry", "m³", "Fixture", "Masonry", []);
        var setup = new ElementSetup("fixture-catalogue", 1, [new("masonry", true, specification.SourceId)]);
        var settings = Details with { Profile = Details.Profile with { ElementSetup = setup, Specifications = [specification] } };
        var saved = workbook.Save(WorkbookPath, legacy with { Details = settings });
        var reopened = workbook.Open(WorkbookPath);
        var stored = Assert.IsType<ElementSetup>(reopened.Details.Profile.ElementSetup);
        Assert.True(Assert.Single(stored.Families).Enabled);
        Assert.Equal(Assert.Single(reopened.Details.Profile.Specifications!).SourceId,
            Assert.Single(stored.Families).SpecificationSourceId);
        var disabled = stored with { Families = [Assert.Single(stored.Families) with { Enabled = false }] };
        var updated = workbook.Save(WorkbookPath, saved with { Details = settings with
            { Profile = settings.Profile with { ElementSetup = disabled } } });
        var persisted = Assert.IsType<ElementSetup>(workbook.Open(WorkbookPath).Details.Profile.ElementSetup);
        Assert.False(Assert.Single(persisted.Families).Enabled);
        Assert.Equal(specification.SourceId, Assert.Single(persisted.Families).SpecificationSourceId);
        Assert.Empty(workbook.OpenReadOnly(WorkbookPath).Estimates);
        Assert.Equal(saved.Version + 1, updated.Version);
    }

    [Fact]
    public void SpecificationOverridesPersistPrecedenceClearAndReset()
    {
        var legacy = workbook.Create(WorkbookPath, Details);
        var buildings = new BuildingSetup(0m, [
            new("main", "Main", [new("ground", "Ground", 0m, null), new("upper", "Upper", 3m, "ground")]),
            new("annex", "Annex", [new("ground", "Ground", 0m, null)])
        ]);
        var setup = new ElementSetup("fixture", 1, [new("masonry", true, "p")])
        {
            SpecificationOverrides = [new("masonry", "main", null, "b"), new("masonry", "main", "upper", null)]
        };
        var profile = Details.Profile with { BuildingSetup = buildings, ElementSetup = setup };
        workbook.Save(WorkbookPath, legacy with { Details = Details with { Profile = profile } });
        var owner = workbook.Open(WorkbookPath);
        var stored = Assert.IsType<ElementSetup>(owner.Details.Profile.ElementSetup);
        Assert.Equal(new EffectiveFamilySpecification("p", SpecificationScope.Project), stored.ResolveSpecification("masonry", "annex", "ground"));
        Assert.Equal(new EffectiveFamilySpecification("b", SpecificationScope.Building), stored.ResolveSpecification("masonry", "main", "ground"));
        Assert.Equal(new EffectiveFamilySpecification(null, SpecificationScope.Level), stored.ResolveSpecification("masonry", "main", "upper"));

        var reset = stored with { SpecificationOverrides = [stored.SpecificationOverrides![0]] };
        workbook.Save(WorkbookPath, owner with { Details = owner.Details with { Profile = profile with { ElementSetup = reset } } });
        Assert.Equal(new EffectiveFamilySpecification("b", SpecificationScope.Building),
            workbook.Open(WorkbookPath).Details.Profile.ElementSetup!.ResolveSpecification("masonry", "main", "upper"));

        Assert.Throws<ArgumentException>(() => (stored with
            { SpecificationOverrides = [new("masonry", "annex", "upper", "x")] }).Validated(buildings));
        Assert.Throws<ArgumentException>(() => (stored with
            { SpecificationOverrides = [new("masonry", "main", null, "x"), new("masonry", "main", null, null)] }).Validated(buildings));
    }

    [Fact]
    public void ElementCatalogueReaderValidatesVersionAndRejectsUnknownFields()
    {
        var path = Path.Combine(directory, "elements.json");
        const string json = """
            {"schemaVersion":1,"id":"fixture","version":2,"source":"Test","licence":"Apache-2.0",
             "families":[{"id":"masonry","name":"Masonry","group":"Structure"}]}
            """;
        File.WriteAllText(path, json);
        Assert.Equal(2, ElementCatalogueReader.Read(path).Version);
        File.WriteAllText(path, json.Replace("\"schemaVersion\":1", "\"schemaVersion\":2"));
        Assert.Throws<ArgumentException>(() => ElementCatalogueReader.Read(path));
        File.WriteAllText(path, json.Replace("\"source\":\"Test\"", "\"script\":\"test\""));
        Assert.Throws<System.Text.Json.JsonException>(() => ElementCatalogueReader.Read(path));
    }

    [Fact]
    public void RejectsSavingAStaleCopy()
    {
        var created = workbook.Create(WorkbookPath, Details);
        var stale = new SqliteProjectWorkbook().Open(WorkbookPath);
        var updated = workbook.Save(WorkbookPath, created with { Details = Details with { Client = "Updated" } });

        Assert.Throws<InvalidOperationException>(() => workbook.Save(WorkbookPath, stale));
        Assert.Equal(updated, workbook.Open(WorkbookPath));
    }

    [Fact]
    public void RejectsAnExistingPathWithoutChangingItsContents()
    {
        File.WriteAllText(WorkbookPath, "existing file");

        Assert.Throws<IOException>(() => workbook.Create(WorkbookPath, Details));
        Assert.Equal("existing file", File.ReadAllText(WorkbookPath));
    }

    [Fact]
    public void RejectsAnEmptyProjectNameBeforeCreatingAFile()
    {
        Assert.Throws<ArgumentException>(() => workbook.Create(WorkbookPath, Details with { Name = " " }));
        Assert.False(File.Exists(WorkbookPath));
    }

    [Fact]
    public void RejectsAnUnsupportedSchemaOnOpenAndSave()
    {
        var project = workbook.Create(WorkbookPath, Details);
        ExecuteSql("PRAGMA user_version = 12;");

        Assert.Throws<InvalidDataException>(() => workbook.Open(WorkbookPath));
        Assert.Throws<InvalidDataException>(() => workbook.Save(WorkbookPath, project));
    }

    [Fact]
    public void RejectsAnUnrelatedSqliteDatabase()
    {
        ExecuteSql("CREATE TABLE example (value TEXT);");

        Assert.Throws<InvalidDataException>(() => workbook.Open(WorkbookPath));
    }

    [Theory]
    [InlineData("UPDATE project_profile SET payload = 'null'")]
    [InlineData("UPDATE project_profile SET payload = '{\"SiteAddress\": 5}'")]
    public void DamagedStoredPayloadsAreReportedAsDamagedProjects(string damage)
    {
        workbook.Create(WorkbookPath, Details);
        ExecuteSql(damage);
        var error = Assert.Throws<InvalidDataException>(() => workbook.Open(WorkbookPath));
        Assert.Contains("profile", error.Message);
    }

    [Fact]
    public void DamagedDraftPayloadIsReportedAsDamaged()
    {
        var project = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath, project.Id, new("Works", EstimateType.Detailed, ""));
        var draft = workbook.ReadDraft(WorkbookPath, project.Id, estimate.Id);
        ExecuteSql("UPDATE estimate_draft SET payload = 'null'");
        Assert.Throws<InvalidDataException>(() => workbook.Approve(WorkbookPath, project.Id, estimate.Id, draft.Version, "Checker"));
    }

    [Fact]
    public void ExtendedPartySnapshotsRoundTrip()
    {
        var office = new OfficeDirectory(Path.Combine(directory, "office.json"));
        var logo = Path.Combine(directory, "logo.png");
        File.WriteAllBytes(logo, [0x89, 0x50, 0x4E, 0x47]);
        var company = new OfficeContact("Synthetic Office", Address: "1 Test Road") with
            { LegalName = "Synthetic Office LLP", Gstin = "29ABCDE1234F1Z5", Pan = "ABCDE1234F", Logo = office.ImportLogo(logo) };
        var contractor = new OfficeContact("Synthetic Builders") with
            { RegistrationClass = "Class I", RegisteredWith = "Synthetic PWD", RegistrationValidUntil = "2027-03-31" };
        var profile = new ProjectProfile(Company: company.Name, CompanyAddress: company.Address, Engineer: "A. Engineer")
        {
            Contractor = contractor.Name, CompanyDirectoryDetails = office.Snapshot(company),
            ContractorDirectoryDetails = office.Snapshot(contractor),
            PreparedByDetails = new ProjectPerson("A. Engineer", "Executive Engineer", "Civil", "REG-1", "BE")
        };
        Assert.Equal("png", profile.CompanyDirectoryDetails!.LogoFormat);
        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(logo)), profile.CompanyDirectoryDetails.LogoData);

        var created = workbook.Create(WorkbookPath, Details with { Profile = profile });
        var reopened = new SqliteProjectWorkbook().Open(WorkbookPath);
        Assert.Equal(created, reopened);
        Assert.Equal("29ABCDE1234F1Z5", reopened.Details.Profile.CompanyDirectoryDetails!.Gstin);
        Assert.Equal("2027-03-31", reopened.Details.Profile.ContractorDirectoryDetails!.RegistrationValidUntil);
        Assert.Equal("Civil", reopened.Details.Profile.PreparedByDetails!.Discipline);
        Assert.Null(reopened.Details.Profile.CheckedByDetails);
    }

    [Fact]
    public void ProfilesWithoutExtendedSnapshotFieldsStillOpen()
    {
        workbook.Create(WorkbookPath, Details);
        ExecuteSql("""
            UPDATE project_profile SET payload = '{"SiteAddress":"","Scope":"","ClientAddress":"","ClientContact":"","ClientReference":"","Company":"Office","CompanyAddress":"","Engineer":"","Designation":"","Registration":"","CheckedBy":"","SanctionReference":"","RateBasis":"","Contractor":"Builder","ClientDirectoryDetails":null,"ContractorDirectoryDetails":{"Address":"A","Contact":"C","Email":"","Phone":"","Reference":"","Registration":"R"}}'
            """);
        var profile = workbook.Open(WorkbookPath).Details.Profile;
        Assert.Null(profile.CompanyDirectoryDetails);
        Assert.Equal("R", profile.ContractorDirectoryDetails!.Registration);
        Assert.Equal("", profile.ContractorDirectoryDetails.Gstin);
        Assert.Equal("", profile.ContractorDirectoryDetails.LogoData);
    }

    [Fact]
    public void UpgradesProfileWorkbookBeforeWritingAnAgreement()
    {
        var saved = workbook.Create(WorkbookPath, Details with { Profile = new(Engineer: "Engineer") });
        ExecuteSql("DROP TABLE agreement_schedule; PRAGMA user_version = 7;");
        Assert.Empty(workbook.ReadAgreements(WorkbookPath, saved.Id));
        Assert.Equal(7L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal("Engineer", workbook.Open(WorkbookPath).Details.Profile.Engineer);
        Assert.Equal(11L, ExecuteSql("PRAGMA user_version;"));
        Assert.Single(Directory.GetFiles(directory, "site.schema7.*.estibak"));
        var agreement = new AgreementSchedule("Contractor", RateCard.BundledVersion, 0, []);
        Assert.Equal(1L, workbook.SaveAgreement(WorkbookPath, saved.Id, agreement, false).Revision);
    }

    [Fact]
    public void SaveDoesNotRecreateAMissingWorkbook()
    {
        var created = workbook.Create(WorkbookPath, Details);
        File.Delete(WorkbookPath);

        Assert.Throws<SqliteException>(() => workbook.Save(WorkbookPath, created));
        Assert.False(File.Exists(WorkbookPath));
    }

    [Fact]
    public void OpensVersionOneAndPreservesItsContentsInAnAutomaticBackup()
    {
        var created = workbook.Create(WorkbookPath, Details);
        ExecuteSql("DROP TABLE estimate_draft; DROP TABLE resource_snapshot; DROP TABLE estimate; PRAGMA user_version = 1;");

        Assert.Equal(created, workbook.Open(WorkbookPath));
        Assert.Equal(11L, ExecuteSql("PRAGMA user_version;"));
        Assert.Empty(workbook.ListEstimates(WorkbookPath, created.Id));
        var backup = Assert.Single(Directory.GetFiles(directory, "site.schema1.*.estibak"));
        Assert.Equal(1L, ExecuteSql("PRAGMA user_version;", backup));
        Assert.Equal(created.Id, ExecuteSql("SELECT id FROM project;", backup));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM sqlite_schema WHERE name = 'estimate';", backup));
        workbook.Open(WorkbookPath);
        Assert.Single(Directory.GetFiles(directory, "*.estibak"));
    }

    [Fact]
    public void CreatesAndEditsIndependentEstimatesAndRejectsStaleEdits()
    {
        var project = workbook.Create(WorkbookPath, Details);
        var civil = workbook.CreateEstimate(WorkbookPath, project.Id,
            new EstimateDetails(" Civil works ", EstimateType.Civil, "Tender scope"));
        var electrical = workbook.CreateEstimate(WorkbookPath, project.Id,
            new EstimateDetails("Electrical services", EstimateType.Services, ""));

        var updated = workbook.SaveEstimate(WorkbookPath, civil with { Details = civil.Details with { Purpose = "Budget" } });
        Assert.Equal(civil.Version + 1, updated.Version);
        Assert.Throws<InvalidOperationException>(() => workbook.SaveEstimate(WorkbookPath, civil));
        Assert.Equal(new[] { updated, electrical }, new SqliteProjectWorkbook().ListEstimates(WorkbookPath, project.Id));
        Assert.Equal(project, workbook.Open(WorkbookPath));
    }

    [Fact]
    public void CopiesSavedEstimatesIntoAnIndependentRestoredWorkbook()
    {
        var project = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath, project.Id,
            new EstimateDetails("Interior", EstimateType.Interior, ""));
        var backupPath = Path.Combine(directory, "site.estibak");
        var restoredPath = Path.Combine(directory, "restored.esti");

        workbook.CopySnapshot(WorkbookPath, backupPath);
        workbook.SaveEstimate(WorkbookPath, estimate with { Details = estimate.Details with { Name = "Modified" } });
        workbook.CopySnapshot(backupPath, restoredPath);

        Assert.Equal(project, workbook.Open(restoredPath));
        Assert.Equal(estimate, Assert.Single(workbook.ListEstimates(restoredPath, project.Id)));
        Assert.Throws<IOException>(() => workbook.CopySnapshot(WorkbookPath, restoredPath));
        Assert.Equal(estimate, Assert.Single(workbook.ListEstimates(restoredPath, project.Id)));
    }

    [Fact]
    public void FailedSnapshotLeavesNoDestinationOrTemporaryFile()
    {
        File.WriteAllText(WorkbookPath, "existing file");
        var backupPath = Path.Combine(directory, "site.estibak");

        Assert.Throws<SqliteException>(() => workbook.CopySnapshot(WorkbookPath, backupPath));
        Assert.Equal(WorkbookPath, Assert.Single(Directory.GetFiles(directory)));
    }

    [Fact]
    public void SaveAsCreatesIndependentIdentityAndKeepsDraftDetailsInCopy()
    {
        var original = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath, original.Id,
            new EstimateDetails("Civil", EstimateType.Civil, ""));
        var copyPath = Path.Combine(directory, "copy.esti");
        workbook.Duplicate(WorkbookPath, copyPath, original with { Details = Details with { Name = "Alternative" } });
        var copy = workbook.Open(copyPath);
        Assert.NotEqual(original.Id, copy.Id);
        Assert.Equal("Alternative", copy.Details.Name);
        var copiedEstimate = Assert.Single(workbook.ListEstimates(copyPath, copy.Id));
        workbook.SaveEstimate(copyPath, copiedEstimate with { Details = copiedEstimate.Details with { Name = "Revised" } });
        Assert.Equal(original, workbook.Open(WorkbookPath));
        Assert.Equal(estimate, Assert.Single(workbook.ListEstimates(WorkbookPath, original.Id)));
        Assert.Throws<IOException>(() => workbook.Duplicate(WorkbookPath, copyPath, original));
        workbook.Save(WorkbookPath, original);
        var stalePath = Path.Combine(directory, "stale.esti");
        Assert.Throws<InvalidOperationException>(() => workbook.Duplicate(WorkbookPath, stalePath, original));
        Assert.False(File.Exists(stalePath));
    }

    [Fact]
    public void HistorySurvivesRestartRelocationArchiveAndPreferenceChanges()
    {
        var database = Path.Combine(directory, "preferences.sqlite");
        var history = new SqliteProjectHistory(database);
        var secondSession = new SqliteProjectHistory(database);
        var project = workbook.Create(WorkbookPath, Details);
        var first = new RecentProject(WorkbookPath, project.Id, project.Details.Name);
        var second = new RecentProject(Path.Combine(directory, "another.esti"), "other", "Other");
        history.Record(first);
        secondSession.Record(second);
        Assert.Equal(new[] { second, first }, history.ReadRecent());
        var moved = first with { Path = Path.Combine(directory, "moved.esti") };
        history.Record(moved, first.Path);
        Assert.Equal(new[] { moved, second }, secondSession.ReadRecent());
        history.Archive(moved.Path);
        Assert.Equal(second, Assert.Single(secondSession.ReadRecent()));
        Assert.Equal(project, workbook.Open(WorkbookPath));
        history.SetRememberProjects(false);
        secondSession.Record(first);
        Assert.False(secondSession.RememberProjects);
        Assert.Empty(history.ReadRecent());
        secondSession.SetRememberProjects(true);
        history.Record(first);
        Assert.Equal(first, Assert.Single(secondSession.ReadRecent()));
    }

    [Fact]
    public void ReadOnlyOpenLeavesLegacyWorkbookByteIdentical()
    {
        var project = workbook.Create(WorkbookPath, Details);
        ExecuteSql("DROP TABLE estimate_draft; DROP TABLE resource_snapshot; DROP TABLE estimate; PRAGMA user_version=1;");
        var original = File.ReadAllBytes(WorkbookPath);
        var view = workbook.OpenReadOnly(WorkbookPath);
        Assert.Equal(project, view.Project);
        Assert.Empty(view.Estimates);
        Assert.Equal(original, File.ReadAllBytes(WorkbookPath));
        Assert.Empty(Directory.GetFiles(directory, "*.estibak"));
    }

    [Fact]
    public void ReadersSeeCommittedDataAndWriterCanRetryAfterLockRelease()
    {
        var project = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath, project.Id, new EstimateDetails("Civil", EstimateType.Civil, ""));
        using var lockHolder = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = WorkbookPath, Pooling = false }.ToString());
        lockHolder.Open();
        using var transaction = lockHolder.BeginTransaction();
        using var edit = lockHolder.CreateCommand();
        edit.Transaction = transaction;
        edit.CommandText = "UPDATE project SET name='Uncommitted'";
        edit.ExecuteNonQuery();
        var view = workbook.OpenReadOnly(WorkbookPath);
        Assert.Equal(project, view.Project);
        Assert.Equal(estimate, Assert.Single(view.Estimates));
        Assert.Equal(5, Assert.Throws<SqliteException>(() => workbook.Save(WorkbookPath, project)).SqliteErrorCode);
        transaction.Rollback();
        Assert.Equal(project.Version + 1, workbook.Save(WorkbookPath, project).Version);
    }

    [Fact]
    public void FailedMigrationRollsBackAndItsBackupCanBeRestored()
    {
        var project = workbook.Create(WorkbookPath, Details);
        ExecuteSql("DROP TABLE estimate_draft; DROP TABLE resource_snapshot; DROP TABLE estimate; CREATE VIEW estimate AS SELECT id FROM project; PRAGMA user_version=1;");
        Assert.Throws<SqliteException>(() => workbook.Open(WorkbookPath));
        Assert.Equal(1L, ExecuteSql("PRAGMA user_version;"));
        var backup = Assert.Single(Directory.GetFiles(directory, "*.estibak"));
        var restored = Path.Combine(directory, "recovered.esti");
        workbook.CopySnapshot(backup, restored);
        Assert.Equal(project, workbook.OpenReadOnly(restored).Project);
        Assert.Equal(1L, ExecuteSql("PRAGMA user_version;", restored));
    }

    [Fact]
    public void LibraryRevisionsPreserveProjectSnapshotsAfterLibraryRemoval()
    {
        var libraryPath = Path.Combine(directory, "resources.sqlite");
        var library = new SqliteResourceLibrary(libraryPath);
        var project = workbook.Create(WorkbookPath, Details);
        var initial = library.Publish(new WorkDefinition("", 0, "Floor finish", "m²", "Custom",
            "2026", "Synthetic", "Test fixture", ""));
        workbook.PinResource(WorkbookPath, project.Id, initial);
        workbook.PinResource(WorkbookPath, project.Id, initial);
        var revised = library.Publish(initial with { Name = "Stone finish" });
        Assert.Equal(initial.Id, revised.Id);
        Assert.Equal(2L, revised.Version);
        Assert.Throws<InvalidOperationException>(() => library.Publish(initial));
        Assert.Contains(initial, library.List());
        Assert.Contains(revised, library.List());
        File.Delete(libraryPath);
        Assert.Equal(initial, Assert.Single(workbook.OpenReadOnly(WorkbookPath).Resources));
        var copy = Path.Combine(directory, "copy.esti");
        workbook.Duplicate(WorkbookPath, copy, project);
        Assert.Equal(initial, Assert.Single(workbook.OpenReadOnly(copy).Resources));
    }

    [Fact]
    public void SavesDirectoryPartyDetailsWithTheProjectProfile()
    {
        var client = new ProjectPartyDetails(" Client address ", "Client contact", "client@example.test", "555-0100", "CLIENT", "");
        var contractor = new ProjectPartyDetails("Contractor address", "Contractor contact", "contractor@example.test",
            "555-0101", "CONTRACTOR", "REG-1");
        var legacy = workbook.Create(WorkbookPath, Details);
        Assert.Null(workbook.OpenReadOnly(WorkbookPath).Project.Details.Profile.ClientDirectoryDetails);
        var updated = legacy.Details.Profile with
        {
            Contractor = "Synthetic contractor", ClientAddress = client.Address, ClientContact = client.Contact,
            ClientDirectoryDetails = client, ContractorDirectoryDetails = contractor
        };
        workbook.Save(WorkbookPath, legacy with { Details = legacy.Details with { Profile = updated } });
        var reopened = workbook.OpenReadOnly(WorkbookPath).Project.Details.Profile;
        Assert.Equal(client.Trimmed(), reopened.ClientDirectoryDetails);
        Assert.Equal(contractor, reopened.ContractorDirectoryDetails);
        Assert.Equal("Client address", reopened.ClientAddress);
    }

    [Fact]
    public void SchemaTwoOpensReadOnlyThenUpgradesWithBackup()
    {
        var project = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath, project.Id, new EstimateDetails("Civil", EstimateType.Civil, ""));
        ExecuteSql("DROP TABLE resource_snapshot; PRAGMA user_version=2;");
        Assert.Empty(workbook.OpenReadOnly(WorkbookPath).Resources);
        Assert.Equal(2L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(project, workbook.Open(WorkbookPath));
        Assert.Equal(estimate, Assert.Single(workbook.OpenReadOnly(WorkbookPath).Estimates));
        Assert.Equal(11L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(2L, ExecuteSql("PRAGMA user_version;", Assert.Single(Directory.GetFiles(directory, "*.estibak"))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void EveryLegacySchemaOpensReadOnlyAndBacksUpBeforeUpgrade(int schema)
    {
        var project = workbook.Create(WorkbookPath, Details);
        var estimate = schema >= 2 ? workbook.CreateEstimate(WorkbookPath, project.Id,
            new EstimateDetails("Legacy fixture", EstimateType.Detailed, "")) : null;
        var resource = new WorkDefinition("fixture", 1, "Legacy material", "m", "Fixture", "1", "Synthetic", "Test", "");
        if (schema >= 3) workbook.PinResource(WorkbookPath, project.Id, resource);
        ExecuteSql("DROP TABLE ra_bill;");
        if (schema < 8) ExecuteSql("DROP TABLE agreement_schedule;");
        if (schema < 7) ExecuteSql("DROP TABLE project_profile;");
        if (schema < 6) ExecuteSql("DROP TABLE draft_policy; DROP TABLE draft_revision; DROP TABLE approved_estimate; DROP TABLE drawing;");
        if (schema < 5) ExecuteSql("DROP TABLE estimate_draft;");
        if (schema < 3) ExecuteSql("DROP TABLE resource_snapshot;");
        if (schema == 3)
            foreach (var column in new[] { "code", "currency", "rate", "originalRate", "originalUnit" })
                ExecuteSql($"ALTER TABLE resource_snapshot DROP COLUMN {column};");
        if (schema < 2) ExecuteSql("DROP TABLE estimate;");
        ExecuteSql($"PRAGMA user_version={schema};");

        var before = File.ReadAllBytes(WorkbookPath);
        Assert.Equal(project, workbook.OpenReadOnly(WorkbookPath).Project);
        Assert.Equal(before, File.ReadAllBytes(WorkbookPath));
        Assert.Equal(project, workbook.Open(WorkbookPath));
        Assert.Equal(11L, ExecuteSql("PRAGMA user_version;"));
        var backup = Assert.Single(Directory.GetFiles(directory, "*.estibak"));
        Assert.Equal((long)schema, ExecuteSql("PRAGMA user_version;", backup));
        Assert.Equal(project, workbook.OpenReadOnly(backup).Project);
        var upgraded = workbook.OpenReadOnly(WorkbookPath);
        if (estimate is null) Assert.Empty(upgraded.Estimates);
        else Assert.Equal(estimate, Assert.Single(upgraded.Estimates));
        if (schema < 3) Assert.Empty(upgraded.Resources);
        else Assert.Equal(resource, Assert.Single(upgraded.Resources));
    }

    [Fact]
    public void ExistingProjectUpgradesAndIssuedReportRetainsItsPartiesAndMeasurements()
    {
        var created = workbook.Create(WorkbookPath, Details);
        var estimate = workbook.CreateEstimate(WorkbookPath,created.Id,new("Site works",EstimateType.Civil,"Detailed estimate"));
        ExecuteSql("DROP TABLE project_profile; PRAGMA user_version=6;");
        Assert.Equal(created,workbook.OpenReadOnly(WorkbookPath).Project);
        Assert.Equal(created,workbook.Open(WorkbookPath));
        Assert.Single(Directory.GetFiles(directory,"*.schema6.*.estibak"));
        var profile = new ProjectProfile(SiteAddress:" Example site ",Company:"Studio A",Engineer:"Engineer A",
            Designation:"Civil engineer", ClientReference:"REQ-01", RateBasis:"00-Default");
        var saved = workbook.Save(WorkbookPath,created with { Details=Details with { Profile=profile } });
        Assert.Equal("Example site",workbook.Open(WorkbookPath).Details.Profile.SiteAddress);
        var draft = workbook.ReadDraft(WorkbookPath,created.Id,estimate.Id);
        var item = new DraftItem("scope","Civil","Earthwork","Surface excavation","floor",null,null,
            [new("gross","Site",false,"1","12","3","","",""),new("opening","Opening",true,"1","2","1","","","")])
        { Pricing = new(70,"Synthetic schedule fixture",1,[],[]) };
        draft = workbook.SaveDraft(WorkbookPath,created.Id,estimate.Id,draft with { Items=[item] });
        var issue = workbook.Approve(WorkbookPath,created.Id,estimate.Id,draft.Version,"Reviewer");
        workbook.Save(WorkbookPath,saved with { Details=saved.Details with { Profile=profile with { Engineer="Engineer B" } } });
        var reopened = Assert.Single(workbook.ReadApprovals(WorkbookPath,created.Id,estimate.Id));
        Assert.Equal("Engineer A",reopened.Project.Details.Profile.Engineer);
        Assert.Equal(2380m,issue.Pricing.Total);
        var report = Path.Combine(directory,"estimate.json");
        EstimateExport.Write(report,"Fixture","APPROVED",reopened.Pricing,true,
            new(reopened.Project.Details,reopened.Estimate,reopened.Draft,reopened.ApprovedBy));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(report));
        Assert.Equal("Engineer A",json.RootElement.GetProperty("cover").GetProperty("Prepared by").GetString());
        Assert.Equal("2380.00",json.RootElement.GetProperty("total").GetString());
        Assert.Equal("-2",json.RootElement.GetProperty("measurements").GetProperty("Rows")[1][8].GetString());
    }

    private object? ExecuteSql(string sql, string? path = null)
    {
        var settings = new SqliteConnectionStringBuilder { DataSource = path ?? WorkbookPath, Pooling = false };
        using var connection = new SqliteConnection(settings.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
