namespace Esti.Domain;

public enum EstimateType
{
    Preliminary = 1,
    Detailed = 2,
    Civil = 3,
    Services = 4,
    Interior = 5,
    Tender = 6,
    Revised = 7,
    Supplementary = 8,
    Comparative = 9
}

public sealed record Estimate(string Id, string ProjectId, EstimateDetails Details, long Version);

public sealed record EstimateDetails(string Name, EstimateType Type, string Purpose)
{
    public EstimateDetails Validated()
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new ArgumentException("Enter an estimate name.");

        if (!Enum.IsDefined(Type))
            throw new ArgumentException("Select an estimate type.");

        return this with { Name = Name.Trim(), Purpose = Purpose.Trim() };
    }
}
