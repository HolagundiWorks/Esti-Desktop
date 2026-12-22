using Esti.Domain;

namespace Esti.Application;

/// <summary>Carries a winning bid's rates into a draft agreement schedule, so they are not typed again.</summary>
public static class TenderAward
{
    /// <summary>
    /// A draft schedule for the bidder, to be checked and frozen. <paramref name="sourceId"/> gives the catalogue row an
    /// item was priced from, where known, so the schedule can still be compared with the estimate.
    /// </summary>
    public static AgreementSchedule Schedule(TenderPackage tender, TenderBid bid, string baseVersion, Func<TenderItem, string?>? sourceId = null)
    {
        var issued = tender.Items.ToDictionary(item => item.Sheet.Id);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var works = new List<AgreementWork>();
        foreach (var line in bid.Lines.Where(line => !line.ProposeOmission))
        {
            var item = issued.GetValueOrDefault(line.ItemId);
            if (line.Rate is null)
                throw new ArgumentException($"{line.Sheet.Description} has no rate. Every item needs one before the bid can become an agreement.");
            var id = item is null ? null : sourceId?.Invoke(item);
            // The same catalogue work on two items keeps both rates, so the second is filed under its own item.
            if (id is null || !used.Add(id)) used.Add(id = line.ItemId);
            var specification = line.ProposedSpecification.Length > 0 ? line.ProposedSpecification : item?.Specification ?? line.Sheet.Description;
            works.Add(new(id, item?.Code is { Length: > 0 } code ? code : $"ITEM-{works.Count + 1:000}", specification, line.Unit,
                $"Bid by {bid.Bidder}", [], null, line.Rate) { Quantity = item?.Quantity ?? line.Quantity() });
        }
        if (works.Count == 0) throw new ArgumentException("This bid has no priced items.");
        return new(bid.Bidder, baseVersion, 0, works);
    }
}
