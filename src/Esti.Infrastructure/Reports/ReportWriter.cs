using System.Globalization;
using ClosedXML.Excel;
using SkiaSharp;

namespace Esti.Infrastructure.Reports;

/// <summary>Writes a <see cref="ReportDocument"/> as a formatted Excel workbook or an A4 landscape PDF.</summary>
public static class ReportWriter
{
    public static void Write(string path, ReportDocument report)
    {
        var format = Path.GetExtension(path).ToLowerInvariant();
        if (format is not (".xlsx" or ".pdf")) throw new ArgumentException("Choose an Excel (.xlsx) or PDF file.");
        var destination = Path.GetFullPath(path);
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".esti-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (format == ".xlsx") Excel(stream, report);
                else Pdf(stream, report);
                stream.Flush(true);
            }
            File.Move(temp, destination, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // ---------------------------------------------------------------------------------------------- Excel

    private static void Excel(Stream stream, ReportDocument report)
    {
        using var workbook = new XLWorkbook();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (report.Cover.Count > 0)
        {
            var cover = workbook.AddWorksheet(SheetName("Cover", names));
            Title(cover, report, report.Title);
            var row = 4;
            foreach (var (label, value) in report.Cover)
            {
                cover.Cell(row, 1).Value = label;
                cover.Cell(row, 1).Style.Font.Bold = true;
                cover.Cell(row, 2).Value = value;
                row++;
            }
            cover.Column(1).Width = 28;
            cover.Column(2).Width = 80;
            cover.Column(2).Style.Alignment.WrapText = true;
            cover.Range(4, 1, Math.Max(4, row - 1), 2).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            if (report.Logo is { Length: > 0 } logo)
            {
                using var image = new MemoryStream(logo);
                try { cover.AddPicture(image).MoveTo(cover.Cell(1, 4)).WithSize(160, 64); }
                catch (ArgumentException) { }
            }
            Print(cover, 0);
        }
        foreach (var table in report.Tables)
        {
            var sheet = workbook.AddWorksheet(SheetName(table.Title, names));
            Title(sheet, report, table.Title);
            var columns = table.Columns.Count;
            for (var column = 0; column < columns; column++)
            {
                var cell = sheet.Cell(4, column + 1);
                cell.Value = table.Columns[column].Header;
                cell.Style.Alignment.Horizontal = table.Columns[column].Align == ReportAlign.Right
                    ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
                sheet.Column(column + 1).Width = table.Columns[column].Width;
            }
            var header = sheet.Range(4, 1, 4, columns);
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8ECF2");
            header.Style.Alignment.WrapText = true;
            // Style whole columns once rather than every cell: per-cell styling made a 500-item export take about a second.
            var last = 4 + table.Rows.Count;
            if (last >= 5)
                for (var column = 0; column < columns; column++)
                {
                    var spec = table.Columns[column];
                    var range = sheet.Range(5, column + 1, last, column + 1);
                    range.Style.Alignment.Horizontal = spec.Align == ReportAlign.Right ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
                    if (spec.Align == ReportAlign.Left) range.Style.Alignment.WrapText = true;
                    if (spec.Format is { } numberFormat) range.Style.NumberFormat.Format = numberFormat;
                }
            var row = 5;
            foreach (var line in table.Rows)
            {
                if (line.Kind == ReportRowKind.Group)
                {
                    // Unmerged on purpose: the heading runs across the empty cells to its right, as a merge would show it,
                    // and merging hundreds of item headings dominated export time.
                    var heading = sheet.Cell(row, 1);
                    heading.Value = line.Cells.FirstOrDefault()?.Text ?? "";
                    var group = sheet.Range(row, 1, row, columns);
                    group.Style.Font.Bold = true;
                    group.Style.Fill.BackgroundColor = XLColor.FromHtml("#F4F6FA");
                    group.Style.Alignment.WrapText = false;
                    heading.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    row++;
                    continue;
                }
                for (var column = 0; column < columns && column < line.Cells.Count; column++)
                {
                    var value = line.Cells[column];
                    var cell = sheet.Cell(row, column + 1);
                    // Text is always stored as text, so a description such as "=1+2" never becomes a formula.
                    if (value.Number is { } number && Exact(number, out var asDouble)) cell.Value = asDouble;
                    else cell.Value = value.Text;
                }
                if (line.Kind == ReportRowKind.Total)
                {
                    var total = sheet.Range(row, 1, row, columns);
                    total.Style.Font.Bold = true;
                    total.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8ECF2");
                }
                row++;
            }
            var body = sheet.Range(4, 1, Math.Max(4, row - 1), columns);
            body.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            body.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            body.Style.Border.InsideBorderColor = XLColor.FromHtml("#C6CCD6");
            body.Style.Border.OutsideBorderColor = XLColor.FromHtml("#C6CCD6");
            body.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            sheet.SheetView.FreezeRows(4);
            Print(sheet, 4);
        }
        if (workbook.Worksheets.Count == 0) workbook.AddWorksheet("Report").Cell(1, 1).Value = report.Title;
        workbook.SaveAs(stream);
    }

    private static void Title(IXLWorksheet sheet, ReportDocument report, string heading)
    {
        sheet.Cell(1, 1).Value = report.Title;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Cell(2, 1).Value = heading == report.Title ? report.Status : $"{heading} · {report.Status}";
    }

    private static void Print(IXLWorksheet sheet, int headerRow)
    {
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.FitToPages(1, 0);
        if (headerRow > 0) sheet.PageSetup.SetRowsToRepeatAtTop(1, headerRow);
        sheet.PageSetup.Footer.Right.AddText("Page &P of &N");
    }

    private static string SheetName(string title, ISet<string> used)
    {
        var clean = new string(title.Where(character => !"[]:*?/\\".Contains(character)).ToArray()).Trim();
        if (clean.Length == 0) clean = "Sheet";
        if (clean.Length > 31) clean = clean[..31];
        var name = clean;
        for (var index = 2; !used.Add(name); index++) name = $"{clean[..Math.Min(clean.Length, 28)]} {index}";
        return name;
    }

    /// <summary>Stores a decimal as an Excel number only when the double round-trips exactly.</summary>
    private static bool Exact(decimal value, out double result)
    {
        result = (double)value;
        return decimal.TryParse(result.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var back) && back == value;
    }

    // ---------------------------------------------------------------------------------------------- PDF

    private const float PageWidth = 842, PageHeight = 595, Margin = 32, CellPad = 4, Line = 12;

    private static void Pdf(Stream stream, ReportDocument report)
    {
        using var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = report.Title, Subject = report.Status, Creator = "ESTI", Producer = "ESTI", Creation = DateTime.UtcNow }) ?? throw new IOException("Could not create the PDF.");
        // ESTI's brand face, IBM Plex Sans (OFL), ships beside the app; it embeds at about a fifth of Segoe UI's size.
        using var regular = Face("IBMPlexSans-Regular.ttf") ?? SKTypeface.FromFamilyName("Segoe UI") ?? SKTypeface.Default;
        using var boldFace = Face("IBMPlexSans-SemiBold.ttf") ?? SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? regular;
        using var body = new SKFont(regular, 8.5f);
        using var strong = new SKFont(boldFace, 8.5f);
        using var heading = new SKFont(boldFace, 11);
        using var titleFont = new SKFont(boldFace, 14);
        using var small = new SKFont(regular, 7.5f);
        using var ink = new SKPaint { IsAntialias = true, Color = new SKColor(0x16, 0x16, 0x16) };
        using var muted = new SKPaint { IsAntialias = true, Color = new SKColor(0x52, 0x58, 0x66) };
        using var rule = new SKPaint { Color = new SKColor(0xC6, 0xCC, 0xD6), StrokeWidth = 0.6f, Style = SKPaintStyle.Stroke };
        using var shade = new SKPaint { Color = new SKColor(0xE8, 0xEC, 0xF2), Style = SKPaintStyle.Fill };
        using var light = new SKPaint { Color = new SKColor(0xF4, 0xF6, 0xFA), Style = SKPaintStyle.Fill };
        var width = PageWidth - 2 * Margin;
        var bottom = PageHeight - Margin - 14;
        SKCanvas? canvas = null;
        var pageNumber = 0;
        float y = 0;

