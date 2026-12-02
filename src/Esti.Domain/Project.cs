namespace Esti.Domain;

public sealed record Project(string Id, ProjectDetails Details, long Version);

public sealed record ProjectPartyDetails(string Address, string Contact, string Email, string Phone,
    string Reference, string Registration)
{
    public ProjectPartyDetails Trimmed() => new(Address.Trim(), Contact.Trim(), Email.Trim(), Phone.Trim(),
        Reference.Trim(), Registration.Trim());
}

public sealed record ProjectProfile(string SiteAddress = "", string Scope = "", string ClientAddress = "",
    string ClientContact = "", string ClientReference = "", string Company = "", string CompanyAddress = "",
    string Engineer = "", string Designation = "", string Registration = "", string CheckedBy = "",
    string SanctionReference = "", string RateBasis = "")
{
    public string Contractor { get; init; } = "";
    public ProjectPartyDetails? ClientDirectoryDetails { get; init; }
    public ProjectPartyDetails? ContractorDirectoryDetails { get; init; }

    public ProjectProfile Trimmed() => new(SiteAddress.Trim(), Scope.Trim(), ClientAddress.Trim(),
        ClientContact.Trim(), ClientReference.Trim(), Company.Trim(), CompanyAddress.Trim(), Engineer.Trim(),
        Designation.Trim(), Registration.Trim(), CheckedBy.Trim(), SanctionReference.Trim(), RateBasis.Trim())
        {
            Contractor = Contractor.Trim(),
            ClientDirectoryDetails = ClientDirectoryDetails?.Trimmed(),
            ContractorDirectoryDetails = ContractorDirectoryDetails?.Trimmed()
        };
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
