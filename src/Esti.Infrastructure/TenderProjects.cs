using Esti.Application;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The bidder's side of a tender package: it becomes a project that holds the tender and the bid being priced.</summary>
public static class TenderProjects
{
    /// <summary>Creates the project for a received package, under the same project code as the issuer's.</summary>
    public static Project Create(IProjectWorkbook workbook, string path, TenderPackage tender, string contractor,
        ProjectPartyDetails? contractorDetails = null) =>
        workbook.Create(path, new ProjectDetails(tender.ProjectCode, tender.ProjectName, tender.Location, tender.ClientName)
        {
            Profile = new ProjectProfile(Scope: tender.Description)
                { Contractor = contractor, ContractorDirectoryDetails = contractorDetails }
        });

    /// <summary>
    /// Puts the tender, and a bid if one came with it, into the project. A tender already there keeps the bid being priced, and
    /// takes the issuer's new encryption key from a tender file that has one.
    /// </summary>
    public static TenderRecord Add(IProjectWorkbook workbook, string path, string projectId, TenderPackage tender, TenderBid? bid = null)
    {
        var stored = workbook.ReadTenders(path, projectId).FirstOrDefault(item => item.Package.TenderId == tender.TenderId);
        if (stored is not null && bid is null && NewBidKey(stored.Package, tender))
            return workbook.SaveTender(path, projectId,
                stored with { Package = stored.Package with { BidKey = tender.BidKey, FileSource = tender.FileSource } });
        if (stored is not null && (stored.Bids.Count > 0 || bid is null)) return stored;
        IReadOnlyList<TenderBid> bids = bid is null ? [] : [bid];
        return workbook.SaveTender(path, projectId,
            stored is null ? new TenderRecord(tender, 0, bids, TenderScoring.PriceOnly) : stored with { Bids = bids });
    }

    /// <summary>Whether a newly received copy of a tender changes who bids are encrypted for. A copy without a key never does.</summary>
    public static bool NewBidKey(TenderPackage stored, TenderPackage received) =>
        received.BidKey.Length > 0 && received.BidKey != stored.BidKey;

    /// <summary>The bid's amount on the issued quantities, which is what the issuer compares.</summary>
    public static decimal Amount(TenderPackage tender, TenderBid bid) => tender.Items.Sum(item => TenderEvaluation.Money(
        (bid.Lines.FirstOrDefault(line => line.ItemId == item.Sheet.Id)?.Rate ?? 0) * item.Quantity));
}
