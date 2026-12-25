using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using static Esti.WinUI.RegionalZoningWindow;

namespace Esti.WinUI;

internal static class KalaburagiZoningForm
{
    internal static FrameworkElement Create(Microsoft.UI.WindowId owner, ByloFormContext? bylo = null)
    {
        const string title = "Kalaburagi zoning";
        const string scope = "Draft 2041 screening for standard rectangular sites. Confirm the applicable approved rules and mapped use with KUDA before submission.";
        string[] names = ["Single dwelling", "Apartments", "Retail / bank", "Office / IT", "Restaurant", "Lodging",
            "Public or semi-public building", "Educational building", "Government hospital", "Private hospital", "Nursing home",
            "Assembly or community hall", "Industrial building", "Storage building", "Mixed development (commercial with dwellings)"];
        var uses = Enum.GetValues<KalaburagiUse>();
        var sides = Enum.GetValues<HospetSide>();
        var use = Choice("Building use", names);
        var mappedUse = Field("Mapped use and approval reference (optional)");
        var reference = Field("Locality or survey number (optional)");
        var ns = Field("North–south dimension before road cut (m)");
        var ew = Field("East–west dimension before road cut (m)");
        var height = Field("Total building height (m)");
        height.Text = "10";
        var front = Choice("Primary front if widest roads tie", Enum.GetNames<HospetSide>());
        var widths = sides.Select(side => Field($"{side} existing road width (m)")).ToArray();
        var lines = sides.Select(side => Field($"{side} building line from plot boundary (m)")).ToArray();
        var widening = sides.Select(side => new RoadWideningInputs(side.ToString(), side.ToString())).ToArray();
        string[] streetOptions = ["Manual or unlisted road", .. KalaburagiRoadLines.DraftTable17.Select(item => item.Stretch)];
        var stretches = sides.Select(side => Choice($"{side} Table 17 road stretch", streetOptions)).ToArray();
        var offsets = sides.Select(side => Field($"{side} surveyed centreline offset (m)")).ToArray();
        var lookup = new StackPanel { Spacing = WorkspaceSpacing.Related };
        for (var i = 0; i < sides.Length; i++)
        {
            stretches[i].SelectedIndex = 0;
            lookup.Children.Add(Pair(stretches[i], offsets[i]));
        }
        var parking = Field("Parking quantity");
        var large = Field("Dwellings above 75 m²");
        var exception = new CheckBox { Content = "Road widening, special-control area or non-standard layout" };
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        var message = ToolWindows.Caption("");
        message.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
        var results = new ZoningResults();
        ReportDocument? report = null;
        var inputs = Card("Site inputs", reference, use, mappedUse, Pair(ns, ew), height, exception,
            ToolWindows.Divider(), ToolWindows.Heading("Road frontages"),
            Wrapped("Leave road widths blank where there is no road. Enter a confirmed line from the boundary, or select its draft Table 17 road stretch and surveyed centreline offset."),
            Pair(widths[0], lines[0]), Pair(widths[1], lines[1]), Pair(widths[2], lines[2]), Pair(widths[3], lines[3]), front, RoadWideningInputs.Group(widening),
            new Expander { Header = "Draft Table 17 building lines", Content = lookup, HorizontalAlignment = HorizontalAlignment.Stretch },
            ToolWindows.Divider(), Pair(parking, large),
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export } }, message);
        var layout = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
            { Children = { inputs, results } };
        var body = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Gutter,
            Children = { Wrapped(scope), layout, ToolWindows.Divider(),
                new HyperlinkButton { Content = KalaburagiZoning.Plan, NavigateUri = new Uri(KalaburagiZoning.Source) },
                new HyperlinkButton { Content = "KUDA land-use maps and plan status", NavigateUri = new Uri("https://kalaburagi.uda.gov.in/en/master-plan") },
                ToolWindows.DeveloperCredit() } };

        foreach (var field in new[] { reference, ns, ew, height, parking, large, mappedUse }.Concat(widths).Concat(lines).Concat(offsets))
            field.TextChanged += (_, _) => Invalidate();
        foreach (var stretch in stretches) stretch.SelectionChanged += (_, _) => Invalidate();
        front.SelectionChanged += (_, _) => Invalidate();
        exception.Checked += (_, _) => Invalidate();
        exception.Unchecked += (_, _) => Invalidate();
        use.SelectionChanged += (_, _) =>
        {
            var label = use.SelectedIndex < 0 ? null : KalaburagiZoning.ParkingInput(uses[use.SelectedIndex]);
            parking.Header = label ?? "";
            if (label is not null) AutomationProperties.SetName(parking, label);
            parking.Visibility = label is null ? Visibility.Collapsed : Visibility.Visible;
            large.Visibility = use.SelectedIndex == (int)KalaburagiUse.Apartments ? Visibility.Visible : Visibility.Collapsed;
            parking.Text = large.Text = "";
            Invalidate();
        };
        foreach (var entry in widening) entry.Changed += Invalidate;
        calculate.Click += (_, _) =>
        {
            try { Calculate(); }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                Invalidate();
                message.Text = error is OverflowException ? "Enter site dimensions and quantities within a practical range." : error.Message;
            }
        };
        export.Click += async (_, _) =>
        {
            if (report is not { } snapshot) return;
            snapshot = bylo?.IncludeProject(snapshot) ?? snapshot;
            export.IsEnabled = false;
            try
            {
                var picker = new FileSavePicker(owner) { SuggestedFileName = title, DefaultFileExtension = ".pdf" };
                picker.FileTypeChoices.Add("PDF document", [".pdf"]);
                var file = await picker.PickSaveFileAsync();
                if (file is null) return;
                await Task.Run(() => ReportWriter.Write(file.Path, snapshot));
                message.Text = $"PDF saved to {file.Path}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
            {
                message.Text = $"PDF export failed. {error.Message}";
            }
            finally { export.IsEnabled = report is not null; }
        };
        parking.Visibility = large.Visibility = Visibility.Collapsed;
        bylo?.Register([("reference", reference, false), ("use", use, false), ("ns", ns, true), ("ew", ew, true),
            ("height", height, true), ("exception", exception, false), ("front", front, false),
            ("parking", parking, true), ("large", large, true), ("mappedUse", mappedUse, false),
            .. sides.SelectMany(side => new (string, Control, bool)[]
            {
                ($"{side}.width", widths[(int)side], true), ($"{side}.line", lines[(int)side], true),
                ($"{side}.stretch", stretches[(int)side], false), ($"{side}.offset", offsets[(int)side], true)
            }), .. widening.SelectMany(input => input.Fields)]);
        Invalidate();
        return new ScrollViewer { Content = body };

        void Invalidate()
        {
            report = null;
            results.Clear();
            export.IsEnabled = false;
            calculate.IsEnabled = use.SelectedIndex >= 0 && exception.IsChecked != true;
            message.Text = exception.IsChecked == true ? "Refer this site to KUDA for a site-specific assessment." : "";
        }

        void Calculate()
        {
            var roads = new List<KarnatakaRoad>();
            var lineEvidence = new List<(string Label, string Value)>();
            foreach (var side in sides)
            {
                var i = (int)side;
                var width = Number(widths[i]);
                var line = Number(lines[i]);
                if (stretches[i].SelectedIndex > 0)
                {
                    var stretch = KalaburagiRoadLines.DraftTable17[stretches[i].SelectedIndex - 1];
                    var offset = Number(offsets[i]) ?? throw new ArgumentException($"Enter the surveyed {side} centreline offset.");
                    var tableLine = KalaburagiRoadLines.FromBoundary(stretch, offset);
                    line = Math.Max(line ?? 0, tableLine);
                    lineEvidence.Add(($"{side} Table 17 line", $"{stretch.Stretch} · {Distance(stretch.FromCentre)} from centreline · surveyed offset {Distance(offset)}"));
                }
                if (width.HasValue) roads.Add(new(side, width.Value, line ?? 0));
                else if (line.HasValue) throw new ArgumentException($"Enter the {side} road width before setting its building line.");
            }
            var cuts = widening.Select((input, i) => input.Cut(Number(widths[i]))).ToArray();
            var (n, e, _) = RoadWidening.Net(Number(ns) ?? 0, Number(ew) ?? 0, cuts[0], cuts[1], cuts[2], cuts[3]);
            var h = Number(height) ?? 0;
            var selected = uses[use.SelectedIndex];
            var p = parking.Visibility == Visibility.Visible ? Number(parking) : null;
            var a = large.Visibility == Visibility.Visible ? Number(large) : null;
            var result = KalaburagiZoning.Calculate(selected, n, e, h, roads,
                front.SelectedIndex >= 0 ? sides[front.SelectedIndex] : null, p, a);
            List<(string Label, string Value)> rows =
            [
                ("Plot area", Area(result.Area)),
                ("Base FAR", result.Far is decimal far ? $"{far:F2} · {result.FarSource}" : "Authority review"),
                ("FAR floor area", result.Far is decimal ratio ? Area(ratio * result.Area) : "Authority review"),
                ("Ground coverage", "No numeric limit in the selected draft table. Confirm with KUDA."),
                ("Setback envelope", $"{Area(result.Envelope)} · {result.SetbackSource}"),
                ("Primary frontage", result.Front.ToString()),
                ("Car parking", result.CarSpaces is decimal cars
                    ? $"{cars:F0} spaces · {Area(cars * KalaburagiZoning.CarBayArea)} bay area · Draft Table 8"
                    : "Enter occupancy quantities or confirm requirements with KUDA."),
                ("Minimum corridor", $"{Distance(result.Corridor)} · Draft section 8"),
                ("Planning basis", KalaburagiZoning.Plan)
            ];
            rows.Add(("Mapped use", string.IsNullOrWhiteSpace(mappedUse.Text)
                ? "Confirm the mapped land use and approvals separately with KUDA."
                : $"{mappedUse.Text.Trim()} · user supplied"));
            foreach (var side in sides) rows.Add(($"{side} setback", Distance(result.Setbacks[side])));
            if (result.ServiceSpaces is decimal service) rows.Add(("Lorry or loading bay parking",
                $"{service:F0} bays · {Area(service * KalaburagiZoning.ServiceBayArea)} · Draft Table 8"));
            if (result.CarSpaces is not null)
                rows.Add(("Parking driveway", "3.00 m minimum. Bay area excludes drive aisles and manoeuvring."));
            if (result.CarSpaces is decimal bays && selected is KalaburagiUse.GovernmentHospital or KalaburagiUse.Hospital)
                rows.Add(("Visitor parking", $"Reserve 10% of the {bays:F0} car spaces under Table 8."));
            if (selected == KalaburagiUse.Apartments)
                rows.Add(("Parking boundary case", "Confirm parking for a dwelling of exactly 75 m² under Table 8."));
            foreach (var finding in result.Findings) rows.Add(("Review", finding));
            List<(string Label, string Value)> cover =
            [
                ("Source", KalaburagiZoning.Plan), ("Locality or survey number", reference.Text),
                ("Building use", names[use.SelectedIndex]), ("Building height", Distance(h)),
                ("Site dimensions", $"{Distance(n)} north–south × {Distance(e)} east–west")
            ];
            foreach (var road in roads)
                cover.Add(($"{road.Side} frontage", $"{Distance(road.Width)} existing width · {Distance(road.BuildingLine)} line from boundary"));
            cover.AddRange(lineEvidence);
            cover.AddRange(widening.SelectMany(input => input.Report()));
            if (p.HasValue) cover.Add(((string)parking.Header, p.Value.ToString(CultureInfo.CurrentCulture)));
            if (a.HasValue) cover.Add(((string)large.Header, a.Value.ToString(CultureInfo.CurrentCulture)));
            report = new ReportDocument(title, "Draft 2041 screening · Confirm approved rules with KUDA", cover, results.Show(rows));
            export.IsEnabled = true;
            message.Text = "Calculation complete.";
        }
    }

    private static TextBlock Wrapped(string text)
    {
        var block = ToolWindows.Body(text);
        block.TextWrapping = TextWrapping.Wrap;
        return block;
    }

    private static decimal? Number(TextBox input) => string.IsNullOrWhiteSpace(input.Text) ? null :
        decimal.TryParse(input.Text, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value)
            ? value : throw new ArgumentException($"Enter a valid number for {input.Header}.");

    private static string Area(decimal value) => $"{value:N2} m²";
    private static string Distance(decimal value) => $"{value:N2} m";
}
