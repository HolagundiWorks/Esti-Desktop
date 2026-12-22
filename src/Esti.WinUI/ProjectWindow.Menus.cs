using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Esti.WinUI;

/// <summary>The shell: main menus are the tabs along the top, and the open tab's items fill the side panel.</summary>
public sealed partial class ProjectWindow
{
    private readonly List<(NavigationViewItem Item, Func<bool> Enabled)> menuStates = [];
    private readonly Dictionary<string, Action> menuCommands = [];
    private string? shownMenu;
    private string? helpTopic;

    private void BuildMenus()
    {
        foreach (var title in IsBuilder ? new[] { "Company", "Project", "Stores", "Rates", "Help" }
            : ["Company", "Project", "Reference", "Help"])
            ShellMenu.Items.Add(new SelectorBarItem { Text = title, Tag = title });

        var settingsKey = new KeyboardAccelerator { Key = (Windows.System.VirtualKey)188, Modifiers = Windows.System.VirtualKeyModifiers.Control };
        settingsKey.Invoked += (_, args) => { if (dialogOpen) return; args.Handled = true; Go("settings"); };
        ShellRoot.KeyboardAccelerators.Add(settingsKey);
    }

    private void ShowMenu(string menu)
    {
        shownMenu = menu;
        Sidebar.MenuItems.Clear();
        menuStates.Clear();
        menuCommands.Clear();
        var items = Sidebar.MenuItems;
        void Separator() => items.Add(new NavigationViewItemSeparator());
        if (IsBuilder) { BuildBuilderMenu(menu, items); return; }
        switch (menu)
        {
            case "Company":
                foreach (var (title, section) in new[] { ("Dashboard", "home"), ("Projects", "projects"), ("Tenders", "company-tenders"),
                    ("Transmittals", "company-documents") }) items.Add(Page(title, section));
                Separator();
                items.Add(Command("New project", "Ctrl+N", () => NewProject(this, new RoutedEventArgs())));
                items.Add(Command("Add existing project…", "Ctrl+O", () => OpenProject(this, new RoutedEventArgs())));
                items.Add(Command("Open project read-only…", null, () => OpenReadOnly(this, new RoutedEventArgs())));
                Separator();
                AddCompanyGroups(items, "Company profile", "Clients", "Contractors");
                break;
            case "Project":
                items.Add(Command("Save", "Ctrl+S", () => SaveProject(this, new RoutedEventArgs()), () => SaveEditor is not null));
                items.Add(Command("Duplicate project…", "Ctrl+Shift+S", () => DuplicateProject(this, new RoutedEventArgs()),
                    () => HasWorkbook && !readOnly));
                items.Add(Command("Close project", "Ctrl+W", () => CloseProject(this, new RoutedEventArgs()),
                    () => HasWorkbook || SaveEditor is not null));
                Separator();
                foreach (var (title, section) in new[]
                {
                    ("Project dashboard", "dashboard"), ("Project details", "details"), ("Project zoning", "project-zoning"),
                    ("Building and levels", "levels"), ("Scope of work", "elements"), ("Level specifications", "level-specifications"),
                    ("Measured elements", "measured-elements"), ("Room finishes", "room-finishes"),
                    ("Estimates", "estimates"), ("Tenders and bids", "tenders"), ("Agreement schedule", "agreement"), ("RA bills", "billing"), ("Additional work", "additional-work"), ("Transmittals", "transmittals")
                })
                {
                    if (section is "levels" or "estimates" or "tenders") Separator();
                    items.Add(Page(title, section, () => HasWorkbook));
                }
                break;
            case "Reference":
                items.Add(Page("Zoning", "zoning"));
                items.Add(Page("Branded materials", "materials"));
                items.Add(Page("Branded works", "branded-works"));
                items.Add(Page("Resource library", "library"));
                items.Add(Page("IS standards", "is-standards"));
                Separator();
                items.Add(Page("Market rates", "market-rates"));
                var rateCard = Group("PWD rates");
                foreach (var (title, category) in new[] { ("Materials", "Materials"), ("Work items", "Works"), ("Notes", "Notes"),
                    ("Labour", "Labour"), ("Hire charges", "Hire charges") })
                    rateCard.MenuItems.Add(Page(title, $"rates:{category}"));
                rateCard.IsExpanded = true;
                items.Add(rateCard);
                break;
            case "Help":
                items.Add(Topic("Quick start", "Quick start", "F1"));
                items.Add(Topic("User manual", "User manual"));
                items.Add(Topic("Keyboard shortcuts", "Keyboard shortcuts"));
                Separator();
                var more = Group("More help topics");
                foreach (var topic in new[] { "Install and migrate", "Backup and recovery", "Troubleshooting", "What's new", "Privacy" })
                    more.MenuItems.Add(Topic(topic, topic));
                items.Add(more);
                Separator();
                items.Add(Page("Support and about", "support"));
                break;
        }
    }

