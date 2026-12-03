using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record ElementSpecChoice(ElementSpecificationSelection? Selection, string Label);

    private void ShowElementSpecification(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var types = profile.MeasuredElementTypes ?? [];
        var type = types.FirstOrDefault(item => item.Id == element.TypeId);
        var page = Show("measured-elements", $"{element.Name} · Element specification", MeasuredElementBreadcrumbs());
        var template = MeasurementTemplate.Find(element.Kind switch
        {
            MeasuredElementKind.FabricatedMember => "weight",
            MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel or MeasuredElementKind.StairTreads
                or MeasuredElementKind.StairRisers => "area",
            _ => "volume"
        });
        var family = profile.ElementSetup?.Families.FirstOrDefault(item => item.FamilyId == element.FamilyId);
        var available = (profile.Specifications ?? []).Where(item => MeasurementCalculator.Compatible(item.Unit, template) &&
                (family?.AllowsSpecification(item.SourceId) ?? true))
            .Select(item => new ElementSpecChoice(new(item.SourceId), $"{item.Code} · {item.Specification}"))
            .Prepend(new ElementSpecChoice(new(null), "Clear specification at this scope"))
            .Prepend(new ElementSpecChoice(null, "Inherit parent specification")).ToArray();
        page.Children.Add(Label(type is null ? "The instance inherits from its level, building or project."
            : $"A change to type {type.Name} applies to linked instances that inherit the type."));
        var typePicker = type is null ? null : Picker("Type specification", type.SpecificationOverride);
        var instancePicker = Picker("Instance specification", element.SpecificationOverride);
        hasPendingEdit = () => Read(instancePicker) != element.SpecificationOverride ||
            (typePicker is not null && Read(typePicker) != type?.SpecificationOverride);
        SaveEditor = () =>
        {
            var updated = element with { SpecificationOverride = Read(instancePicker) };
            var updatedTypes = type is null || typePicker is null ? profile.MeasuredElementTypes :
                types.Select(item => item.Id == type.Id ? item with { SpecificationOverride = Read(typePicker) } : item).ToArray();
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                { MeasuredElements = profile.MeasuredElements!.Select(item => item.Id == element.Id ? updated : item).ToArray(),
                    MeasuredElementTypes = updatedTypes } } });
            ShowMeasuredElements();
            ReportStatus("Element specifications saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Actions(Action("Save element specifications", SaveEditor, true), Action("Back to measured elements", async () =>
        {
            if (await CanLeave()) ShowMeasuredElements();
        })));

        ComboBox Picker(string header, ElementSpecificationSelection? selection)
        {
            var selected = available.FirstOrDefault(item => item.Selection == selection);
            if (selected is null)
            {
                var saved = profile.Specifications?.FirstOrDefault(item => item.SourceId == selection?.SourceId);
                selected = new ElementSpecChoice(selection, saved is null ? "Saved specification unavailable"
                    : $"{saved.Code} · {saved.Specification} (saved selection)");
            }
            var picker = new ComboBox { Header = header, DisplayMemberPath = nameof(ElementSpecChoice.Label),
                ItemsSource = available.Contains(selected) ? available : available.Append(selected).ToArray(), SelectedItem = selected };
            page.Children.Add(picker);
            return picker;
        }

        static ElementSpecificationSelection? Read(ComboBox picker) => (picker.SelectedItem as ElementSpecChoice)?.Selection;
    }
}
