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
        foreach (var title in IsBuilder ? new[] { "File", "Company", "Project", "Stores", "Rates", "Administration", "Help" }
            : ["File", "Company", "Project", "Reference", "Administration", "Help"])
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
        if (menu == "Help") { AddHelpItems(items); return; }
        switch (menu)
        {
            case "File": AddFileItems(items); break;
            case "Company": AddCompanyItems(items); break;
            case "Project": AddProjectItems(items); break;
            case "Administration": AddAdministrationItems(items); break;
            case "Stores":
                foreach (var (title, section) in new[] { ("Purchase orders", "stores-orders"), ("Stock", "stores-stock"), ("Suppliers", "stores-suppliers"),
                    ("Items and warehouses", "stores-items") }) items.Add(Page(title, section));
                break;
            default: AddReferenceItems(items); break;
        }
    }

    private static void Separate(IList<object> items) => items.Add(new NavigationViewItemSeparator());

    private NavigationViewItem Submenu(string title, bool expanded, params (string Title, string Section)[] pages)
    {
        var group = Group(title);
        foreach (var (name, section) in pages) group.MenuItems.Add(Page(name, section, section == "zoning" || IsReferencePage(section) ? null : () => HasWorkbook));
        group.IsExpanded = expanded;
        return group;
    }

    private static bool IsReferencePage(string section) => section is "materials" or "branded-works" or "is-standards"
        || section.StartsWith("rates:", StringComparison.Ordinal);

    /// <summary>Everything that opens, saves or closes, in the same order in ARTO and COBIT.</summary>
    private void AddFileItems(IList<object> items)
    {
        items.Add(Command("New project", "Ctrl+N", () => NewProject(this, new RoutedEventArgs())));
        if (IsBuilder) items.Add(Command("Open tender…", null, async () => await Run(OpenTender)));
        items.Add(Command("Add existing project…", "Ctrl+O", () => OpenProject(this, new RoutedEventArgs())));
        if (!IsBuilder) items.Add(Command("Open project read-only…", null, () => OpenReadOnly(this, new RoutedEventArgs())));
        Separate(items);
        items.Add(Command("Save", "Ctrl+S", () => SaveProject(this, new RoutedEventArgs()), () => SaveEditor is not null));
        if (!IsBuilder) items.Add(Command("Duplicate project…", "Ctrl+Shift+S", () => DuplicateProject(this, new RoutedEventArgs()),
            () => HasWorkbook && !readOnly));
        items.Add(Command("Close project", "Ctrl+W", () => CloseProject(this, new RoutedEventArgs()),
            () => HasWorkbook || SaveEditor is not null));
        Separate(items);
        items.Add(Page("Office server", "office-server"));
        Separate(items);
        items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
        items.Add(Command("Exit", "Alt+F4", async () => await CloseWhenReady()));
    }

    /// <summary>What runs across all projects, then the registers.</summary>
    private void AddCompanyItems(IList<object> items)
    {
        items.Add(Page("Dashboard", "home"));
        items.Add(Page("Projects", "projects"));
        items.Add(Page("Tenders", "company-tenders"));
        items.Add(Page("Transmittals", "company-documents"));
        if (IsBuilder) items.Add(Page("Schedule", "company-schedule"));
        Separate(items);
        items.Add(Page("Company profile", CompanySection));
        items.Add(Page("Clients", "Clients"));
        if (!IsBuilder) items.Add(Page("Contractors", "Contractors"));
    }

    /// <summary>A project's modules in the order the work is done.</summary>
    private void AddProjectItems(IList<object> items)
    {
        items.Add(Page("Project dashboard", "dashboard", () => HasWorkbook));
        items.Add(Submenu("Setup", true, ("Project details", "details"), ("Project zoning", "project-zoning"), ("Building and levels", "levels")));
        var quantities = Submenu("Quantities", false, ("Scope of work", "elements"), ("Level specifications", "level-specifications"),
            ("Measured elements", "measured-elements"), ("Room finishes", "room-finishes"));
        quantities.MenuItems.Add(Command("Drawing takeoff", null, async () => await Run(OpenTakeoff), () => HasWorkbook && !readOnly));
        items.Add(quantities);
        items.Add(Submenu("Estimating", false, ("Quantity mapper", "mapper"), ("Estimates", "estimates"), ("Tenders and bids", "tenders"),
            ("Agreement schedule", "agreement")));
        items.Add(Submenu("Execution", false, IsBuilder
            ? [("Schedule", "schedule"), ("Materials needed", "material-needs"), ("From site", "site"), ("RA bills", "billing"), ("Additional work", "additional-work"), ("Transmittals", "transmittals")]
            : [("From site", "site"), ("RA bills", "billing"), ("Additional work", "additional-work"), ("Transmittals", "transmittals")]));
    }

    /// <summary>Rates first, then catalogues and regulations.</summary>
    private void AddReferenceItems(IList<object> items)
    {
        if (IsBuilder) items.Add(Page("My rate lists", "my-rates"));
        var rateCard = Group("PWD rates");
        foreach (var (title, category) in new[] { ("Materials", "Materials"), ("Work items", "Works"), ("Notes", "Notes"),
            ("Labour", "Labour"), ("Hire charges", "Hire charges") })
            rateCard.MenuItems.Add(Page(title, $"rates:{category}"));
        rateCard.IsExpanded = true;
        items.Add(rateCard);
        items.Add(Page("Market rates", "market-rates"));
        items.Add(Page("Mapped items", "mapped-items"));
        items.Add(Page("Resource library", "library"));
        Separate(items);
        if (IsBuilder) { items.Add(Page("IS standards", "is-standards")); return; }
        items.Add(Submenu("Catalogues", false, ("Branded materials", "materials"), ("Branded works", "branded-works")));
        items.Add(Submenu("Regulations", true, ("Zoning", "zoning"), ("IS standards", "is-standards")));
    }

    private void AddHelpItems(IList<object> items)
    {
        if (IsBuilder) items.Add(Topic("COBIT guide", "COBIT guide", "F1"));
        else items.Add(Topic("Quick start", "Quick start", "F1"));
        if (!IsBuilder)
        {
            items.Add(Topic("User manual", "User manual"));
            items.Add(Topic("Keyboard shortcuts", "Keyboard shortcuts"));
        }
        Separate(items);
        var more = Group("More help topics");
        foreach (var topic in new[] { "Install and migrate", "Backup and recovery", "Troubleshooting", "What's new", "Privacy" })
            more.MenuItems.Add(Topic(topic, topic));
        items.Add(more);
        items.Add(Page("Support and about", "support"));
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
        ["Tenders and bids"] = "partnership", ["Agreement schedule"] = "license", ["RA bills"] = "receipt", ["From site"] = "list--checked", ["Users and sign-in"] = "partnership", ["Lock"] = "license", ["Additional work"] = "license", ["Transmittals"] = "document", ["Contract and rates"] = "license",
        ["Company profile"] = "enterprise", ["Schedule"] = "list--checked", ["Purchase orders"] = "receipt", ["Stock"] = "box", ["Suppliers"] = "partnership", ["Materials needed"] = "box", ["Items and warehouses"] = "catalog",
        ["My rate lists"] = "money", ["COBIT guide"] = "help", ["Clients"] = "user--multiple", ["Contractors"] = "tools",
        ["Quantity mapper"] = "link", ["Mapped items"] = "category", ["Materials"] = "box", ["Work items"] = "list", ["Notes"] = "document",
        ["Labour"] = "user--multiple", ["Hire charges"] = "tools",
        ["Zoning"] = "map", ["Branded materials"] = "box", ["Branded works"] = "category", ["Resource library"] = "catalog",
        ["IS standards"] = "book", ["PWD rates"] = "money", ["Market rates"] = "money",
        ["Quick start"] = "help", ["User manual"] = "book", ["Keyboard shortcuts"] = "keyboard",
        ["More help topics"] = "information", ["Back up company…"] = "save", ["Restore company…"] = "upload", ["Network sharing"] = "partnership", ["Office server"] = "enterprise", ["Setup"] = "information", ["Quantities"] = "ruler",
        ["Estimating"] = "calculator", ["Execution"] = "receipt", ["Catalogues"] = "catalog", ["Regulations"] = "book", ["Database"] = "catalog", ["Drawing takeoff"] = "ruler", ["Support and about"] = "information"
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
        // File is a list of commands, so choosing it opens no page.
        var first = menu switch
        {
            "File" => null, "Administration" => "database", "Company" => "home", "Project" => HasWorkbook ? "dashboard" : "projects", "Stores" => "stores-orders", "Rates" => "my-rates",
            "Reference" => "zoning", _ => "support"
        };
        if (first is not null) await NavigateToSection(first);
    }

    private void SetSidebarSelection(string section)
    {
        var menu = section switch
        {
            "home" or "projects" or "company-tenders" or "company-documents" or "company-schedule" or "Company settings" or "Clients" or "Contractors"
                => "Company",
            "settings" => "File",
            "database" or "users" or "sharing" => "Administration",
            "office-server" => "File",
            "zoning" or "materials" or "branded-works" or "library" or "is-standards" or "rates" or "market-rates" or "rate-card-unavailable" or "mapped-items" or "mapped-item-edit" => "Reference",
            "support" => "Help",
            _ when section.StartsWith("stores-", StringComparison.Ordinal) => "Stores",
            _ => HasWorkbook && ProjectTab(section) is not null ? "Project" : "Company"
        };
        if (IsBuilder && (section == "my-rates" || menu == "Reference" && section != "zoning")) menu = "Rates";
        var tag = section switch
        {
            "specifications" => "elements",
            "estimate-edit" or "draft" or "assembly" or "measurement-edit" or "price" or "rate-analysis" => "estimates",
            "bill" or "received-bill" => "billing",
            "mapped-item-edit" => "mapped-items",
            "mapped-use" or "links" => "estimates",
            "additional-work-edit" => "additional-work",
            "transmittal-edit" or "drawing-tree" => "transmittals",
            "bid" => "tenders",
            "task-edit" or "work-calendar" => "schedule",
            "stores-order" => "stores-orders",
            "stores-move" => "stores-stock",
            "stores-supplier" => "stores-suppliers",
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
