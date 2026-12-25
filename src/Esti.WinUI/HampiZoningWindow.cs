using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

internal sealed class HampiZoningWindow : Window
{
    private const string Source = "Hampi Local Planning Area Master Plan, Part B";
    private const string Maps = "https://hwhama.tpa.gov.in/en/LPAM";
    private const string Regulations = "https://hwhama.tpa.gov.in/en/node/118";

    public HampiZoningWindow()
    {
        ToolWindows.Prepare(this, CreateContent(AppWindow.Id), "Hampi Zoning Calculator", 1120, 760,
            ElementTheme.Default, showPin: true, stripTitle: "Hampi Zoning");
    }

    internal static FrameworkElement CreateContent(Microsoft.UI.WindowId owner,
        ProjectZoningDraft? draft = null, Action<Func<ProjectZoningDraft>, Func<bool>, Action>? bind = null,
        ProjectDetails? projectDetails = null, ByloFormContext? bylo = null)
    {
        var village = Choice("Village", HampiZoning.Villages);
        var area = Choice("Mapped planning area");
        var land = Choice("Mapped land use", new[]
        {
            "Residential", "Commercial", "Public or institutional", "Public utility", "Transport",
            "Park or open space", "Monument, heritage, industrial or other restricted land"
        });
        var control = Choice("Special control status", new[]
        {
            "Outside mapped special controls", "Monument regulated area", "Monument prohibited area",
            "Heritage precinct, river buffer or eco-sensitive area", "Parcel status unconfirmed"
        });
        var survey = Field("Survey or parcel number (optional)");
        var plot = Field("Site area before road cut (m²)");
        var distance = Field("Distance from existing built-up envelope (m)");
        var monument = Field("Protected monument height (m)");
        var clearance = new CheckBox { Content = "Archaeology clearance confirmed" };
        var building = Choice("Eligible building type");
        var front = Choice("Front boundary", Enum.GetNames<HospetSide>());
        var ns = Field("North–south dimension before road cut (m)");
        var ew = Field("East–west dimension before road cut (m)");
        var widening = new RoadWideningInputs("Front", "front");
        var road = Field("Existing public road width (m)");
        var roadClass = Choice("Road classification (Table 15)", new[]
        {
            "Other or unlisted public road", "State highway · rural", "Major district road · rural",
            "Other district road · rural", "Village road", "State highway · urban", "Major district road · urban"
        });
        roadClass.SelectedIndex = 0;
        var offset = Field("Surveyed road centreline to plot boundary (m)");
        var garage = new CheckBox { Content = "Car garage on the right" };
        var complex = new CheckBox { Content = "Corner site, private access, road widening or special layout" };
        var parking = Field("Parking quantity");
        var coveredArea = Field("Proposed covered area (m², optional)");
        var large = Field("Dwellings above 150 m² carpet area");
        var homes = Field("Dwellings with 75–150 m² carpet area");
        var height = Field("Proposed height (m, optional)");
        if (bylo is not null) height.Text = "8";
        var floors = Field("Proposed storeys including ground (optional)");
        var eligibility = ToolWindows.Caption("");
        eligibility.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(eligibility, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var message = ToolWindows.Caption("");
        message.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(message, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var output = new ZoningResults();
        var calculate = new Button { Content = "Calculate", IsEnabled = false,
            Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        ReportDocument? report = null;
        var solar = new ZoningSolarInputs(Invalidate);

        var location = Section("Parcel and eligibility", village, area, Pair(survey, land), control,
            distance, monument, clearance, plot, building, eligibility);
        var site = Section("Site inputs", Pair(ns, ew), Pair(height, floors),
            ToolWindows.Divider(), ToolWindows.Heading("Road frontage"), Pair(front, road), RoadWideningInputs.Group([widening]), roadClass, offset, garage, complex,
            ToolWindows.Divider(), parking, homes, large, coveredArea, solar.Panel, new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { calculate, export }
            }, message);
        var form = new StackPanel { Spacing = WorkspaceSpacing.Gutter, Children = { location, site } };
        var page = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Gutter) { Children = { form, output } };
        var footer = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children =
            {
                ToolWindows.Divider(),
                new StackPanel { Orientation = Orientation.Horizontal, Children =
                    {
                        new HyperlinkButton { Content = "Official parcel maps", NavigateUri = new Uri(Maps) },
                        new HyperlinkButton { Content = "Zonal regulations", NavigateUri = new Uri(Regulations) }
                    } },
                ToolWindows.DeveloperCredit()
            } };
        var root = new StackPanel { Spacing = WorkspaceSpacing.Gutter, Padding = ToolWindows.PagePadding,
            Children = { page, footer } };

        village.SelectionChanged += (_, _) =>
        {
            area.ItemsSource = village.SelectedItem is string selected ? HampiZoning.Areas(selected).Select(AreaLabel).ToArray() : [];
            area.SelectedIndex = -1;
            land.SelectedIndex = control.SelectedIndex = -1;
            survey.Text = plot.Text = distance.Text = monument.Text = "";
            clearance.IsChecked = false;
            RefreshEligibility();
        };
        foreach (var choice in new[] { area, land, control })
            choice.SelectionChanged += (_, _) => RefreshEligibility();
        foreach (var field in new[] { plot, distance, monument })
            field.TextChanged += (_, _) => RefreshEligibility();
        clearance.Checked += (_, _) => RefreshEligibility();
        clearance.Unchecked += (_, _) => RefreshEligibility();
        building.SelectionChanged += (_, _) =>
        {
            var use = building.SelectedItem as HampiBuilding;
            parking.Header = use?.ParkingInput ?? "Parking quantity";
            parking.Visibility = VisibilityFor(use?.ParkingInput is not null);
            large.Visibility = VisibilityFor(use?.DwellingParking == true);
            homes.Visibility = VisibilityFor(use?.Mixed == true);
            parking.Text = large.Text = homes.Text = "";
            Invalidate();
        };
        foreach (var field in new[] { survey, ns, ew, road, offset, height, floors, parking, large, homes })
            field.TextChanged += (_, _) => Invalidate();
        widening.Changed += Invalidate;
        front.SelectionChanged += (_, _) => Invalidate();
        roadClass.SelectionChanged += (_, _) =>
        {
            offset.Visibility = VisibilityFor(roadClass.SelectedIndex > 0);
            Invalidate();
        };
        foreach (var flag in new[] { garage, complex })
        {
            flag.Checked += (_, _) => Invalidate();
            flag.Unchecked += (_, _) => Invalidate();
        }
        calculate.Click += (_, _) => Calculate();
        export.Click += async (_, _) =>
        {
            if (report is not { } snapshot) return;
            snapshot = bylo?.IncludeProject(snapshot) ?? snapshot;
            export.IsEnabled = false;
            try
            {
                var picker = new FileSavePicker(owner) { SuggestedFileName = "Hampi zoning calculation", DefaultFileExtension = ".pdf" };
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

        coveredArea.TextChanged += (_, _) => Invalidate();
        offset.Visibility = parking.Visibility = large.Visibility = homes.Visibility = Visibility.Collapsed;
        RefreshEligibility();
        draft ??= bylo?.Draft;
        bind ??= bylo?.Bind;
        if (bind is not null)
            ProjectZoningForm.Bind(draft, bind, building, RefreshEligibility,
                [("village", village, false), ("area", area, false), ("landUse", land, false),
                ("control", control, false), ("survey", survey, false), ("plotArea", plot, true),
                ("settlementDistance", distance, true), ("monumentHeight", monument, true),
                ("clearance", clearance, false), ("building", building, false),
                ("front", front, false), ("northSouth", ns, true), ("eastWest", ew, true),
                ("roadWidth", road, true), ("roadClass", roadClass, false), ("offset", offset, true),
                ("garage", garage, false), ("complex", complex, false), ("parking", parking, true),
                ("largeDwellings", large, true), ("proposedHeight", height, true), ("proposedFloors", floors, true),
                ("coveredArea", coveredArea, true), .. solar.Fields, .. widening.Fields]);
        return new ScrollViewer { Content = root };

        HampiArea? SelectedArea() => village.SelectedItem is string selected && area.SelectedIndex >= 0
            ? HampiZoning.Areas(selected)[area.SelectedIndex] : null;

        void RefreshEligibility()
        {
            var selectedArea = SelectedArea();
            var regulated = control.SelectedIndex == (int)HampiControl.RegulatedMonument;
            area.IsEnabled = village.SelectedIndex >= 0;
            survey.IsEnabled = land.IsEnabled = control.IsEnabled = plot.IsEnabled = selectedArea.HasValue;
            distance.Visibility = VisibilityFor(selectedArea == HampiArea.Settlement);
            monument.Visibility = clearance.Visibility = VisibilityFor(regulated);
            var previous = building.SelectedItem as HampiBuilding;
            var uses = selectedArea is { } selected && land.SelectedIndex >= 0 && control.SelectedIndex >= 0 &&
                Number(plot) is decimal plotArea && (!regulated || clearance.IsChecked == true)
                ? HampiZoning.EligibleUses((string)village.SelectedItem, selected, (HampiLandUse)land.SelectedIndex,
                    (HampiControl)control.SelectedIndex, plotArea, Number(distance), Number(monument)) : [];
            if (building.ItemsSource is not IEnumerable<HampiBuilding> existing || !existing.SequenceEqual(uses))
            {
                building.ItemsSource = uses;
                building.SelectedItem = uses.FirstOrDefault(use => use == previous);
            }
            building.IsEnabled = uses.Count > 0;
            eligibility.Text = uses.Count > 0 ? "Choose a use screened for the entered parcel information." :
                village.SelectedIndex < 0 ? "Choose the village first." :
                selectedArea is null || land.SelectedIndex < 0 || control.SelectedIndex < 0 || Number(plot) is null
                    ? "Use the official survey map to confirm the area, land use and special controls. Enter the net site area." :
                "No building types are available for this selection. Check the parcel classification, settlement distance or required clearances with HWHAMA.";
            Invalidate();
        }

        void Invalidate()
        {
            report = null;
            output.Clear();
            message.Text = "";
            calculate.IsEnabled = building.SelectedItem is HampiBuilding;
            export.IsEnabled = false;
        }

        void Calculate()
        {
            if (building.SelectedItem is not HampiBuilding use || SelectedArea() is not { } selectedArea) return;
            try
            {
                if (complex.IsChecked == true)
                    throw new ArgumentException("This parcel requires a separate access, corner, road-widening or layout review by HWHAMA.");
                if (front.SelectedIndex < 0) throw new ArgumentException("Select the front boundary.");
                var roadWidth = Required(road);
                var boundary = (HospetSide)front.SelectedIndex;
                var net = RoadWideningInputs.Single(Required(ns), Required(ew), boundary, widening.Cut(roadWidth), Required(plot));
                var plotArea = net.Area;
                var (width, depth) = HospetZoning.SiteDimensions(net.NorthSouth, net.EastWest, boundary);
                var (far, coverage, maxHeight, maxFloors, roadThreshold) = HampiZoning.Limits(use, selectedArea, plotArea, roadWidth,
                    control.SelectedIndex == (int)HampiControl.RegulatedMonument ? Required(monument) : null);
                var setbacks = HampiZoning.Setbacks(use, depth, width, garage.IsChecked == true);
                var buildingLine = HampiZoning.BuildingLine((HampiRoadClass)roadClass.SelectedIndex);
                var frontSetback = buildingLine is decimal line ? Math.Max(setbacks.Front, line - Required(offset)) : setbacks.Front;
                var footprint = Math.Min(plotArea * coverage / 100, use.MaximumFootprint ?? decimal.MaxValue);
                var envelope = Math.Max(0, depth - frontSetback - setbacks.Rear) * Math.Max(0, width - setbacks.Left - setbacks.Right);
                var proposedHeight = Optional(height);
                var proposedFloors = Optional(floors);
                if (proposedFloors.HasValue && proposedFloors != decimal.Truncate(proposedFloors.Value))
                    throw new ArgumentException("Enter a whole number of proposed storeys.");
                var parkingResult = use.ParkingInput is null ? null :
                    HampiZoning.Parking(use, Required(parking, allowZero: true), use.DwellingParking ? Required(large, allowZero: true) : 0,
                        use.Mixed ? Required(homes, allowZero: true) : 0);
                var rows = new List<(string Label, string Value)>
                {
                    ("Maximum FAR", far?.ToString("0.00") ?? "Confirm road-width fallback with HWHAMA"),
                    ("FAR floor area", far.HasValue ? SquareMetres(plotArea * far.Value) : "Authority review"),
                    ("Maximum footprint by coverage and use", SquareMetres(footprint)),
                    ("Controlling footprint", SquareMetres(Math.Min(footprint, envelope))),
                    ("Rectangular setback envelope", SquareMetres(envelope)),
                    ("Maximum height", Metres(maxHeight)),
                    ("Maximum storeys", maxFloors?.ToString(CultureInfo.CurrentCulture) ?? "Subject to height and design review"),
                    ("Front setback", Metres(frontSetback)), ("Rear setback", Metres(setbacks.Rear)),
                    ("Left setback", Metres(setbacks.Left)), ("Right setback", Metres(setbacks.Right)),
                    ("Minimum corridor", Metres(use.Corridor))
                };
                rows.Insert(2, ("Table 5 coverage", $"{coverage:0}%"));
                rows.Insert(0, ("Plot area", SquareMetres(plotArea)));
                rows.AddRange(solar.Evaluate(plotArea, "Part B Table 3"));
                if (use.Group == HampiBuildingGroup.Public)
                {
                    var proposedCovered = Optional(coveredArea);
                    rows.Add(("Accessibility", proposedCovered switch
                    {
                        >= 300 => "Schedule II applies. Verify the accessible route, parking, entrances, corridors and facilities.",
                        null => "Enter the proposed covered area to screen the 300 m² Schedule II threshold.",
                        _ => "The 300 m² Schedule II threshold is not reached. Check other applicable accessibility provisions."
                    }));
                    if (proposedCovered is decimal covered && covered > Math.Min(footprint, envelope))
                        rows.Add(("Proposed footprint check", "Proposed covered area exceeds the controlling footprint."));
                }
                if (use.MaximumFootprint.HasValue) rows.Add(("Kiosk size limit", SquareMetres(use.MaximumFootprint.Value)));
                if (buildingLine.HasValue) rows.Add(("Building line from road centreline", Metres(buildingLine.Value)));
                if (parkingResult is { } p)
                {
                    rows.Add(("Car parking", $"{p.Spaces:0} spaces · {SquareMetres(p.CarArea)}"));
                    rows.Add(("Two-wheeler and cycle allocation", SquareMetres(p.TwoWheelerArea)));
                }
                else rows.Add(("Parking", "Confirm the applicable provision for this use with HWHAMA."));
                if (proposedHeight.HasValue && proposedHeight > maxHeight) rows.Add(("Height check", "Proposed height exceeds the limit"));
                if (proposedFloors.HasValue && maxFloors.HasValue && proposedFloors > maxFloors)
                    rows.Add(("Storey check", "Proposed storeys exceed the limit"));
                if (selectedArea == HampiArea.Core && roadThreshold > 0 && roadWidth <= roadThreshold)
                    rows.Add(("Table 5 road band", $"The plot-area row calls for a road over {roadThreshold:0} m"));
                if (plotArea > 750) rows.Add(("Entrance", "Bell-mouth entrance required by Table 5"));

                var inputs = new List<(string Label, string Value)>
                {
                    ("Village", (string)village.SelectedItem), ("Survey or parcel", survey.Text),
                    ("Planning area", AreaLabel(selectedArea)), ("Mapped land use", (string)land.SelectedItem),
                    ("Special control", (string)control.SelectedItem), ("Building type", use.Name),
                    ("Net site area", SquareMetres(plotArea)), ("Site dimensions", $"{Metres(depth)} depth × {Metres(width)} width"),
                    ("Front boundary", (string)front.SelectedItem), ("Existing road", Metres(roadWidth)),
                    ("Road class", (string)roadClass.SelectedItem), ("Source", Source)
                };
                inputs.AddRange(widening.Report());
                if (projectDetails is { } project)
                    inputs.InsertRange(0, [("Project", project.Name), ("Project code", project.Number)]);
                if (garage.IsChecked == true) inputs.Add(("Car garage on right", "Yes"));
                if (selectedArea == HampiArea.Settlement) inputs.Add(("Distance from built-up envelope", Metres(Required(distance, allowZero: true))));
                if (buildingLine.HasValue) inputs.Add(("Surveyed centreline offset", Metres(Required(offset))));
                if (control.SelectedIndex == (int)HampiControl.RegulatedMonument)
                {
                    inputs.Add(("Protected monument height", Metres(Required(monument))));
                    inputs.Add(("Archaeology clearance confirmed", "Yes"));
                }
                if (proposedHeight.HasValue) inputs.Add(("Proposed height", Metres(proposedHeight.Value)));
                if (Optional(coveredArea) is decimal statedCoveredArea) inputs.Add(("Proposed covered area", SquareMetres(statedCoveredArea)));
                if (proposedFloors.HasValue) inputs.Add(("Proposed storeys", proposedFloors.Value.ToString(CultureInfo.CurrentCulture)));
                if (use.ParkingInput is string basis) inputs.Add((basis, parking.Text));
                if (use.Mixed) inputs.Add(("Dwellings with 75–150 m² carpet area", homes.Text));
                if (use.DwellingParking) inputs.Add(("Dwellings above 150 m²", large.Text));
                report = new ReportDocument("Hampi zoning calculation", "Preliminary screening · HWHAMA confirmation required", inputs,
                    output.Show(rows));
                export.IsEnabled = true;
                message.Text = "Confirm the parcel classification and proposal with HWHAMA before filing.";
            }
            catch (Exception error) when (error is ArgumentException or OverflowException)
            {
                Invalidate();
                message.Text = error.Message;
            }
        }
    }

    private static string AreaLabel(HampiArea area) => area switch
    {
        HampiArea.Core => "Core zone",
        HampiArea.Settlement => "Buffer or peripheral settlement",
        HampiArea.KondanayakanahalliCluster => "Kondanayakanahalli–Malapanagudi development area",
        HampiArea.HosaMalapanagudiCluster => "Hosa Malapanagudi–Galemmanagudi development area",
        HampiArea.Agriculture => "Agricultural zone",
        _ => "Designated tourism hub"
    };

    private static Visibility VisibilityFor(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    private static string Metres(decimal value) => $"{value:N2} m";
    private static string SquareMetres(decimal value) => $"{value:N2} m²";

    private static decimal? Number(TextBox field) =>
        decimal.TryParse(field.Text, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value)
            ? value : null;

    private static decimal Required(TextBox field, bool allowZero = false) =>
        Number(field) is decimal value && (value > 0 || allowZero && value == 0) ? value :
            throw new ArgumentException($"Enter a valid value for {field.Header}.");

    private static decimal? Optional(TextBox field) => string.IsNullOrWhiteSpace(field.Text) ? null : Required(field);

    private static ComboBox Choice(string label, IEnumerable<string>? items = null)
    {
        var field = new ComboBox { Header = label, PlaceholderText = "Select", ItemsSource = items?.ToArray(),
            HorizontalAlignment = HorizontalAlignment.Stretch, DisplayMemberPath = items is null && label == "Eligible building type" ? "Name" : "" };
        ToolWindows.StyleControl(field);
        AutomationProperties.SetName(field, label);
        return field;
    }

    private static TextBox Field(string label)
    {
        var field = new TextBox { Header = label };
        ToolWindows.StyleControl(field);
        AutomationProperties.SetName(field, label);
        return field;
    }

    private static FrameworkElement Section(string title, params FrameworkElement[] fields)
    {
        var content = new StackPanel { Spacing = WorkspaceSpacing.Related };
        content.Children.Add(ToolWindows.Heading(title));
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
