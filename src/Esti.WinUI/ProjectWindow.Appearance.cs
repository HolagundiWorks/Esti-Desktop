using System.Data.Common;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;
using Appearance = Esti.Infrastructure.SqliteProjectHistory.Appearance;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private readonly UISettings systemColors = new();
    private ThemeSettings? contrast;
    private Appearance appearance = Appearance.System;

    private void InitializeAppearance()
    {
        try { appearance = history.ReadAppearance(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException)
        {
            Status.Text = "Appearance preference is unavailable. Using the Windows theme.";
        }
        contrast = ThemeSettings.CreateForWindowId(AppWindow.Id);
        ApplyAppearance();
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
        var foreground = systemColors.GetColorValue(UIColorType.Foreground);
        var lightForeground = 5 * foreground.G + 2 * foreground.R + foreground.B > 8 * 128;
        ShellRoot.RequestedTheme = appearance switch
        {
            Appearance.Light => ElementTheme.Light,
            Appearance.Dark => ElementTheme.Dark,
            _ => lightForeground ? ElementTheme.Dark : ElementTheme.Light
        };
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
            AppWindow.TitleBar.PreferredTheme = appearance switch
            {
                Appearance.Light => Microsoft.UI.Windowing.TitleBarTheme.Light,
                Appearance.Dark => Microsoft.UI.Windowing.TitleBarTheme.Dark,
                _ => Microsoft.UI.Windowing.TitleBarTheme.UseDefaultAppMode
            };
        var highContrast = contrast?.HighContrast == true;
        BrandImage.Visibility = highContrast ? Visibility.Collapsed : Visibility.Visible;
        BrandLabel.Visibility = highContrast ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowAppearance()
    {
        var page = Show("settings", "Settings");
        page.Children.Add(SectionHeading("Appearance"));
        page.Children.Add(Label("Windows contrast themes take priority over this setting."));
        var choices = new RadioButtons { Header = "App theme", ItemsSource = Enum.GetNames<Appearance>(), SelectedIndex = (int)appearance };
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
                Status.Text = $"App theme set to {appearance}.";
                return Task.CompletedTask;
            });
        };
    }
}
