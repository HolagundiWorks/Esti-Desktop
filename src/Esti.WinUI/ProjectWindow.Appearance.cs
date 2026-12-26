using System.Data.Common;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Density = Esti.Infrastructure.SqliteProjectHistory.Density;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private ThemeSettings? contrast;
    private Density density = Density.Compact;
    private readonly CarbonDesktop carbonDesktop = new();

    private void InitializeAppearance()
    {
        try { density = history.ReadDensity(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException)
        {
            Status.Text = "Command density preference is unavailable. Using Compact.";
        }
        contrast = ThemeSettings.CreateForWindowId(AppWindow.Id);
        ApplyAppearance();
        ApplyDensity();
        contrast.Changed += ContrastChanged;
        Closed += (_, _) => contrast.Changed -= ContrastChanged;
    }

    private void ContrastChanged(ThemeSettings sender, object args) => DispatcherQueue.TryEnqueue(ApplyAppearance);

    private void ApplyAppearance()
    {
        // App.xaml sets the light theme. Only a Windows contrast theme changes what is shown.
        var highContrast = contrast?.HighContrast == true;
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            AppWindow.TitleBar.PreferredTheme = highContrast
                ? Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode : Microsoft.UI.Windowing.TitleBarTheme.Light;
        BrandImage.Visibility = highContrast ? Visibility.Collapsed : Visibility.Visible;
        BrandLabel.Visibility = highContrast ? Visibility.Visible : Visibility.Collapsed;
        if (sorReference is not null)
            ToolWindows.ApplyAppearance(sorReference);
    }

    private void ApplyDensity()
    {
        carbonDesktop.ApplyDensity(density);
        StatusBand.MinHeight = carbonDesktop.ControlHeight;
        carbonDesktop.StyleButton(ReferenceTool);
        carbonDesktop.StyleButton(CompanyButton);
        CarbonActionIcons.SetLabel(LockButton, "Lock");
        CarbonActionIcons.SetLabel(OpenExportButton, "Open export");
        carbonDesktop.StyleButton(LockButton);
    }

    private void ShowAppearance()
    {
        var page = Show("settings", "Settings");
        var signing = WorkspaceSection("Files sent to other companies");
        signing.Children.Add(SigningSummary());
        page.Children.Add(signing);
        var appearance = WorkspaceSection("Appearance");
        page.Children.Add(appearance);
        // For testing the controls, not for daily use: scripts/Test-WinUIWorkspace.ps1 sets this.
        if (Environment.GetEnvironmentVariable("ESTI_COMPONENT_GALLERY") == "1")
            appearance.Children.Add(Action("Component gallery", () =>
            {
                ShowComponentGallery();
                return Task.CompletedTask;
            }));
        appearance.Children.Add(Label("The app has one light theme. Windows contrast themes take priority over it."));
        var densities = new RadioButtons { Header = "Command density", ItemsSource = Enum.GetNames<Density>(), SelectedIndex = (int)density };
        AutomationProperties.SetName(densities, "Command density");
        appearance.Children.Add(densities);
        densities.SelectionChanged += async (_, _) =>
        {
            if (densities.SelectedIndex < 0 || (Density)densities.SelectedIndex == density) return;
            await Run(() =>
            {
                var selection = (Density)densities.SelectedIndex;
                try { history.SetDensity(selection); }
                catch { densities.SelectedIndex = (int)density; throw; }
                density = selection;
                ApplyDensity();
                Status.Text = $"Command density set to {density}.";
                return Task.CompletedTask;
            });
        };
        var recent = WorkspaceSection("Recent projects");
        page.Children.Add(recent);
        var remember = new CheckBox { Content = "Remember recent projects on this PC", IsChecked = history.RememberProjects };
        recent.Children.Add(remember);
        recent.Children.Add(Label("Turning this off also clears the list. Project files are not affected."));
        remember.Click += async (_, _) => await Run(() =>
        {
            var on = remember.IsChecked == true;
            try { history.SetRememberProjects(on); }
            catch { remember.IsChecked = !on; throw; }
            Status.Text = on ? "Recent projects are remembered." : "Recent projects are off and the list is cleared.";
            return Task.CompletedTask;
        });
    }
}