    /// <summary>The less frequent company pages, grouped so that the menu stays short.</summary>
    private void AddCompanyGroups(IList<object> items, params string[] records)
    {
        var details = Group("Records");
        foreach (var title in records) details.MenuItems.Add(Page(title, title == "Company profile" ? "Company settings" : title));
        details.IsExpanded = true;
        items.Add(details);
        var access = Group("Sharing and sign-in");
        access.MenuItems.Add(Page("Connector", "online"));
        access.MenuItems.Add(Page("Users and sign-in", "users"));
        access.MenuItems.Add(Command("Lock", null, async () => await Run(Lock)));
        items.Add(access);
        var other = Group("Switch company");
        other.MenuItems.Add(Command("Open company…", null, async () => await Run(() => SwitchCompany(create: false))));
        other.MenuItems.Add(Command("New company…", null, async () => await Run(() => SwitchCompany(create: true))));
        items.Add(other);
        items.Add(new NavigationViewItemSeparator());
        items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
        items.Add(Command("Exit", "Alt+F4", Close));
    }

    // Items inside a group carry their icon where one is listed.
    private static readonly Dictionary<string, string> MenuIcons = new()
    {
        ["New project"] = "document--add", ["Open project…"] = "folder--open", ["Open project read-only…"] = "view",
        ["Open tender…"] = "document", ["Add existing project…"] = "folder--open", ["Open company…"] = "enterprise", ["New company…"] = "document--add", ["Projects"] = "list", ["Tenders"] = "partnership",  ["Project dashboard"] = "dashboard", ["Save"] = "save", ["Duplicate project…"] = "copy", ["Close project"] = "close",
        ["Projects list"] = "list", ["Settings"] = "settings", ["Exit"] = "logout",
        ["Dashboard"] = "dashboard", ["Project details"] = "information", ["Project zoning"] = "map",
        ["Building and levels"] = "building", ["Scope of work"] = "list--checked", ["Level specifications"] = "layers",
        ["Measured elements"] = "ruler", ["Room finishes"] = "floorplan", ["Estimates"] = "calculator",
        ["Tenders and bids"] = "partnership", ["Agreement schedule"] = "license", ["RA bills"] = "receipt", ["Users and sign-in"] = "partnership", ["Lock"] = "license", ["Connector"] = "partnership", ["Additional work"] = "license", ["Transmittals"] = "document", ["Contract and rates"] = "license",
        ["Company profile"] = "enterprise", ["Schedule"] = "list--checked", ["Purchase orders"] = "receipt", ["Stock"] = "box", ["Items and warehouses"] = "catalog",
        ["My rate lists"] = "money", ["ESTI-Builder guide"] = "help", ["Clients"] = "user--multiple", ["Contractors"] = "tools",
        ["Zoning"] = "map", ["Branded materials"] = "box", ["Branded works"] = "category", ["Resource library"] = "catalog",
        ["IS standards"] = "book", ["PWD rates"] = "money", ["Market rates"] = "money",
        ["Quick start"] = "help", ["User manual"] = "book", ["Keyboard shortcuts"] = "keyboard",
        ["More help topics"] = "information", ["Records"] = "user--multiple", ["Sharing and sign-in"] = "partnership", ["Switch company"] = "enterprise", ["Support and about"] = "information"
    };

    private static NavigationViewItem Group(string text) => new()
        { Content = text, SelectsOnInvoked = false, Icon = MenuIcons.TryGetValue(text, out var icon) ? CarbonActionIcons.NavigationIcon(icon) : null };

