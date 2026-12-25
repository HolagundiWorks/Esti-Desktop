using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using static Esti.WinUI.RegionalZoningWindow;

namespace Esti.WinUI;

internal static class CityDwellingWindow
{
    internal static FrameworkElement Create(Microsoft.UI.WindowId owner, CityDwellingProfile profile,
        ByloFormContext context)
    {
        var mangaluru = profile == CityDwellingProfile.Mangaluru;
        var usesParkingBasis = profile is CityDwellingProfile.Mysuru or CityDwellingProfile.Mangaluru;
        var vijayapura = profile == CityDwellingProfile.Vijayapura;
        var (city, source, url) = profile switch
        {
            CityDwellingProfile.Mangaluru => ("Mangaluru", "Mangaluru Zonal Regulations · Tables 1, 3, 4, 7 and 8",
                "https://mangaluru.uda.gov.in/sites/mangaluru.uda.gov.in/files/new%20ZR%20manglore.pdf"),
            CityDwellingProfile.Tumakuru => ("Tumakuru", "Tumakuru Master Plan Revision II · Tables 2–4 and 8",
                "https://tumakuru.uda.gov.in/sites/tumakuru.uda.gov.in/files/Tumkur%20ZR.pdf"),
            CityDwellingProfile.Bidar => ("Bidar", "Bidar Master Plan R1 2021 · Tables 1–3",
                "https://bidar.uda.gov.in/sites/bidar.uda.gov.in/files/BUDA%20ZR%20%2846-102%29_11zon%20%281%29.pdf"),
            CityDwellingProfile.Karwar => ("Karwar", "Karwar Master Plan 2021 Revision I · Tables II–IV",
                "https://indiapropertyregister.com/files/plans/e604a3d9a21a6c0efe442e564c384d46264e93a5f39cee7da117a17ff8d55a07.pdf"),
            CityDwellingProfile.GadagBetageri => ("Gadag–Betageri", "Gadag–Betageri Zonal Regulations · Tables 3–6",
                "https://gadag-betageri.uda.gov.in/sites/gadag-betageri.uda.gov.in/files/ZONAL%20REGULATIONGADAG_compressed.pdf"),
            CityDwellingProfile.Ballari => ("Ballari", "Ballari Master Plan 2021 · Tables 2–4",
                "https://bellary.uda.gov.in/en/zonal-regulation"),
            CityDwellingProfile.Vijayapura => ("Vijayapura", "Vijayapura Master Plan 2031 Revision II · Tables 2, 3 and 4.1",
                "https://vijayapura.uda.gov.in/sites/vijayapura.uda.gov.in/files/ZR%202031.pdf"),
            _ => ("Mysuru–Nanjangud", "Mysuru–Nanjangud Master Plan II 2031 · Tables 5-1, 5-2, 6-1 and 7-1",
                "https://www.biltraxmedia.com/wp-content/uploads/2019/08/DCR_Mysore_2031-1.pdf")
        };
        var depth = Field("North–south dimension before road cut (m)");
        var width = Field("East–west dimension before road cut (m)");
        var height = Field("Building height (m)");
        height.Text = "6";
        var boundary = Choice("Front boundary", Enum.GetNames<HospetSide>());
        boundary.SelectedIndex = 0;
        var existing = Field("Existing public road width (m)");
        var widening = new RoadWideningInputs("Front", "front");
        var proposed = Choice("Proposed road width (m)", CityDwellingZoning.MangaluruProposedWidths()
            .Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        var density = Choice("Confirmed mapped density", ["Intensively developed", "Moderately developed"]);
        var floor = Field("Dwelling floor area for parking (m²)");
        var line = Field("Confirmed building line inward from plot boundary (m, optional)");
        var confirmed = new CheckBox { Content = "Verified residential zoning and no special controls" };
        FrameworkElement[] siteFields =
        [
            Pair(depth, width), usesParkingBasis ? Pair(RoadWideningInputs.Height(height), floor) : RoadWideningInputs.Height(height),
            Pair(boundary, existing), RoadWideningInputs.Group([widening]),
            .. (vijayapura ? (FrameworkElement[])[density] : []), line, confirmed
        ];
        var inputs = Card("Single dwelling · rectangular residential plot", siteFields);
        var results = new ZoningResults();
        var status = ToolWindows.Caption("");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(status,
            Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var calculate = new Button { Content = "Calculate", Style = (Style)CarbonDesktop.Resources["AccentButtonStyle"] };
        var export = new Button { Content = "Export PDF…", IsEnabled = false };
        CarbonButtons.Size(calculate, export);
        CarbonActionIcons.SetLabel(calculate, "Calculate");
        CarbonActionIcons.SetLabel(export, "Export PDF…");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related,
            Children = { calculate, export } };
        var body = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Section,
            Children = { ToolWindows.Title($"{city} zoning"), inputs, actions, status, results,
                new HyperlinkButton { Content = source, NavigateUri = new Uri(url) } } };
        ReportDocument? report = null;
        var exporting = false;
        var fields = new (string Key, Control Field, bool Numeric)[]
        {
            ("depth", depth, true), ("width", width, true), ("height", height, true), ("existingRoad", existing, true),
            ("front", boundary, false), ("line", line, true), ("confirmed", confirmed, false)
        };
        if (usesParkingBasis) fields = [.. fields, ("floor", floor, true)];
        if (vijayapura) fields = [.. fields, ("density", density, false)];
        context.Register(mangaluru ? [.. fields, ("proposedRoad", proposed, false), .. widening.Fields] : [.. fields, .. widening.Fields]);
        foreach (var field in fields.Select(item => item.Field).OfType<TextBox>())
            field.TextChanged += (_, _) => Invalidate();
        boundary.SelectionChanged += (_, _) => Invalidate();
        density.SelectionChanged += (_, _) => Invalidate();
        proposed.SelectionChanged += (_, _) => Invalidate();
        confirmed.Checked += (_, _) => Invalidate();
        confirmed.Unchecked += (_, _) => Invalidate();
        widening.Changed += Invalidate;
        calculate.Click += (_, _) =>
        {
            Invalidate();
            try
            {
                if (confirmed.IsChecked != true)
                    throw new ArgumentException("Confirm the plot is mapped residential and free of special controls before screening.");
                if (vijayapura && density.SelectedIndex < 0)
                    throw new ArgumentException("Select the confirmed mapped density from the Vijayapura master plan.");
                var road = Read(existing);
                var proposedWidth = widening.Proposed ?? (mangaluru && proposed.SelectedItem is string selection
                    ? decimal.Parse(selection, System.Globalization.CultureInfo.InvariantCulture) : road);
                var cut = widening.Cut(road, widening.Proposed);
                var preCutArea = Read(depth) * Read(width);
                var side = (HospetSide)boundary.SelectedIndex;
                var net = RoadWideningInputs.Single(Read(depth), Read(width), side, cut);
                var (w, d) = HospetZoning.SiteDimensions(net.NorthSouth, net.EastWest, side);
                var value = CityDwellingZoning.Calculate(profile, d, w, Read(height), Read(existing), proposedWidth,
                    usesParkingBasis ? Read(floor) : 0, string.IsNullOrWhiteSpace(line.Text) ? 0 : Read(line, true),
                    vijayapura && density.SelectedIndex == 1,
                    profile == CityDwellingProfile.Mysuru ? net.Area + preCutArea - net.Area : null,
                    null);
                var netArea = net.Area;
                var farArea = profile == CityDwellingProfile.Mysuru ? netArea + preCutArea - net.Area : netArea;
                List<(string, string)> rows =
                [
                    ("Plot area", Area(netArea)), ("Base FAR", value.Far.ToString("0.00")),
                    ("FAR floor area", Area(farArea * value.Far)), ("Maximum coverage", value.Coverage is decimal coverage ? $"{coverage:0}% · {Area(netArea * coverage / 100)}" : "Confirm a separate plot coverage limit with the authority."),
                    ("Front setback", Metres(value.Front)), ("Rear setback", Metres(value.Rear)),
                    ("Left setback", Metres(value.Left)), ("Right setback", Metres(value.Right)),
                    ("Setback envelope", Area(value.Envelope(d, w))), ("Controlling footprint", value.Footprint(d, w, netArea) is decimal footprint ? Area(footprint) : "Requires confirmed plot coverage."),
                    ("Car parking", value.ParkingSpaces is int count ? $"{count} spaces · {Area(count * value.BayArea)} bay area" :
                        !usesParkingBasis ? "Confirm single-dwelling parking with the authority." :
                        "Table 8 has no explicit result at exactly 100 m². Confirm the required bays."),
                    ("Corridor width", mangaluru ? "No minimum stated for the internal single-dwelling row · Table 7" :
                        "Confirm applicable building bye-laws for this proposal."),
                    ("Assessment scope", "Preliminary master-plan baseline. Verify local amendments and site controls with the authority.")
                ];
                if (farArea != netArea) rows.Add(("Original plot area used for FAR", Area(farArea)));
                if (value.MaxFloors is string floors) rows.Add(("Maximum floors", floors));
                if (value.RoadCentreline is decimal centreline)
                    rows.Add(("Table 3 building line from road centreline", Metres(centreline)));
                if (Read(height) > 15)
                    rows.Add(("Tall building review", "Setbacks are screened by height. Confirm height eligibility, access and fire clearances separately."));
                if (mangaluru && Read(height) > 10)
                    rows.Add(("Fire clearance", "Check the fire service NOC and fire safety provisions under section 8.3."));
                var cover = fields.Select(item => item.Field).OfType<TextBox>()
                    .Select(field => ((string)field.Header, field.Text)).ToList();
                cover.Add(("Front boundary", (string)boundary.SelectedItem));
                if (vijayapura) cover.Add(("Mapped density", (string)density.SelectedItem));
                if (mangaluru) cover.Add(("Proposed road width (m)", proposedWidth.ToString()));
                cover.AddRange(widening.Report());
                cover.Add(("Net site area", Area(netArea)));
                if (farArea != netArea) cover.Add(("Original plot area used for FAR", Area(farArea)));
                cover.Add(("Rule source", $"{source} · {url}"));
                report = new($"{city} zoning calculation", "Preliminary assessment", cover, results.Show(rows));
                export.IsEnabled = !exporting;
            }
            catch (ArgumentException error) { status.Text = error.Message; }
        };
        export.Click += async (_, _) =>
        {
            if (report is null || exporting) return;
            var snapshot = context.IncludeProject(report);
            exporting = true;
            export.IsEnabled = false;
            try
            {
                var picker = new FileSavePicker(owner) { SuggestedFileName = $"{city} zoning", DefaultFileExtension = ".pdf" };
                picker.FileTypeChoices.Add("PDF document", [".pdf"]);
                if (await picker.PickSaveFileAsync() is not { } file) return;
                await Task.Run(() => ReportWriter.Write(file.Path, snapshot));
                status.Text = $"PDF saved to {file.Path}";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                or System.Runtime.InteropServices.COMException)
            {
                status.Text = $"PDF export failed. {error.Message}";
            }
            finally { exporting = false; export.IsEnabled = report is not null; }
        };
        return new ScrollViewer { Content = body };

        void Invalidate()
        {
            report = null;
            export.IsEnabled = false;
            status.Text = "";
            results.Clear();
        }
    }

    private static decimal Read(TextBox box, bool allowZero = false) =>
        decimal.TryParse(box.Text, System.Globalization.NumberStyles.Number & ~System.Globalization.NumberStyles.AllowThousands,
            System.Globalization.CultureInfo.CurrentCulture, out var value) && (value > 0 || allowZero && value == 0)
            ? value : throw new ArgumentException($"Enter a valid value for {box.Header}.");

    private static string Area(decimal value) => $"{value:N2} m²";
    private static string Metres(decimal value) => $"{value:N2} m";
}
