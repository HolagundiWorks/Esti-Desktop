using System.Globalization;
using Esti.Domain;

namespace Esti.Infrastructure.Tests;

/// <summary>
/// Builds a synthetic demonstration set with every input filled: office records, contractor rate lists, a project with
/// property, levels, measured elements, finishes and estimates, an approval, a tender with bids, an agreement and a bill.
/// All names, numbers and rates are invented.
/// </summary>
internal static class DemoData
{
    // A 1 x 1 pixel PNG, so logo fields are filled without shipping artwork.
    private const string Pixel = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    private static readonly string LongText = string.Join(" ", Enumerable.Repeat(
        "Supply, fix, cure and protect complete as directed, including all leads and lifts.", 24));
    private const string Unicode = "ಕನ್ನಡ · हिन्दी · M²/m³ · 12 mm Ø · ₹ 1,00,000 · “quoted” & <tagged> 'O''Brien'";

    public sealed record Result(string Project, string Office, string Rates, string Tender, string[] Bids);

    public static Result Build(string folder)
    {
        var data = Path.Combine(folder, "Data");
        Directory.CreateDirectory(data);
        var logo = Path.Combine(folder, "logo.png");
        File.WriteAllBytes(logo, Convert.FromBase64String(Pixel));

        // Office records: company, two engineers, a client and two contractors, every field filled.
        var office = new OfficeDirectory(Path.Combine(data, "office.json"));
        var stored = office.ImportLogo(logo);
        OfficeContact Contact(string id, string number, string name, string pan) => new(name, "Asha Demo",
            "demo@example.com", "+91 00000 00000", "No. 1, Sample Road, Demo Nagar, Hospet 583201", "REF-" + number,
            "REG/2026/" + number)
        {
            Id = id, Number = number, LegalName = name + " Private Limited", Branch = "Head office",
            Designation = "Managing partner", Website = "www.example.com", Gstin = $"29{pan}1Z5", Pan = pan,
            RegistrationClass = "Class I", RegisteredWith = "Demo Works Department", RegistrationValidUntil = "2028-03-31",
            Logo = stored
        };
        var company = Contact("company", "OFF-00001", "Demo Consulting Engineers", "ABCDE1234F");
        var client = Contact("client-1", "CLT-00001", "Demo Client Trust with a deliberately long registered name for wrapping", "BCDEF2345G");
        var builder = Contact("builder-1", "CTR-00001", "Demo Builders", "CDEFG3456H");
        var second = Contact("builder-2", "CTR-00002", "Second Demo Constructions " + Unicode, "DEFGH4567J");
        var engineers = new[]
        {
            new OfficeEngineer("Ravi Demo", "Principal engineer", "Structural", "KA/ENG/0001", "M.Tech (Structures)"),
            new OfficeEngineer("Meena Demo", "Quantity surveyor", "Estimating", "KA/QS/0002", "B.E. (Civil)")
        };
        office.Save(new OfficeProfile(company, [], [client], [builder, second]).WithEngineers(engineers));

        // Contractor rate lists with three versions, including a zero rate, paise and a very large rate.
        var rates = new ContractorRateStore(Path.Combine(data, "contractor-rates.json"));
        foreach (var contractor in new[] { builder, second })
        {
            var lines = Enumerable.Range(1, 60).Select(number => new ContractorRateLine($"D.{number}",
                number == 1 ? LongText : $"Demo work item {number}", new[] { "m²", "m³", "m", "kg", "each", "LS" }[number % 6],
                number == 2 ? 0m : number == 3 ? 99999999.99m : 100.25m * number)).ToArray();
            rates.Publish(contractor.Id, "Opening list", lines, 0);
            rates.Publish(contractor.Id, "Quarterly revision " + Unicode,
                lines.Select(line => line with { Rate = line.Rate > 1_000_000 ? line.Rate : decimal.Round(line.Rate * 1.05m, 2) }).ToArray(), 1);
            rates.Publish(contractor.Id, "Negotiated", lines.Take(40).ToArray(), 2);
        }

        var workbook = new SqliteProjectWorkbook();
        var path = Path.Combine(folder, "Demo project (all inputs).esti");
        var property = new ProjectProperty
        {
            Title = "Demo site title", ClientNameOnAadhaar = "Demo Client", PlotNumber = "12/A", AssessmentNumber = "ASM-000123",
            AreaOrLocality = "Demo Nagar", SurveyNumber = "Sy. 45/2", PidNumber = "PID-000-111-222", Ward = "Ward 7",
            Khata = "A Khata 555", SiteArea = 1200.5m, Depth = 40m, Width = 30m, AverageDepth = 39.75m, AverageWidth = 30.2m,
            DepthRunsEastWest = true, CheckBandiNorth = "12 m road", CheckBandiEast = "Plot 13",
            CheckBandiSouth = "Drain", CheckBandiWest = "Plot 11"
        };
        var levels = new BuildingLevels("main", "Main block",
        [
            new("basement", "Basement", -3m, null) { LevelNumber = -1, LintelHeight = 2.1m },
            new("ground", "Ground floor", 0m, null) { LevelNumber = 0, LintelHeight = 2.1m },
            new("first", "First floor", 3.2m, null) { LevelNumber = 1, LintelHeight = 2.1m },
            new("terrace", "Terrace", 6.4m, null) { LevelNumber = 2, LintelHeight = 1m }
        ]);
        var annex = new BuildingLevels("annex", "Annex " + Unicode,
            [new("annex-ground", "Ground floor", 0m, null) { LevelNumber = 0, LintelHeight = 2.1m },
             new("annex-roof", "Roof", 3m, null) { LevelNumber = 1, LintelHeight = 1m }]);
        var setup = new BuildingSetup(100m, [levels, annex])
        {
            DatumLevels = new(ProjectDatumReference.NaturalGround, 100m, 99.4m, 100.6m), DefaultLintelHeight = 2.1m
        };

        var families = new[] { "earthworks", "foundations", "rcc-vertical", "rcc-horizontal", "slabs", "stairs", "fabrication", "masonry", "commercial-envelope" };
        ProjectSpecification Specification(string id, string name, string unit) => new(id, id, name, unit, "Synthetic demo", "Works", ["Demo parent heading"]);
        var specifications = new[] { Specification("D.1", "Excavation", "m³"), Specification("D.2", "Plaster", "m²"),
            Specification("D.3", "Masonry and concrete", "m³"), Specification("D.4", "Steel", "kg"), Specification("D.5", "Skirting", "m") };
        const string Custom = "custom-item-demo";
        var elementSetup = new ElementSetup("esti-elements", 2, [.. families.Select(id => new FamilySelection(id, true,
                id switch { "earthworks" => "D.1", "commercial-envelope" => "D.2", "fabrication" => "D.4", _ => "D.3" })),
            new FamilySelection(Custom, true, "D.2")])
        {
            CustomItems = [new CustomScopeItem(Custom, "Demo custom panelling", MeasuredElementKind.AcpPanel)],
            SpecificationOverrides = [new FamilySpecificationOverride("masonry", "main", "first", "D.3"),
                new FamilySpecificationOverride("masonry", "annex", null, "D.3")]
        };
        var bars = new ReinforcementSet("Demo drawing S-101 rev B",
        [
            new("bar-1", "A1", "Fe 500D", 16m, "00", 3.5m, 8, 1.58m) { ApprovedSegmentsMetres = [3m, 0.6m], ApprovedLengthAdjustmentMetres = -0.1m },
            new("bar-2", "S1", "Fe 500D", 8m, "51", 1.2m, 21, 0.395m) { ApprovedSpacingZones = [new(1m, 0.1m), new(2m, 0.2m)] }
        ]);
        var openings = new WallOpening[]
        {
            new("o1", "D1", 0.6m, 0m, 1.0m, 2.1m, "Door schedule") { TypeId = "door-type" },
            new("o2", "W1", 2.4m, 0.9m, 1.5m, 1.2m, "Window schedule")
        };
        MeasuredElement Element(string id, MeasuredElementKind kind, decimal length, decimal breadth, decimal? depth,
            string? top = null, int count = 2) => new(id, $"Demo {kind}", kind, "main", "ground", top, length, breadth, depth,
            count, 0m, "Demo drawing A-201");
        var elements = Enum.GetValues<MeasuredElementKind>().Select(kind => kind switch
        {
            MeasuredElementKind.MasonryWall => Element("wall", kind, 6m, 0.23m, null, "first", 1) with
            {
                TypeId = "wall-type", WallOpenings = openings,
                Finishes = [new(WallFace.A, Enum.GetValues<FinishLayer>()[0], FinishAreaBasis.DeductAllMeasuredOpenings, "D.2", "Finish schedule")
                    { RevealDepthMetres = 0.2m, RevealsIncludeSill = true }]
            },
            MeasuredElementKind.FabricatedMember => Element("member", kind, 4.5m, 0m, null) with { ApprovedUnitMass = 12.5m },
            MeasuredElementKind.RectangularColumn => Element("column", kind, 3.2m, 0.3m, 0.45m) with { Reinforcement = bars },
            MeasuredElementKind.RectangularBeam => Element("beam", kind, 5m, 0.23m, 0.45m) with
                { SteelAllowance = new(120m, "Preliminary allowance from the demo brief") },
            MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel or MeasuredElementKind.StairTreads
                or MeasuredElementKind.StairRisers or MeasuredElementKind.FoundationFormwork or MeasuredElementKind.AreaWall =>
                Element(kind.ToString(), kind, 3m, 1.2m, null) with { AreaPlane = Enum.GetValues<AreaPlane>()[0],
                    SpecificationOverride = new("D.2") },
            _ => Element(kind.ToString(), kind, 2.5m, 1.8m, 0.4m) with
            {
                SpecificationOverride = MeasuredElement.RequiresActivitySpecification(kind) ? new("D.1") : null
            }
        }).Append(Element("custom", MeasuredElementKind.AcpPanel, 2m, 1m, null) with { CustomScopeItemId = Custom, AreaPlane = Enum.GetValues<AreaPlane>()[0] })
            .ToArray();
        var rooms = new[]
        {
            new RoomFinish("room-1", "Hall " + Unicode, "main", "ground", RoomFinishSurface.Floor, 42.5m, 1.25m, "D.2", "Room schedule")
                { Layers = [new("l1", "Screed", "D.2"), new("l2", "Waterproofing", "D.2")] },
            new RoomFinish("room-2", "Hall", "main", "ground", RoomFinishSurface.Ceiling, 42.5m, 0m, "D.2", "Room schedule")
        };

        var profile = new ProjectProfile("No. 12/A, Demo Nagar, Hospet", LongText, client.Address, client.Contact, "CL-REF-9",
            company.Name, company.Address, engineers[0].Name, engineers[0].Designation, engineers[0].Registration,
            engineers[1].Name, "SAN/2026/0042", "Demo schedule of rates 2026-Q4")
        {
            Contractor = builder.Name, Property = property, BuildingSetup = setup, ZoningAuthority = PlanningAuthority.Hospet,
            Zoning = new ProjectZoningSettings("Residential", 9.75m,
                [new(HospetSide.North, 12m, HospetRoadLine.ByWidth, 6.5m) { Name = "Demo main road" }], HospetSide.North, false, 4m, 2m),
            ClientDirectoryDetails = office.Snapshot(client), ContractorDirectoryDetails = office.Snapshot(builder),
            CompanyDirectoryDetails = office.Snapshot(company), PreparedByDetails = engineers[0].Snapshot(),
            CheckedByDetails = engineers[1].Snapshot(), AdoptedStandards = [IsMaterialStandards.All[0].Number],
            Transmittals =
            [
                new("tr-1", 1, "2026-12-01", "Sent", client.Name, client.Contact, "Courier", "For approval", "Drawings and estimate", LongText,
                    [new("A-201", "Floor plans", "B", 3), new("EST-1", "Detailed estimate", "1", 2)])
                    { AcknowledgedBy = client.Contact, AcknowledgedDate = "2026-12-03" },
                new("tr-2", 2, "2026-12-10", "Received", builder.Name, engineers[0].Name, "Email", "For record", "Method statement", Unicode,
                    [new("MS-1", "Method statement", "0", 1)])
            ],
            ElementSetup = elementSetup, Specifications = specifications, MeasuredElements = elements, RoomFinishes = rooms,
            MeasuredElementTypes = [new("wall-type", "230 mm brick wall", MeasuredElementKind.MasonryWall, 0.23m, null, null)],
            WallOpeningTypes = [new("door-type", "Flush door 1000 x 2100", 1.0m, 2.1m)]
        };
        var project = workbook.Create(path, new ProjectDetails("DEMO-0001", "Demo project with every input filled",
            "Hospet, Karnataka", client.Name));
        project = workbook.Save(path, project with { Details = project.Details with { Profile = profile } });

        // Pinned rates: one per unit, with a very small and a very large rate.
        WorkDefinition Pin(string id, string name, string unit, string rate) =>
            new(id, 1, name, unit, "Works", "Demo 2026", "Synthetic demo", "Synthetic", "") { Currency = "INR", Rate = rate, Code = id };
        WorkDefinition[] pinned =
        [
            Pin("D.1", "Earthwork excavation in ordinary soil", "m³", "260"),
            Pin("D.2", "Cement plaster 12 mm in CM 1:4", "m²", "320.50"),
            Pin("D.3", "Brick masonry in CM 1:6", "m³", "7250"),
            Pin("D.4", "Reinforcement steel Fe 500D", "kg", "82.75"),
            Pin("D.5", "Skirting " + Unicode, "m", "0.01"),
            Pin("D.6", "Flush door shutter", "each", "99999999.99"),
            Pin("D.7", "Site clearance", "LS", "150000")
        ];
        workbook.PinResources(path, project.Id, pinned);

        var estimate = workbook.CreateEstimate(path, project.Id,
            new("Demo tender works", EstimateType.Tender, "Every measurement template and input"));
        var draft = workbook.ReadDraft(path, project.Id, estimate.Id);
        var items = MeasurementTemplate.All.Select((template, index) =>
        {
            var resource = template.Unit switch
            {
                "m³" => pinned[index % 2 == 0 ? 0 : 2], "m²" => pinned[1], "kg" => pinned[3], "m" => pinned[4],
                "each" => pinned[5], _ => pinned[6]
            };
            string Value(int field, string value) => field < template.Fields.Length ? value : "";
            var lump = template.Key == "lump";
            var rows = new List<MeasurementRow>
            {
                new("1", "Typical row " + Unicode, false, lump ? "1" : "2", Value(0, "5.25"), Value(1, "0.23"), Value(2, "3.10"),
                    "", "Measured on site")
            };
            if (!lump)
            {
                rows.Add(new("2", "Smallest accepted sizes", false, "1", Value(0, "0.001"), Value(1, "0.001"), Value(2, "0.001"), "", "Edge case"));
                rows.Add(new("3", "Large sizes", false, "100", Value(0, "1000"), Value(1, "10"), Value(2, "5"), "", "Edge case"));
                rows.Add(new("4", "Deduction", true, "1", Value(0, "0.9"), Value(1, "0.23"), Value(2, "2.1"), "", "Opening"));
            }
            return new DraftItem($"item-{template.Key}", "Civil works", template.Label, $"{resource.Name} measured as {template.Label.ToLowerInvariant()}",
                template.Key, resource.Id, resource.Version, rows);
        }).ToArray();
        draft = workbook.SaveDraft(path, project.Id, estimate.Id, draft with { Items = items });
        var approved = workbook.Approve(path, project.Id, estimate.Id, draft.Version, engineers[1].Name);

        // A tender from the approval with two submitted bids: rates, remarks, specification changes and a changed row.
        var package = TenderPackage.From(approved, company.Name, "2027-01-31", LongText);
        var tenderPath = Path.Combine(folder, "Demo tender.estitender");
        TenderFiles.WriteTender(tenderPath, package);
        var bids = new List<TenderBid>();
        var bidPaths = new List<string>();
        foreach (var (contractor, factor) in new[] { (builder, 1.00m), (second, 0.92m) })
        {
            var blank = TenderBid.Blank(package);
            var lines = blank.Lines.Select((line, index) => line with
            {
                Rate = decimal.Round(100m * (index + 1) * factor, 2),
                Remarks = index == 0 ? "Rate holds for 90 days. " + Unicode : "Includes labour and material.",
                ProposedSpecification = index == 1 ? "Use 15 mm plaster in two coats instead." : "",
                ProposeOmission = index == 2,
                RowRemarks = new Dictionary<string, string> { [line.Sheet.Rows[0].Id] = "Checked against drawing." }
            }).Append(new BidLine(new DraftItem($"added-{contractor.Number}", "Added by bidder", "", "Temporary site fencing",
                "length", null, null, [new("1", "Boundary", false, "1", "120", "", "", "", "Added")]), "m", 450m,
                "Needed for safety.", "", false, new Dictionary<string, string>())).ToArray();
            var bid = (blank with { Bidder = contractor.Name, Remarks = LongText, SubmittedAt = DateTimeOffset.UtcNow, Version = 1, Lines = lines })
                .Validated(package);
            var file = Path.Combine(folder, $"Demo bid {contractor.Number}.estibid");
            TenderFiles.WriteBid(file, package, bid);
            bids.Add(bid);
            bidPaths.Add(file);
        }
        var scoring = new TenderScoring(70, [new("Experience", 20), new("Programme", 10)],
            new Dictionary<string, IReadOnlyDictionary<string, decimal>>
            {
                [builder.Name] = new Dictionary<string, decimal> { ["Experience"] = 100, ["Programme"] = 75 },
                [second.Name] = new Dictionary<string, decimal> { ["Experience"] = 0, ["Programme"] = 100 }
            });
        workbook.SaveTender(path, project.Id, new TenderRecord(package, 0, bids, scoring));

        // Agreement from the pinned works, frozen, and one running-account bill.
        var works = pinned.Select(item => new AgreementWork(item.Id, item.Code, item.Name, item.Unit, "Synthetic demo", [],
            decimal.Parse(item.Rate, CultureInfo.InvariantCulture), item.Id == "D.2" ? 305m : null)).ToArray();
        var agreement = workbook.SaveAgreement(path, project.Id,
            new AgreementSchedule(builder.Name, "2026-Q4", 0, works) { ContractorCode = builder.Number, RateList = "v3 · Negotiated" }, false);
        workbook.SaveAgreement(path, project.Id, agreement, true);
        var bill = workbook.CreateBill(path, project.Id, builder.Name, "2026-12-01");
        workbook.SaveBill(path, project.Id, bill with
        {
            Items = [new BillItem("D.3", "masonry", [new("a", "Plinth wall", false, "1", "25", "230 mm", "0.9", "", "RA 1")])]
        });
        // ESTI-Builder data: the first builder as the company, with two versions of its own rate list.
        var own = Path.Combine(folder, "Builder Data");
        Directory.CreateDirectory(own);
        var ownOffice = new OfficeDirectory(Path.Combine(own, "office.json"));
        ownOffice.Save(new OfficeProfile(builder with { Logo = ownOffice.ImportLogo(logo) }, [], [client], []).WithEngineers(engineers));
        var ownRates = new ContractorRateStore(Path.Combine(own, "contractor-rates.json"));
        var mine = pinned.Select(item => new ContractorRateLine(item.Code, item.Name, item.Unit,
            decimal.Parse(item.Rate, CultureInfo.InvariantCulture))).ToArray();
        ownRates.Publish("self", "Opening list", mine, 0);
        ownRates.Publish("self", "Current", mine.Select(line => line with { Rate = line.Rate > 1_000_000 ? line.Rate : decimal.Round(line.Rate * 0.97m, 2) }).ToArray(), 1);

        return new(path, Path.Combine(data, "office.json"), Path.Combine(data, "contractor-rates.json"), tenderPath, [.. bidPaths]);
    }
}
