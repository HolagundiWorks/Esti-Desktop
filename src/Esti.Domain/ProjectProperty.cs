namespace Esti.Domain;

public sealed record ProjectProperty
{
    public string Title { get; init; } = "";
    public string ClientNameOnAadhaar { get; init; } = "";
    public string PlotNumber { get; init; } = "";
    public string AssessmentNumber { get; init; } = "";
    public string AreaOrLocality { get; init; } = "";
    public string SurveyNumber { get; init; } = "";
    public string PidNumber { get; init; } = "";
    public string Ward { get; init; } = "";
    public string Khata { get; init; } = "";
    public decimal? SiteArea { get; init; }
    public decimal? Depth { get; init; }
    public decimal? Width { get; init; }
    public decimal? AverageDepth { get; init; }
    public decimal? AverageWidth { get; init; }
    public bool DepthRunsEastWest { get; init; }
    public string CheckBandiNorth { get; init; } = "";
    public string CheckBandiEast { get; init; } = "";
    public string CheckBandiSouth { get; init; } = "";
    public string CheckBandiWest { get; init; } = "";

    // Average surveyed dimensions take precedence when provided.
    public decimal? RegulationDepth => AverageDepth ?? Depth;
    public decimal? RegulationWidth => AverageWidth ?? Width;

    public decimal? AreaForRegulation() => SiteArea ?? RegulationDepth * RegulationWidth;

    public (decimal? NorthSouth, decimal? EastWest) SurveyAxes() => DepthRunsEastWest
        ? (RegulationWidth, RegulationDepth) : (RegulationDepth, RegulationWidth);

    public ProjectProperty Validated()
    {
        if (SiteArea is <= 0 || Depth is <= 0 || Width is <= 0 || AverageDepth is <= 0 || AverageWidth is <= 0)
            throw new ArgumentException("Site area and dimensions must be greater than zero when entered.");
        return this with
        {
            Title = Title.Trim(), ClientNameOnAadhaar = ClientNameOnAadhaar.Trim(), PlotNumber = PlotNumber.Trim(),
            AssessmentNumber = AssessmentNumber.Trim(), AreaOrLocality = AreaOrLocality.Trim(),
            SurveyNumber = SurveyNumber.Trim(), PidNumber = PidNumber.Trim(), Ward = Ward.Trim(), Khata = Khata.Trim(),
            CheckBandiNorth = CheckBandiNorth.Trim(), CheckBandiEast = CheckBandiEast.Trim(),
            CheckBandiSouth = CheckBandiSouth.Trim(), CheckBandiWest = CheckBandiWest.Trim()
        };
    }
}

public sealed record ProjectZoningSettings(string BuildingType, decimal? BuildingHeight, HospetRoad[] Roads,
    HospetSide? PrimaryFront, bool RightGarage, decimal? ParkingBasis, decimal? LargeDwellings)
{
    public ProjectZoningSettings Validated()
    {
        if (BuildingHeight is <= 0 || ParkingBasis is < 0 || LargeDwellings is < 0)
            throw new ArgumentException("Check building height and parking inputs.");
        if (Roads is null || Roads.Select(road => road.Side).Distinct().Count() != Roads.Length ||
            Roads.Any(road => !Enum.IsDefined(road.Side) || !Enum.IsDefined(road.Line) ||
                road.Width <= 0 || road.BoundaryFromCentre is <= 0))
            throw new ArgumentException("Enter one positive road width per direction and positive surveyed offsets.");
        if (PrimaryFront is { } front && !Roads.Any(road => road.Side == front && road.Width == Roads.Max(candidate => candidate.Width)))
            throw new ArgumentException("Choose the primary front from the widest roads.");
        return this with { BuildingType = BuildingType.Trim(), Roads = Roads.Select(road => road with { Name = road.Name.Trim() }).ToArray() };
    }
}

public enum PlanningAuthority { Hospet, Hampi, BBMP, Belagavi, HubballiDharwad }

/// <summary>Editable calculator inputs. Proposal results are recalculated from the saved inputs.</summary>
public sealed record ProjectZoningDraft(IReadOnlyDictionary<string, string> Values);
