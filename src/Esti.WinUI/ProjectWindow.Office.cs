using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static readonly string[] ContactFields = ["Name", "Contact person", "Email", "Phone", "Address", "Reference", "Registration"];

    private static string[] ContactValues(OfficeContact item) =>
        [item.Name, item.Contact ?? "", item.Email ?? "", item.Phone ?? "", item.Address ?? "", item.Reference ?? "", item.Registration ?? ""];

    private void ShowOffice(string section, OfficeContact? selected = null)
    {
        var profile = office.Read();
        var page = Show(section, section);
        var company = section == "Company settings";
        var clients = section == "Clients";
        if (company)
        {
            ShowContactSummary(page, profile.Company, [0, 2, 3, 4]);
            page.Children.Add(Label("Preparing engineers"));
            page.Children.Add(Label(profile.Engineers.Length == 0 ? "—" : string.Join(Environment.NewLine, profile.Engineers)));
            page.Children.Add(Action("Edit company settings", () =>
            {
                EditOffice(section, profile, profile.Company);
                return Task.CompletedTask;
            }, true));
            return;
        }
        var singular = clients ? "client" : "contractor";
        var entries = clients ? profile.Clients : profile.Contractors;
        var list = new ListView { ItemsSource = entries,
            DisplayMemberPath = nameof(OfficeContact.Name), MaxHeight = 230, SelectedItem = selected };
        AutomationProperties.SetName(list, section);
        page.Children.Add(entries.Length == 0 ? Label($"No {section.ToLowerInvariant()} yet. Select New {singular} to add one.") : list);
        var summary = new StackPanel { Spacing = 8 };
        page.Children.Add(summary);
        var edit = Action($"Edit {singular}", () =>
        {
            if (list.SelectedItem is OfficeContact contact) EditOffice(section, profile, contact);
            return Task.CompletedTask;
        });
        void Refresh()
        {
            summary.Children.Clear();
            edit.IsEnabled = list.SelectedItem is OfficeContact;
            if (list.SelectedItem is OfficeContact contact)
                ShowContactSummary(summary, contact, clients ? [0, 1, 2, 3, 4, 5] : [0, 1, 2, 3, 4, 5, 6]);
        }
        list.SelectionChanged += (_, _) => Refresh();
        page.Children.Add(Actions(Action($"New {singular}", () =>
        {
            EditOffice(section, profile, null);
            return Task.CompletedTask;
        }, true), edit));
        Refresh();
    }

    private static void ShowContactSummary(StackPanel target, OfficeContact contact, int[] indices)
    {
        var values = ContactValues(contact);
        foreach (var index in indices)
            target.Children.Add(Label($"{ContactFields[index]}  {(!string.IsNullOrWhiteSpace(values[index]) ? values[index] : "—")}"));
    }

    private void EditOffice(string section, OfficeProfile snapshot, OfficeContact? record)
    {
        var company = section == "Company settings";
        var clients = section == "Clients";
        var singular = clients ? "client" : "contractor";
        var page = Show(section, company ? "Edit company settings" : record is null ? $"New {singular}" : $"Edit {singular}",
            [new(section, () => ShowOffice(section, record))]);
        var existing = record ?? new OfficeContact("");
        var values = ContactValues(existing);
        var indices = company ? new[] { 0, 2, 3, 4 } : clients ? new[] { 0, 1, 2, 3, 4, 5 } : [0, 1, 2, 3, 4, 5, 6];
        var fields = indices.ToDictionary(index => index, index => AddText(page, index == 0 ? "Name (required)" : ContactFields[index], values[index]));
        AutomationProperties.SetIsRequiredForForm(fields[0], true);
        FocusWhenLoaded(fields[0]);
        var engineers = company ? AddText(page, "Preparing engineers (one name per line)", string.Join(Environment.NewLine, snapshot.Engineers)) : null;
        if (engineers is not null) { engineers.AcceptsReturn = true; engineers.MinHeight = 92; }
        string[] ReadValues() => values.Select((value, index) => fields.TryGetValue(index, out var field) ? field.Text.Trim() : value).ToArray();
        string[] EngineerNames() => engineers?.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
        hasPendingEdit = () => !ReadValues().SequenceEqual(values) || (company && !EngineerNames().SequenceEqual(snapshot.Engineers));
        page.Children.Add(Actions(Action(company ? "Save settings" : $"Save {singular}", () =>
        {
            if (!CheckRequiredName(fields[0], "Enter a name.")) return Task.CompletedTask;
            var input = ReadValues();
            var updated = new OfficeContact(input[0], input[1], input[2], input[3], input[4], input[5], input[6]);
            var current = office.Read();
            if (company)
            {
                if (current.Company != snapshot.Company || !current.Engineers.SequenceEqual(snapshot.Engineers))
                    throw new InvalidOperationException("Company settings changed. Reopen the editor.");
                current = current with { Company = updated, Engineers = EngineerNames() };
            }
            else
            {
                var entries = (clients ? current.Clients : current.Contractors).ToList();
                var index = record is null ? -1 : entries.IndexOf(record);
                if ((record is not null && index < 0) || entries.Where((_, position) => position != index)
                    .Any(item => item.Name.Equals(updated.Name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("This record changed or the name already exists.");
                if (index < 0) entries.Add(updated);
                else entries[index] = updated;
                current = clients ? current with { Clients = [.. entries] } : current with { Contractors = [.. entries] };
            }
            office.Save(current);
            ShowOffice(section, updated);
            Status.Text = "Saved.";
            return Task.CompletedTask;
        }, true), Action("Cancel", () =>
        {
            ShowOffice(section);
            return Task.CompletedTask;
        })));
    }
}
