using System.Globalization;
using Esti.Domain;

namespace Esti.Application;

/// <summary>Something due, late or beyond the agreement, and the project page where it is dealt with.</summary>
public sealed record AttentionItem(string Text, string Section, bool Urgent);

/// <summary>A tender as the attention list sees it. <paramref name="Answered"/> is bids received, or the builder's own submitted.</summary>
public sealed record TenderState(string Title, string Due, bool Answered, bool Closed);

public static class Attention
{
    public const int DueSoonDays = 7;

    /// <summary>The share of an agreed quantity at which an item is raised, early enough to seek approval.</summary>
    public const decimal NearShare = 0.8m;

    /// <param name="bills">Every bill with its priced lines, drafts included.</param>
    public static IReadOnlyList<AttentionItem> For(DateOnly today, bool builder, IEnumerable<TenderState> tenders,
        IReadOnlyList<ProjectTask> tasks, string scheduleStart, IEnumerable<(RaBill Bill, IReadOnlyList<BillLine> Lines)> bills,
        WorkCalendar? calendar = null)
    {
        var items = new List<AttentionItem>();
        foreach (var tender in tenders.Where(tender => !tender.Answered && !tender.Closed))
        {
            if (!DateOnly.TryParseExact(tender.Due, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var due)) continue;
            var days = due.DayNumber - today.DayNumber;
            if (days > DueSoonDays) continue;
            var when = days < 0 ? $"due {-days} day(s) ago" : days == 0 ? "due today" : $"due in {days} day(s)";
            items.Add(new($"{(builder ? "Bid not submitted" : "No bid received")} for {tender.Title}: {when}.", "tenders", days <= 0));
        }
        if (tasks.Count > 0 && scheduleStart.Length > 0)
        {
            var late = Schedule.Calculate(tasks, Schedule.Date(scheduleStart), calendar).Count(task => task.Late(today));
            if (late > 0) items.Add(new($"{late} task(s) past their finish date.", "schedule", true));
        }
        foreach (var contractor in bills.GroupBy(item => item.Bill.Contractor, StringComparer.OrdinalIgnoreCase))
        {
            // The latest bill carries every item with its quantity to date.
            var latest = contractor.OrderByDescending(item => item.Bill.Number).First();
            void Raise(int count, string text, bool urgent)
            {
                if (count > 0) items.Add(new($"{contractor.Key}: {count} {text}.", "billing", urgent));
            }
            Raise(latest.Lines.Count(line => line.ExcessQuantity > 0), "item(s) billed beyond the agreed quantity", true);
            Raise(latest.Lines.Count(line => !line.Additional && line.ExcessQuantity == 0 && line.AgreedQuantity is > 0
                && line.UpToDateQuantity() >= line.AgreedQuantity * NearShare), "item(s) near the agreed quantity", false);
            Raise(latest.Lines.Count(line => line.Additional && line.Reference.Length == 0),
                "additional item(s) without an instruction or approval reference", true);
            if (!latest.Bill.Final) items.Add(new($"{contractor.Key}: RA bill {latest.Bill.Number} is still a draft.", "billing", false));
        }
        return items.OrderByDescending(item => item.Urgent).ToArray();
    }
}
