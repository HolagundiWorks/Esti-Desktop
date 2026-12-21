using Esti.Domain;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record IsStandardRow(IsStandard Standard)
    {
        public string Label => $"{Standard.Number} · {Standard.Title}";
    }

    /// <summary>BIS standards that material specifications cite, with their grades and classes, and the detailing rules ESTI uses.</summary>
    private void ShowIsStandards()
    {
        var page = Show("is-standards", "IS standards");
        page.Children.Add(Label(IsMaterialStandards.Disclaimer));
        page.Children.Add(Label("Reinforcement detailing uses " + IsReinforcementDetailing.RuleSet + ". Open it from a member's Reinforcement schedule."));
        var fields = FormFields(page);
        var category = new ComboBox { Header = "Material group", ItemsSource = IsMaterialStandards.Categories.Prepend("All groups").ToArray(), SelectedIndex = 0, MinWidth = 220 };
        var search = AddText(fields, "Search number, title or class", "");
        fields.Children.Insert(0, category);
        var list = new ListView { DisplayMemberPath = nameof(IsStandardRow.Label), MaxHeight = 360, Header = "Standards" };
        AutomationProperties.SetName(list, "IS standards");
        var detail = Label("");
        var count = Label("");
        void Refresh()
        {
            var group = category.SelectedIndex <= 0 ? null : (string)category.SelectedItem;
            var found = IsMaterialStandards.Find(group, search.Text);
            list.ItemsSource = found.Select(item => new IsStandardRow(item)).ToArray();
            count.Text = $"{found.Count} standard{(found.Count == 1 ? "" : "s")}.";
            detail.Text = "";
        }
        list.SelectionChanged += (_, _) =>
            detail.Text = list.SelectedItem is IsStandardRow row ? $"{row.Standard.Number}\n{row.Standard.Title}\nGrades and classes: {row.Standard.Classes}\nGroup: {row.Standard.Category}" : "";
        category.SelectionChanged += (_, _) => Refresh();
        search.TextChanged += (_, _) => Refresh();
        page.Children.Add(count);
        page.Children.Add(list);
        page.Children.Add(detail);
        Refresh();
    }
}
