using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

/// <summary>
/// Shared typography and native window setup for ESTI tools.
/// </summary>
internal static class ToolWindows
{
    /// <summary>Page padding and spacing used by shell workspaces.</summary>
    public static readonly Thickness PagePadding = new(12);
    public const double Spacing = 12;

    private static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];

    public static TextBlock Title(string text) => Styled(text, "WorkspaceHeading");
    public static TextBlock Heading(string text) => Styled(text, "WorkspaceSectionHeading");
    public static TextBlock Body(string text) => Styled(text, "WorkspaceBody");
    public static TextBlock Caption(string text) => Styled(text, "WorkspaceCaption");

    private static TextBlock Styled(string text, string style)
    {
        var block = new TextBlock { Text = text, Style = (Style)Resources[style], TextWrapping = TextWrapping.Wrap };
        block.FontFamily = Font;
        return block;
    }

    public static ToggleButton KeepOnTop(Window window, bool pinned = false, bool compact = false)
    {
        var toggle = new ToggleButton
        {
            Content = compact ? new SymbolIcon(Symbol.Pin) : "Keep on top",
            MinHeight = 32,
            IsChecked = pinned
        };
        AutomationProperties.SetName(toggle, "Keep on top");
        ToolTipService.SetToolTip(toggle, "Keep on top");
        if (window.AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            toggle.IsEnabled = false;
            return toggle;
        }
        presenter.IsAlwaysOnTop = pinned;
        toggle.Checked += (_, _) => presenter.IsAlwaysOnTop = true;
        toggle.Unchecked += (_, _) => presenter.IsAlwaysOnTop = false;
        return toggle;
    }

    public static void Prepare(Window window, FrameworkElement root, string title, int width, int height, ElementTheme theme)
    {
        window.Title = title;
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
        window.Content = new ContentControl
        {
            Content = root, FontFamily = Font, FontSize = CarbonDesktop.BodySize,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            IsTabStop = false
        };
        ApplyAppearance(window, theme);
    }

    public static void ApplyAppearance(Window window, ElementTheme theme)
    {
        if (window.Content is not ContentControl root) return;
        root.RequestedTheme = theme;
        var dark = theme == ElementTheme.Dark;
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        if (window.AppWindow.TitleBar is { } bar && AppWindowTitleBar.IsCustomizationSupported())
        {
            bar.ResetToDefault();
            bar.PreferredTheme = highContrast ? TitleBarTheme.UseDefaultAppMode : dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        }
        root.Background = highContrast ? null : (SolidColorBrush)((ResourceDictionary)
            Resources.ThemeDictionaries[dark ? "Default" : "Light"])["EstiLayer"];
    }
}
