using System.Data.Common;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;
using Appearance = Esti.Infrastructure.SqliteProjectHistory.Appearance;
using Density = Esti.Infrastructure.SqliteProjectHistory.Density;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private readonly UISettings systemColors = new();
    private ThemeSettings? contrast;
    private Appearance appearance = Appearance.System;
    private Density density = Density.Compact;
    private readonly CarbonDesktop carbonDesktop = new();
    private static readonly string[] ThemeNames = ["System", "Gray 10", "Gray 100", "White", "Gray 90"];

    private void InitializeAppearance()
    {
        try { appearance = history.ReadAppearance(); density = history.ReadDensity(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException)
        {
            Status.Text = "Appearance preference is unavailable. Using the Windows theme.";
        }
        contrast = ThemeSettings.CreateForWindowId(AppWindow.Id);
        ApplyAppearance();
        ApplyDensity();
        systemColors.ColorValuesChanged += SystemColorsChanged;
        contrast.Changed += ContrastChanged;
        Closed += (_, _) =>
        {
            systemColors.ColorValuesChanged -= SystemColorsChanged;
            contrast.Changed -= ContrastChanged;
        };
    }

    private void SystemColorsChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(ApplyAppearance);
    private void ContrastChanged(ThemeSettings sender, object args) => DispatcherQueue.TryEnqueue(ApplyAppearance);

    private void ApplyAppearance()
    {
        CarbonDesktop.ApplyPalette(appearance);
        var foreground = systemColors.GetColorValue(UIColorType.Foreground);
        var lightForeground = 5 * foreground.G + 2 * foreground.R + foreground.B > 8 * 128;
        ShellRoot.RequestedTheme = appearance switch
        {
            Appearance.Light or Appearance.White => ElementTheme.Light,
            Appearance.Dark or Appearance.Gray90 => ElementTheme.Dark,
            _ => lightForeground ? ElementTheme.Dark : ElementTheme.Light
        };
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            AppWindow.TitleBar.PreferredTheme = appearance switch
            {
                Appearance.Light or Appearance.White => Microsoft.UI.Windowing.TitleBarTheme.Light,
                Appearance.Dark or Appearance.Gray90 => Microsoft.UI.Windowing.TitleBarTheme.Dark,
                _ => Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode
            };
        var highContrast = contrast?.HighContrast == true;
        BrandImage.Visibility = highContrast ? Visibility.Collapsed : Visibility.Visible;
        BrandLabel.Visibility = highContrast ? Visibility.Visible : Visibility.Collapsed;
        if (sorReference is not null)
            ToolWindows.ApplyAppearance(sorReference, ShellRoot.RequestedTheme);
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
        StatusBand.Visibility = IsAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowAppearance()
    {
        var page = Show("settings", "Settings");
        page.Children.Add(SectionHeading("Files sent to other companies"));
        page.Children.Add(SigningSummary());
        page.Children.Add(SectionHeading("Appearance"));
        page.Children.Add(Action("Component gallery", () =>
        {
            ShowComponentGallery();
            return Task.CompletedTask;
        }));
        page.Children.Add(Label("Windows contrast themes take priority over this setting."));
        var choices = new RadioButtons { Header = "App theme", ItemsSource = ThemeNames, SelectedIndex = (int)appearance };
        AutomationProperties.SetName(choices, "App theme");
        page.Children.Add(choices);
        choices.SelectionChanged += async (_, _) =>
        {
            if (choices.SelectedIndex < 0 || (Appearance)choices.SelectedIndex == appearance) return;
            await Run(() =>
            {
                var selection = (Appearance)choices.SelectedIndex;
                try { history.SetAppearance(selection); }
                catch
                {
                    choices.SelectedIndex = (int)appearance;
                    throw;
                }
                appearance = selection;
                ApplyAppearance();
                Status.Text = $"App theme set to {ThemeNames[(int)appearance]}.";
                return Task.CompletedTask;
            });
        };
        var densities = new RadioButtons { Header = "Command density", ItemsSource = Enum.GetNames<Density>(), SelectedIndex = (int)density };
        AutomationProperties.SetName(densities, "Command density");
        page.Children.Add(densities);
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
        page.Children.Add(SectionHeading("Recent projects"));
        var remember = new CheckBox { Content = "Remember recent projects on this PC", IsChecked = history.RememberProjects };
        page.Children.Add(remember);
        page.Children.Add(Label("Turning this off also clears the list. Project files are not affected."));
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
