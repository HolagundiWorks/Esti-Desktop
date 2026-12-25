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

    /// <summary>BIS standards that material specifications cite, with their grades and classes, and the detailing rules ARTO uses.</summary>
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
        AsTable(list, Column<IsStandardRow>("Number", 2, item => item.Standard.Number), Column<IsStandardRow>("Title", 6, item => item.Standard.Title), Column<IsStandardRow>("Group", 2, item => item.Standard.Category));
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
        var adoption = new StackPanel { Spacing = WorkspaceSpacing.Related };
        page.Children.Add(adoption);
        page.Children.Add(count);
        page.Children.Add(list);
        page.Children.Add(detail);
        if (project is { } owner && projectPath is { } path)
        {
            var adopted = Label("");
            void ShowAdopted() => adopted.Text = (owner.Details.Profile.AdoptedStandards ?? []).Count == 0
                ? "No standards adopted for this project."
                : "Adopted by this project: " + string.Join("; ", owner.Details.Profile.AdoptedStandards!);
            void Change(Func<IReadOnlyList<string>, IReadOnlyList<string>> update)
            {
                var profile = owner.Details.Profile;
                var next = update(profile.AdoptedStandards ?? []);
                project = owner = workbook.Save(path, owner with { Details = owner.Details with
                    { Profile = profile with { AdoptedStandards = next.Count == 0 ? null : next } } });
                ShowAdopted();
            }
            var adopt = Action("Adopt for this project", () =>
            {
                if (list.SelectedItem is not IsStandardRow row) throw new ArgumentException("Select a standard first.");
                Change(current => current.Contains(row.Standard.Number) ? current : [.. current, row.Standard.Number]);
                ReportStatus($"{row.Standard.Number} adopted. It appears on the cover of estimate reports.");
                return Task.CompletedTask;
            }, true);
            var release = Action("Remove from this project", () =>
            {
                if (list.SelectedItem is not IsStandardRow row) throw new ArgumentException("Select a standard first.");
                Change(current => current.Where(number => number != row.Standard.Number).ToArray());
                ReportStatus($"{row.Standard.Number} removed.");
                return Task.CompletedTask;
            });
            adopt.IsEnabled = release.IsEnabled = false;
            list.SelectionChanged += (_, _) => adopt.IsEnabled = release.IsEnabled = !readOnly && list.SelectedItem is IsStandardRow;
            ShowAdopted();
            adoption.Children.Add(adopted);
            adoption.Children.Add(Actions(adopt, release));
        }
        Refresh();
    }
}
