# Projects workspace
Dependencies: ProjectWindow.xaml, App.xaml and shared constructors in ProjectWindow.cs. The remaining sections share the same native shell.

    private void ShowProjects()
    {
        var page = Show("projects", "Projects");
        page.Children.Add(Actions(Action("New project", CreateProject, true), Action("Open projectâ€¦", () => ChooseProject(false))));
        try
        {
            var remember = new CheckBox { Content = "Remember recent projects", IsChecked = history.RememberProjects };
            var recent = new ListView { DisplayMemberPath = "Name", MaxHeight = 260 };
            var empty = Label("");
            var heading = SectionHeading("Recent projects");
            AutomationProperties.SetLabeledBy(recent, heading);
            var open = Action("Open or locateâ€¦", async () =>
            {
                if (recent.SelectedItem is not RecentProject item || !await CanLeave()) return;
                var file = File.Exists(item.Path) ? item.Path : await PickOpen(ProjectExtension);
                if (file is not null) Open(file, false, item);
            });
            var archive = Action("Archive from list", () =>
            {
                if (recent.SelectedItem is not RecentProject item) return Task.CompletedTask;
                history.Archive(item.Path);
                RefreshRecent();
                if (recent.Visibility == Visibility.Visible) recent.Focus(FocusState.Programmatic);
                else remember.Focus(FocusState.Programmatic);
                ReportStatus("Project removed from the recent list.");
                return Task.CompletedTask;
            });
            recent.SelectionChanged += (_, _) => UpdateActions();
            remember.Click += async (_, _) => await Run(() =>
            {
                history.SetRememberProjects(remember.IsChecked == true);
                RefreshRecent();
                return Task.CompletedTask;
            });
            var panel = new StackPanel { Spacing = 8, Children = { heading, remember, empty, recent, Actions(open, archive) } };
            page.Children.Add(new Border
            {
                Child = panel, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspacePanel"],
                MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch
            });
            RefreshRecent();

            void RefreshRecent()
            {
                var items = history.ReadRecent();
                recent.ItemsSource = items;
                recent.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                empty.Visibility = items.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
                empty.Text = remember.IsChecked == true ? "No recent projects." : "Recent projects are turned off.";
                UpdateActions();
            }

            void UpdateActions() => open.IsEnabled = archive.IsEnabled = recent.SelectedItem is RecentProject;
        }
        catch (Exception error) when (error is IOException or DbException or UnauthorizedAccessException)
        {
            Status.Text = "Recent projects are unavailable.";
        }
    }
