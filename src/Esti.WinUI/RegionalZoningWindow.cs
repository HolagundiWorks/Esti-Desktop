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
    public RegionalZoningWindow(RegionalPlanningArea city)
    {
        var belagavi = city == RegionalPlanningArea.Belagavi;
        var title = belagavi ? "Belagavi Zoning Calculator" : "Hubballi–Dharwad Zoning Calculator";
        var density = Choice(belagavi ? "Mapped density area" : "Mapped FAR area",
            belagavi ? ["Intensively populated", "Moderately populated"] : ["Zone A", "Zone B"]);
        var zone = Choice("Mapped land use", ["Residential", "Commercial"]);
        var usage = Choice("Building type", []);
        var reference = Field("Locality or survey number (optional)");
        var area = Field("Net plot area (m²)");
        var road = Field("Existing public road width (m)");
        var front = Choice("Front boundary", Enum.GetNames<HospetSide>());
        var ns = Field("North–south dimension (m)");
        var ew = Field("East–west dimension (m)");
        var height = Field("Proposed building height (m)");
        var line = Field("Confirmed building line from plot boundary (m, optional)");
        var parking = Field("Floor area assessed for parking (m²)");
        var complex = new CheckBox { Content = "Corner, irregular, road widening or special-control site" };
        var status = ToolWindows.Caption("");
        status.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var note = ToolWindows.Caption("Preliminary screening from the named master plan. Check the mapped plot and any applicable amendments with the authority.");
        note.TextWrapping = TextWrapping.Wrap;
        var results = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        ReportDocument? report = null;
        IReadOnlyList<RegionalBuildingUse> allowed = [];
        var inputs = Card("Parcel and building", reference, Pair(density, zone), Pair(area, road), front, Pair(ns, ew),
            complex, usage, Pair(height, line), parking, new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export }
            }, status);
        var page = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
            { Children = { inputs, Card("Development limits", results) } };
        var source = belagavi
            ? "https://belagavi.uda.gov.in/en/zonal-regulation"
            : "https://hubballi-dharwad.uda.gov.in/en/planning";
        var body = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Gutter,
            Children = { note, page, ToolWindows.Divider(),
                new HyperlinkButton { Content = "Authority zoning sources", NavigateUri = new Uri(source) },
                new HyperlinkButton { Content = "Karnataka zoning amendments", NavigateUri = new Uri("https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-05-22.10356/") },
                ToolWindows.DeveloperCredit() } };
        ToolWindows.Prepare(this, new ScrollViewer { Content = body }, title, 1120, 760,
            ElementTheme.Default, showPin: true, stripTitle: title);

        foreach (var field in new[] { reference, ns, ew, height, line, parking }) field.TextChanged += (_, _) => Invalidate();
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
            export.IsEnabled = false;
            try
            {
                var picker = new FileSavePicker(AppWindow.Id) { SuggestedFileName = title, DefaultFileExtension = ".pdf" };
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
        Refresh();

        RegionalBuildingUse? Use() => usage.SelectedIndex >= 0 && usage.SelectedIndex < allowed.Count ? allowed[usage.SelectedIndex] : null;

        void Refresh()
        {
            var previous = Use();
            IReadOnlyList<RegionalBuildingUse> choices = density.SelectedIndex < 0 || zone.SelectedIndex < 0 || complex.IsChecked == true
                ? [] : RegionalZoning.Uses(city, zone.SelectedIndex == 1, Parse(area) ?? 0, Parse(road) ?? 0);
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
            results.Children.Clear();
            export.IsEnabled = false;
            var selected = Use();
            parking.Visibility = selected is null or RegionalBuildingUse.House ? Visibility.Collapsed : Visibility.Visible;
            calculate.IsEnabled = selected.HasValue;
            status.Text = complex.IsChecked == true ? "Refer this parcel for site-specific authority review." :
                allowed.Count == 0 ? "Enter the mapped area, land use, plot area and existing road width." : "";
        }

        void Calculate()
        {
            if (Use() is not { } selected) return;
            if (front.SelectedIndex < 0) throw new ArgumentException("Select the front boundary.");
            var (width, depth) = HospetZoning.SiteDimensions(Required(ns), Required(ew), (HospetSide)front.SelectedIndex);
            var plotArea = Required(area);
            var roadWidth = Required(road);
            var lineDistance = string.IsNullOrWhiteSpace(line.Text) ? 0 : Required(line, true);
            var result = RegionalZoning.Calculate(city, selected, density.SelectedIndex == 0, plotArea, depth, width,
                roadWidth, Required(height), lineDistance, selected == RegionalBuildingUse.House ? null : Required(parking));
            var setbacks = result.Setbacks;
            var footprint = Math.Min(plotArea * result.Coverage / 100, setbacks.Envelope(depth, width));
            var rows = new List<(string Label, string Value)>
            {
                ("Base FAR", $"{result.Far:0.00}"), ("FAR floor area", Square(plotArea * result.Far)),
                ("Table coverage", $"{result.Coverage:0}%"), ("Maximum footprint", Square(footprint)),
                ("Front setback", Metres(setbacks.Front)), ("Rear setback", Metres(setbacks.Rear)),
                ("Left setback", Metres(setbacks.Left)), ("Right setback", Metres(setbacks.Right))
            };
            if (result.CarSpaces is decimal spaces)
            {
                rows.Add(("Car parking", $"{spaces:0} spaces · {Square(result.CarBayArea)} car bay area"));
                rows.Add(("Two-wheeler allocation", belagavi ? "Reserve 10% of car parking per Table 11 notes" :
                    Square(spaces * 3.125m)));
            }
            else if (!belagavi && plotArea > 200) rows.Add(("Car parking", "1 space for the dwelling"));
            else if (!belagavi && plotArea > 100) rows.Add(("Parking", "2 scooter spaces for the dwelling"));
            else rows.Add(("Parking", "Confirm single-dwelling requirements with the authority"));

            results.Children.Clear();
            foreach (var (label, value) in rows)
            {
                var row = ToolWindows.Body($"{label} · {value}");
                row.TextWrapping = TextWrapping.Wrap;
                results.Children.Add(row);
            }
            var entries = new List<(string Label, string Value)>
            {
                ("Locality or survey reference", reference.Text), ("Mapped area", (string)density.SelectedItem),
                ("Mapped land use", (string)zone.SelectedItem), ("Building type", UseName(selected)),
                ("Net plot area", Square(plotArea)), ("Existing public road", Metres(roadWidth)),
                ("Dimensions", $"{Metres(depth)} depth × {Metres(width)} width"),
                ("Front boundary", (string)front.SelectedItem), ("Proposed height", Metres(Required(height))),
                ("Confirmed building line", Metres(lineDistance)), ("Source", result.Reference)
            };
            if (selected != RegionalBuildingUse.House) entries.Add(("Floor area assessed for parking", parking.Text));
            report = new ReportDocument(title, "Preliminary screening · Confirm with the planning authority", entries,
                [new ReportTable("Development limits", [new("Measure", 44), new("Result", 56)],
                    rows.Select(row => new ReportRow([row.Label, row.Value])).ToArray())]);
            export.IsEnabled = true;
        }
    }

    private static string UseName(RegionalBuildingUse use) => use switch
    {
        RegionalBuildingUse.House => "Single-family dwelling",
        RegionalBuildingUse.Retail => "Retail shop",
        RegionalBuildingUse.Office => "Office building",
        _ => "Restaurant"
    };

    private static string Square(decimal value) => $"{value:N2} m²";
    private static string Metres(decimal value) => $"{value:N2} m";
    private static decimal? Parse(TextBox field) => decimal.TryParse(field.Text,
        NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value) ? value : null;

    private static decimal Required(TextBox field, bool allowZero = false) =>
        Parse(field) is decimal value && (value > 0 || allowZero && value == 0) ? value :
            throw new ArgumentException($"Enter a valid value for {field.Header}.");

    private static ComboBox Choice(string label, string[] choices)
    {
        var box = new ComboBox { Header = label, ItemsSource = choices, PlaceholderText = "Select",
            HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolWindows.StyleControl(box);
        AutomationProperties.SetName(box, label);
        return box;
    }

    private static TextBox Field(string label)
    {
        var field = new TextBox { Header = label };
        ToolWindows.StyleControl(field);
        AutomationProperties.SetName(field, label);
        return field;
    }

    private static FrameworkElement Card(string name, params FrameworkElement[] fields)
    {
        var content = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { ToolWindows.Heading(name) } };
        foreach (var field in fields) content.Children.Add(field);
        return ToolWindows.Layer(content);
    }

    private static WorkspaceGrid Pair(params FrameworkElement[] fields)
    {
        var grid = new WorkspaceGrid(WorkspaceComposition.Paired, WorkspaceSpacing.Related);
        foreach (var field in fields) grid.Children.Add(field);
        return grid;
    }
}
