using System.Globalization;

namespace Esti.Infrastructure.Reports;

public enum ReportAlign { Left, Right }

public enum ReportRowKind { Normal, Group, Total }

/// <param name="Width">Relative width for PDF columns and the character width for Excel columns.</param>
/// <param name="Format">Excel number format for numeric cells, such as <c>#,##0.00</c>.</param>
public sealed record ReportColumn(string Header, float Width, ReportAlign Align = ReportAlign.Left, string? Format = null);

/// <summary>A cell's display text, and its exact value when it is a number Excel should store as one.</summary>
public sealed record ReportCell(string Text, decimal? Number = null)
{
    public static implicit operator ReportCell(string text) => new(text);

    public static ReportCell Money(decimal? value) => value is { } number
        ? new(number.ToString("N2", CultureInfo.GetCultureInfo("en-IN")), number) : new("");

    public static ReportCell Quantity(decimal? value, string format = "0.000") => value is { } number
        ? new(number.ToString(format, CultureInfo.InvariantCulture), number) : new("");
}

/// <summary>A row of cells. A group row is a heading spanning the table; a total row is emphasised.</summary>
public sealed record ReportRow(IReadOnlyList<ReportCell> Cells, ReportRowKind Kind = ReportRowKind.Normal)
{
    public static ReportRow Group(string heading) => new([heading], ReportRowKind.Group);
}

public sealed record ReportTable(string Title, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<ReportRow> Rows);

/// <summary>A printable report: a title block, cover details and one or more tables.</summary>
public sealed record ReportDocument(string Title, string Status, IReadOnlyList<(string Label, string Value)> Cover,
    IReadOnlyList<ReportTable> Tables)
{
    /// <summary>Optional PNG or JPEG logo shown on the cover.</summary>
    public byte[]? Logo { get; init; }
}
