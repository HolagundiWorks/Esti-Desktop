using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

internal sealed class BengaluruZoningWindow : Window
{
    private const string Plan = "https://site.bbmp.gov.in/documents/Zoning_Regulations_RMP2015f.pdf";
    private const string January = "https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-01-05.9676/";
    private const string October = "https://egazette.servantsofknowledge.in/details/in.gazette.karnataka_eo.2026-10-17.12631/";
    private const string Byelaws = "https://site.bbmp.gov.in/documents/BBMP%20Building%20Bye-Laws%202003.pdf";

    public BengaluruZoningWindow() => ToolWindows.Prepare(this, CreateContent(AppWindow.Id), "BBMP Zoning Calculator",
        1120, 760, ElementTheme.Default, showPin: true, stripTitle: "BBMP Zoning");

    internal static FrameworkElement CreateContent(Microsoft.UI.WindowId owner,
        ProjectZoningDraft? draft = null, Action<Func<ProjectZoningDraft>, Func<bool>, Action>? bind = null,
        ProjectDetails? projectDetails = null, ByloFormContext? bylo = null)
    {
        var corporation = Choice("City corporation", ["Central", "North", "South", "East", "West"]);
        var location = Field("Ward, locality or survey number (optional)");
        var zone = Choice("Mapped RMP land use", ["Residential (Main)", "Residential (Mixed)", "Commercial (Central)", "Commercial (Business)"]);
        var ring = Choice("RMP planning ring", ["Ring I", "Ring II", "Ring III"]);
        var plot = Field("Plot area before road cut (m²)");
        var road = Field("Existing public road width (m)");
        var front = Choice("Front boundary", Enum.GetNames<HospetSide>());
        var ns = Field("North–south dimension before road cut (m)");
        var ew = Field("East–west dimension before road cut (m)");
        var widening = new RoadWideningInputs("Front", "front");
        var side = Choice("Single side setback", ["Left", "Right"]);
        var height = Field("Height above parking stilt (m)");
        if (bylo is not null) height.Text = "10";
        var stilt = Field("Parking-only stilt height (m, optional)");
        var buildingLine = Field("Confirmed building line from plot boundary (m, optional)");
        var complex = new CheckBox { Content = "Corner plot, irregular site, private access, road widening or special overlay" };
        var use = Choice("Screened building type", []);
        var floorArea = Field("Proposed FAR-counted floor area (m², optional)");
        var footprint = Field("Proposed footprint (m², optional)");
        var parkingArea = Field("Floor area for parking calculation (m²)");
        var small = Field("Dwellings smaller than 50 m²");
        var regular = Field("Dwellings over 50 m² and up to 150 m²");
        var otherDwellings = new CheckBox { Content = "Includes units exactly 50 m² or over 150 m²" };
        var legacy = new CheckBox { Content = "Include 2003 Table 4 setback comparison" };
        var screening = ToolWindows.Caption("");
        var status = ToolWindows.Caption("");
        foreach (var note in new[] { screening, status })
        {
            note.TextWrapping = TextWrapping.Wrap;
            AutomationProperties.SetLiveSetting(note, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        }
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        var resultBody = new ZoningResults();
        ReportDocument? report = null;
        IReadOnlyList<BengaluruUse> choices = [];

        var form = new StackPanel { Spacing = WorkspaceSpacing.Gutter, Children =
        {
            Section("Site inputs", Pair(corporation, location), Pair(zone, ring), plot,
                Pair(ns, ew), ToolWindows.Divider(), ToolWindows.Heading("Road frontage"), Pair(front, road), RoadWideningInputs.Group([widening]), complex, use, screening),
            Section("Building proposal", Pair(height, stilt), side, buildingLine, Pair(floorArea, footprint),
                parkingArea, Pair(small, regular), otherDwellings, legacy,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export } }, status)
        } };
        var page = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
            { Children = { form, resultBody } };
        var sources = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children =
        {
            ToolWindows.Divider(),
            Sources(("RMP 2015", Plan), ("January 2026 Gazette", January)),
            Sources(("October 2026 Gazette", October), ("Building byelaws", Byelaws)),
            ToolWindows.DeveloperCredit()
        } };
        var root = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Gutter,
            Children = { page, sources } };

        foreach (var field in new[] { plot, road, ns, ew }) field.TextChanged += (_, _) => Refresh();
        foreach (var picker in new[] { corporation, zone, ring, front }) picker.SelectionChanged += (_, _) => Refresh();
        widening.Changed += () => Refresh();
        complex.Checked += (_, _) => Refresh();
        complex.Unchecked += (_, _) => Refresh();
        use.SelectionChanged += (_, _) =>
        {
            var selected = SelectedUse();
            var apartment = selected is BengaluruUse.Apartment or BengaluruUse.Mixed;
            small.Visibility = regular.Visibility = otherDwellings.Visibility = Show(apartment);
            parkingArea.Visibility = Show(selected.HasValue && selected is not (BengaluruUse.Apartment or BengaluruUse.House));
            Invalidate();
        };
        foreach (var field in new[] { location, height, stilt, buildingLine, floorArea, footprint, parkingArea, small, regular })
            field.TextChanged += (_, _) => Invalidate();
        side.SelectionChanged += (_, _) => Invalidate();
        foreach (var flag in new[] { legacy, otherDwellings })
        {
            flag.Checked += (_, _) => Invalidate();
            flag.Unchecked += (_, _) => Invalidate();
        }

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
                var picker = new FileSavePicker(owner) { SuggestedFileName = "BBMP zoning calculation", DefaultFileExtension = ".pdf" };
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

        small.Visibility = regular.Visibility = parkingArea.Visibility = otherDwellings.Visibility = Visibility.Collapsed;
        Refresh();
        draft ??= bylo?.Draft;
        bind ??= bylo?.Bind;
        if (bind is not null)
            ProjectZoningForm.Bind(draft, bind, use, Refresh, [
                ("corporation", corporation, false), ("location", location, false), ("zone", zone, false),
                ("ring", ring, false), ("plotArea", plot, true), ("roadWidth", road, true),
                ("front", front, false), ("northSouth", ns, true), ("eastWest", ew, true),
                ("complex", complex, false), ("building", use, false), ("setbackSide", side, false),
                ("heightAboveStilt", height, true), ("stiltHeight", stilt, true), ("buildingLine", buildingLine, true),
                ("floorArea", floorArea, true), ("footprint", footprint, true), ("parkingArea", parkingArea, true),
                ("smallDwellings", small, true), ("regularDwellings", regular, true),
                ("otherDwellings", otherDwellings, false), ("legacyComparison", legacy, false), .. widening.Fields]);
        return new ScrollViewer { Content = root };

        BengaluruUse? SelectedUse() => use.SelectedIndex >= 0 && use.SelectedIndex < choices.Count ? choices[use.SelectedIndex] : null;

        void Refresh()
        {
            var previous = SelectedUse();
            IReadOnlyList<BengaluruUse> available = [];
            side.Visibility = Show(Number(plot) is > 0 and <= 150);
            if (corporation.SelectedIndex >= 0 && zone.SelectedIndex >= 0 && ring.SelectedIndex >= 0 && front.SelectedIndex >= 0 &&
                complex.IsChecked != true && Number(plot) is > 0 and <= 4000 && Number(road) is > 0 &&
                Number(ns) is > 0 && Number(ew) is > 0)
            {
                var (width, _) = HospetZoning.SiteDimensions(Required(ns), Required(ew), (HospetSide)front.SelectedIndex);
                available = BengaluruZoning.Uses((BengaluruZone)zone.SelectedIndex, (BengaluruRing)ring.SelectedIndex,
                    Required(plot), Required(road), width);
            }
            if (!choices.SequenceEqual(available))
            {
                choices = available;
                use.ItemsSource = choices.Select(UseName).ToArray();
                use.SelectedIndex = previous is { } old ? Array.IndexOf(choices.ToArray(), old) : -1;
            }
            use.IsEnabled = choices.Count > 0;
            screening.Text = complex.IsChecked == true ? "Refer this parcel to the city corporation for its site-specific requirements." :
                choices.Count == 0 ? "Confirm the corporation, mapped zone and ring, then enter a rectangular plot up to 4,000 m² and its public-road frontage." :
                "Choose a building type screened against the entered land use and road.";
            Invalidate();
        }

        void Invalidate()
        {
            report = null;
            resultBody.Clear();
            status.Text = "";
            calculate.IsEnabled = SelectedUse().HasValue;
            export.IsEnabled = false;
        }

        void Calculate()
        {
            if (SelectedUse() is not { } selected) return;
            var roadWidth = Required(road);
            var boundary = (HospetSide)front.SelectedIndex;
            var net = RoadWideningInputs.Single(Required(ns), Required(ew), boundary, widening.Cut(roadWidth), Required(plot));
            var area = net.Area;
            var mappedZone = (BengaluruZone)zone.SelectedIndex;
            var planningRing = (BengaluruRing)ring.SelectedIndex;
            var (width, depth) = HospetZoning.SiteDimensions(net.NorthSouth, net.EastWest, boundary);
            if (side.Visibility == Visibility.Visible && side.SelectedIndex < 0)
                throw new ArgumentException("Select the side that will carry the required setback.");
            var aboveStilt = Required(height);
            var stiltHeight = Optional(stilt, allowZero: true) ?? 0;
            var line = Optional(buildingLine, allowZero: true) ?? 0;
            var setbacks = BengaluruZoning.Setbacks(area, depth, width, aboveStilt, stiltHeight, side.SelectedIndex == 0, line);
            var far = BengaluruZoning.BaseFar(mappedZone, area, roadWidth);
            var maximumFloorArea = area * far;
            var envelope = Math.Min(area, setbacks.Envelope(depth, width));
            var rows = new List<(string Label, string Value)>
            {
                ("Plot area", Area(area)),
                ("Base FAR", far?.ToString("0.00") ?? "Authority review at exactly 9 m road width"),
                ("FAR-counted floor area", maximumFloorArea.HasValue ? Area(maximumFloorArea.Value) : "Authority review"),
                ("Setback-limited footprint", Area(envelope)),
                ("Front setback", Metres(setbacks.Front)), ("Rear setback", Metres(setbacks.Rear)),
                ("Left setback", Metres(setbacks.Left)), ("Right setback", Metres(setbacks.Right)),
                ("Proposed total height", Metres(aboveStilt + stiltHeight))
            };
            if (line > 0) rows.Add(("Confirmed building line from boundary", Metres(line)));
            var corridor = selected switch
            {
                BengaluruUse.House or BengaluruUse.Apartment => 1.2m,
                BengaluruUse.Restaurant => 2m,
                _ => 1.5m
            };
            rows.Add(("Minimum exit corridor", $"{Metres(corridor)} · RMP Table 24. Check exit count, accessibility and applicable fire rules."));
            if (aboveStilt + stiltHeight >= 15) rows.Add(("Fire and life safety", "National Building Code review required"));
            if (mappedZone == BengaluruZone.ResidentialMain && roadWidth < 9 && aboveStilt + stiltHeight > 15)
                rows.Add(("Height check", "Residential Main limits total height to 15 m on a road narrower than 9 m."));
            if (mappedZone == BengaluruZone.CommercialCentral && area <= 500 && aboveStilt <= 12)
                rows.Add(("Commercial Central", "Confirm the zone-specific setback provision under §4.3.2 with the city corporation"));
            if (Optional(footprint) is { } proposedFootprint)
                rows.Add(("Footprint check", proposedFootprint > envelope ? "Exceeds the setback envelope" : "Within the setback envelope"));
            if (Optional(floorArea) is { } proposedArea && maximumFloorArea.HasValue)
                rows.Add(("FAR check", proposedArea > maximumFloorArea ? "Exceeds base FAR allowance" : "Within base FAR allowance"));

            if (selected == BengaluruUse.Apartment)
            {
                var cap = BengaluruZoning.ApartmentLimit(planningRing, area, roadWidth);
                if (cap.HasValue) rows.Add(("Dwelling limit", cap.Value.ToString("0", CultureInfo.CurrentCulture)));
                if (otherDwellings.IsChecked == true)
                    rows.Add(("Parking", "Confirm the rules for dwelling areas outside the calculator’s two bands"));
                else
                {
                    var smallCount = Optional(small, allowZero: true) ?? 0;
                    var regularCount = Optional(regular, allowZero: true) ?? 0;
                    if (cap.HasValue && smallCount + regularCount > cap)
                        rows.Add(("Dwelling count check", "Exceeds the dwelling limit"));
                    var (resident, visitor) = BengaluruZoning.ApartmentParking(smallCount, regularCount);
                    rows.Add(("Resident and visitor parking", $"{resident:0} resident + {visitor:0} visitor spaces"));
                    rows.Add(("RMP car bay area", Area((resident + visitor) * 13.75m)));
                }
            }
            else if (selected == BengaluruUse.House)
                rows.Add(("Parking", "Confirm single-house provision with the city corporation"));
            else
            {
                var assessedArea = Required(parkingArea);
                if (assessedArea <= 100 && (mappedZone == BengaluruZone.CommercialCentral ||
                    mappedZone == BengaluruZone.ResidentialMixed && planningRing == BengaluruRing.First))
                    rows.Add(("Parking", "Confirm the small-building exemption and equivalent parking fee"));
                else
                {
                    var spaces = BengaluruZoning.CommercialParking(selected, assessedArea);
                    rows.Add(("RMP car parking", $"{spaces:0} spaces · {Area(spaces * 13.75m)} bay area"));
                }
                if (selected == BengaluruUse.Mixed)
                {
                    var smallCount = Optional(small, allowZero: true) ?? 0;
                    var regularCount = Optional(regular, allowZero: true) ?? 0;
                    if (otherDwellings.IsChecked == true)
                        rows.Add(("Dwelling parking", "Confirm the rules for dwelling areas outside the calculator’s two bands"));
                    else if (smallCount + regularCount > 0)
                    {
                        var (resident, visitor) = BengaluruZoning.ApartmentParking(smallCount, regularCount);
                        rows.Add(("Dwelling parking", $"{resident:0} resident + {visitor:0} visitor spaces · {Area((resident + visitor) * 13.75m)} bay area"));
                    }
                }
            }

            if (legacy.IsChecked == true)
            {
                var reference = BengaluruZoning.LegacyTable4(selected, depth, width, aboveStilt + stiltHeight);
                rows.Add(("2003 Table 4 reference", reference is null ? "Table 4 covers buildings up to 9.5 m" :
                    $"Front {Metres(reference.Front)} · rear {Metres(reference.Rear)} · left {Metres(reference.Left)} · right {Metres(reference.Right)}"));
            }
            var inputs = new List<(string Label, string Value)>
            {
                ("City corporation", (string)corporation.SelectedItem), ("Parcel reference", location.Text),
                ("Mapped zone", (string)zone.SelectedItem), ("Planning ring", (string)ring.SelectedItem),
                ("Building type", UseName(selected)), ("Net plot area", Area(area)),
                ("Front boundary", (string)front.SelectedItem), ("Existing road width", Metres(roadWidth)),
                ("Survey dimensions", $"{Metres(depth)} depth × {Metres(width)} width"),
                ("Height above stilt", Metres(aboveStilt)), ("Parking stilt height", Metres(stiltHeight)),
                ("Sources", "RMP 2015 and January / October 2026 Gazettes")
            };
            inputs.AddRange(widening.Report());
            if (projectDetails is { } project)
                inputs.InsertRange(0, [("Project", project.Name), ("Project code", project.Number)]);
            if (line > 0) inputs.Add(("Confirmed building line", Metres(line)));
            if (Optional(floorArea) is { } enteredArea) inputs.Add(("Proposed FAR-counted floor area", Area(enteredArea)));
            if (Optional(footprint) is { } enteredFootprint) inputs.Add(("Proposed footprint", Area(enteredFootprint)));
            if (selected is BengaluruUse.Apartment or BengaluruUse.Mixed)
            {
                inputs.Add(("Dwellings smaller than 50 m²", small.Text));
                inputs.Add(("Dwellings over 50 m² and up to 150 m²", regular.Text));
                if (otherDwellings.IsChecked == true) inputs.Add(("Includes other dwelling sizes", "Yes"));
            }
            if (selected is not (BengaluruUse.House or BengaluruUse.Apartment))
                inputs.Add(("Floor area assessed for parking", Area(Required(parkingArea))));
            if (legacy.IsChecked == true) inputs.Add(("Reference comparison", "2003 building byelaws, Table 4"));
            report = new ReportDocument("BBMP zoning calculation", "Preliminary screening · Confirm with the city corporation",
                inputs, resultBody.Show(rows));
            export.IsEnabled = true;
            status.Text = "Confirm survey classification, special restrictions and parking layout before filing.";
        }
    }

    private static string UseName(BengaluruUse use) => use switch
    {
        BengaluruUse.House => "Single-family dwelling",
        BengaluruUse.Apartment => "Apartment building",
        BengaluruUse.Retail => "Retail shop",
        BengaluruUse.Office => "Office building",
        BengaluruUse.Mixed => "Mixed development (commercial with dwellings)",
        BengaluruUse.Restaurant => "Restaurant",
        _ => "Non-star hotel or lodge"
    };

    private static Visibility Show(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
    private static string Area(decimal value) => $"{value:N2} m²";
    private static string Metres(decimal value) => $"{value:N2} m";
    private static decimal? Number(TextBox box) => decimal.TryParse(box.Text, NumberStyles.Number & ~NumberStyles.AllowThousands,
        CultureInfo.CurrentCulture, out var value) ? value : null;
    private static decimal Required(TextBox box, bool allowZero = false) => Number(box) is decimal value &&
        (value > 0 || allowZero && value == 0) ? value : throw new ArgumentException($"Enter a valid value for {box.Header}.");
    private static decimal? Optional(TextBox box, bool allowZero = false) =>
        string.IsNullOrWhiteSpace(box.Text) ? null : Required(box, allowZero);

    private static ComboBox Choice(string title, string[] items)
    {
        var control = new ComboBox { Header = title, ItemsSource = items, PlaceholderText = "Select",
            HorizontalAlignment = HorizontalAlignment.Stretch };
        ToolWindows.StyleControl(control);
        AutomationProperties.SetName(control, title);
        return control;
    }

    private static TextBox Field(string title)
    {
        var field = new TextBox { Header = title };
        ToolWindows.StyleControl(field);
        AutomationProperties.SetName(field, title);
        return field;
    }

    private static FrameworkElement Section(string title, params FrameworkElement[] fields)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { ToolWindows.Heading(title) } };
        foreach (var field in fields) panel.Children.Add(field);
        return ToolWindows.Layer(panel);
    }

    private static WorkspaceGrid Pair(params FrameworkElement[] fields)
    {
        var grid = new WorkspaceGrid(WorkspaceComposition.Paired, WorkspaceSpacing.Related);
        foreach (var field in fields) grid.Children.Add(field);
        return grid;
    }

    private static StackPanel Sources(params (string Label, string Url)[] links)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (label, url) in links) row.Children.Add(new HyperlinkButton { Content = label, NavigateUri = new(url) });
        return row;
    }
}
