using System.Globalization;

namespace Esti.Infrastructure.Reports;

public static partial class ProjectReports
{
    /// <summary>A purchase order to send to the supplier. No taxes or payment terms: those are agreed outside ARTO.</summary>
    public static ReportDocument Order(PurchaseOrder order, IReadOnlyDictionary<string, StockItem> items, string buyer,
        Supplier? supplier = null)
    {
        var rows = order.Lines.Select((line, index) => new ReportRow(
        [
            (index + 1).ToString(CultureInfo.InvariantCulture), items[line.ItemId].Code, items[line.ItemId].Name, items[line.ItemId].Unit,
            ReportCell.Quantity(line.Quantity, "0.00"), ReportCell.Money(line.Rate), ReportCell.Money(line.Amount)
        ])).ToList();
        rows.Add(new ReportRow(["", "", "Total (₹)", "", "", "", ReportCell.Money(order.Total)], ReportRowKind.Total));
        var cover = new List<(string, string)>
        {
            ("Order", order.Reference), ("Date", order.Date), ("Supplier", order.Supplier),
            ("Supplier address", supplier?.Address ?? ""), ("Supplier GSTIN", supplier?.Gstin ?? ""),
            ("Supplier contact", string.Join(", ", new[] { supplier?.Contact, supplier?.Phone, supplier?.Email }.Where(text => !string.IsNullOrEmpty(text)))),
            ("Ordered by", buyer),
            ("Project code", order.ProjectCode), ("Status", order.Status)
        }.Where(field => field.Item2.Length > 0).ToList();
        return new ReportDocument($"Purchase order {order.Reference}", order.Status, cover,
            [new ReportTable("Items", [Sl, new("Code", 10), new("Item", 40), new("Unit", 7),
                new("Quantity", 11, ReportAlign.Right, Qty), new("Rate", 11, ReportAlign.Right, Money),
                new("Amount", 14, ReportAlign.Right, Money)], rows)]);
    }
}
