using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Esti.Infrastructure;

namespace Esti.Desktop;

internal sealed class OfficeWorkspace : WorkspaceView
{
    private static readonly string[] ContactFields = ["Name", "Contact person", "Email", "Phone", "Address", "Reference", "Registration"];
    private readonly OfficeDirectory directory;
    private readonly string section;
    private readonly StackPanel content = new() { MaxWidth = 680 };
    private bool editing;

    public OfficeWorkspace(OfficeDirectory directory, string section)
    {
        this.directory = directory;
        this.section = section;
        Title = section;
        Content = new ScrollViewer { Content = content, Padding = new Thickness(20) };
        ShowSummary();
    }

    private bool Company => section == "Company settings";
    private bool Clients => section == "Clients";
    private string Singular => Clients ? "client" : "contractor";
    private OfficeContact[] Contacts(OfficeProfile profile) => Clients ? profile.Clients : profile.Contractors;

    internal override bool CanLeave() => !editing || MessageBox.Show(Shell, "Discard unsaved changes?", "ESTI",
        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void ShowSummary()
    {
        editing = false;
        content.Children.Clear();
        if (!ReadOffice(out var profile)) return;
        if (Company)
        {
            var values = ContactValues(profile.Company);
            foreach (var index in new[] { 0, 2, 3, 4 }) AddField(ContactFields[index], values[index], readOnly: true);
            AddField("Preparing engineers", string.Join(Environment.NewLine, profile.Engineers), readOnly: true, multiline: true);
            AddButton("Edit company settings", () => ShowEditor(profile, -1), primary: true);
            return;
        }

        var contacts = Contacts(profile);
        var list = new ListBox { ItemsSource = contacts, DisplayMemberPath = nameof(OfficeContact.Name), MinHeight = 90 };
        System.Windows.Automation.AutomationProperties.SetName(list, section);
        content.Children.Add(list);
        var summary = new TextBlock { Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        content.Children.Add(summary);
        AddButton($"New {Singular}", () => ShowEditor(profile, -1), primary: true);
        var edit = AddButton($"Edit {Singular}", () => ShowEditor(profile, list.SelectedIndex));
        edit.IsEnabled = false;
        list.SelectionChanged += (_, _) =>
        {
            edit.IsEnabled = list.SelectedItem is OfficeContact;
            summary.Text = list.SelectedItem is OfficeContact contact
                ? string.Join(Environment.NewLine, ContactValues(contact).Where(value => value.Length > 0))
                : "";
        };
    }

    private void ShowEditor(OfficeProfile profile, int index)
    {
        editing = true;
        content.Children.Clear();
        var contacts = Contacts(profile);
        var record = Company ? profile.Company : index >= 0 ? contacts[index] : new OfficeContact("");
        var values = ContactValues(record);
        var fields = new TextBox?[values.Length];
        var visible = Company ? new[] { 0, 2, 3, 4 } : Clients ? new[] { 0, 1, 2, 3, 4, 5 } : [0, 1, 2, 3, 4, 5, 6];
        foreach (var position in visible) fields[position] = AddField(ContactFields[position], values[position]);
        var engineers = Company ? AddField("Preparing engineers (one name per line)",
            string.Join(Environment.NewLine, profile.Engineers), multiline: true) : null;
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        content.Children.Add(status);
        AddButton(Company ? "Save settings" : $"Save {Singular}", () =>
        {
            var saved = fields.Select((field, position) => field?.Text.Trim() ?? values[position]).ToArray();
            if (saved[0].Length == 0)
            {
                status.Text = "Enter a name.";
                fields[0]!.Focus();
                return;
            }
            // Keep fields added in later versions that this editor does not show.
            var updated = record with { Name = saved[0], Contact = saved[1], Email = saved[2], Phone = saved[3],
                Address = saved[4], Reference = saved[5], Registration = saved[6] };
            if (!ReadOffice(out var current)) return;
            if (Company)
            {
                if (current.Company != profile.Company || !current.Engineers.SequenceEqual(profile.Engineers))
                {
                    status.Text = "Company settings changed. Cancel and reopen the editor.";
                    return;
                }
                var names = engineers!.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                current = current with { Company = updated, Engineers = names };
            }
            else
            {
                var currentContacts = Contacts(current);
                var position = index < 0 ? -1 : Array.IndexOf(currentContacts, record);
                if (index >= 0 && position < 0 || currentContacts.Where((_, i) => i != position)
                    .Any(contact => contact.Name.Equals(updated.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    status.Text = "This record changed or the name already exists.";
                    return;
                }
                var entries = currentContacts.ToList();
                if (position < 0) entries.Add(updated);
                else entries[position] = updated;
                current = Clients ? current with { Clients = [.. entries] } : current with { Contractors = [.. entries] };
            }
            try { directory.Save(current); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                status.Text = ex.Message;
                return;
            }
            ShowSummary();
        }, primary: true);
        AddButton("Cancel", ShowSummary);
        fields[0]!.Focus();
    }

    private bool ReadOffice(out OfficeProfile profile)
    {
        try { profile = directory.Read(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            profile = OfficeProfile.Empty;
            content.Children.Add(new TextBlock { Text = "The office directory could not be read.", TextWrapping = TextWrapping.Wrap });
            return false;
        }
    }

    private TextBox AddField(string name, string value, bool readOnly = false, bool multiline = false)
    {
        var field = new TextBox { Text = value, IsReadOnly = readOnly, AcceptsReturn = multiline,
            MinLines = multiline ? 3 : 1, TextWrapping = TextWrapping.Wrap };
        content.Children.Add(new Label { Content = name, Target = field });
        content.Children.Add(field);
        return field;
    }

    private Button AddButton(string name, Action action, bool primary = false)
    {
        var button = new Button { Content = name, HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 6, 12, 6) };
        if (primary) button.SetResourceReference(StyleProperty, "PrimaryButton");
        button.Click += (_, _) => action();
        content.Children.Add(button);
        return button;
    }

    private static string[] ContactValues(OfficeContact contact) =>
        [contact.Name, contact.Contact ?? "", contact.Email ?? "", contact.Phone ?? "", contact.Address ?? "",
         contact.Reference ?? "", contact.Registration ?? ""];
}
