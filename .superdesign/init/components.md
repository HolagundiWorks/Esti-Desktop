# Native controls and shared view constructors
WinUI 3 via Windows App SDK. Compose built-in Button, MenuFlyout, NavigationView, ListView, TextBlock and Border. Default control templates and UI Automation peers.

    private static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap,
        FontFamily = (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["EstiFont"] };

    private static TextBlock SectionHeading(string text)
    {
        var heading = new TextBlock { Text = text, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceSectionHeading"] };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        return heading;
    }

    private Button Action(string text, Func<Task> action, bool primary = false)
    {
        var button = new Button { Content = text, MinHeight = 32 };
        if (primary) button.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
        button.Click += async (_, _) => await Run(action);
        return button;
    }

    private static VariableSizedWrapGrid Actions(params Button[] buttons)
    {
        var bar = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(0, 0, 8, 6);
            bar.Children.Add(button);
        }
        return bar;
    }

    private StackPanel Show(string section, string heading)
    {
        activeSection = section;
        hasPendingEdit = null;
        saveEditor = null;
        var page = new StackPanel { Spacing = 16, Padding = new Thickness(24) };
        var title = new TextBlock { Text = heading, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceHeading"] };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        page.Children.Add(title);
        Workspace.Content = new ScrollViewer { Content = page };
        ProjectIdentity.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        ProjectTitle.Text = project?.Details.Name ?? "";
        ProjectNumber.Text = project?.Details.Number ?? "";
        ProjectNumber.Visibility = ProjectNumber.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        DetailsLink.Visibility = EstimatesLink.Visibility = AgreementLink.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        RateNavigation.Visibility = section == "rates" ? Visibility.Visible : Visibility.Collapsed;
        Sidebar.SelectedItem = section switch
        {
            "projects" => ProjectsLink, "details" => DetailsLink, "estimates" => EstimatesLink, "agreement" => AgreementLink,
            "settings" => Sidebar.SettingsItem, _ => null
        };
        return page;
    }
