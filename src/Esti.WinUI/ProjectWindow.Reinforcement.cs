using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record BarQuantityRow(ReinforcementQuantity Quantity)
    {
        public string Label => $"{Quantity.Bar.Mark} · {Quantity.Bar.Grade} · Ø{Quantity.Bar.DiameterMillimetres} mm · " +
            $"{Quantity.TotalCount} bars · {Quantity.TotalMassKg} kg";
    }

    private void ShowReinforcement(MeasuredElement element)
    {
        if (project is not { } owner || projectPath is not { } path || !ReinforcementTakeoff.Supports(element.Kind)) return;
        var page = Show("measured-elements", $"{element.Name} · Reinforcement schedule", MeasuredElementBreadcrumbs());
        var quantities = ReinforcementTakeoff.Calculate(element);
        page.Children.Add(Label($"Member count: {element.Count}"));
        if (element.SteelAllowance is { } allowance)
        {
            try
            {
                var concrete = MeasuredElementQuantities.Calculate(element, owner.Details.Profile.BuildingSetup, owner.Details.Profile.ElementSetup);
                page.Children.Add(Label($"Preliminary steel allowance: {concrete.Net * allowance.KilogramsPerCubicMetre} kg · " +
                    $"{allowance.KilogramsPerCubicMetre} kg/m³ · {allowance.Source}"));
            }
            catch (Exception error) when (error is ArgumentException or ArithmeticException) { page.Children.Add(Label(error.Message)); }
        }
        if (element.Reinforcement is { } set)
        {
            page.Children.Add(Label($"Approved source: {set.ApprovedReference}"));
            page.Children.Add(Label($"Scheduled steel: {quantities.Sum(row => row.TotalMassKg)} kg"));
        }
        else page.Children.Add(Label("No bar marks have been recorded."));
        var list = new ListView { Header = "Bar bending schedule", DisplayMemberPath = nameof(BarQuantityRow.Label),
            ItemsSource = quantities.Select(item => new BarQuantityRow(item)).ToArray(), MaxHeight = 300 };
        AsTable(list, Column<BarQuantityRow>("Mark", 1, item => item.Quantity.Bar.Mark), Column<BarQuantityRow>("Grade", 1, item => item.Quantity.Bar.Grade), Column<BarQuantityRow>("Diameter (mm)", 1, item => $"{item.Quantity.Bar.DiameterMillimetres}", true), Column<BarQuantityRow>("Bars", 1, item => $"{item.Quantity.TotalCount}", true), Column<BarQuantityRow>("Mass (kg)", 1, item => $"{item.Quantity.TotalMassKg}", true));
        var detail = Label("");
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not BarQuantityRow row) { detail.Text = ""; return; }
            var quantity = row.Quantity;
            var bar = quantity.Bar;
            detail.Text = $"Shape reference: {bar.ShapeReference}\n" +
                $"{bar.CountPerMember} per member × {element.Count} members × {bar.CuttingLengthMetres} m × " +
                $"{bar.UnitMassKgPerMetre} kg/m = {quantity.TotalMassKg} kg\n" +
                (bar.ApprovedSpacingZones is { } zones ? "Spacing zones: " + string.Join("; ", zones.Select(zone => $"{zone.LengthMetres}@{zone.SpacingMetres}")) + "\n" : "") +
                $"Total cutting length: {quantity.TotalLengthMetres} m\nActivity: {quantity.ActivityId}";
        };
        page.Children.Add(list);
        page.Children.Add(detail);
        if (!readOnly)
        {
            var edit = Action("Edit", () =>
            {
                if (list.SelectedItem is BarQuantityRow row) EditReinforcementBar(element, row.Quantity.Bar);
                return Task.CompletedTask;
            });
            var remove = Action("Remove", async () =>
            {
                if (list.SelectedItem is not BarQuantityRow row || element.Reinforcement is not { } saved) return;
                var confirmation = new ContentDialog { Title = "Remove bar mark?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirmation) != ContentDialogResult.Primary) return;
                var remaining = saved.Bars.Where(bar => bar.Id != row.Quantity.Bar.Id).ToArray();
                var updated = element with { Reinforcement = remaining.Length == 0 ? null : saved with { Bars = remaining } };
                SaveReinforcement(owner, path, updated);
                ShowReinforcement(updated);
                ReportStatus("Bar mark removed.");
            });
            edit.IsEnabled = remove.IsEnabled = false;
            list.SelectionChanged += (_, _) => edit.IsEnabled = remove.IsEnabled = list.SelectedItem is BarQuantityRow;
            if (element.SteelAllowance is null)
            {
                page.Children.Add(Actions(Action("Add bar mark", () => { EditReinforcementBar(element, null); return Task.CompletedTask; }),
                    edit, remove));
                page.Children.Add(Action("Import BBS…", () => ImportReinforcement(element)));
            }
            if (element.Reinforcement is null)
                page.Children.Add(Action("Preliminary steel allowance", () => { EditSteelAllowance(element); return Task.CompletedTask; }));
        }
        page.Children.Add(Action("IS detailing rules", () => { ShowIsDetailing(element); return Task.CompletedTask; }));
        page.Children.Add(Action("Back", () => { ShowMeasuredElements(); return Task.CompletedTask; }));
    }

    private void ShowIsDetailing(MeasuredElement element)
    {
        var page = Show("measured-elements", $"{element.Name} · IS detailing rules", MeasuredElementBreadcrumbs());
        page.Children.Add(Label(IsReinforcementDetailing.RuleSet + ". These values are a starting point: approved detailing always overrides them."));
        var inputs = FormFields(page);
        var diameter = new ComboBox { Header = "Bar diameter (mm)", ItemsSource = IsReinforcementDetailing.StandardDiameters, SelectedItem = 8m };
        var steel = new ComboBox { Header = "Steel grade", ItemsSource = IsReinforcementDetailing.SteelGrades, DisplayMemberPath = nameof(SteelGrade.Name), SelectedIndex = 2 };
        var concrete = new ComboBox { Header = "Concrete grade (M)", ItemsSource = IsReinforcementDetailing.ConcreteGrades, SelectedItem = 25 };
        inputs.Children.Add(diameter);
        inputs.Children.Add(steel);
        inputs.Children.Add(concrete);
        var width = AddText(inputs, "Member width (mm)", (element.BreadthOrThickness * 1000m).ToString("0.##", CultureInfo.CurrentCulture));
        var depth = AddText(inputs, "Member depth (mm)", element.FootingThickness is { } value ? (value * 1000m).ToString("0.##", CultureInfo.CurrentCulture) : "");
        var cover = AddText(inputs, "Clear cover (mm)", "25");
        var straight = AddText(inputs, "Straight bar length (mm)", "");
        var crank = AddText(inputs, "Crank height (mm)", "");
        var cranks = AddText(inputs, "Cranks (1 to 4)", "2");
        var result = Label("");
        page.Children.Add(result);
        SteelGrade Grade() => (SteelGrade)steel.SelectedItem;
        decimal Diameter() => (decimal)diameter.SelectedItem;
        decimal? Stirrup()
        {
            if (!decimal.TryParse(width.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var w) ||
                !decimal.TryParse(depth.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var d) ||
                !decimal.TryParse(cover.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var c)) return null;
            return IsReinforcementDetailing.StirrupCuttingLength(w, d, c, Diameter());
        }
        static decimal? Millimetres(TextBox box) =>
            decimal.TryParse(box.Text, NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var value) ? value : null;
        decimal? Hooked() => Millimetres(straight) is { } length ? IsReinforcementDetailing.HookedBarCuttingLength(length, Diameter()) : null;
        decimal? Cranked() => Millimetres(straight) is { } length && Millimetres(crank) is { } height
            && int.TryParse(cranks.Text, NumberStyles.None, CultureInfo.CurrentCulture, out var number)
                ? IsReinforcementDetailing.CrankedCuttingLength(length, height, number) : null;
        Task UseBar(string shape, decimal length)
        {
            EditReinforcementBar(element, null, new ReinforcementBar("", "", Grade().Name, Diameter(), shape,
                Math.Round(length / 1000m, 3), 1, Math.Round(IsReinforcementDetailing.UnitMass(Diameter()), 3)));
            return Task.CompletedTask;
        }
        void Refresh()
        {
            try
            {
                var dia = Diameter();
                var grade = Grade();
                var m = (int)concrete.SelectedItem;
                var lines = new List<string>
                {
                    $"Unit mass: {IsReinforcementDetailing.UnitMass(dia):0.000} kg/m",
                    $"Development length (tension): {IsReinforcementDetailing.DevelopmentLength(dia, grade, m):0} mm · (compression): {IsReinforcementDetailing.DevelopmentLength(dia, grade, m, true):0} mm",
                    dia <= 36m ? $"Lap length: flexural tension {IsReinforcementDetailing.LapLength(dia, grade, m, LapCondition.FlexuralTension):0} mm · direct tension {IsReinforcementDetailing.LapLength(dia, grade, m, LapCondition.DirectTension):0} mm · compression {IsReinforcementDetailing.LapLength(dia, grade, m, LapCondition.Compression):0} mm"
                        : "Bars larger than 36 mm are welded or coupled, not lapped.",
                    $"Bend deductions: 45° {IsReinforcementDetailing.BendDeduction(dia, 45):0} · 90° {IsReinforcementDetailing.BendDeduction(dia, 90):0} · 135° {IsReinforcementDetailing.BendDeduction(dia, 135):0} · 180° {IsReinforcementDetailing.BendDeduction(dia, 180):0} mm",
                    $"Standard 180° hook: {IsReinforcementDetailing.StandardHook(dia):0} mm · stirrup hook extension: {IsReinforcementDetailing.StirrupHookExtension(dia):0} mm"
                };
                if (Stirrup() is { } stirrup) lines.Add($"Closed stirrup cutting length: {stirrup:0} mm");
                if (Hooked() is { } hooked) lines.Add($"Bar with a 180° hook at both ends: {hooked:0} mm");
                if (Cranked() is { } bent) lines.Add($"Cranked bar at 45°: {bent:0} mm");
                result.Text = string.Join("\n", lines);
            }
            catch (ArgumentException error) { result.Text = error.Message; }
        }
        foreach (var box in new[] { width, depth, cover, straight, crank, cranks }) box.TextChanged += (_, _) => Refresh();
        diameter.SelectionChanged += (_, _) => Refresh();
        steel.SelectionChanged += (_, _) => Refresh();
        concrete.SelectionChanged += (_, _) => Refresh();
        Refresh();
        page.Children.Add(Actions(
            Action("Back", () => { ShowReinforcement(element); return Task.CompletedTask; }),
            Action("Use as hooked bar mark", () => UseBar("Straight, 180° hooks at both ends (IS 2502)",
                Hooked() ?? throw new ArgumentException("Enter the straight bar length in millimetres."))),
            Action("Use as cranked bar mark", () => UseBar($"Cranked at 45°, {cranks.Text.Trim()} cranks (IS 2502)",
                Cranked() ?? throw new ArgumentException("Enter the straight bar length, crank height and number of cranks."))),
            Action("Use as stirrup bar mark", () =>
            {
                var length = Stirrup() ?? throw new ArgumentException("Enter the member width, depth and clear cover in millimetres.");
                return UseBar("Closed stirrup, 135° hooks (IS 2502)", length);
            }, true)));
    }

    private async Task ImportReinforcement(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var file = await PickOpen(".csv");
        if (file is null) return;
        var page = Show("measured-elements", "Review approved reinforcement import", MeasuredElementBreadcrumbs());
        page.Children.Add(Label("Import replaces the schedule for this element. Counts in the CSV are per member."));
        var reference = AddText(page, "Approved drawing or BBS revision", "");
        var preview = new ListView { Header = "Imported bar marks", MaxHeight = 300 };
        page.Children.Add(AsTable(preview, Column<BarQuantityRow>("Bar mark", 1, row => row.Label)));
        var total = Label("");
        page.Children.Add(total);
        MeasuredElement? pending = null;
        var commit = Action("Replace reinforcement schedule", () =>
        {
            if (pending is not { } updated) return Task.CompletedTask;
            SaveReinforcement(owner, path, updated);
            ShowReinforcement(updated);
            ReportStatus("Approved reinforcement imported.");
            return Task.CompletedTask;
        });
        commit.IsEnabled = false;
        reference.TextChanged += (_, _) =>
        {
            commit.IsEnabled = false;
            pending = null;
            preview.ItemsSource = null;
            total.Text = "";
        };
        page.Children.Add(Actions(Action("Preview approved reinforcement", async () =>
        {
            var approved = reference.Text;
            commit.IsEnabled = false;
            pending = null;
            preview.ItemsSource = null;
            total.Text = "";
            var schedule = await Working("Reading the schedule…", () => ApprovedReinforcementCsv.Read(file, approved, element.Reinforcement));
            if (!ReferenceEquals(Workspace.Content is ScrollViewer viewer ? viewer.Content : null, page) || approved != reference.Text)
                return;
            var updated = element with { Reinforcement = schedule };
            var quantities = ReinforcementTakeoff.Calculate(updated);
            preview.ItemsSource = quantities.Select(item => new BarQuantityRow(item)).ToArray();
            total.Text = $"Scheduled steel: {quantities.Sum(item => item.TotalMassKg)} kg";
            pending = updated;
            commit.IsEnabled = true;
        }, true), commit, Action("Cancel", () => { ShowReinforcement(element); return Task.CompletedTask; })));
    }

    private void EditReinforcementBar(MeasuredElement element, ReinforcementBar? existing, ReinforcementBar? template = null)
    {
        var seed = existing ?? template;
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var current = element.Reinforcement;
        var page = Show("measured-elements", existing is null ? "Add bar mark" : "Edit bar mark", MeasuredElementBreadcrumbs());
        page.Children.Add(Label($"Enter values from the approved detailing for one member. ARTO multiplies the count across {element.Count} identical members."));
        var identity = WorkspaceSection("Bar identification");
        var detail = WorkspaceSection("Cutting length and mass");
        page.Children.Add(SectionLayout(identity, detail));
        var dimensions = FormFields(detail);
        var reference = AddText(identity, "Approved drawing or BBS revision", current?.ApprovedReference ?? "");
        reference.IsReadOnly = current is not null;
        var barFields = FormFields(identity);
        var mark = AddText(barFields, "Bar mark", existing?.Mark ?? "");
        var grade = AddText(barFields, "Steel grade", seed?.Grade ?? "");
        var shape = AddText(barFields, "Shape reference", seed?.ShapeReference ?? "");
        var diameter = AddText(barFields, "Diameter (mm)", Format(seed?.DiameterMillimetres));
        var length = AddText(dimensions, "Approved cutting length (m)", Format(seed?.CuttingLengthMetres));
        var adjustment = AddText(dimensions, "Approved signed length adjustment (m)", Format(existing?.ApprovedLengthAdjustmentMetres));
        var count = AddText(dimensions, "Bars per member", (existing ?? template)?.CountPerMember.ToString(CultureInfo.CurrentCulture) ?? "");
        var mass = AddText(dimensions, "Approved unit mass (kg/m)", Format(seed?.UnitMassKgPerMetre));
        var segments = AddText(detail, "Approved segments in metres (optional, separated by semicolons)",
            existing?.ApprovedSegmentsMetres is { } saved ? string.Join("; ", saved.Select(value => Format(value))) : "");
        var spacing = AddText(detail, "Approved spacing zones (optional, length@spacing in metres, separated by semicolons)",
            existing?.ApprovedSpacingZones is { } savedZones ? string.Join("; ", savedZones.Select(zone => $"{Format(zone.LengthMetres)}@{Format(zone.SpacingMetres)}")) : "");
        // IS helpers fill fields the approved detailing has not supplied. They never overwrite a value without a click.
        var helpers = WorkspaceSection("IS rules (awaiting an engineer's review)");
        page.Children.Add(helpers);
        var lapFields = FormFields(helpers);
        var concreteGrade = new ComboBox { Header = "Concrete grade (M)", ItemsSource = IsReinforcementDetailing.ConcreteGrades, SelectedItem = 25 };
        var lapCondition = new ComboBox { Header = "Lap condition", ItemsSource = Enum.GetValues<LapCondition>(), SelectedIndex = 0 };
        var lapCount = AddText(lapFields, "Laps per bar", "1");
        lapFields.Children.Insert(0, concreteGrade);
        lapFields.Children.Insert(1, lapCondition);
        SteelGrade? SteelByName()
        {
            static string Key(string name) => name.Split('(')[0].Replace(" ", "").ToUpperInvariant();
            return IsReinforcementDetailing.SteelGrades.FirstOrDefault(item => Key(item.Name) == Key(grade.Text));
        }
        helpers.Children.Add(Actions(
            Action("Fill unit mass from IS 1786", () =>
            {
                mass.Text = Math.Round(IsReinforcementDetailing.UnitMass(ReadDecimal(diameter)), 3).ToString(CultureInfo.CurrentCulture);
                return Task.CompletedTask;
            }),
            Action("Add IS lap allowance to cutting length", () =>
            {
                var steel = SteelByName() ?? throw new ArgumentException("Enter a steel grade the IS rules know, such as Fe 500 or Fe 415.");
                if (!int.TryParse(lapCount.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var laps) || laps is < 1 or > 10)
                    throw new ArgumentException("Enter 1 to 10 laps per bar.");
                var lap = IsReinforcementDetailing.LapLength(ReadDecimal(diameter), steel, (int)concreteGrade.SelectedItem, (LapCondition)lapCondition.SelectedItem);
                length.Text = (ReadDecimal(length) + laps * Math.Round(lap) / 1000m).ToString(CultureInfo.CurrentCulture);
                ReportStatus($"Added {laps} × {Math.Round(lap)} mm of lap to the cutting length.");
                return Task.CompletedTask;
            })));
        var dirty = false;
        foreach (var field in new[] { reference, mark, grade, shape, diameter, length, segments, adjustment, count, mass, spacing })
            field.TextChanged += (_, _) => dirty = true;
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            var zones = string.IsNullOrWhiteSpace(spacing.Text) ? null : spacing.Text.Split(';').Select(part =>
            {
                var pair = part.Split('@');
                if (pair.Length != 2) throw new ArgumentException("Enter each spacing zone as length@spacing, for example 1.2@0.1.");
                return new SpacingZone(ReadDecimalValue(pair[0], "the zone length"), ReadDecimalValue(pair[1], "the zone spacing"));
            }).ToArray();
            var barsPerMember = 0;
            if (zones is not null && string.IsNullOrWhiteSpace(count.Text)) barsPerMember = ReinforcementBar.SpacingCount(zones);
            else if (!int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out barsPerMember))
                throw new ArgumentException("Enter a whole number of bars per member.");
            var approvedSegments = string.IsNullOrWhiteSpace(segments.Text) ? null : segments.Text.Split(';')
                .Select(value => ReadDecimalValue(value, "approved segments")).ToArray();
            decimal? approvedAdjustment = string.IsNullOrWhiteSpace(adjustment.Text) ? null : ReadDecimal(adjustment);
            var cuttingLength = approvedSegments is not null && string.IsNullOrWhiteSpace(length.Text)
                ? ReinforcementBar.SegmentCuttingLength(approvedSegments, approvedAdjustment
                    ?? throw new ArgumentException("Enter the approved signed adjustment. Use zero when no adjustment applies."))
                : ReadDecimal(length);
            var bar = new ReinforcementBar(existing?.Id ?? Guid.NewGuid().ToString("N"), mark.Text.Trim(), grade.Text.Trim(),
                ReadDecimal(diameter), shape.Text.Trim(), cuttingLength, barsPerMember, ReadDecimal(mass))
                { ApprovedSegmentsMetres = approvedSegments, ApprovedLengthAdjustmentMetres = approvedAdjustment, ApprovedSpacingZones = zones };
            var previous = current?.Bars ?? [];
            var bars = existing is null ? previous.Append(bar).ToArray()
                : previous.Select(item => item.Id == bar.Id ? bar : item).ToArray();
            var updated = element with { Reinforcement = new ReinforcementSet(reference.Text.Trim(), bars) };
            SaveReinforcement(owner, path, updated);
            ShowReinforcement(updated);
            ReportStatus("Reinforcement schedule saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Back", async () =>
        {
            if (await CanLeave()) ShowReinforcement(element);
        }), Action("Save bar mark", SaveEditor, true));

        static string Format(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
        static decimal ReadDecimal(TextBox field) => ReadDecimalValue(field.Text, field.Header?.ToString() ?? "the value");
        static decimal ReadDecimalValue(string text, string label) =>
            decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite |
                NumberStyles.AllowTrailingWhite, CultureInfo.CurrentCulture, out var value)
                ? value : throw new ArgumentException($"Enter a decimal value for {label}.");
    }

    private void EditSteelAllowance(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path || element.Reinforcement is not null) return;
        var page = Show("measured-elements", "Preliminary steel allowance", MeasuredElementBreadcrumbs());
        page.Children.Add(Label("Use a documented project allowance for early planning. The result stays in the measured element review."));
        var rate = AddText(page, "Allowance (kg/m³)", element.SteelAllowance?.KilogramsPerCubicMetre.ToString(CultureInfo.CurrentCulture) ?? "");
        var source = AddText(page, "Allowance source", element.SteelAllowance?.Source ?? "");
        hasPendingEdit = () => rate.Text != (element.SteelAllowance?.KilogramsPerCubicMetre.ToString(CultureInfo.CurrentCulture) ?? "")
            || source.Text != (element.SteelAllowance?.Source ?? "");
        SaveEditor = () =>
        {
            if (!decimal.TryParse(rate.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var value))
                throw new ArgumentException("Enter a positive allowance in kg/m³.");
            var updated = element with { SteelAllowance = new PreliminarySteelAllowance(value, source.Text.Trim()) };
            SaveReinforcement(owner, path, updated);
            ShowReinforcement(updated);
            ReportStatus("Preliminary allowance saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Back", async () =>
        {
            if (await CanLeave()) ShowReinforcement(element);
        }), Action("Save allowance", SaveEditor, true));
        if (element.SteelAllowance is not null)
            page.Children.Add(Action("Clear preliminary allowance", async () =>
            {
                var dialog = new ContentDialog { Title = "Clear the preliminary allowance?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Clear allowance", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
                var updated = element with { SteelAllowance = null };
                SaveReinforcement(owner, path, updated);
                ShowReinforcement(updated);
            }));
    }

    private void SaveReinforcement(Project owner, string path, MeasuredElement updated)
    {
        var profile = owner.Details.Profile;
        project = workbook.Save(path, owner with { Details = owner.Details with
            { Profile = profile with { MeasuredElements = profile.MeasuredElements!.Select(element =>
                element.Id == updated.Id ? updated : element).ToArray() } } });
    }
}
