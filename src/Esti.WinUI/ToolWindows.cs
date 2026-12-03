using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

/// <summary>
/// Shared setup for ESTI's tool windows so they match the shell: IBM Plex Sans inherited by every element,
/// the shell's type ramp, its 24 px page padding and the workspace colours.
/// </summary>
internal static class ToolWindows
{
    /// <summary>Page padding and spacing used by shell workspaces.</summary>
    public static readonly Thickness PagePadding = new(24, 16, 24, 16);
    public const double Spacing = 12;

    private static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];

    // The shell's type ramp: page title 32, section heading 20, body 14, caption 12.
    public static TextBlock Title(string text) => Styled(text, "WorkspaceHeading");
    public static TextBlock Heading(string text) => Styled(text, "WorkspaceSectionHeading");
    public static TextBlock Body(string text) => Styled(text, "BodyTextBlockStyle");
    public static TextBlock Caption(string text) => Styled(text, "CaptionTextBlockStyle");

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
        var dark = theme == ElementTheme.Dark
            || (theme == ElementTheme.Default && Microsoft.UI.Xaml.Application.Current.RequestedTheme == ApplicationTheme.Dark);
        // Workspace layer colours from App.xaml (EstiLayer): #262626 dark, #FFFFFF light.
        var layer = dark ? ColorHelper.FromArgb(255, 0x26, 0x26, 0x26) : Colors.White;
        if (root is Panel panel && panel.Background is null) panel.Background = new SolidColorBrush(layer);
        // A ContentControl lets FontFamily and FontSize inherit into every TextBlock, TextBox and list item.
        window.Content = new ContentControl
        {
            Content = root, FontFamily = Font, FontSize = 14, RequestedTheme = theme,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            IsTabStop = false
        };
        if (window.AppWindow.TitleBar is { } bar && AppWindowTitleBar.IsCustomizationSupported())
        {
            var background = root is Panel { Background: SolidColorBrush brush } ? brush.Color : layer;
            bar.BackgroundColor = bar.ButtonBackgroundColor = bar.InactiveBackgroundColor = bar.ButtonInactiveBackgroundColor = background;
            bar.ForegroundColor = bar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        }
    }
}
