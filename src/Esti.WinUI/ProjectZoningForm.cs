using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Persists editable form values in their dependency order, before proposal calculation.</summary>
internal static class ProjectZoningForm
{
    internal static void Bind(ProjectZoningDraft? draft, Action<Func<ProjectZoningDraft>, Func<bool>, Action> bind,
        ComboBox? building, Action? refreshBuildingChoices, params (string Key, Control Field, bool Numeric)[] fields)
    {
        foreach (var (key, field, numeric) in fields)
        {
            if (draft?.Values.TryGetValue(key, out var value) != true) continue;
            if (ReferenceEquals(field, building)) refreshBuildingChoices?.Invoke();
            switch (field)
            {
                case TextBox text:
                    text.Text = numeric && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var quantity)
                        ? quantity.ToString(CultureInfo.CurrentCulture) : value;
                    break;
                case ComboBox choice:
                    if (choice.ItemsSource is System.Collections.IEnumerable options)
                        choice.SelectedItem = options.Cast<object>().FirstOrDefault(item => ChoiceKey(item) == value);
                    break;
                case CheckBox check:
                    check.IsChecked = value == "true";
                    break;
            }
        }

        string[] Snapshot() => fields.Select(item => Text(item.Field)).ToArray();
        var baseline = Snapshot();
        bind(Read, () => !baseline.SequenceEqual(Snapshot()), () => baseline = Snapshot());

        ProjectZoningDraft Read()
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, field, numeric) in fields)
            {
                var value = Text(field);
                if (string.IsNullOrWhiteSpace(value)) continue;
                if (numeric)
                {
                    if (!decimal.TryParse(value, NumberStyles.Number & ~NumberStyles.AllowThousands,
                            CultureInfo.CurrentCulture, out var quantity) || quantity < 0)
                        throw new ArgumentException($"Enter a valid value for {((TextBox)field).Header}.");
                    value = quantity.ToString(CultureInfo.InvariantCulture);
                }
                values.Add(key, value);
            }
            return new(values);
        }
    }

    private static string Text(Control field) => field switch
    {
        TextBox text => text.Text,
        ComboBox choice => ChoiceKey(choice.SelectedItem),
        CheckBox check => check.IsChecked == true ? "true" : "false",
        _ => throw new ArgumentException("Unsupported zoning input.", nameof(field))
    };

    private static string ChoiceKey(object? item) => item switch
    {
        HampiBuilding use => use.Name,
        HospetSide side => side.ToString(),
        string text => text,
        _ => ""
    };
}
