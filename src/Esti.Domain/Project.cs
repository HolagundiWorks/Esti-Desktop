namespace Esti.Domain;

public sealed record Project(string Id, ProjectDetails Details, long Version);

public sealed record ProjectPartyDetails(string Address, string Contact, string Email, string Phone,
    string Reference, string Registration)
{
    // Optional snapshot fields added after the original six. Older profiles open with empty values.
    public string DirectoryId { get; init; } = "";
    public string DirectoryNumber { get; init; } = "";
    public string LegalName { get; init; } = "";
    public string Branch { get; init; } = "";
    public string Designation { get; init; } = "";
    public string Website { get; init; } = "";
    public string Gstin { get; init; } = "";
    public string Pan { get; init; } = "";
    public string RegistrationClass { get; init; } = "";
    public string RegisteredWith { get; init; } = "";
    /// <summary>ISO date (yyyy-MM-dd) or empty.</summary>
    public string RegistrationValidUntil { get; init; } = "";
    /// <summary>Embedded logo image so the project keeps it when moved; base64 PNG or JPEG bytes, or empty.</summary>
    public string LogoData { get; init; } = "";
    /// <summary>"png", "jpeg" or empty.</summary>
    public string LogoFormat { get; init; } = "";

    public ProjectPartyDetails Trimmed() => this with
    {
        Address = Address.Trim(), Contact = Contact.Trim(), Email = Email.Trim(), Phone = Phone.Trim(),
        Reference = Reference.Trim(), Registration = Registration.Trim(), LegalName = LegalName?.Trim() ?? "",
        Branch = Branch?.Trim() ?? "", Designation = Designation?.Trim() ?? "", Website = Website?.Trim() ?? "",
        Gstin = Gstin?.Trim() ?? "", Pan = Pan?.Trim() ?? "", RegistrationClass = RegistrationClass?.Trim() ?? "",
        RegisteredWith = RegisteredWith?.Trim() ?? "", RegistrationValidUntil = RegistrationValidUntil?.Trim() ?? "",
        LogoData = LogoData ?? "", LogoFormat = LogoFormat ?? ""
    };
}

/// <summary>An engineer's details copied from the company profile when the project is saved.</summary>
public sealed record ProjectPerson(string Name, string Designation, string Discipline, string Registration, string Credentials)
{
    /// <summary>Designation and discipline as one line, for reports and older readers.</summary>
    public string Role() => string.Join(", ", new[] { Designation, Discipline }.Where(part => !string.IsNullOrWhiteSpace(part)));
    /// <summary>Registration and credentials as one line, for reports and older readers.</summary>
    public string Qualification() => string.Join(", ", new[] { Registration, Credentials }.Where(part => !string.IsNullOrWhiteSpace(part)));
}

