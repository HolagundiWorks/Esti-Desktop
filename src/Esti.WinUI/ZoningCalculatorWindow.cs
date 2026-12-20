using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

internal sealed class ZoningCalculatorWindow : Window
{
    public ZoningCalculatorWindow()
    {
        const string title = "BYLO Calc";
        var owner = AppWindow.Id;
        (string Id, string Name, Func<ByloFormContext, FrameworkElement> Create)[] authorities =
        [
            ("hospet", "Hospet", context => HospetZoningWindow.CreateContent(owner, bylo: context)),
            ("hampi", "Hampi", context => HampiZoningWindow.CreateContent(owner, bylo: context)),
            ("bbmp", "BBMP (Bengaluru)", context => BengaluruZoningWindow.CreateContent(owner, bylo: context)),
            ("belagavi", "Belagavi", context => RegionalZoningWindow.CreateContent(owner, RegionalPlanningArea.Belagavi, bylo: context)),
            ("hubballi-dharwad", "Hubballi–Dharwad", context => RegionalZoningWindow.CreateContent(owner, RegionalPlanningArea.HubballiDharwad, bylo: context)),
            ("kalaburagi", "Kalaburagi · Draft 2041", context => KalaburagiZoningForm.Create(owner, context)),
            ("karnataka", "Karnataka General · Outside Local Planning Areas", context => KarnatakaZoningWindow.CreateContent(owner, context)),
            ("mysuru", "Mysuru–Nanjangud", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Mysuru, context)),
            ("mangaluru", "Mangaluru", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Mangaluru, context)),
            ("tumakuru", "Tumakuru", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Tumakuru, context)),
            ("bidar", "Bidar", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Bidar, context)),
            ("karwar", "Karwar", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Karwar, context)),
            ("gadag-betageri", "Gadag–Betageri", context => CityDwellingWindow.Create(owner, CityDwellingProfile.GadagBetageri, context)),
            ("ballari", "Ballari", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Ballari, context)),
            ("vijayapura", "Vijayapura", context => CityDwellingWindow.Create(owner, CityDwellingProfile.Vijayapura, context))
        ];

        var selector = RegionalZoningWindow.Choice("Planning authority", authorities.Select(authority => authority.Name).ToArray());
        selector.PlaceholderText = "Select an authority";
        var logo = BrandImage("bylo-logo.png");
        logo.Width = logo.Height = WorkspaceSpacing.Major;
        var brandMatte = new SolidColorBrush((Windows.UI.Color)CarbonDesktop.Resources["CarbonWhite"]);
        var logoSurface = new Border { Background = brandMatte, Child = logo };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related,
            Children = { logoSurface, ToolWindows.Heading("Building Bye-Laws Calculator") } };
        var status = ToolWindows.Caption("");
        status.TextWrapping = TextWrapping.Wrap;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(status,
            Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var fileMenu = new MenuBarItem { Title = "File" };
        var projectMenu = new MenuBarItem { Title = "Project" };
        var referenceMenu = new MenuBarItem { Title = "Reference" };
        var menu = new MenuBar { Items = { fileMenu, projectMenu, referenceMenu } };
        var header = new StackPanel { Padding = ToolWindows.PagePadding, Spacing = WorkspaceSpacing.Related,
            Children = { brand, menu, selector, status } };
        var splash = BrandImage("bylo-splash.png");
        splash.MaxWidth = 960;
        var welcome = new Border { Padding = ToolWindows.PagePadding,
            Child = new Border { Background = brandMatte, Child = splash, HorizontalAlignment = HorizontalAlignment.Center } };
        var host = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = welcome
        };
        var layout = new Grid();
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new());
        var divider = ToolWindows.Divider();
        Grid.SetRow(divider, 1);
        Grid.SetRow(host, 2);
        layout.Children.Add(header);
        layout.Children.Add(divider);
        layout.Children.Add(host);

        var fields = new[] { "Project name", "Client name", "PID", "Ward", "Area / locality", "City", "Village" }
            .Select(RegionalZoningWindow.Field).ToArray();
        var details = new ScrollViewer
        {
            Content = new Border { Padding = ToolWindows.PagePadding, Child = RegionalZoningWindow.Card("Project details",
                RegionalZoningWindow.Pair(fields[0], fields[1]), RegionalZoningWindow.Pair(fields[2], fields[3]),
                RegionalZoningWindow.Pair(fields[4], fields[5]), fields[6]) }
        };
        var forms = new FrameworkElement?[authorities.Length];
        var bindings = new Dictionary<string, (Func<ProjectZoningDraft> Read, Func<bool> Dirty, Action MarkSaved)>();
        var savedForms = new Dictionary<string, ProjectZoningDraft>();
        ByloProjectDetails savedDetails = ReadDetails();
        string savedAuthority = "";
        string? projectPath = null;
        FrameworkElement? definitions = null;
        var busy = false;
        var closing = false;

        AddCommand(fileMenu, "New project", async () =>
        {
            if (await CanLeave()) Load(new(ByloProjectFile.CurrentVersion, new("", "", "", "", "", "", ""), "", []), null);
        });
        AddCommand(fileMenu, "Open project…", Open, Windows.System.VirtualKey.O);
        AddCommand(fileMenu, "Save project", () => Save(false), Windows.System.VirtualKey.S);
        AddCommand(fileMenu, "Save project as…", () => Save(true));
        AddCommand(projectMenu, "Project details", () => Show(details));
        AddCommand(projectMenu, "Zoning calculator", () => { ShowAuthority(); return Task.CompletedTask; });
        AddCommand(referenceMenu, "Definitions", () => Show(definitions ??= ByloDefinitions.Create()));
        selector.SelectionChanged += (_, _) => ShowAuthority();
        header.Loaded += (_, _) => selector.Focus(FocusState.Programmatic);
        ToolWindows.Prepare(this, layout, title, 1160, 800, ElementTheme.Default, showPin: true, stripTitle: title);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "bylo-calc.ico"));
        AppWindow.Closing += async (_, args) =>
        {
            if (closing || !IsDirty() && !busy) return;
            args.Cancel = true;
            if (busy || !await CanLeave()) return;
            closing = true;
            Close();
        };

        Task Show(FrameworkElement page)
        {
            host.Content = page;
            return Task.CompletedTask;
        }

        void ShowAuthority()
        {
            var index = selector.SelectedIndex;
            if (index < 0) { host.Content = welcome; return; }
            var authority = authorities[index];
            host.Content = forms[index] ??= authority.Create(new(savedForms.GetValueOrDefault(authority.Id),
                (read, dirty, mark) => bindings[authority.Id] = (read, dirty, mark), ReadReportDetails));
        }

        ByloProjectDetails ReadDetails() => new(fields[0].Text.Trim(), fields[1].Text.Trim(), fields[2].Text.Trim(),
            fields[3].Text.Trim(), fields[4].Text.Trim(), fields[5].Text.Trim(), fields[6].Text.Trim());

        (string Label, string Value)[] ReadReportDetails() =>
            fields.Select(field => ((string)field.Header, field.Text.Trim())).ToArray();

        string AuthorityId() => selector.SelectedIndex < 0 ? "" : authorities[selector.SelectedIndex].Id;

        bool IsDirty() => ReadDetails() != savedDetails || AuthorityId() != savedAuthority
            || bindings.Values.Any(binding => binding.Dirty());

        async Task<bool> CanLeave()
        {
            if (!IsDirty()) return true;
            var confirm = new ContentDialog
            {
                XamlRoot = layout.XamlRoot, Title = "Discard unsaved project changes?",
                PrimaryButtonText = "Discard changes", CloseButtonText = "Keep editing", DefaultButton = ContentDialogButton.Close
            };
            return await confirm.ShowAsync() == ContentDialogResult.Primary;
        }

        async Task Open()
        {
            if (!await CanLeave()) return;
            var picker = new FileOpenPicker(owner);
            picker.FileTypeFilter.Add(ByloProjectFile.Extension);
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            var project = await ByloProjectFile.LoadAsync(file.Path);
            if ((project.Authority.Length != 0 && !authorities.Any(item => item.Id == project.Authority))
                || project.Forms.Keys.Any(key => !authorities.Any(item => item.Id == key)))
                throw new InvalidDataException("This project contains an authority that this version of BYLO Calc does not support.");
            Load(project, file.Path);
        }

        void Load(ByloProjectFile project, string? path)
        {
            selector.SelectedIndex = -1;
            Array.Clear(forms);
            bindings.Clear();
            savedForms = project.Forms;
            savedDetails = project.Details;
            savedAuthority = project.Authority;
            string[] values = [savedDetails.ProjectName, savedDetails.ClientName, savedDetails.Pid, savedDetails.Ward,
                savedDetails.Area, savedDetails.City, savedDetails.Village];
            for (var i = 0; i < fields.Length; i++) fields[i].Text = values[i] ?? "";
            projectPath = path;
            selector.SelectedIndex = Array.FindIndex(authorities, item => item.Id == savedAuthority);
            ShowAuthority();
            status.Text = path is null ? "New project." : $"Opened {Path.GetFileName(path)}.";
        }

        async Task Save(bool saveAs)
        {
            var path = projectPath;
            if (path is null || saveAs)
            {
                var picker = new FileSavePicker(owner) { SuggestedFileName = "BYLO project", DefaultFileExtension = ByloProjectFile.Extension };
                picker.FileTypeChoices.Add("BYLO project", [ByloProjectFile.Extension]);
                path = (await picker.PickSaveFileAsync())?.Path;
                if (path is null) return;
            }
            var drafts = new Dictionary<string, ProjectZoningDraft>(savedForms);
            foreach (var (id, binding) in bindings) drafts[id] = binding.Read();
            var project = new ByloProjectFile(ByloProjectFile.CurrentVersion, ReadDetails(), AuthorityId(), drafts);
            await project.SaveAsync(path);
            projectPath = path;
            savedForms = drafts;
            savedDetails = project.Details;
            savedAuthority = project.Authority;
            foreach (var (id, binding) in bindings)
                if (drafts.TryGetValue(id, out var draft) && binding.Read().Values.SequenceEqual(draft.Values))
                    binding.MarkSaved();
            status.Text = $"Saved {Path.GetFileName(path)}.";
        }

        void AddCommand(MenuBarItem parent, string name, Func<Task> action, Windows.System.VirtualKey key = Windows.System.VirtualKey.None)
        {
            var item = new MenuFlyoutItem { Text = name };
            if (key != Windows.System.VirtualKey.None)
                item.KeyboardAccelerators.Add(new() { Key = key, Modifiers = Windows.System.VirtualKeyModifiers.Control });
            item.Click += async (_, _) =>
            {
                if (busy) return;
                busy = true;
                try { await action(); }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
                    or System.Text.Json.JsonException or System.Runtime.InteropServices.COMException)
                {
                    status.Text = error.Message;
                }
                finally { busy = false; }
            };
            parent.Items.Add(item);
        }
    }

    private static Image BrandImage(string fileName) => new()
    {
        Source = new BitmapImage(new Uri($"ms-appx:///Assets/{fileName}")),
        Stretch = Stretch.Uniform
    };
}
