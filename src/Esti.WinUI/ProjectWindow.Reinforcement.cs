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
            var edit = Action("Edit selected bar mark", () =>
            {
                if (list.SelectedItem is BarQuantityRow row) EditReinforcementBar(element, row.Quantity.Bar);
                return Task.CompletedTask;
            });
            var remove = Action("Remove selected bar mark", async () =>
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
                page.Children.Add(Action("Import approved BBS CSV", () => ImportReinforcement(element)));
            }
            if (element.Reinforcement is null)
                page.Children.Add(Action("Preliminary steel allowance", () => { EditSteelAllowance(element); return Task.CompletedTask; }));
        }
        page.Children.Add(Action("Back to measured elements", () => { ShowMeasuredElements(); return Task.CompletedTask; }));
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
        page.Children.Add(preview);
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
            var schedule = await Task.Run(() => ApprovedReinforcementCsv.Read(file, approved, element.Reinforcement));
            if (!ReferenceEquals(Workspace.Content is ScrollViewer viewer ? viewer.Content : null, page) || approved != reference.Text)
                return;
            var updated = element with { Reinforcement = schedule };
            var quantities = ReinforcementTakeoff.Calculate(updated);
            preview.ItemsSource = quantities.Select(item => new BarQuantityRow(item)).ToArray();
            preview.DisplayMemberPath = nameof(BarQuantityRow.Label);
            total.Text = $"Scheduled steel: {quantities.Sum(item => item.TotalMassKg)} kg";
            pending = updated;
            commit.IsEnabled = true;
        }, true), commit, Action("Cancel", () => { ShowReinforcement(element); return Task.CompletedTask; })));
    }

    private void EditReinforcementBar(MeasuredElement element, ReinforcementBar? existing)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var current = element.Reinforcement;
        var page = Show("measured-elements", existing is null ? "Add bar mark" : "Edit bar mark", MeasuredElementBreadcrumbs());
        page.Children.Add(Label($"Enter values from the approved detailing for one member. ESTI multiplies the count across {element.Count} identical members."));
        var identity = WorkspaceSection("Bar identification");
        var detail = WorkspaceSection("Cutting length and mass");
        page.Children.Add(SectionLayout(identity, detail));
        var dimensions = FormFields(detail);
        var reference = AddText(identity, "Approved drawing or BBS revision", current?.ApprovedReference ?? "");
        reference.IsReadOnly = current is not null;
        var barFields = FormFields(identity);
        var mark = AddText(barFields, "Bar mark", existing?.Mark ?? "");
        var grade = AddText(barFields, "Steel grade", existing?.Grade ?? "");
        var shape = AddText(barFields, "Shape reference", existing?.ShapeReference ?? "");
        var diameter = AddText(barFields, "Diameter (mm)", Format(existing?.DiameterMillimetres));
        var length = AddText(dimensions, "Approved cutting length (m)", Format(existing?.CuttingLengthMetres));
        var adjustment = AddText(dimensions, "Approved signed length adjustment (m)", Format(existing?.ApprovedLengthAdjustmentMetres));
        var count = AddText(dimensions, "Bars per member", existing?.CountPerMember.ToString(CultureInfo.CurrentCulture) ?? "");
        var mass = AddText(dimensions, "Approved unit mass (kg/m)", Format(existing?.UnitMassKgPerMetre));
        var segments = AddText(detail, "Approved segments in metres (optional, separated by semicolons)",
            existing?.ApprovedSegmentsMetres is { } saved ? string.Join("; ", saved.Select(value => Format(value))) : "");
        var spacing = AddText(detail, "Approved spacing zones (optional, length@spacing in metres, separated by semicolons)",
            existing?.ApprovedSpacingZones is { } savedZones ? string.Join("; ", savedZones.Select(zone => $"{Format(zone.LengthMetres)}@{Format(zone.SpacingMetres)}")) : "");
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
        SetFormActions(Action("Back to reinforcement schedule", async () =>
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
        SetFormActions(Action("Back to reinforcement schedule", async () =>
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
