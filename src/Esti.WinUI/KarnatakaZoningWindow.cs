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

internal sealed class KarnatakaZoningWindow : Window
{
    private const string TitleText = "Karnataka General Zoning";
    private const string Scope = "Preliminary screening for standard rectangular sites outside declared Local Planning Areas. Confirm site-specific rules with the local authority.";

    public KarnatakaZoningWindow() =>
        ToolWindows.Prepare(this, CreateContent(AppWindow.Id), TitleText, 1120, 760,
            ElementTheme.Default, showPin: true, stripTitle: TitleText);

    internal static FrameworkElement CreateContent(Microsoft.UI.WindowId owner, ByloFormContext? bylo = null)
    {
        var uses = Enum.GetValues<KarnatakaBuildingUse>();
        string[] labels = ["Single dwelling", "Multiple dwellings", "Group housing", "Retail / mercantile",
            "Private office", "Public or semi-public office", "Restaurant", "Hotel or lodge", "Star hotel (up to 3 stars)",
            "Star hotel (above 3 stars)", "Middle or high school", "College or higher education", "Private hospital",
            "Public hospital", "Nursing home / polyclinic", "Assembly hall", "Community hall", "Marriage hall / Kalyana Mantapa",
            "Stadium or exhibition centre", "Warehouse", "Industrial", "Mixed development (commercial with dwellings)"];
        var outside = new CheckBox { Content = "Confirmed outside a declared Local Planning Area" };
        var parcel = Field("Village / survey number (optional)");
        var use = Choice("Building use", labels);
        var ns = Field("North–south dimension before road cut (m)");
        var ew = Field("East–west dimension before road cut (m)");
        var height = Field("Building height including stilt (m)");
        height.Text = "10";
        var confirmedFar = Field("Confirmed FAR (optional)");
        var confirmedCoverage = Field("Confirmed ground coverage % (optional)");
        var limitsSource = Field("Authority or bye-law reference");
        var swapSides = new CheckBox { Content = "Swap left and right setbacks (residential plots up to 150 m²)" };
        var front = Choice("Primary front if widest roads tie", Enum.GetNames<HospetSide>());
        var sides = Enum.GetValues<HospetSide>();
        var widths = sides.Select(side => Field($"{side} road width (m)")).ToArray();
        var lines = sides.Select(side => Field($"{side} building line (m)")).ToArray();
        var widening = sides.Select(side => new RoadWideningInputs(side.ToString(), side.ToString())).ToArray();
        var parking = Field("Parking input");
        var additional = Field("Additional parking input");
        var special = new CheckBox { Content = "Special-control, gramatana or other exception site" };
        var courtWidth = Field("Courtyard width (m)");
        var courtDepth = Field("Courtyard depth (m)");
        var courtWall = Field("Highest courtyard wall (m)");
        var construction = Field("Proposed construction area (m²)");
        var hotWater = new CheckBox { Content = "Building has a hot-water system" };
        var evTotal = Field("Parking spaces assessed for EV charging");
        var evPercent = Field("Authority-confirmed EV share (%)");
        var evSource = Field("EV notification reference");
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        var status = ToolWindows.Caption("");
        status.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var results = new ZoningResults();
        ReportDocument? report = null;

        var inputs = Card("Site inputs", outside, special, parcel, use, Pair(ns, ew), height,
            ToolWindows.Divider(), ToolWindows.Heading("Road frontages"),
            Wrapped("Leave road widths blank where there is no road. Enter prescribed building lines measured from the plot boundary."),
            Pair(widths[0], lines[0]), Pair(widths[1], lines[1]), Pair(widths[2], lines[2]), Pair(widths[3], lines[3]), front, RoadWideningInputs.Group(widening), swapSides,
            new Expander { Header = "Authority-confirmed FAR and coverage", HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { Pair(confirmedFar, confirmedCoverage), limitsSource } } },
            new Expander { Header = "Open courtyard · Table 7", HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { Pair(courtWidth, courtDepth), courtWall } } },
            new Expander { Header = "Solar and EV charging", HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = WorkspaceSpacing.Related,
                    Children = { construction, hotWater, Pair(evTotal, evPercent), evSource } } },
            ToolWindows.Divider(), Pair(parking, additional),
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export } }, status);
        var layout = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
            { Children = { inputs, results } };
        var page = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Gutter,
            Children = { Wrapped(Scope), layout, ToolWindows.Divider(),
                new HyperlinkButton { Content = KarnatakaZoning.Gazette, NavigateUri = new Uri(KarnatakaZoning.SourceUrl) },
                ToolWindows.DeveloperCredit() } };

        foreach (var field in new[] { parcel, ns, ew, height, parking, additional, confirmedFar, confirmedCoverage,
            limitsSource, courtWidth, courtDepth, courtWall, construction, evTotal, evPercent, evSource }.Concat(widths).Concat(lines))
            field.TextChanged += (_, _) => Invalidate();
        hotWater.Checked += (_, _) => Invalidate();
        hotWater.Unchecked += (_, _) => Invalidate();
        front.SelectionChanged += (_, _) => Invalidate();
        outside.Checked += (_, _) => Invalidate();
        outside.Unchecked += (_, _) => Invalidate();
        special.Checked += (_, _) => Invalidate();
        special.Unchecked += (_, _) => Invalidate();
        swapSides.Checked += (_, _) => Invalidate();
        swapSides.Unchecked += (_, _) => Invalidate();
        use.SelectionChanged += (_, _) => Invalidate();
        foreach (var entry in widening) entry.Changed += Invalidate;
        calculate.Click += (_, _) =>
        {
            try { Calculate(); }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                Invalidate();
                status.Text = error is OverflowException ? "Enter dimensions and quantities within a practical range." : error.Message;
            }
        };
        export.Click += async (_, _) =>
        {
            if (report is not { } snapshot) return;
            snapshot = bylo?.IncludeProject(snapshot) ?? snapshot;
            export.IsEnabled = false;
            try
            {
                var picker = new FileSavePicker(owner) { SuggestedFileName = TitleText, DefaultFileExtension = ".pdf" };
                picker.FileTypeChoices.Add("PDF document", [".pdf"]);
                var file = await picker.PickSaveFileAsync();
                if (file is null) return;
                await Task.Run(() => ReportWriter.Write(file.Path, snapshot));
                status.Text = $"PDF saved to {file.Path}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
            {
                status.Text = $"PDF export failed. {error.Message}";
            }
            finally { export.IsEnabled = report is not null; }
        };
        bylo?.Register([("outside", outside, false), ("special", special, false), ("parcel", parcel, false),
            ("use", use, false), ("ns", ns, true), ("ew", ew, true),
            ("height", height, true), ("front", front, false), ("parking", parking, true), ("additional", additional, true),
            ("swapSides", swapSides, false), ("confirmedFar", confirmedFar, true), ("confirmedCoverage", confirmedCoverage, true),
            ("limitsSource", limitsSource, false),
            ("courtWidth", courtWidth, true), ("courtDepth", courtDepth, true), ("courtWall", courtWall, true),
            ("construction", construction, true), ("hotWater", hotWater, false),
            ("evTotal", evTotal, true), ("evPercent", evPercent, true), ("evSource", evSource, false),
            .. sides.SelectMany(side => new (string, Control, bool)[]
            {
                ($"{side}.width", widths[(int)side], true), ($"{side}.line", lines[(int)side], true)
            }), .. widening.SelectMany(input => input.Fields)]);
        Invalidate();
        return new ScrollViewer { Content = page };

        void Invalidate()
        {
            report = null;
            results.Clear();
            export.IsEnabled = false;
            var selected = use.SelectedIndex >= 0;
            var (first, second) = selected ? KarnatakaZoning.ParkingFields(uses[use.SelectedIndex]) : ("", null);
            SetParkingField(parking, first);
            SetParkingField(additional, second);
            calculate.IsEnabled = outside.IsChecked == true && special.IsChecked != true && selected;
            status.Text = special.IsChecked == true ? "Refer this site for a site-specific assessment." :
                outside.IsChecked != true ? "Confirm jurisdiction to calculate." : "";
        }

        void Calculate()
        {
            var roads = new List<KarnatakaRoad>();
            foreach (var side in sides)
            {
                var i = (int)side;
                var width = Number(widths[i]);
                var line = Number(lines[i]);
                if (width.HasValue) roads.Add(new(side, width.Value, line ?? 0));
                else if (line.HasValue) throw new ArgumentException($"Enter the road width for the {side.ToString().ToLowerInvariant()} building line.");
            }
            var cuts = widening.Select((input, i) => input.Cut(Number(widths[i]))).ToArray();
            var (n, e, _) = RoadWidening.Net(Number(ns) ?? 0, Number(ew) ?? 0, cuts[0], cuts[1], cuts[2], cuts[3]);
            var h = Number(height) ?? 0;
            var preferred = front.SelectedIndex < 0 ? (HospetSide?)null : sides[front.SelectedIndex];
            var p = parking.Visibility == Visibility.Visible ? Number(parking) : null;
            var a = additional.Visibility == Visibility.Visible ? Number(additional) : null;
            var courtyardWidth = Number(courtWidth);
            var courtyardDepth = Number(courtDepth);
            var courtyardWall = Number(courtWall);
            var courtyard = courtyardWidth.HasValue || courtyardDepth.HasValue || courtyardWall.HasValue
                ? new KarnatakaCourtyard(courtyardWidth ?? 0, courtyardDepth ?? 0, courtyardWall ?? 0) : null;
            var result = KarnatakaZoning.Calculate(outside.IsChecked == true, uses[use.SelectedIndex], n, e, h, roads, preferred, p, a,
                swapSides.IsChecked == true, courtyard);
            var builtArea = Number(construction);
            var evSpaces = Number(evTotal);
            var evShare = Number(evPercent);
            if (builtArea is <= 0) throw new ArgumentException("Enter a positive construction area.");
            if ((evSpaces.HasValue || evShare.HasValue) &&
                (evSpaces is not decimal count || count < 0 || count != decimal.Truncate(count) ||
                    evShare is null or < 0 or > 100 || string.IsNullOrWhiteSpace(evSource.Text)))
                throw new ArgumentException("Enter whole parking spaces, the confirmed EV percentage and its notification reference.");
            var localFar = result.Far is null ? Number(confirmedFar) : null;
            var localCoverage = result.Coverage is null ? Number(confirmedCoverage) : null;
            if (localFar is <= 0 || localCoverage is <= 0 or > 100)
                throw new ArgumentException("Enter a positive confirmed FAR and a coverage percentage above zero and no greater than 100.");
            if ((localFar.HasValue || localCoverage.HasValue) && string.IsNullOrWhiteSpace(limitsSource.Text))
                throw new ArgumentException("Enter the authority or bye-law reference for the confirmed limits.");
            var far = result.Far ?? localFar;
            var coverage = result.Coverage ?? localCoverage;
            List<(string Label, string Value)> rows =
            [
                ("Plot area", Area(result.PlotArea)),
                ("FAR", far is decimal ratio ? $"{ratio:F2}" + (result.Far.HasValue ? " · Table 6" : " · Authority-confirmed input")
                    : "Enter the applicable FAR confirmed by the local authority."),
                ("FAR floor area", far is decimal factor ? Area(factor * result.PlotArea) : "Awaiting confirmed FAR"),
                ("Ground coverage limit", coverage is decimal percentLimit ? $"{percentLimit:0.##}%" + (result.Coverage.HasValue ? " · Table 6" : " · Authority-confirmed input")
                    : "Enter the applicable ground coverage limit confirmed by the local authority."),
                ("Setback envelope coverage", $"{result.Envelope / result.PlotArea:P2} of plot area"),
                ("Setback envelope", Area(result.Envelope)),
                ("Controlling footprint", coverage is decimal percent
                    ? Area(Math.Min(result.Envelope, result.PlotArea * percent / 100)) : "Subject to applicable coverage"),
                ("Primary frontage", (preferred ?? roads.MaxBy(road => road.Width)!.Side).ToString()),
                ("Minimum road width", result.MinimumRoadWidth > 0 ? Distance(result.MinimumRoadWidth) : "Confirm applicable access requirements"),
                ("Height limit", result.HeightLimit is decimal limit ? $"Below {Distance(limit)}" : "Check applicable height band and overlays"),
                ("Corridor width", "Confirm applicable building bye-laws"),
                ("Car spaces · Table 8", result.CarBays is decimal bays
                    ? $"{bays:F0} × 2.50 × 5.50 m · {Area(bays * KarnatakaZoning.BayArea)} excluding circulation"
                    : "Enter applicable occupancy quantities or confirm with the authority")
            ];
            foreach (var road in roads.Where(road => road.BuildingLine > 0))
                rows.Add(($"{road.Side} building line from boundary", Distance(road.BuildingLine)));
            if (result.Floors is { } floors) rows.Add(("Floor configuration", floors));
            if (result.ParkingLocation is { } location) rows.Add(("Parking location in setback table", location));
            foreach (var side in sides) rows.Add(($"{side} setback", Distance(result.Setbacks[side])));
            rows.Add(("Rules applied", result.Source));
            if (courtyard is not null) rows.Add(("Open courtyard excluded from footprint", Area(courtyard.Width * courtyard.Depth)));
            rows.Add(("Solar water heating", result.PlotArea > 250 && builtArea > 250 && hotWater.IsChecked == true
                ? "Annexure II fallback triggers solar-assisted hot water. Verify local bye-laws and notified capacity."
                : builtArea is null ? "Enter construction area and hot-water details to screen Annexure II."
                : "Annexure II fallback trigger not met. Check applicable local bye-laws."));
            rows.Add(("EV charging", evSpaces.HasValue && evShare.HasValue
                ? $"{Math.Ceiling(evSpaces.Value * evShare.Value / 100):0} spaces · confirmed {evShare:0.##}%"
                : "Confirm the applicable notification under Regulation 16(2), note 12."));
            foreach (var finding in result.Findings) rows.Add(("Review", finding));

            List<(string Label, string Value)> cover =
            [
                ("Source", KarnatakaZoning.Gazette), ("Jurisdiction", "Outside a declared Local Planning Area (user confirmed)"),
                ("Village / survey number", parcel.Text), ("Building use", (string)use.SelectedItem),
                ("Site dimensions", $"{Distance(n)} north–south × {Distance(e)} east–west"), ("Proposed height", Distance(h))
            ];
            foreach (var road in roads)
                cover.Add(($"{road.Side} road", $"{Distance(road.Width)} wide · building line {Distance(road.BuildingLine)} from boundary"));
            cover.AddRange(widening.SelectMany(input => input.Report()));
            if (p.HasValue) cover.Add(((string)parking.Header, p.Value.ToString(CultureInfo.CurrentCulture)));
            if (a.HasValue) cover.Add(((string)additional.Header, a.Value.ToString(CultureInfo.CurrentCulture)));
            if (localFar.HasValue) cover.Add(("Confirmed FAR", $"{localFar:F2}"));
            if (localCoverage.HasValue) cover.Add(("Confirmed ground coverage", $"{localCoverage:0.##}%"));
            if (localFar.HasValue || localCoverage.HasValue) cover.Add(("Authority or bye-law reference", limitsSource.Text.Trim()));
            if (courtyard is not null) cover.Add(("Open courtyard and highest wall", $"{Distance(courtyard.Width)} × {Distance(courtyard.Depth)} · wall {Distance(courtyard.HighestWall)}"));
            if (builtArea.HasValue) cover.Add(("Construction area and hot-water system", $"{Area(builtArea.Value)} · {(hotWater.IsChecked == true ? "Yes" : "No")}"));
            if (evSpaces.HasValue) cover.Add(("EV charging basis", $"{evSpaces:0} spaces · {evShare:0.##}% · {evSource.Text.Trim()}"));
            report = new ReportDocument(TitleText, Scope, cover,
                results.Show(rows));
            export.IsEnabled = true;
            status.Text = "Calculation complete.";
        }
    }

    private static void SetParkingField(TextBox field, string? label)
    {
        if (!Equals(field.Header, label ?? "") && field.Header is not null)
        {
            field.Header = label ?? "";
            field.Text = "";
        }
        field.Visibility = string.IsNullOrEmpty(label) ? Visibility.Collapsed : Visibility.Visible;
        if (label is not null) AutomationProperties.SetName(field, label);
    }

    private static TextBlock Wrapped(string text)
    {
        var block = ToolWindows.Body(text);
        block.TextWrapping = TextWrapping.Wrap;
        return block;
    }

    private static string Area(decimal value) => $"{value:N2} m²";
    private static string Distance(decimal value) => $"{value:N2} m";
    private static decimal? Number(TextBox input) => string.IsNullOrWhiteSpace(input.Text) ? null :
        decimal.TryParse(input.Text, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value)
            ? value : throw new ArgumentException($"Enter a valid number for {input.Header}.");
}