        void NewPage()
        {
            if (canvas is not null) document.EndPage();
            canvas = document.BeginPage(PageWidth, PageHeight);
            pageNumber++;
            canvas.DrawText(Fit(report.Title, titleFont, width * 0.65f), Margin, Margin + 10, SKTextAlign.Left, titleFont, ink);
            canvas.DrawText(report.Status, PageWidth - Margin, Margin + 10, SKTextAlign.Right, body, muted);
            canvas.DrawLine(Margin, Margin + 18, PageWidth - Margin, Margin + 18, rule);
            canvas.DrawText(Fit(report.Title, small, width * 0.7f), Margin, PageHeight - Margin + 4, SKTextAlign.Left, small, muted);
            canvas.DrawText($"Page {pageNumber}", PageWidth - Margin, PageHeight - Margin + 4, SKTextAlign.Right, small, muted);
            y = Margin + 34;
        }

        bool Fits(float height) => y + height <= bottom;

        NewPage();
        // Cover: optional logo, then label / value pairs.
        if (report.Logo is { Length: > 0 } logo)
        {
            using var bitmap = SKBitmap.Decode(logo);
            if (bitmap is not null)
            {
                var scale = Math.Min(160f / bitmap.Width, 56f / bitmap.Height);
                var rect = SKRect.Create(PageWidth - Margin - bitmap.Width * scale, y - 6, bitmap.Width * scale, bitmap.Height * scale);
                using var image = SKImage.FromBitmap(bitmap);
                canvas!.DrawImage(image, rect, new SKSamplingOptions(SKFilterMode.Linear));
            }
        }
        // Keep cover values clear of the logo in the top-right corner.
        var coverWidth = width - 190 - (report.Logo is { Length: > 0 } ? 180 : 0);
        foreach (var (label, value) in report.Cover)
        {
            var lines = Wrap(value, body, coverWidth);
            var height = Math.Max(1, lines.Count) * Line + 2;
            if (!Fits(height)) NewPage();
            canvas!.DrawText(label, Margin, y + 9, SKTextAlign.Left, strong, ink);
            for (var index = 0; index < lines.Count; index++)
                canvas.DrawText(lines[index], Margin + 190, y + 9 + index * Line, SKTextAlign.Left, body, ink);
            y += height;
        }
        if (report.Cover.Count > 0) y += 10;

