using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

internal sealed class HospetZoningWindow : Window
{
    private static FontFamily WindowFont => CarbonDesktop.Font;
    private const string SourceText = "Hospet Master Plan (Revision 1) · Tables 1–3, 11, 12, 14 and 18. Confirm applicable amendments and site-specific rules with HUDA.";
    private sealed record Readout((string Label, string Value)[] Rows, string Note, bool HighlightFirst = false);
    private static readonly string[] RequiredDocuments =
    [
        "As Built Drawings",
        "Form-3 (Current Year)",
        "Property Tax Register Extract",
        "Sale Deed / Title Deed / Gift Deed",
        "HUDA Approved Layout Copy",
        "Khata documents from 1975 onwards (if the layout copy is unavailable)",
        "Encumbrance Certificate (Till Date)",
        "Aadhaar cards for all partners",
        "Power of Attorney (if applicable)",
        "Partnership Deed (if applicable)"
    ];
    private sealed record BuildingUse(string Label, HospetUse? SiteUse, HospetParkingUse? Parking,
        HospetCorridorUse Corridor, string? ParkingBasis = null);
    private static readonly BuildingUse[] BuildingUses =
    [
        new("Residential · multi-family", HospetUse.Residential, HospetParkingUse.Multifamily, HospetCorridorUse.Residential,
            "Dwellings of 75–150 m² carpet area"),
        new("Residential · single dwelling", HospetUse.Residential, null, HospetCorridorUse.Residential),
        new("Mixed · commercial with dwellings", HospetUse.Mixed, HospetParkingUse.Mixed, HospetCorridorUse.Commercial, "Shop carpet area (m²)"),
        new("Commercial · retail", HospetUse.Commercial, HospetParkingUse.Retail, HospetCorridorUse.Commercial, "Carpet area (m²)"),
        new("Commercial · shop (100 m² exception)", HospetUse.Commercial, HospetParkingUse.Shop, HospetCorridorUse.Commercial, "Carpet area (m²)"),
        new("Commercial · office", HospetUse.Commercial, HospetParkingUse.Office, HospetCorridorUse.Commercial, "Floor area (m²)"),
        new("Commercial · restaurant", HospetUse.Commercial, HospetParkingUse.Restaurant, HospetCorridorUse.Commercial, "Floor area (m²)"),
        new("Commercial · lodge or tourist home", HospetUse.Commercial, HospetParkingUse.Lodging, HospetCorridorUse.Commercial, "Guest rooms"),
        new("Commercial · nursing home", HospetUse.Commercial, HospetParkingUse.NursingHome, HospetCorridorUse.Commercial, "Beds"),
        new("Commercial · cinema or auditorium", HospetUse.Commercial, HospetParkingUse.Assembly, HospetCorridorUse.Assembly, "Seats"),
        new("Public · assembly or auditorium", HospetUse.PublicAndUtility, HospetParkingUse.Assembly, HospetCorridorUse.Assembly, "Seats"),
        new("Public · Kalyana Mantapa", HospetUse.PublicAndUtility, HospetParkingUse.KalyanaMantapa, HospetCorridorUse.Assembly, "Auditorium floor area (m²)"),
        new("Public · government office", HospetUse.PublicAndUtility, HospetParkingUse.Government, HospetCorridorUse.GovernmentOffice, "Carpet area (m²)"),
        new("Public · government hospital", HospetUse.PublicAndUtility, HospetParkingUse.Hospital, HospetCorridorUse.GovernmentHospital, "Beds"),
        new("Public · educational", HospetUse.PublicAndUtility, HospetParkingUse.Educational, HospetCorridorUse.Educational,
            "Administrative and public-service carpet area (m²)"),
        new("Public · hostel", HospetUse.PublicAndUtility, HospetParkingUse.Hostel, HospetCorridorUse.Other, "Rooms"),
        new("Public · other, transport or utility", HospetUse.PublicAndUtility, null, HospetCorridorUse.Other),
        new("Hospital · non-government", null, HospetParkingUse.Hospital, HospetCorridorUse.Other, "Beds"),
        new("Industrial", null, HospetParkingUse.Industrial, HospetCorridorUse.Other, "Carpet area (m²)"),
        new("Storage", null, HospetParkingUse.Storage, HospetCorridorUse.Other, "Area (m²)")
    ];
    private static readonly decimal[] RoadWidths = [0, .. RoadWidthCatalogue.For("hospet")];
    private static readonly string[] RoadLines =
    [
        "Width-based road", "NH 13 / 63 · row 1 (21 m)", "NH 13 / 63 · row 4 (40 m)",
        "State highway · row 2 (21 m)", "State highway · row 5 (40 m)",
        "Major district road · row 3 (13 m)", "Major district road · row 6 (25 m)"
    ];

