using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private readonly List<(MenuFlyoutItem Item, Func<bool> Enabled)> menuStates = [];

    private void BuildMenus()
    {
        var file = new MenuBarItem { Title = "File" };
        file.Items.Add(Entry("New project", "Ctrl+N", () => NewProject(this, new RoutedEventArgs())));
        file.Items.Add(Entry("Open project…", "Ctrl+O", () => OpenProject(this, new RoutedEventArgs())));
        file.Items.Add(Entry("Open project read-only…", null, () => OpenReadOnly(this, new RoutedEventArgs())));
        file.Items.Add(new MenuFlyoutSeparator());
        file.Items.Add(Entry("Save", "Ctrl+S", () => SaveProject(this, new RoutedEventArgs()), () => SaveEditor is not null));
        file.Items.Add(Entry("Duplicate project…", "Ctrl+Shift+S", () => DuplicateProject(this, new RoutedEventArgs()),
            () => HasWorkbook && !readOnly));
        file.Items.Add(Entry("Close project", "Ctrl+W", () => CloseProject(this, new RoutedEventArgs()),
            () => HasWorkbook || SaveEditor is not null));
        file.Items.Add(new MenuFlyoutSeparator());
        file.Items.Add(Entry("Projects list", null, () => Go("projects")));
        file.Items.Add(Entry("Settings", "Ctrl+,", () => Go("settings")));
        file.Items.Add(new MenuFlyoutSeparator());
        file.Items.Add(Entry("Exit", "Alt+F4", Close));

        var projectMenu = new MenuBarItem { Title = "Project" };
        foreach (var (title, section) in new[]
        {
            ("Dashboard", "dashboard"), ("Project details", "details"), ("Project zoning", "project-zoning"),
            ("Building and levels", "levels"), ("Scope of work", "elements"), ("Level specifications", "level-specifications"),
            ("Measured elements", "measured-elements"), ("Room finishes", "room-finishes"),
            ("Estimates", "estimates"), ("Agreement schedule", "agreement"), ("RA bills", "billing")
        })
        {
            if (section is "elements" or "estimates" or "agreement") projectMenu.Items.Add(new MenuFlyoutSeparator());
            projectMenu.Items.Add(Entry(title, null, () => Go(section), () => HasWorkbook));
        }

        var officeMenu = new MenuBarItem { Title = "Office" };
        officeMenu.Items.Add(Entry("Company settings", null, () => Go("Company settings")));
        officeMenu.Items.Add(Entry("Clients", null, () => Go("Clients")));
        officeMenu.Items.Add(Entry("Contractors", null, () => Go("Contractors")));

        var reference = new MenuBarItem { Title = "Reference" };
        reference.Items.Add(Entry("Zoning", null, () => Go("zoning")));
        reference.Items.Add(Entry("Branded materials", null, () => Go("materials")));
        reference.Items.Add(Entry("Branded works", null, () => Go("branded-works")));
        reference.Items.Add(Entry("Resource library", null, () => Go("library")));
        reference.Items.Add(Entry("IS standards", null, () => Go("is-standards")));
        reference.Items.Add(new MenuFlyoutSeparator());
        var rateCard = new MenuFlyoutSubItem { Text = "RateCard" };
        foreach (var (title, category) in new[] { ("Materials", "Materials"), ("Work items", "Works"), ("Notes", "Notes"),
            ("Labour", "Labour"), ("Hire charges", "Hire charges") })
            rateCard.Items.Add(Entry(title, null, () => Go($"rates:{category}")));
        reference.Items.Add(rateCard);

        var help = new MenuBarItem { Title = "Help" };
        help.Items.Add(Entry("How to use ESTI (quick start)", "F1", () => OpenHelp("Quick start")));
        help.Items.Add(Entry("User manual", null, () => OpenHelp("User manual")));
        help.Items.Add(Entry("Keyboard shortcuts", null, () => OpenHelp("Keyboard shortcuts")));
        help.Items.Add(new MenuFlyoutSeparator());
        var more = new MenuFlyoutSubItem { Text = "More help topics" };
        foreach (var topic in new[] { "Install and migrate", "Backup and recovery", "Troubleshooting", "What's new", "Privacy" })
            more.Items.Add(Entry(topic, null, () => OpenHelp(topic)));
        help.Items.Add(more);
        help.Items.Add(new MenuFlyoutSeparator());
        help.Items.Add(Entry("Support and about", null, () => Go("support")));

        var settingsKey = new KeyboardAccelerator { Key = (Windows.System.VirtualKey)188, Modifiers = Windows.System.VirtualKeyModifiers.Control };
        settingsKey.Invoked += (_, args) => { if (dialogOpen) return; args.Handled = true; Go("settings"); };
        ShellRoot.KeyboardAccelerators.Add(settingsKey);

        foreach (var menu in new[] { file, projectMenu, officeMenu, reference, help }) ShellMenu.Items.Add(menu);
        RefreshMenus();
    }

    private MenuFlyoutItem Entry(string text, string? shortcut, Action run, Func<bool>? enabled = null)
    {
        var item = new MenuFlyoutItem { Text = text };
        if (shortcut is not null) item.KeyboardAcceleratorTextOverride = shortcut;
        item.Click += (_, _) => { if (!dialogOpen) run(); };
        if (enabled is not null) menuStates.Add((item, enabled));
        return item;
    }

    private void RefreshMenus()
    {
        foreach (var (item, enabled) in menuStates) item.IsEnabled = enabled();
    }

    private async void Go(string section) => await NavigateToSection(section);

    private async void OpenHelp(string topic) => await Run(async () =>
    {
        if (await CanLeave()) ShowSupport(topic);
    });
}