        foreach (var table in report.Tables)
        {
            var total = table.Columns.Sum(column => column.Width);
            var widths = table.Columns.Select(column => column.Width / total * width).ToArray();
            float RowHeight(IReadOnlyList<string[]> wrapped) => wrapped.Max(cell => Math.Max(1, cell.Length)) * Line + 2 * CellPad;

            string[][] Cells(IReadOnlyList<ReportCell> cells, SKFont font) => table.Columns.Select((column, index) =>
                Wrap(index < cells.Count ? cells[index].Text : "", font, widths[index] - 2 * CellPad).ToArray()).ToArray();

            var headerCells = Cells(table.Columns.Select(column => (ReportCell)column.Header).ToArray(), strong);
            var headerHeight = RowHeight(headerCells);

            void DrawRow(string[][] cells, float height, SKFont font, SKPaint? fill)
            {
                var x = Margin;
                if (fill is not null) canvas!.DrawRect(Margin, y, width, height, fill);
                for (var index = 0; index < cells.Length; index++)
                {
                    canvas!.DrawRect(x, y, widths[index], height, rule);
                    var right = table.Columns[index].Align == ReportAlign.Right;
                    for (var lineIndex = 0; lineIndex < cells[index].Length; lineIndex++)
                        canvas.DrawText(cells[index][lineIndex], right ? x + widths[index] - CellPad : x + CellPad,
                            y + CellPad + 9 + lineIndex * Line, right ? SKTextAlign.Right : SKTextAlign.Left, font, ink);
                    x += widths[index];
                }
                y += height;
            }

            void Header()
            {
                canvas!.DrawText(table.Title, Margin, y + 11, SKTextAlign.Left, heading, ink);
                y += 18;
                DrawRow(headerCells, headerHeight, strong, shade);
            }

            if (!Fits(18 + headerHeight + Line + 2 * CellPad)) NewPage();
            Header();
            foreach (var row in table.Rows)
            {
                if (row.Kind == ReportRowKind.Group)
                {
                    var lines = Wrap(row.Cells.FirstOrDefault()?.Text ?? "", strong, width - 2 * CellPad);
                    var height = Math.Max(1, lines.Count) * Line + 2 * CellPad;
                    if (!Fits(height + Line + 2 * CellPad)) { NewPage(); Header(); }
                    canvas!.DrawRect(Margin, y, width, height, light);
                    canvas.DrawRect(Margin, y, width, height, rule);
                    for (var index = 0; index < lines.Count; index++)
                        canvas.DrawText(lines[index], Margin + CellPad, y + CellPad + 9 + index * Line, SKTextAlign.Left, strong, ink);
                    y += height;
                    continue;
                }
                var font = row.Kind == ReportRowKind.Total ? strong : body;
                var cells = Cells(row.Cells, font);
                var rowHeight = RowHeight(cells);
                if (!Fits(rowHeight)) { NewPage(); Header(); }
                DrawRow(cells, rowHeight, font, row.Kind == ReportRowKind.Total ? shade : null);
            }
            y += 16;
        }
        document.EndPage();
        document.Close();
    }

    /// <summary>A font file from the app's Assets folder, or null when it is not installed with this build.</summary>
    private static SKTypeface? Face(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", file);
        return File.Exists(path) ? SKTypeface.FromFile(path) : null;
    }

    private static string Fit(string text, SKFont font, float width)
    {
        if (font.MeasureText(text) <= width) return text;
        while (text.Length > 1 && font.MeasureText(text + "…") > width) text = text[..^1];
        return text + "…";
    }

    /// <summary>Word-wraps text to a width, breaking long words where needed and keeping explicit line breaks.</summary>
    private static List<string> Wrap(string text, SKFont font, float width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : $"{line} {word}";
                if (font.MeasureText(candidate) <= width) { line = candidate; continue; }
                if (line.Length > 0) lines.Add(line);
                line = word;
                while (font.MeasureText(line) > width && line.Length > 1)
                {
                    var cut = line.Length - 1;
                    while (cut > 1 && font.MeasureText(line[..cut]) > width) cut--;
                    lines.Add(line[..cut]);
                    line = line[cut..];
                }
            }
            lines.Add(line);
        }
        return lines;
    }
}