    public HospetZoningWindow()
    {
        var layout = CreateContent(AppWindow.Id);
        ToolWindows.Prepare(this, layout, "Hospet Zoning Regulation Calculator", 1160, 800,
            showPin: true, stripTitle: "Hospet Zoning", stripFont: WindowFont);
        layout.Loaded += (_, _) =>
        {
            var scale = layout.XamlRoot.RasterizationScale;
            var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,
                Microsoft.UI.Windowing.DisplayAreaFallback.Nearest).WorkArea;
            var widthPixels = Math.Min(area.Width, (int)Math.Round(1160 * scale));
            var heightPixels = Math.Min(area.Height, (int)Math.Round(800 * scale));
            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
                area.X + (area.Width - widthPixels) / 2, area.Y + (area.Height - heightPixels) / 2, widthPixels, heightPixels));
        };

    }

    internal static Grid CreateContent(Microsoft.UI.WindowId owner, bool embedded = false,
        ProjectDetails? projectDetails = null, Action<Func<ProjectZoningSettings>, Func<bool>, Action>? bindEditor = null,
        ByloFormContext? bylo = null)
    {
        var property = projectDetails?.Profile.Property;
        var use = Choice(property is null ? "Building use" : "Building type", BuildingUses.Select(item => item.Label).ToArray());
        var cards = new Grid { RowSpacing = WorkspaceSpacing.Gutter };
        var calculations = new List<Func<ReportTable>>();
        var readouts = new List<StackPanel>();
        ReportDocument? calculatedReport = null;
        var exportPdf = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(exportPdf);
        CarbonActionIcons.SetLabel(exportPdf, "Export PDF…");
        var exportStatus = Regular(ToolWindows.Caption(""));
        AutomationProperties.SetLiveSetting(exportStatus, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var exporting = false;
        var northSouth = Field("North–south before road cut (m)");
        var eastWest = Field("East–west before road cut (m)");
        var height = Field("Building height (m)");
        if (bylo is not null) height.Text = "10";
        var garage = new CheckBox { Content = "Car garage on the right side of the primary front" };
        StyleControl(garage);
        var tie = Choice("Choose the primary front (equal road widths)", []);
        tie.Visibility = Visibility.Collapsed;
        var surveyedDistances = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var site = new StackPanel { Spacing = WorkspaceSpacing.Related,
            Children = { Regular(ToolWindows.Heading("Site inputs")), Columns([use, height], [new GridLength(1.6, GridUnitType.Star), new GridLength(1, GridUnitType.Star)]), property is null ? Pair(northSouth, eastWest) : Regular(ToolWindows.Body(ProjectGeometry())),
                ToolWindows.Divider(), Regular(ToolWindows.Heading("Road frontages")),
                RoadRow(Regular(ToolWindows.Caption("Side")), Regular(ToolWindows.Caption("Road width")),
                    Regular(ToolWindows.Caption("Road classification"))) } };
        var sideInputs = Enum.GetValues<HospetSide>().Select(side =>
        {
            var width = Choice($"{side} road width", ["No road", .. RoadWidths.Skip(1).Select(value => $"{value:0.##} m"), "Other width…"], showHeader: false);
            var name = Field($"{side} road name (optional)");
            name.Visibility = Visibility.Collapsed;
            var custom = Field($"{side} custom road width (m)");
            var line = Choice($"{side} road classification", RoadLines, showHeader: false);
            var centre = Field($"{side} surveyed centreline to plot boundary (m, optional)");
            custom.Visibility = Visibility.Collapsed;
            centre.Visibility = Visibility.Collapsed;
            line.IsEnabled = false;
            surveyedDistances.Children.Add(centre);
            site.Children.Add(RoadRow(Regular(ToolWindows.Caption(side.ToString())), width, line));
            site.Children.Add(custom);
            if (property is not null) site.Children.Add(name);
            width.SelectionChanged += (_, _) =>
            {
                custom.Visibility = width.SelectedIndex == RoadWidths.Length ? Visibility.Visible : Visibility.Collapsed;
                line.IsEnabled = width.SelectedIndex > 0;
                name.Visibility = line.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
                centre.Visibility = line.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            };
            return (Side: side, Width: width, Custom: custom, Line: line, Centre: centre, Name: name);
        }).ToArray();
        site.Children.Add(tie);
        var surveyed = new Expander { Header = "Surveyed centreline distances",
            HorizontalAlignment = HorizontalAlignment.Stretch, Content = surveyedDistances };
        StyleControl(surveyed);
        site.Children.Add(surveyed);
        var widening = sideInputs.Select(input => new RoadWideningInputs(input.Side.ToString(), input.Side.ToString())).ToArray();
        if (property is null) site.Children.Add(RoadWideningInputs.Group(widening));
        foreach (var entry in widening) entry.Changed += () => InvalidateSite();
        site.Children.Add(garage);
        var basis = Field(BuildingUses[0].ParkingBasis!);
        var largeUnits = Field("Dwellings over 150 m² carpet area");
        var homes = Field("Dwellings of 75–150 m² carpet area");
        homes.Visibility = Visibility.Collapsed;
        var parkingFields = new StackPanel { Spacing = WorkspaceSpacing.Related,
            Children = { ToolWindows.Divider(), Regular(ToolWindows.Heading("Parking inputs")), Pair(basis, largeUnits), homes } };
        site.Children.Add(parkingFields);

        AddResult("Floor area ratio (FAR)", "Table 3", () =>
        {
            var roads = ReadRoads();
            var plot = PlotArea();
            var result = HospetZoning.Development(SiteUse(), plot, roads[0].Width);
            return new Readout([("FAR", $"{result.Far:0.00}"), ("Plot area", $"{plot:N2} m²"),
                ("FAR floor area", $"{result.FloorArea:N2} m²"),
                ("Plot coverage", $"{result.CoveragePercent:0}% · {result.Footprint:N2} m²"),
                (property is null ? "Front road" : "Main road", DescribeRoad(roads[0])),
                .. (property is null ? [] : roads.Skip(1).Select((road, index) => ($"Sub road {index + 1}", DescribeRoad(road))).ToArray())],
                $"FAR row {result.FarRow} · coverage row {result.CoverageRow}" +
                (plot > 750 ? "\nTable 3 calls for a bell-mouth entrance." : ""), true);
        });
        AddResult("Controlling setbacks", "Tables 1, 2, 18", () =>
        {
            var buildingHeight = Read(height);
            var roads = ReadRoads();
            var (ns, ew) = Axes();
            var (frontage, depth) = HospetZoning.SiteDimensions(ns, ew, roads[0].Side);
            var boundaries = HospetZoning.SiteSetbacks(SiteUse(), ns, ew,
                buildingHeight, roads, roads[0].Side, garage.IsChecked == true);
            decimal Setback(HospetSide side) => boundaries.Single(boundary => boundary.Side == side).EffectiveSetback;
            var envelope = Math.Max(0, ns - Setback(HospetSide.North) - Setback(HospetSide.South))
                * Math.Max(0, ew - Setback(HospetSide.East) - Setback(HospetSide.West));
            var coverage = HospetZoning.Development(SiteUse(), PlotArea(), roads[0].Width).Footprint;
            var notes = boundaries.Where(side => roads.Any(road => road.Side == side.Side)).Select(side =>
                side.BuildingLine is decimal line
                    ? $"{side.Side} base: {side.Setback:0.00} m · building line: {line:0.00} m from road centreline."
                    : $"{side.Side}: no width-based building line listed.");
            return new Readout([("Primary frontage", $"{frontage:N2} m"), ("Plot depth", $"{depth:N2} m"),
                ("Setback envelope", $"{envelope:N2} m²"), ("Controlling footprint", $"{Math.Min(envelope, coverage):N2} m²"),
                .. boundaries.Select(side => ($"{side.Side} · {side.Role}", $"{side.EffectiveSetback:0.00} m"))],
                $"Table {(buildingHeight <= 15 ? 1 : 2)} · distances from plot boundary\n" + string.Join("\n", notes) +
                (boundaries.Any(side => side.AssumesCentredRoad)
                    ? "\nEstimated centreline offset uses half the road width. Enter surveyed distances to replace it." : ""));
        });

        foreach (var field in new[] { northSouth, eastWest, height }) field.TextChanged += (_, _) => InvalidateSite();
        garage.Checked += (_, _) => InvalidateSite();
        garage.Unchecked += (_, _) => InvalidateSite();
        use.SelectionChanged += (_, _) => InvalidateSite();
        tie.SelectionChanged += (_, _) => InvalidateSite();
        foreach (var side in sideInputs)
        {
            side.Width.SelectionChanged += (_, _) => UpdateTie();
            side.Custom.TextChanged += (_, _) => UpdateTie();
            side.Line.SelectionChanged += (_, _) => InvalidateSite();
            side.Centre.TextChanged += (_, _) => InvalidateSite();
            side.Name.TextChanged += (_, _) => InvalidateSite();
        }

        AddResult("Parking", "Table 11", () =>
        {
            if (SelectedUse().Parking is not HospetParkingUse parking)
                return new Readout([], "Table 11 has no specific parking rate for this building use.");
            var residential = parking == HospetParkingUse.Multifamily;
            var mixed = parking == HospetParkingUse.Mixed;
            var result = HospetZoning.Parking(parking,
                Read(basis, residential || mixed), residential || mixed ? Read(largeUnits, true) : 0, mixed ? Read(homes, true) : 0);
            return new Readout([("Car spaces by occupancy", $"{result.CarSpaces:N0}"),
                ("Minimum car parking area", $"{result.CarArea:N2} m²"),
                ("Scooter and cycle allocation (25%)", $"{result.ScooterCycleArea:N2} m²")],
                "Car bay: 2.50 × 5.00 m. Excludes access aisles and setbacks." +
                (residential || mixed ? " Table 11 lists dwellings from 75 m² upward." : "") +
                (mixed ? " Shop carpet area up to 100 m² is exempt; dwellings are added to the shop spaces." : ""));
        });
        use.SelectionChanged += (_, _) =>
        {
            var selected = SelectedUse();
            parkingFields.Visibility = selected.Parking.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (selected.ParkingBasis is string label)
            {
                basis.Header = label;
                AutomationProperties.SetName(basis, label);
            }
            basis.Text = "";
            largeUnits.Text = homes.Text = "";
            homes.Visibility = selected.Parking == HospetParkingUse.Mixed ? Visibility.Visible : Visibility.Collapsed;
            largeUnits.Visibility = selected.Parking is HospetParkingUse.Multifamily or HospetParkingUse.Mixed ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumnSpan(basis, largeUnits.Visibility == Visibility.Visible ? 1 : 2);
            InvalidateSite();
        };
        AddResult("Corridor", "Table 12", () =>
        {
            var selected = SelectedUse();
            return new Readout([("Minimum corridor width", $"{HospetZoning.Corridor(selected.Corridor):0.00} m")],
                selected.Label, true);
        });
        var solar = new ZoningSolarInputs(InvalidateSite);
        site.Children.Add(solar.Panel);
        AddResult("Solar requirements", "Table 14", () =>
            new Readout(solar.Evaluate(PlotArea(), "Table 14"), ""));
        AddResult("Deviation comparison", "Scenario", () =>
        {
            var roads = ReadRoads();
            var result = HospetZoning.DeviationScenario(SiteUse(), PlotArea(), roads[0].Width);
            return new Readout([
                ("FAR (+5%)", $"{result.Far:0.00##} → {result.ScenarioFar:0.00##}"),
                ("FAR floor area", $"{result.FloorArea:N2} → {result.ScenarioFloorArea:N2} m²"),
                ("Ground coverage (+20%)", $"{result.CoveragePercent:0.##}% → {result.ScenarioCoveragePercent:0.##}%"),
                ("Covered ground area", $"{result.Footprint:N2} → {result.ScenarioFootprint:N2} m²")],
                "Table 3 values → requested scenario. Increases are relative to the applicable values. Confirm any permissible deviation with HUDA.");
        });
        basis.TextChanged += (_, _) => InvalidateSite();
        largeUnits.TextChanged += (_, _) => InvalidateSite();
        homes.TextChanged += (_, _) => InvalidateSite();
        var calculateAll = new Button { Content = "Calculate all", HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center, Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        CarbonActionIcons.SetLabel(calculateAll, "Calculate all");
        StyleControl(calculateAll);
        StyleControl(exportPdf);
        calculateAll.Click += (_, _) => CalculateAll();
        exportPdf.Click += async (_, _) =>
        {
            if (calculatedReport is not { } report || exporting) return;
            report = bylo?.IncludeProject(report) ?? report;
            exporting = true;
            exportPdf.IsEnabled = false;
            exportStatus.Text = "";
            try
            {
                var picker = new FileSavePicker(owner)
                {
                    SuggestedFileName = "Hospet zoning calculation",
                    DefaultFileExtension = ".pdf"
                };
                picker.FileTypeChoices.Add("PDF document", [".pdf"]);
                var destination = await picker.PickSaveFileAsync();
                if (destination is null) return;
                await Task.Run(() => ReportWriter.Write(destination.Path, report));
                exportStatus.Text = $"PDF saved to {destination.Path}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                or System.Runtime.InteropServices.COMException)
            {
                exportStatus.Text = $"PDF export failed. {error.Message}";
            }
            finally
            {
                exporting = false;
                exportPdf.IsEnabled = calculatedReport is not null;
            }
        };
        var paired = false;
        ArrangeCards(paired);
        cards.SizeChanged += (_, args) =>
        {
            var next = paired ? args.NewSize.Width >= 576 : args.NewSize.Width >= 600; // dead band: a scrollbar must not flip the layout
            if (next == paired) return;
            paired = next;
            ArrangeCards(paired);
        };
        var page = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter)
        {
            Children = { ToolWindows.Layer(site), cards }
        };
        page.KeyDown += (_, args) =>
        {
            if (args.Key != Windows.System.VirtualKey.Enter || args.OriginalSource is not TextBox) return;
            args.Handled = true;
            CalculateAll();
        };
        var layout = new Grid { Padding = ToolWindows.PagePadding, RowSpacing = WorkspaceSpacing.Gutter };
        layout.Resources["ContentControlThemeFontFamily"] = WindowFont;
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new());
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { exportPdf, calculateAll } };
        if (embedded)
        {
            var authority = Choice("Planning authority", ["Hospet"]);
            var header = new Grid { ColumnSpacing = WorkspaceSpacing.Related };
            header.ColumnDefinitions.Add(new());
            header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            header.Children.Add(authority);
            Grid.SetColumn(actions, 1);
            header.Children.Add(actions);
            layout.Children.Add(header);
        }
        else
        {
            layout.Children.Add(actions);
        }
        var documents = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children =
            { Regular(ToolWindows.Heading("Documents required")), ToolWindows.Divider() } };
        for (var index = 0; index < RequiredDocuments.Length; index++)
            documents.Children.Add(Regular(ToolWindows.Body($"{index + 1}. {RequiredDocuments[index]}")));
        var scrollContent = new StackPanel { Spacing = WorkspaceSpacing.Gutter, Children = { page, ToolWindows.Layer(documents) } };
        var scroll = new ScrollViewer { Content = scrollContent };
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        var source = Regular(ToolWindows.Caption(SourceText));
        var footer = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { ToolWindows.Divider(), source, ToolWindows.DeveloperCredit(), exportStatus } };
        Grid.SetRow(footer, 2);
        layout.Children.Add(footer);
        if (projectDetails?.Profile.Zoning is { } saved)
        {
            var selected = Array.FindIndex(BuildingUses, item => item.Label == saved.BuildingType);
            if (selected >= 0) use.SelectedIndex = selected;
            height.Text = Format(saved.BuildingHeight);
            foreach (var road in saved.Roads)
            {
                var input = sideInputs[(int)road.Side];
                var listed = Array.IndexOf(RoadWidths, road.Width);
                input.Width.SelectedIndex = listed > 0 ? listed : RoadWidths.Length;
                if (listed < 0) input.Custom.Text = Format(road.Width);
                input.Line.SelectedIndex = (int)road.Line;
                input.Centre.Text = Format(road.BoundaryFromCentre);
                input.Name.Text = road.Name;
            }
            if (saved.PrimaryFront is { } front) tie.SelectedItem = front;
            garage.IsChecked = saved.RightGarage;
            basis.Text = Format(saved.ParkingBasis);
            largeUnits.Text = Format(saved.LargeDwellings);
        }

        if (bindEditor is not null)
        {
            var baseline = EditorValues();
            bindEditor(ReadSettings, () => !baseline.SequenceEqual(EditorValues()), () => baseline = EditorValues());
        }
        if (bylo is not null)
            ProjectZoningForm.Bind(bylo.Draft, bylo.Bind, tie, UpdateTie,
                [("use", use, false), ("height", height, true), ("northSouth", northSouth, true),
                    ("eastWest", eastWest, true), ("garage", garage, false),
                    .. sideInputs.SelectMany(input => new (string, Control, bool)[]
                    {
                        ($"{input.Side}.width", input.Width, false), ($"{input.Side}.custom", input.Custom, true),
                        ($"{input.Side}.line", input.Line, false), ($"{input.Side}.centre", input.Centre, true),
                        ($"{input.Side}.name", input.Name, false)
                    }),
                    ("front", tie, false), ("parking", basis, true), ("large", largeUnits, true), .. solar.Fields, .. widening.SelectMany(input => input.Fields)]);
        return layout;

        static string Format(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";

        string ProjectGeometry()
        {
            if (property is null) return "";
            return $"Surveyed site · Area: {Measure(property.SiteArea, "m²")} · " +
                $"Depth: {Measure(property.RegulationDepth, "m")} · Width: {Measure(property.RegulationWidth, "m")}\n" +
                "Edit survey dimensions in Project details. Average dimensions apply when entered.";
        }

        static string Measure(decimal? value, string unit) => value is null ? "—" : $"{Format(value)} {unit}";

        decimal PlotArea() => property is null ? NetSite().Area :
            property.AreaForRegulation() ??
            throw new ArgumentException("Enter the site area or both site dimensions in Project details → Property and survey.");

        (decimal NorthSouth, decimal EastWest) Axes()
        {
            if (property is null) { var net = NetSite(); return (net.NorthSouth, net.EastWest); }
            var (ns, ew) = property.SurveyAxes();
            return ns.HasValue && ew.HasValue ? (ns.Value, ew.Value) :
                throw new ArgumentException("Enter the site depth and width in Project details → Property and survey.");
        }

        (decimal NorthSouth, decimal EastWest, decimal Area) NetSite()
        {
            var cuts = widening.Select((entry, i) => entry.Cut(sideInputs[i].Width.SelectedIndex > 0
                ? RoadWidth(sideInputs[i].Width, sideInputs[i].Custom, true) : null)).ToArray();
            return RoadWidening.Net(Read(northSouth), Read(eastWest), cuts[0], cuts[1], cuts[2], cuts[3]);
        }

        static string DescribeRoad(HospetRoad road) => string.IsNullOrWhiteSpace(road.Name)
            ? $"{road.Side} · {road.Width:0.##} m" : $"{road.Name.Trim()} · {road.Side} · {road.Width:0.##} m";

        object?[] EditorValues() =>
            [use.SelectedIndex, height.Text, garage.IsChecked, tie.SelectedItem, basis.Text, largeUnits.Text,
                .. sideInputs.SelectMany(input => new object?[] {input.Width.SelectedIndex, input.Custom.Text,
                    input.Line.SelectedIndex, input.Centre.Text, input.Name.Text})];

        ProjectZoningSettings ReadSettings() => new ProjectZoningSettings(SelectedUse().Label, Optional(height),
            RoadInputs(), tie.SelectedItem as HospetSide?, garage.IsChecked == true,
            SelectedUse().Parking.HasValue ? Optional(basis, true) : null,
            SelectedUse().Parking is HospetParkingUse.Multifamily or HospetParkingUse.Mixed ? Optional(largeUnits, true) : null).Validated();

        static decimal? Optional(TextBox field, bool allowZero = false) =>
            string.IsNullOrWhiteSpace(field.Text) ? null : Read(field, allowZero);

        decimal RoadWidth(ComboBox choice, TextBox custom, bool validate)
        {
            if (choice.SelectedIndex < RoadWidths.Length) return RoadWidths[choice.SelectedIndex];
            return validate ? Read(custom) : decimal.TryParse(custom.Text, NumberStyles.Number & ~NumberStyles.AllowThousands,
                CultureInfo.CurrentCulture, out var value) ? Math.Max(0, value) : 0;
        }

        HospetRoad[] RoadInputs() => sideInputs.Where(input => input.Width.SelectedIndex > 0).Select(input =>
            new HospetRoad(input.Side, RoadWidth(input.Width, input.Custom, true),
                (HospetRoadLine)input.Line.SelectedIndex, Optional(input.Centre)) { Name = input.Name.Text }).ToArray();

        HospetRoad[] ReadRoads() => HospetZoning.OrderRoads(RoadInputs(), tie.SelectedItem as HospetSide?);

        void UpdateTie()
        {
            var selected = tie.SelectedItem;
            var widths = sideInputs.Select(input => (input.Side, Width: RoadWidth(input.Width, input.Custom, false))).ToArray();
            var widest = widths.Max(input => input.Width);
            var tied = widths.Where(input => widest > 0 && input.Width == widest).Select(input => input.Side).ToArray();
            tie.ItemsSource = tied;
            tie.SelectedIndex = selected is HospetSide side ? Array.IndexOf(tied, side) : -1;
            tie.Visibility = tied.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            InvalidateSite();
        }

        void InvalidateSite()
        {
            foreach (var content in readouts) content.Children.Clear();
            calculatedReport = null;
            exportPdf.IsEnabled = false;
            exportStatus.Text = "";
        }

        void CalculateAll()
        {
            var tables = calculations.Select(calculate => calculate()).ToList();
            if (!tables.Any(table => table.Rows.Count > 1))
                return;
            tables.Add(new ReportTable("Documents required", [new("No.", 8), new("Document", 92)],
                RequiredDocuments.Select((document, index) => new ReportRow([$"{index + 1}", document])).ToArray()));

            var inputs = new List<(string Label, string Value)>
            {
                ("Building use", SelectedUse().Label),

                ("Building height (m)", height.Text)
            };
            if (property is null)
            {
                inputs.Add(("North–south (m)", northSouth.Text));
                inputs.Add(("East–west (m)", eastWest.Text));
            }
            else
            {
                inputs.Add(("Project", projectDetails!.Name));
                inputs.Add(("Project code", projectDetails.Number));
                inputs.Add(("Surveyed site area (m²)", Format(property.SiteArea)));
                inputs.Add(("Regulation depth (m)", Format(property.RegulationDepth)));
                inputs.Add(("Regulation width (m)", Format(property.RegulationWidth)));
                inputs.Add(("Survey depth axis", property.DepthRunsEastWest ? "East–west" : "North–south"));
            }
            foreach (var side in sideInputs.Where(side => side.Width.SelectedIndex > 0))
            {
                var width = side.Width.SelectedIndex == RoadWidths.Length ? $"{side.Custom.Text} m" : side.Width.SelectedItem?.ToString();
                inputs.Add(($"{side.Side} frontage", $"{width} · {side.Line.SelectedItem}" +
                    (string.IsNullOrWhiteSpace(side.Name.Text) ? "" : $" · {side.Name.Text.Trim()}") +
                    (string.IsNullOrWhiteSpace(side.Centre.Text) ? "" : $" · surveyed offset {side.Centre.Text} m")));
            }
            if (tie.SelectedItem is HospetSide front) inputs.Add(("Selected primary front", front.ToString()));
            if (garage.IsChecked == true) inputs.Add(("Right-side car garage", "Yes"));
            if (SelectedUse().ParkingBasis is string parkingBasis) inputs.Add((parkingBasis, basis.Text));
            if (SelectedUse().Parking == HospetParkingUse.Mixed) inputs.Add(("Dwellings of 75–150 m² carpet area", homes.Text));
            if (SelectedUse().Parking is HospetParkingUse.Multifamily or HospetParkingUse.Mixed)
                inputs.Add(("Dwellings over 150 m² carpet area", largeUnits.Text));
            if (property is null) inputs.AddRange(widening.SelectMany(input => input.Report()));
            inputs.Add(("Rule source", SourceText));
            calculatedReport = new ReportDocument("Hospet zoning calculation", "Preliminary assessment", inputs, tables);
            exportStatus.Text = "";
            exportPdf.IsEnabled = !exporting;
        }

        void ArrangeCards(bool twoColumns)
        {
            var columns = twoColumns ? 2 : 1;
            cards.ColumnSpacing = twoColumns ? WorkspaceSpacing.Gutter : 0;
            cards.ColumnDefinitions.Clear();
            cards.RowDefinitions.Clear();
            for (var column = 0; column < columns; column++)
                cards.ColumnDefinitions.Add(new());
            for (var row = 0; row < (cards.Children.Count + columns - 1) / columns; row++)
                cards.RowDefinitions.Add(new() { Height = GridLength.Auto });
            for (var index = 0; index < cards.Children.Count; index++)
            {
                var card = (FrameworkElement)cards.Children[index];
                Grid.SetRow(card, index / columns);
                Grid.SetColumn(card, index % columns);
                Grid.SetColumnSpan(card, index == cards.Children.Count - 1 && cards.Children.Count % columns != 0 ? columns : 1);
            }
        }

        BuildingUse SelectedUse() => BuildingUses[use.SelectedIndex];

        HospetUse SiteUse() => SelectedUse().SiteUse ??
            throw new ArgumentException("Tables 1–3 do not establish the applicable site rules for this selection.");

        void AddResult(string title, string table, Func<Readout> calculate)
        {
            var body = new StackPanel { Spacing = WorkspaceSpacing.Micro };
            var content = new StackPanel { Spacing = WorkspaceSpacing.Related,
                Children = { SummaryRow(Regular(ToolWindows.Heading(title)), Regular(ToolWindows.Caption(table))), ToolWindows.Divider() } };
            content.Children.Add(body);
            cards.Children.Add(ToolWindows.Layer(content));
            readouts.Add(body);
            calculations.Add(() =>
            {
                body.Children.Clear();
                Readout result;
                try
                {
                    result = calculate();
                    for (var row = 0; row < result.Rows.Length; row++)
                    {
                        var (label, value) = result.Rows[row];
                        var prominent = row == 0 && result.HighlightFirst;
                        var number = Regular(prominent ? ToolWindows.Title(value) : ToolWindows.Body(value));
                        var line = SummaryRow(Regular(ToolWindows.Caption(label)), number);
                        body.Children.Add(prominent ? new Border
                        {
                            Style = (Style)CarbonDesktop.Resources["ToolWindowSurface"],
                            Padding = new Thickness(WorkspaceSpacing.Related), Child = line
                        } : line);
                    }
                    body.Children.Add(Regular(ToolWindows.Caption(result.Note)));
                }
                catch (Exception error) when (error is ArgumentException or OverflowException)
                {
                    result = new Readout([], error is OverflowException ? "The entered values are too large." : error.Message);
                    body.Children.Add(Regular(ToolWindows.Body(result.Note)));
                }
                var rows = result.Rows.Select(row => new ReportRow([row.Label, row.Value])).ToList();
                rows.Add(new ReportRow(["Note", result.Note]));
                return new ReportTable($"{title} · {table}", [new("Measure", 36), new("Result", 64)], rows);
            });
        }
    }

    private static Grid Pair(FrameworkElement first, FrameworkElement second) =>
        Columns([first, second], [new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star)]);

    private static Grid SummaryRow(FrameworkElement label, FrameworkElement value) =>
        Columns([label, value], [new GridLength(1, GridUnitType.Star), GridLength.Auto]);

    private static Grid RoadRow(FrameworkElement side, FrameworkElement width, FrameworkElement classification)
    {
        side.VerticalAlignment = VerticalAlignment.Center;
        return Columns([side, width, classification],
            [new GridLength(48), new GridLength(104), new GridLength(1, GridUnitType.Star)]);
    }

    private static Grid Columns(FrameworkElement[] fields, GridLength[] widths)
    {
        var row = new Grid { ColumnSpacing = WorkspaceSpacing.Related };
        for (var column = 0; column < fields.Length; column++)
        {
            row.ColumnDefinitions.Add(new() { Width = widths[column] });
            Grid.SetColumn(fields[column], column);
            row.Children.Add(fields[column]);
        }
        return row;
    }

    private static ComboBox Choice(string name, string[] options, bool showHeader = true)
    {
        var choice = new ComboBox { Header = showHeader ? name : null, ItemsSource = options, SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch };
        StyleControl(choice);
        AutomationProperties.SetName(choice, name);
        return choice;
    }

    private static TextBox Field(string name)
    {
        var input = new TextBox { Header = name, VerticalAlignment = VerticalAlignment.Bottom };
        StyleControl(input);
        AutomationProperties.SetName(input, name);
        return input;
    }

    private static TextBlock Regular(TextBlock text)
    {
        text.FontFamily = WindowFont;
        text.FontWeight = Microsoft.UI.Text.FontWeights.Normal;
        return text;
    }

    private static void StyleControl(Control control)
    {
        ToolWindows.StyleControl(control);
        control.FontFamily = WindowFont;
        control.FontWeight = Microsoft.UI.Text.FontWeights.Normal;
    }

    private static decimal Read(TextBox field, bool allowZero = false)
    {
        if (allowZero && string.IsNullOrWhiteSpace(field.Text)) return 0;
        if (decimal.TryParse(field.Text, NumberStyles.Number & ~NumberStyles.AllowThousands,
                CultureInfo.CurrentCulture, out var value) && (value > 0 || allowZero && value == 0)) return value;
        throw new ArgumentException($"Enter a {(allowZero ? "non-negative" : "positive")} number for {field.Header}.");
    }
}
