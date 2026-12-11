using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

/// <summary>
/// Shared typography and native window setup for ESTI tools.
/// </summary>
internal static class ToolWindows
{
    public static readonly Thickness PagePadding = new(WorkspaceSpacing.Padding);

    private static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];
    public static FontFamily NumericFont => (FontFamily)Resources["EstiNumericFont"];

    public static Border Layer(UIElement child) => new()
    {
        Child = child,
        Padding = PagePadding,
        Style = (Style)Resources["ToolWindowLayer"]
    };

    public static void StyleControl(Control control)
    {
        control.FontFamily = Font;
        control.FontSize = CarbonDesktop.BodySize;
    }

    public static Border Divider() => new() { Style = (Style)Resources["WorkspaceDivider"] };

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

    public static void Prepare(Window window, FrameworkElement root, string title,
        int width, int height, ElementTheme theme)
    {
        window.Title = title;
        var layout = new Grid();
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new());
        Grid.SetRow(root, 1);
        layout.Children.Add(root);
        window.Content = new Border
        {
            Child = layout,
            Style = (Style)Resources["ToolWindowSurface"]
        };

        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
                window.ExtendsContentIntoTitleBar = true;
                var strip = new TitleBar();
                layout.Children.Insert(0, strip);
                window.SetTitleBar(strip);
            }
        }

        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
        ApplyAppearance(window, theme);
    }

    public static void ApplyAppearance(Window window, ElementTheme theme)
    {
        if (window.Content is not FrameworkElement root) return;
        root.RequestedTheme = theme;
        var dark = theme == ElementTheme.Dark;
        var highContrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        if (AppWindowTitleBar.IsCustomizationSupported())
            window.AppWindow.TitleBar.PreferredTheme = highContrast
                ? TitleBarTheme.UseDefaultAppMode : dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
    }
}
