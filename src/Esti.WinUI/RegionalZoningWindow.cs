using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

internal sealed class RegionalZoningWindow : Window
{
    public RegionalZoningWindow(RegionalPlanningArea city) =>
        ToolWindows.Prepare(this, CreateContent(AppWindow.Id, city), CityTitle(city), 1120, 760,
            ElementTheme.Default, showPin: true, stripTitle: CityTitle(city));

    internal static FrameworkElement CreateContent(Microsoft.UI.WindowId owner, RegionalPlanningArea city,
        ProjectZoningDraft? draft = null, Action<Func<ProjectZoningDraft>, Func<bool>, Action>? bind = null,
        ProjectDetails? projectDetails = null, ByloFormContext? bylo = null)
    {
        var belagavi = city == RegionalPlanningArea.Belagavi;
        var title = CityTitle(city);
        var density = Choice(belagavi ? "Mapped density area" : "Mapped FAR area",
            belagavi ? ["Intensively populated", "Moderately populated"] : ["Zone A", "Zone B"]);
        var zone = Choice("Mapped land use", ["Residential", "Commercial"]);
        var usage = Choice("Building type", []);
        var reference = Field("Locality or survey number (optional)");
        var area = Field("Plot area before road cut (m²)");
        var road = Field("Existing public road width (m)");
        var front = Choice("Front boundary", Enum.GetNames<HospetSide>());
        var ns = Field("North–south dimension before road cut (m)");
        var ew = Field("East–west dimension before road cut (m)");
        var widening = new RoadWideningInputs("Front", "front");
        var height = Field("Proposed building height (m)");
        if (bylo is not null) height.Text = "10";
        var line = Field("Confirmed building line from plot boundary (m, optional)");
        var parking = Field("Floor area assessed for parking (m²)");
        var small = Field(belagavi ? "Dwellings below 100 m²" : "Dwellings up to 75 m²");
        var regular = Field(belagavi ? "Dwellings above 100 m²" : "Dwellings above 75 m² through 150 m²");
        var large = Field(belagavi ? "Dwellings of exactly 100 m²" : "Confirmed car spaces for dwellings above 150 m²");
        var complex = new CheckBox { Content = "Corner, irregular, road widening or special-control site" };
        var status = ToolWindows.Caption("");
        status.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var note = ToolWindows.Caption("Preliminary screening from the named master plan. Check the mapped plot and any applicable amendments with the authority.");
        note.TextWrapping = TextWrapping.Wrap;
        var results = new ZoningResults();
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        ReportDocument? report = null;
        IReadOnlyList<RegionalBuildingUse> allowed = [];
        var inputs = Card("Site inputs", reference, Pair(density, zone), usage, Pair(ns, ew), Pair(area, height),
            ToolWindows.Divider(), ToolWindows.Heading("Road frontage"), Pair(front, road), RoadWideningInputs.Group([widening]), line, complex,
            ToolWindows.Divider(), parking, Pair(small, regular), large, new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export }
            }, status);
        var page = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
            { Children = { inputs, results } };
        var source = belagavi
            ? "https://belagavi.uda.gov.in/en/zonal-regulation"
            : "https://hubballi-dharwad.uda.gov.in/en/planning";
        var body = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Gutter,
            Children = { note, page, ToolWindows.Divider(),
                new HyperlinkButton { Content = "Authority zoning sources", NavigateUri = new Uri(source) },
                new HyperlinkButton { Content = "Karnataka zoning amendments", NavigateUri = new Uri("https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-05-22.10356/") },
                ToolWindows.DeveloperCredit() } };

        foreach (var field in new[] { reference, ns, ew, height, line, parking, small, regular, large }) field.TextChanged += (_, _) => Invalidate();
        foreach (var field in new[] { area, road }) field.TextChanged += (_, _) => Refresh();
        foreach (var picker in new[] { density, zone }) picker.SelectionChanged += (_, _) => Refresh();
        front.SelectionChanged += (_, _) => Invalidate();
        complex.Checked += (_, _) => Refresh();
        complex.Unchecked += (_, _) => Refresh();
        usage.SelectionChanged += (_, _) => Invalidate();
        calculate.Click += (_, _) =>
        {
            try { Calculate(); }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                Invalidate();
                status.Text = error.Message;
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
                status.Text = $"PDF saved to {file.Path}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
            {
                status.Text = $"PDF export failed. {error.Message}";
            }
            finally { export.IsEnabled = report is not null; }
        };
        widening.Changed += () => Refresh();
        Refresh();
        draft ??= bylo?.Draft;
        bind ??= bylo?.Bind;
        if (bind is not null)
            ProjectZoningForm.Bind(draft, bind, usage, Refresh, [
                ("reference", reference, false), ("density", density, false), ("zone", zone, false),
                ("area", area, true), ("roadWidth", road, true), ("front", front, false),
                ("northSouth", ns, true), ("eastWest", ew, true), ("complex", complex, false),
                ("building", usage, false), ("height", height, true), ("buildingLine", line, true), ("parkingArea", parking, true),
                ("apartmentsSmall", small, true), ("apartmentsRegular", regular, true), ("apartmentsLarge", large, true), .. widening.Fields]);
        return new ScrollViewer { Content = body };

        RegionalBuildingUse? Use() => usage.SelectedIndex >= 0 && usage.SelectedIndex < allowed.Count ? allowed[usage.SelectedIndex] : null;

        void Refresh()
        {
            var previous = Use();
            IReadOnlyList<RegionalBuildingUse> choices = density.SelectedIndex < 0 || zone.SelectedIndex < 0 || complex.IsChecked == true
                ? [] : RegionalZoning.Uses(city, zone.SelectedIndex == 1, Parse(area) ?? (Parse(ns) ?? 0) * (Parse(ew) ?? 0), Parse(road) ?? 0, density.SelectedIndex == 0);
            if (!allowed.SequenceEqual(choices))
            {
                allowed = choices;
                usage.ItemsSource = choices.Select(UseName).ToArray();
                usage.SelectedIndex = previous is { } selected ? Array.IndexOf(choices.ToArray(), selected) : -1;
            }
            usage.IsEnabled = choices.Count > 0;
            Invalidate();
        }

        void Invalidate()
        {
            report = null;
            results.Clear();
            export.IsEnabled = false;
            var selected = Use();
            parking.Visibility = selected is null or RegionalBuildingUse.House or RegionalBuildingUse.Apartments ? Visibility.Collapsed : Visibility.Visible;
            small.Visibility = regular.Visibility = large.Visibility = selected is RegionalBuildingUse.Apartments or RegionalBuildingUse.Mixed ? Visibility.Visible : Visibility.Collapsed;
            calculate.IsEnabled = selected.HasValue;
            status.Text = complex.IsChecked == true ? "Refer this parcel for site-specific authority review." :
                allowed.Count == 0 ? "Enter the mapped area, land use, plot area and existing road width." : "";
        }

        void Calculate()
        {
            if (Use() is not { } selected) return;
            if (front.SelectedIndex < 0) throw new ArgumentException("Select the front boundary.");
            var boundary = (HospetSide)front.SelectedIndex;
            var roadWidth = Required(road);
            var net = RoadWideningInputs.Single(Required(ns), Required(ew), boundary, widening.Cut(roadWidth), Required(area));
            var (width, depth) = HospetZoning.SiteDimensions(net.NorthSouth, net.EastWest, boundary);
            var plotArea = net.Area;
            var lineDistance = string.IsNullOrWhiteSpace(line.Text) ? 0 : Required(line, true);
            var apartments = selected is RegionalBuildingUse.Apartments or RegionalBuildingUse.Mixed;
            decimal Count(TextBox field) => string.IsNullOrWhiteSpace(field.Text) ? 0 : Required(field, true);
            var other = apartments ? Count(large) : 0;
            if (belagavi && other > 0)
                throw new ArgumentException("Table 11 does not classify dwellings of exactly 100 m². Confirm their parking requirements with BUDA.");
            var result = RegionalZoning.Calculate(city, selected, density.SelectedIndex == 0, plotArea, depth, width,
                roadWidth, Required(height), lineDistance, selected is RegionalBuildingUse.House or RegionalBuildingUse.Apartments ? null : Required(parking),
                apartments ? Count(small) : 0, apartments ? Count(regular) : 0, other);
            var setbacks = result.Setbacks;
            var footprint = Math.Min(plotArea * result.Coverage / 100, setbacks.Envelope(depth, width));
            var rows = new List<(string Label, string Value)>
            {
                ("Plot area", Square(plotArea)),
                ("Base FAR", $"{result.Far:0.00}"), ("FAR floor area", Square(plotArea * result.Far)),
                ("Table coverage", $"{result.Coverage:0}%"), ("Maximum footprint", Square(footprint)),
                ("Front setback", Metres(setbacks.Front)), ("Rear setback", Metres(setbacks.Rear)),
                ("Left setback", Metres(setbacks.Left)), ("Right setback", Metres(setbacks.Right))
            };
            if (result.PremiumFar > 0)
                rows.Add(("Premium FAR subject to approval", $"+{result.PremiumFar:0.00} · {Square(plotArea * result.PremiumFar)} additional area"));
            if (lineDistance > 0) rows.Add(("Confirmed building line from boundary", Metres(lineDistance)));
            if (Required(height) > (belagavi ? 15 : 12))
                rows.Add(("Height review", "Confirm access, fire requirements and other height controls with the authority."));
            if (selected == RegionalBuildingUse.Mixed && zone.SelectedIndex != 1)
                rows.Add(("Commercial use in Residential (Mixed)", "Commercial use may not exceed 30% of the total built-up area · Master Plan clause 11.2."));
            if (selected == RegionalBuildingUse.Mixed)
                rows.Add(("Ground-floor rule", "Shops on the ground floor: the commercial rules apply to the whole building. If the ground floor is residential, assess the building as a dwelling or apartments."));
            rows.Add(("Minimum corridor", selected switch
            {
                RegionalBuildingUse.House when belagavi => "1.00 m · Table 13",
                RegionalBuildingUse.Apartments when belagavi => "1.00 m · Table 13",
                RegionalBuildingUse.Apartments => "1.50 m for the common stair corridor · Table 10-6",
                RegionalBuildingUse.House => "Table 10-6 lists no corridor width for an internal dwelling stair. Verify applicable access rules.",
                RegionalBuildingUse.Retail or RegionalBuildingUse.Office => belagavi ? "2.00 m · Table 13" : "1.50 m · Table 10-6",
                RegionalBuildingUse.Mixed => belagavi ? "2.00 m for commercial areas, 1.00 m for dwellings · Table 13" : "1.50 m · Table 10-6 (use the stair corridor width for the dwellings)",
                _ => "Confirm the applicable restaurant or assembly classification."
            }));
            if (result.CarSpaces is decimal spaces)
            {
                rows.Add(("Car parking", $"{spaces:0} spaces · {Square(result.CarBayArea)} car bay area"));
                rows.Add(("Two-wheeler allocation", belagavi ? "Reserve 10% of car parking per Table 11 notes" :
                    Square(spaces * 3.125m)));
                if (!belagavi) rows.Add(("Combined car and scooter parking", Square(spaces * 16.875m)));
                if (apartments && !belagavi) rows.Add(("Visitor parking", "Confirm the visitor share of additional parking under Table 11-10."));
            }
            else if (!belagavi && plotArea > 200) rows.Add(("Car parking", "1 space for the dwelling"));
            else if (!belagavi && plotArea > 100) rows.Add(("Parking", "2 scooter spaces for the dwelling"));
            else rows.Add(("Parking", "Confirm single-dwelling requirements with the authority"));

            var entries = new List<(string Label, string Value)>
            {
                ("Locality or survey reference", reference.Text), ("Mapped area", (string)density.SelectedItem),
                ("Mapped land use", (string)zone.SelectedItem), ("Building type", UseName(selected)),
                ("Net plot area (after road cut)", Square(plotArea)), ("Existing public road", Metres(roadWidth)),
                ("Dimensions", $"{Metres(depth)} depth × {Metres(width)} width"),
                ("Front boundary", (string)front.SelectedItem), ("Proposed height", Metres(Required(height))),
                ("Confirmed building line", Metres(lineDistance)), ("Source", result.Reference)
            };
            entries.AddRange(widening.Report());
            if (projectDetails is { } project)
                entries.InsertRange(0, [("Project", project.Name), ("Project code", project.Number)]);
            if (apartments)
                entries.AddRange([(Convert.ToString(small.Header)!, small.Text), (Convert.ToString(regular.Header)!, regular.Text),
                    (Convert.ToString(large.Header)!, large.Text)]);
            if (selected is not (RegionalBuildingUse.House or RegionalBuildingUse.Apartments)) entries.Add(("Floor area assessed for parking", parking.Text));
            report = new ReportDocument(title, "Preliminary screening · Confirm with the planning authority", entries,
                results.Show(rows));
            export.IsEnabled = true;
        }
    }

    private static string CityTitle(RegionalPlanningArea city) =>
        city == RegionalPlanningArea.Belagavi ? "Belagavi Zoning Calculator" : "Hubballi–Dharwad Zoning Calculator";

    private static string UseName(RegionalBuildingUse use) => use switch
    {
        RegionalBuildingUse.House => "Single-family dwelling",
        RegionalBuildingUse.Retail => "Retail shop",
        RegionalBuildingUse.Office => "Office building",
        RegionalBuildingUse.Apartments => "Apartments",
        RegionalBuildingUse.Mixed => "Mixed development (commercial with dwellings)",
        _ => "Restaurant"
    };

    private static string Square(decimal value) => $"{value:N2} m²";
    private static string Metres(decimal value) => $"{value:N2} m";
    private static decimal? Parse(TextBox field) => decimal.TryParse(field.Text,
        NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value) ? value : null;

    private static decimal Required(TextBox field, bool allowZero = false) =>
        Parse(field) is decimal value && (value > 0 || allowZero && value == 0) ? value :
            throw new ArgumentException($"Enter a valid value for {field.Header}.");

    internal static ComboBox Choice(string label, string[] choices)
    {
        var box = new ComboBox { Header = label, ItemsSource = choices, PlaceholderText = "Select",
            HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolWindows.StyleControl(box);
        AutomationProperties.SetName(box, label);
        return box;
    }

    internal static TextBox Field(string label)
    {
        var field = new TextBox { Header = label };
        ToolWindows.StyleControl(field);
        AutomationProperties.SetName(field, label);
        return field;
    }

    internal static FrameworkElement Card(string name, params FrameworkElement[] fields)
    {
        var content = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { ToolWindows.Heading(name) } };
        foreach (var field in fields) content.Children.Add(field);
        return ToolWindows.Layer(content);
    }

    internal static WorkspaceGrid Pair(params FrameworkElement[] fields)
    {
        var grid = new WorkspaceGrid(WorkspaceComposition.Paired, WorkspaceSpacing.Related);
        foreach (var field in fields) grid.Children.Add(field);
        return grid;
    }
}
