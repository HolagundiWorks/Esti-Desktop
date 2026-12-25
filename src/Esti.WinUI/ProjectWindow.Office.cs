using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    [Flags]
    private enum OfficeKind { Company = 1, Client = 2, Contractor = 4, All = Company | Client | Contractor }

    private enum FieldInput { Text, Upper, Multiline, Date }

    private sealed record ContactField(string Label, OfficeKind Kinds, Func<OfficeContact, string> Get,
        Func<OfficeContact, string, OfficeContact> Set, FieldInput Input = FieldInput.Text);

    private static readonly ContactField[] ContactFields =
    [
        new("Name", OfficeKind.All, item => item.Name, (item, value) => item with { Name = value }),
        new("Legal name", OfficeKind.Company, item => item.LegalName, (item, value) => item with { LegalName = value }),
        new("Branch or office", OfficeKind.Company, item => item.Branch, (item, value) => item with { Branch = value }),
        new("Contact person", OfficeKind.All, item => item.Contact ?? "", (item, value) => item with { Contact = value }),
        new("Designation", OfficeKind.Company | OfficeKind.Contractor, item => item.Designation, (item, value) => item with { Designation = value }),
        new("Email", OfficeKind.All, item => item.Email ?? "", (item, value) => item with { Email = value }),
        new("Phone", OfficeKind.All, item => item.Phone ?? "", (item, value) => item with { Phone = value }),
        new("Address", OfficeKind.All, item => item.Address ?? "", (item, value) => item with { Address = value }, FieldInput.Multiline),
        new("Website", OfficeKind.Company, item => item.Website, (item, value) => item with { Website = value }),
        new("GSTIN", OfficeKind.Company | OfficeKind.Contractor, item => item.Gstin, (item, value) => item with { Gstin = value }, FieldInput.Upper),
        new("PAN", OfficeKind.Company | OfficeKind.Contractor, item => item.Pan, (item, value) => item with { Pan = value }, FieldInput.Upper),
        new("Reference", OfficeKind.Client | OfficeKind.Contractor, item => item.Reference ?? "", (item, value) => item with { Reference = value }),
        new("Registration number", OfficeKind.All, item => item.Registration ?? "", (item, value) => item with { Registration = value }),
        new("Registration class or category", OfficeKind.Contractor, item => item.RegistrationClass, (item, value) => item with { RegistrationClass = value }),
        new("Registered with", OfficeKind.Contractor, item => item.RegisteredWith, (item, value) => item with { RegisteredWith = value }),
        new("Registration valid until", OfficeKind.Contractor, item => item.RegistrationValidUntil,
            (item, value) => item with { RegistrationValidUntil = value }, FieldInput.Date),
    ];

    private static OfficeKind KindOf(string section) => section switch
    {
        "Company settings" => OfficeKind.Company, "Clients" => OfficeKind.Client, _ => OfficeKind.Contractor
    };

    private static IEnumerable<ContactField> FieldsFor(OfficeKind kind) => ContactFields.Where(field => field.Kinds.HasFlag(kind));

    private static string ContactSection(ContactField field) => field.Label switch
    {
        "Name" or "Legal name" or "Branch or office" or "Reference" => "Identity",
        "Contact person" or "Designation" or "Email" or "Phone" or "Address" or "Website" => "Contact details",
        _ => "Tax and registration"
    };

    private static bool HasLogo(OfficeKind kind) => kind is OfficeKind.Company or OfficeKind.Contractor;

    private void ShowOffice(string section, OfficeContact? selected = null)
    {
        var profile = office.Read();
        var page = Show(section, section == CompanySection ? "Company profile" : section);
        var kind = KindOf(section);
        if (kind == OfficeKind.Company)
        {
            page.Children.Add(Action(IsBuilder ? "Edit company profile" : "Edit company settings", () =>
            {
                EditOffice(section, profile, profile.Company);
                return Task.CompletedTask;
            }, true));
            ShowContactSummary(page, profile.Company, kind);
            page.Children.Add(SigningSummary());
            ShowEngineers(page, profile);
            return;
        }
        var singular = kind == OfficeKind.Client ? "client" : "contractor";
        var entries = kind == OfficeKind.Client ? profile.Clients : profile.Contractors;
        var list = new ListView { ItemsSource = entries,
            DisplayMemberPath = nameof(OfficeContact.DisplayLabel), MaxHeight = 230, SelectedItem = selected };
        AsTable(list, Column<OfficeContact>("Number", 1, item => item.Number), Column<OfficeContact>("Name", 3, item => item.Name));
        AutomationProperties.SetName(list, section);
        var edit = Action($"Edit {singular}", () =>
        {
            if (list.SelectedItem is OfficeContact contact) EditOffice(section, profile, contact);
            return Task.CompletedTask;
        });
        // Clients and contractors are registered in Esti Admin; the other apps show them.
        if (IsAdmin)
            page.Children.Add(new ActionRow { HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Right, Children = { Action($"New {singular}", () =>
            {
                EditOffice(section, profile, null);
                return Task.CompletedTask;
            }, true) } });
        if (entries.Length == 0)
        {
            page.Children.Add(EmptyState("user", IsAdmin ? $"No {section.ToLowerInvariant()} yet. Select New {singular} to add one."
                : $"No {section.ToLowerInvariant()} yet. Add them in Esti Admin."));
            return;
        }
        var directory = WorkspaceSection($"{section} directory");
        directory.Children.Add(list);
        var details = WorkspaceSection($"Selected {singular}");
        var summary = new StackPanel { Spacing = WorkspaceSpacing.Related };
        details.Children.Add(summary);
        page.Children.Add(Compose(WorkspaceComposition.ListDetail, directory, details));
        void Refresh()
        {
            summary.Children.Clear();
            edit.IsEnabled = list.SelectedItem is OfficeContact;
            if (list.SelectedItem is OfficeContact contact)
            {
                if (IsAdmin) summary.Children.Add(edit);
                if (!string.IsNullOrWhiteSpace(contact.Number)) summary.Children.Add(SummaryRow("Record number", contact.Number));
                // Contractor rates belong to estimating, not to registration.
                if (kind == OfficeKind.Contractor && !IsAdmin) summary.Children.Add(ContractorRateSection(contact));
                ShowContactSummary(summary, contact, kind);
            }
            else summary.Children.Add(Label($"Select a {singular} to see details."));
        }
        list.SelectionChanged += (_, _) => Refresh();
        Refresh();
    }

    private void ShowContactSummary(StackPanel target, OfficeContact contact, OfficeKind kind)
    {
        if (HasLogo(kind))
        {
            var logo = LogoImage(contact.Logo);
            target.Children.Add(logo is null ? SummaryRow("Logo", "—") : new StackPanel { Spacing = 4, Children = { SummaryLabel("Logo"), logo } });
        }
        var sections = FieldsFor(kind).GroupBy(ContactSection).Select(group =>
        {
            var section = WorkspaceSection(group.Key);
            var fields = FormFields(section);
            foreach (var field in group)
                fields.Children.Add(SummaryRow(field.Label, field.Input == FieldInput.Date ? FormatDate(field.Get(contact)) : field.Get(contact)));
            return section;
        }).ToArray();
        target.Children.Add(Compose(WorkspaceComposition.FullWidth, sections));
    }

    private Border SummaryRow(string label, string value)
    {
        var name = SummaryLabel(label);
        var text = Label(string.IsNullOrWhiteSpace(value) ? "—" : value);
        var row = new WorkspaceGrid(WorkspaceComposition.ListDetail, WorkspaceSpacing.Micro) { Children = { name, text } };
        return new Border { Child = row, Padding = new Thickness(0, 0, 0, WorkspaceSpacing.Related),
            Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["StructuredRow"] };
    }

    private TextBlock SummaryLabel(string label)
    {
        var text = Label(label);
        text.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        return text;
    }

    private static string FormatDate(string iso) =>
        DateOnly.TryParseExact(iso, OfficeContact.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : iso;

    private Image? LogoImage(string? name)
    {
        var file = office.LogoPath(name);
        if (file is null) return null;
        var image = new Image { Source = new BitmapImage(new Uri(file)), MaxHeight = 96, MaxWidth = 240,
            HorizontalAlignment = HorizontalAlignment.Left, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
        AutomationProperties.SetName(image, "Logo");
        return image;
    }

    private void EditOffice(string section, OfficeProfile snapshot, OfficeContact? record)
    {
        var kind = KindOf(section);
        var company = kind == OfficeKind.Company;
        var singular = kind == OfficeKind.Client ? "client" : "contractor";
        var page = Show(section, company ? "Edit company settings" : record is null ? $"New {singular}" : $"Edit {singular}",
            [new(section, () => ShowOffice(section, record))]);
        var existing = record ?? new OfficeContact("");
        var logo = existing.Logo;
        var sections = FieldsFor(kind).GroupBy(ContactSection).ToArray();
        var panels = sections.ToDictionary(group => group.Key, group => WorkspaceSection(group.Key));
        if (HasLogo(kind))
        {
            var branding = WorkspaceSection("Logo");
            AddLogoPicker(branding, () => logo, value => logo = value);
            page.Children.Add(Compose(WorkspaceComposition.EditorInspector, panels[sections[0].Key], branding));
        }
        page.Children.Add(Compose(WorkspaceComposition.FullWidth, sections.Skip(HasLogo(kind) ? 1 : 0)
            .Select(group => panels[group.Key]).ToArray()));
        var readers = new List<Func<OfficeContact, OfficeContact>>();
        TextBox? nameBox = null;
        foreach (var group in sections)
        {
            var fields = FormFields(panels[group.Key], WorkspaceComposition.Collection);
            foreach (var field in group)
            {
                var label = field.Label == "Name" ? (company ? "Display name (required)" : "Name (required)") : field.Label;
                if (field.Input == FieldInput.Date)
                {
                    var picker = new CalendarDatePicker { Header = label, PlaceholderText = "No date", HorizontalAlignment = HorizontalAlignment.Stretch };
                    if (DateOnly.TryParseExact(field.Get(existing), OfficeContact.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        picker.Date = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue));
                    fields.Children.Add(picker);
                    readers.Add(item => field.Set(item, picker.Date is { } chosen
                        ? DateOnly.FromDateTime(chosen.Date).ToString(OfficeContact.DateFormat, CultureInfo.InvariantCulture) : ""));
                    continue;
                }
                var box = AddText(fields, label, field.Get(existing));
                if (field.Input == FieldInput.Upper) box.CharacterCasing = CharacterCasing.Upper;
                if (field.Input == FieldInput.Multiline) { box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.MinHeight = 64; }
                nameBox ??= box;
                readers.Add(item => field.Set(item, box.Text.Trim()));
            }
        }
        AutomationProperties.SetIsRequiredForForm(nameBox!, true);
        FocusWhenLoaded(nameBox!);
        OfficeContact Read() => readers.Aggregate(existing with { Logo = logo }, (item, read) => read(item));
        hasPendingEdit = () => Read() != existing;
        SaveEditor = () =>
        {
            if (!CheckRequiredName(nameBox!, "Enter a name.")) return Task.CompletedTask;
            var updated = Read().Validated();
            var entity = kind == OfficeKind.Client ? NumberedEntity.Client : NumberedEntity.Contractor;
            RequireRole(UserRole.Manager, "change company records");
            office.Update(current =>
            {
                if (company)
                {
                    if (current.Company != snapshot.Company)
                        throw new InvalidOperationException("The company profile changed. Reopen the editor.");
                    return current with { Company = updated };
                }
                var clients = kind == OfficeKind.Client;
                var entries = (clients ? current.Clients : current.Contractors).ToList();
                var index = record is null ? -1 : entries.IndexOf(record);
                if ((record is not null && index < 0) || entries.Where((_, position) => position != index)
                    .Any(item => item.Name.Equals(updated.Name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("This record changed or the name already exists.");
                if (index < 0)
                {
                    updated = updated with { Id = Guid.NewGuid().ToString("D"),
                        Number = numbering.Reserve(entity, DateOnly.FromDateTime(DateTime.Now)) };
                    entries.Add(updated);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(updated.Id)) updated = updated with { Id = Guid.NewGuid().ToString("D") };
                    entries[index] = updated;
                }
                return clients ? current with { Clients = [.. entries] } : current with { Contractors = [.. entries] };
            });
            if (!company && record is null) RecordCommittedNumber(entity, updated.Number, updated.Id);
            ShowOffice(section, updated);
            Status.Text = "Saved.";
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", () =>
        {
            ShowOffice(section);
            return Task.CompletedTask;
        }), Action(company ? "Save settings" : $"Save {singular}", SaveEditor, true));
    }

    private const string CompanySection = "Company settings";

    private void ShowEngineers(StackPanel page, OfficeProfile profile)
    {
        var engineers = profile.EngineerDetails();
        var heading = SectionHeading("Engineers");
        page.Children.Add(heading);
        page.Children.Add(Label("Engineers listed here can be chosen as Prepared by and Checked by in a project."));
        var list = new ListView { ItemsSource = engineers, DisplayMemberPath = nameof(OfficeEngineer.Name), MaxHeight = 230 };
        AsTable(list, Column<OfficeEngineer>("Name", 2, item => item.Name), Column<OfficeEngineer>("Designation", 2, item => item.Designation), Column<OfficeEngineer>("Discipline", 2, item => item.Discipline));
        AutomationProperties.SetLabeledBy(list, heading);
        var summary = new StackPanel { Spacing = 8 };
        var edit = Action("Edit engineer", () =>
        {
            if (list.SelectedItem is OfficeEngineer engineer) EditEngineer(profile, engineer);
            return Task.CompletedTask;
        });
        var remove = Action("Remove engineer", async () =>
        {
            if (list.SelectedItem is not OfficeEngineer engineer) return;
            var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = $"Remove {engineer.Name} from the company profile?",
                Content = "Projects keep the details they already saved.", PrimaryButtonText = "Remove", CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
            var current = office.Read();
            if (!current.EngineerDetails().SequenceEqual(engineers))
                throw new InvalidOperationException("The engineer list changed. Reopen the company profile.");
            RequireRole(UserRole.Manager, "change company records");
            office.Save(current.WithEngineers(engineers.Where(item => item != engineer)));
            ShowOffice(CompanySection);
            Status.Text = $"Removed {engineer.Name}.";
        });
        page.Children.Add(Actions(Action("New engineer", () =>
        {
            EditEngineer(profile, null);
            return Task.CompletedTask;
        })));
        page.Children.Add(engineers.Count == 0 ? EmptyState("user", "No engineers yet. Select New engineer to add one.") : list);
        if (engineers.Count > 0) page.Children.Add(Actions(edit, remove));
        page.Children.Add(summary);
        void Refresh()
        {
            summary.Children.Clear();
            edit.IsEnabled = remove.IsEnabled = list.SelectedItem is OfficeEngineer;
            if (list.SelectedItem is not OfficeEngineer engineer) return;
            foreach (var (key, value) in EngineerRows(engineer.Snapshot())) summary.Children.Add(SummaryRow(key, value));
        }
        list.SelectionChanged += (_, _) => Refresh();
        Refresh();
    }

    private static (string Key, string Value)[] EngineerRows(ProjectPerson person) =>
        [("Designation", person.Designation), ("Discipline", person.Discipline),
         ("Registration number", person.Registration), ("Credentials", person.Credentials)];

    private void EditEngineer(OfficeProfile snapshot, OfficeEngineer? record)
    {
        var page = Show(CompanySection, record is null ? "New engineer" : "Edit engineer",
            [new(CompanySection, () => ShowOffice(CompanySection))]);
        var existing = record ?? new OfficeEngineer("");
        var identity = WorkspaceSection("Engineer details");
        var qualifications = WorkspaceSection("Registration and credentials");
        page.Children.Add(SectionLayout(identity, qualifications));
        var name = AddText(identity, "Name (required)", existing.Name);
        AutomationProperties.SetIsRequiredForForm(name, true);
        var designation = AddText(identity, "Designation", existing.Designation);
        var discipline = AddText(identity, "Discipline", existing.Discipline);
        var registration = AddText(qualifications, "Registration number", existing.Registration);
        var credentials = AddText(qualifications, "Credentials", existing.Credentials);
        FocusWhenLoaded(name);
        OfficeEngineer Read() => new(name.Text.Trim(), designation.Text.Trim(), discipline.Text.Trim(),
            registration.Text.Trim(), credentials.Text.Trim());
        hasPendingEdit = () => Read() != existing;
        SaveEditor = () =>
        {
            if (!CheckRequiredName(name, "Enter the engineer's name.")) return Task.CompletedTask;
            var updated = Read().Validated();
            var current = office.Read();
            var list = current.EngineerDetails().ToList();
            if (!list.SequenceEqual(snapshot.EngineerDetails()))
                throw new InvalidOperationException("The engineer list changed. Reopen the company profile.");
            var index = record is null ? -1 : list.IndexOf(record);
            if (index < 0) list.Add(updated);
            else list[index] = updated;
            RequireRole(UserRole.Manager, "change company records");
            office.Save(current.WithEngineers(list));
            ShowOffice(CompanySection);
            Status.Text = $"Saved {updated.Name}.";
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", async () =>
        {
            if (await CanLeave()) ShowOffice(CompanySection);
        }), Action("Save engineer", SaveEditor, true));
    }

    private void AddLogoPicker(StackPanel page, Func<string> current, Action<string> update)
    {
        var preview = new ContentControl();
        var remove = new Button { Content = "Remove logo", MinHeight = 32 };
        CarbonButtons.Ghost(remove, danger: true);
        CarbonActionIcons.SetLabel(remove, "Remove logo");
        remove.Click += (_, _) => { update(""); Refresh(); };
        var choose = Action("Choose logo…", async () =>
        {
            var file = await PickOpen(".png", ".jpg", ".jpeg");
            if (file is null) return;
            update(office.ImportLogo(file));
            Refresh();
        });
        page.Children.Add(new StackPanel { Spacing = 8, Children = { SummaryLabel("Logo (PNG or JPEG, up to 2 MB)"), preview, Actions(choose, remove) } });
        Refresh();

        void Refresh()
        {
            var image = LogoImage(current());
            preview.Content = image ?? (object)Label("No logo.");
            remove.IsEnabled = image is not null;
        }
    }
}
