namespace Esti.Domain;

public sealed record AgreementWork(string SourceId, string Code, string Specification, string Unit, string Source,
    IReadOnlyList<string> ParentSpecifications, decimal? BaseRate, decimal? OverrideRate)
{
    public decimal? Rate => OverrideRate ?? BaseRate;
}

public sealed record AgreementSchedule(string Contractor, string BaseVersion, long Revision,
    IReadOnlyList<AgreementWork> Works, string? FrozenVersion = null)
{
    public bool IsFrozen => FrozenVersion is not null;
}