public sealed record ProjectProfile(string SiteAddress = "", string Scope = "", string ClientAddress = "",
    string ClientContact = "", string ClientReference = "", string Company = "", string CompanyAddress = "",
    string Engineer = "", string Designation = "", string Registration = "", string CheckedBy = "",
    string SanctionReference = "", string RateBasis = "")
{
    public string Contractor { get; init; } = "";
    public const string Metric = "metric", Imperial = "imperial";
    /// <summary>Metric or imperial, fixed once chosen; empty for a project made before the choice.</summary>
    public string UnitSystem { get; init; } = "";
    /// <summary>The unit the project's CAD drawings are drawn in: mm, cm, m, in or ft.</summary>
    public string DrawingUnit { get; init; } = "m";
    public ProjectProperty Property { get; init; } = new();
    public ProjectZoningSettings? Zoning { get; init; }
    public PlanningAuthority ZoningAuthority { get; init; }
    public ProjectZoningDraft? HampiZoning { get; init; }
    public ProjectZoningDraft? BbmpZoning { get; init; }
    public ProjectZoningDraft? BelagaviZoning { get; init; }
    public ProjectZoningDraft? HubballiDharwadZoning { get; init; }
    public IReadOnlyList<ProjectSpecification>? Specifications { get; init; }
    public BuildingSetup? BuildingSetup { get; init; }
    public ElementSetup? ElementSetup { get; init; }
    public IReadOnlyList<MeasuredElement>? MeasuredElements { get; init; }
    public IReadOnlyList<MeasuredElementType>? MeasuredElementTypes { get; init; }
    public IReadOnlyList<WallOpeningType>? WallOpeningTypes { get; init; }
    public IReadOnlyList<RoomFinish>? RoomFinishes { get; init; }
    public IReadOnlyList<string>? CadTakeoffImports { get; init; }
    public CadDrawingLink? CadDrawing { get; init; }
    /// <summary>Drawing identities of the CAD takeoffs already imported, so a changed file is recognised as a revision.</summary>
    public IReadOnlyList<string>? CadTakeoffDrawings { get; init; }
    /// <summary>BIS standards (numbers from <see cref="IsMaterialStandards"/>) the project's material specifications adopt.</summary>
    public IReadOnlyList<string>? AdoptedStandards { get; init; }
    public DateTimeOffset? SpecificationsFrozenAt { get; init; }
    public IReadOnlyList<Transmittal>? Transmittals { get; init; }
    public IReadOnlyList<ProjectTask>? Tasks { get; init; }
    public IReadOnlyList<AdditionalWork>? AdditionalWorks { get; init; }
    /// <summary>The date the schedule counts from, as year-month-day.</summary>
    public string ScheduleStart { get; init; } = "";
    /// <summary>Working days and holidays for the schedule, or null when every day is worked.</summary>
    public WorkCalendar? WorkCalendar { get; init; }
    /// <summary>Copies of the programme kept to measure later changes against.</summary>
    public IReadOnlyList<ScheduleBaseline>? Baselines { get; init; }
    /// <summary>A builder's own code for the project, beside the shared project code, for their filing order.</summary>
    public string BuilderCode { get; init; } = "";
    public ProjectPartyDetails? ClientDirectoryDetails { get; init; }
    public ProjectPartyDetails? ContractorDirectoryDetails { get; init; }
    /// <summary>Preparing-office details copied from company settings when the project is saved.</summary>
    public ProjectPartyDetails? CompanyDirectoryDetails { get; init; }
    public ProjectPerson? PreparedByDetails { get; init; }
    public ProjectPerson? CheckedByDetails { get; init; }

    /// <summary>The file shared with ARTO CAD, the standards drawn to and the drawings whose quantities are kept.</summary>
    public ProjectSync? Sync { get; init; }

    public ProjectProfile Trimmed() => new(SiteAddress.Trim(), Scope.Trim(), ClientAddress.Trim(),
        ClientContact.Trim(), ClientReference.Trim(), Company.Trim(), CompanyAddress.Trim(), Engineer.Trim(),
        Designation.Trim(), Registration.Trim(), CheckedBy.Trim(), SanctionReference.Trim(), RateBasis.Trim())
        {
            Contractor = Contractor.Trim(),
            DrawingUnit = DrawingUnit,
            UnitSystem = UnitSystem is "" or Metric or Imperial ? UnitSystem : throw new ArgumentException("The project units are metric or imperial."),
            Property = Property.Validated(),
            Zoning = Zoning?.Validated(),
            ZoningAuthority = ZoningAuthority,
            HampiZoning = HampiZoning,
            BbmpZoning = BbmpZoning,
            BelagaviZoning = BelagaviZoning,
            HubballiDharwadZoning = HubballiDharwadZoning,
            Specifications = Specifications,
            BuildingSetup = BuildingSetup?.Validated(),
            ElementSetup = ElementSetup?.Validated(BuildingSetup),
            MeasuredElements = ValidateMeasuredElements(),
            MeasuredElementTypes = MeasuredElementTypes,
            WallOpeningTypes = WallOpeningTypes,
            RoomFinishes = RoomFinish.Validate(RoomFinishes, BuildingSetup),
            CadTakeoffImports = CadTakeoffImports,
            CadDrawing = CadDrawing?.Validated(),
            CadTakeoffDrawings = CadTakeoffDrawings,
            Sync = Sync?.Validated(),
            AdoptedStandards = ValidateStandards(AdoptedStandards),
            SpecificationsFrozenAt = SpecificationsFrozenAt,
            Transmittals = Transmittal.Validate(Transmittals),
            Tasks = ProjectTask.Validate(Tasks),
            AdditionalWorks = AdditionalWork.Validate(AdditionalWorks),
            ScheduleStart = string.IsNullOrWhiteSpace(ScheduleStart) ? "" : Schedule.Date(ScheduleStart.Trim()).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            WorkCalendar = WorkCalendar.Validate(WorkCalendar),
            Baselines = ScheduleBaseline.Validate(Baselines),
            BuilderCode = BuilderCode?.Trim() ?? "",
            ClientDirectoryDetails = ClientDirectoryDetails?.Trimmed(),
            ContractorDirectoryDetails = ContractorDirectoryDetails?.Trimmed(),
            CompanyDirectoryDetails = CompanyDirectoryDetails?.Trimmed(),
            PreparedByDetails = PreparedByDetails,
            CheckedByDetails = CheckedByDetails
        };

    private static IReadOnlyList<string>? ValidateStandards(IReadOnlyList<string>? numbers)
    {
        if (numbers is null) return null;
        if (numbers.Count > IsMaterialStandards.All.Count || numbers.Distinct(StringComparer.Ordinal).Count() != numbers.Count ||
            numbers.Any(number => IsMaterialStandards.All.All(item => item.Number != number)))
            throw new ArgumentException("Choose each adopted standard once, from the IS standards list.");
        return numbers;
    }

    private IReadOnlyList<MeasuredElement>? ValidateMeasuredElements()
    {
        var types = new Dictionary<string, MeasuredElementType>(StringComparer.Ordinal);
        if (MeasuredElementTypes is { Count: > 10_000 }) throw new ArgumentException("A project may have up to 10,000 element types.");
        foreach (var type in MeasuredElementTypes ?? [])
            if (type is null || !types.TryAdd(type.Validated().Id, type))
                throw new ArgumentException("Each element type must have a unique ID.");
        var openingTypes = new Dictionary<string, WallOpeningType>(StringComparer.Ordinal);
        if (WallOpeningTypes is { Count: > 10_000 }) throw new ArgumentException("A project may have up to 10,000 opening types.");
        foreach (var type in WallOpeningTypes ?? [])
            if (type is null || !openingTypes.TryAdd(type.Validated().Id, type))
                throw new ArgumentException("Each opening type must have a unique ID.");
        if (MeasuredElements is null) return null;
        if (MeasuredElements.Count > 10_000) throw new ArgumentException("A project may have up to 10,000 measured elements.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var cadRows = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in MeasuredElements)
        {
            if (element is null || string.IsNullOrWhiteSpace(element.Id) || !ids.Add(element.Id))
                throw new ArgumentException("Each measured element must have a unique ID.");
            foreach (var row in new[] { element.CadLength, element.CadArea, element.CadCount }.OfType<CadRowEvidence>())
                if (!cadRows.Add(row.Key + "|" + row.Unit))
                    throw new ArgumentException($"CAD row {row.Mark} is already linked to another element.");
            if (element.CustomScopeItemId is { } customId &&
                ElementSetup?.CustomItems?.Any(item => item.Id == customId && item.Geometry == element.Kind) != true)
                throw new ArgumentException("The measurement must match its custom scope item.");
            if (element.TypeId is { } id && (!types.TryGetValue(id, out var type) || type.Kind != element.Kind
                || type.Breadth != element.BreadthOrThickness || type.Depth != element.FootingThickness
                || (type.FootingLength is { } length && length != element.Length)))
                throw new ArgumentException("The measured element must match its selected type.");
            _ = ReinforcementTakeoff.Calculate(element).Sum(row => row.TotalMassKg);
            element.SteelAllowance?.Validate(element);
            element.ValidateOpeningSchedule();
            foreach (var opening in element.WallOpenings ?? [])
                if (opening.TypeId is { } openingId && (!openingTypes.TryGetValue(openingId, out var openingType)
                    || openingType.RoughWidthMetres != opening.RoughWidthMetres || openingType.RoughHeightMetres != opening.RoughHeightMetres))
                    throw new ArgumentException("The opening dimensions must match the selected opening type.");
            WallFinishQuantities.Validate(element);
        }
        return MeasuredElements;
    }

    public IReadOnlyList<ProjectSpecification> EstimatableSpecifications()
    {
        if (Specifications is not { Count: > 0 and <= 10_000 } items)
            throw new ArgumentException("Select at least one specification and up to 10,000 before freezing.");
        var sources = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.SourceId) || string.IsNullOrWhiteSpace(item.Code)
                || string.IsNullOrWhiteSpace(item.Specification) || !sources.Add(item.SourceId))
                throw new ArgumentException("Each selected specification must have a unique source, code and description.");
            if (MeasurementTemplate.ForRateUnit(item.Unit).Count == 0)
                throw new ArgumentException($"The unit '{item.Unit}' for {item.Code} is not supported for measurement.");
            if (item.CatalogueWork is { } work &&
                (work.Code != item.Code || !MeasurementCalculator.Compatible(work.Unit,
                    MeasurementTemplate.Suggest(item.Unit, item.Specification))))
                throw new ArgumentException($"The resource for {item.Code} does not match the specification.");
        }
        return items;
    }
}

public sealed record ProjectDetails(string Number, string Name, string Location, string Client)
{
    public ProjectProfile Profile { get; init; } = new();

    public ProjectDetails Validated()
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new ArgumentException("Enter a project name.");

        return new ProjectDetails(Number.Trim(), Name.Trim(), Location.Trim(), Client.Trim())
        { Profile = Profile.Trimmed() };
    }
}