    private NavigationViewItem Page(string text, string tag, Func<bool>? enabled = null, string? shortcut = null)
    {
        var item = new NavigationViewItem { Content = text, Tag = tag };
        if (MenuIcons.TryGetValue(text, out var icon)) item.Icon = CarbonActionIcons.NavigationIcon(icon);
        AutomationProperties.SetName(item, text);
        if (shortcut is not null) ToolTipService.SetToolTip(item, shortcut);
        if (enabled is not null) menuStates.Add((item, enabled));
        return item;
    }

    private NavigationViewItem Command(string text, string? shortcut, Action run, Func<bool>? enabled = null)
    {
        var item = Page(text, "command:" + text, enabled, shortcut);
        item.SelectsOnInvoked = false;
        menuCommands["command:" + text] = run;
        return item;
    }

    private NavigationViewItem Topic(string text, string topic, string? shortcut = null)
    {
        var item = Page(text, "help:" + topic, shortcut: shortcut);
        menuCommands["help:" + topic] = () => OpenHelp(topic);
        return item;
    }

    private void InvokeMenuItem(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (dialogOpen || args.InvokedItemContainer is not NavigationViewItem { Tag: string tag }) return;
        if (menuCommands.TryGetValue(tag, out var run)) run();
        else Go(tag);
    }

    private async void SelectMenu(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (syncingSidebar || sender.SelectedItem?.Tag is not string menu || menu == shownMenu) return;
        if (busy) { SetSidebarSelection(activeSection); return; }
        ShowMenu(menu);
        RefreshMenus();
        var first = menu switch
        {
            "Company" => "home", "Project" => HasWorkbook ? "dashboard" : "projects", "Stores" => "stores-orders", "Rates" => "my-rates",
            "Reference" => "zoning", _ => "support"
        };
        if (first is not null) await NavigateToSection(first);
    }

    private void SetSidebarSelection(string section)
    {
        var menu = section switch
        {
            "home" or "projects" or "company-tenders" or "company-documents" or "company-schedule" or "Company settings" or "Clients" or "Contractors"
                or "settings" or "users" or "online" => "Company",
            "zoning" or "materials" or "branded-works" or "library" or "is-standards" or "rates" or "market-rates" or "rate-card-unavailable" => "Reference",
            "support" => "Help",
            _ when section.StartsWith("stores-", StringComparison.Ordinal) => "Stores",
            _ => HasWorkbook && ProjectTab(section) is not null ? "Project" : "Company"
        };
        if (IsBuilder && (section == "my-rates" || menu == "Reference" && section != "zoning")) menu = "Rates";
        var tag = section switch
        {
            "specifications" => "elements",
            "estimate-edit" or "draft" or "drawings" or "assembly" or "measurement-edit" or "price" or "rate-analysis" => "estimates",
            "bill" => "billing",
            "additional-work-edit" => "additional-work",
            "transmittal-edit" => "transmittals",
            "bid" => "tenders",
            "task-edit" => "schedule",
            "stores-order" => "stores-orders",
            "stores-move" => "stores-stock",
            "rates" => $"rates:{rateCategory}",
            "support" => helpTopic is null ? "support" : "help:" + helpTopic,
            _ => section
        };
        syncingSidebar = true;
        try
        {
            if (shownMenu != menu) ShowMenu(menu);
            ShellMenu.SelectedItem = ShellMenu.Items.First(item => (string)item.Tag == menu);
            var all = Sidebar.MenuItems.OfType<NavigationViewItem>()
                .SelectMany(item => item.MenuItems.OfType<NavigationViewItem>().Prepend(item));
            // Open the group that holds the page, so that its selection shows.
            foreach (var group in Sidebar.MenuItems.OfType<NavigationViewItem>())
                if (group.MenuItems.OfType<NavigationViewItem>().Any(item => item.Tag as string == tag)) group.IsExpanded = true;
            Sidebar.SelectedItem = all.FirstOrDefault(item => item.Tag as string == tag);
        }
        finally { syncingSidebar = false; }
        RefreshMenus();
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
