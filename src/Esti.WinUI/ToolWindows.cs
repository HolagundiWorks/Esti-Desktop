using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;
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

    public static FontIcon StyleIconCommand(ButtonBase button, string glyph, string name)
    {
        var idleStyle = (Style)Resources["FloatingIcon"];
        var icon = new FontIcon { Glyph = glyph, Style = idleStyle, IsHitTestVisible = false };
        button.MinWidth = icon.FontSize + CarbonDesktop.ControlPadding.Left + CarbonDesktop.ControlPadding.Right;
        icon.FontSize *= 0.75;
        button.Content = icon;
        button.Height = WorkspaceSpacing.Major;
        button.MinHeight = 0;
        button.Padding = CarbonDesktop.ControlPadding;
        var transparent = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Background = transparent;
        button.BorderThickness = new Thickness(0);
        var prefix = button is ToggleButton ? "ToggleButtonBackground" : "ButtonBackground";
        foreach (var state in new[] { "PointerOver", "Pressed", "Disabled", "Checked", "CheckedPointerOver", "CheckedPressed" })
            button.Resources[prefix + state] = transparent;
        foreach (var state in new[] { "PointerOver", "Pressed", "CheckedPointerOver", "CheckedPressed" })
            button.Resources[prefix + "HighLightOverlay" + state] = transparent;
        if (button is ToggleButton toggle)
        {
            var activeStyle = (Style)Resources["FloatingIconActive"];
            toggle.Checked += (_, _) => icon.Style = activeStyle;
            toggle.Unchecked += (_, _) => icon.Style = idleStyle;
        }
        icon.Opacity = button.IsEnabled ? 1 : 0.5;
        button.IsEnabledChanged += (_, _) => icon.Opacity = button.IsEnabled ? 1 : 0.5;
        StyleControl(button);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return icon;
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

    internal const string DeveloperName = "Vishwabhiram D Holagundi";
    internal const string DeveloperEmail = "vishwabhiram@gmail.com";
    internal const string DeveloperGitHub = "https://github.com/HolagundiWorks";

    internal static TextBlock DeveloperCredit()
    {
        var credit = Caption($"Developed by {DeveloperName} · {DeveloperEmail} · github.com/HolagundiWorks");
        credit.TextWrapping = TextWrapping.Wrap;
        return credit;
    }

    public static void Prepare(Window window, FrameworkElement root, string title,
        int width, int height, ElementTheme theme, bool showPin = false, string stripTitle = "", FontFamily? stripFont = null)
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
            presenter.IsAlwaysOnTop = !showPin;
            ToggleButton? pin = null;
            if (showPin)
            {
                pin = new ToggleButton();
                var floatingIcon = StyleIconCommand(pin, "\uEE49", "Keep on top");
                pin.Checked += (_, _) =>
                {
                    presenter.IsAlwaysOnTop = true;
                    floatingIcon.Glyph = "\uEE47";
                };
                pin.Unchecked += (_, _) =>
                {
                    presenter.IsAlwaysOnTop = false;
                    floatingIcon.Glyph = "\uEE49";
                };
            }

            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                presenter.IsMinimizable = false;
                presenter.IsMaximizable = false;
                window.ExtendsContentIntoTitleBar = true;
                var strip = new TitleBar { LeftHeader = pin, Title = stripTitle };
                if (stripFont is not null)
                {
                    var label = Body(stripTitle);
                    label.FontFamily = stripFont;
                    label.FontWeight = Microsoft.UI.Text.FontWeights.Normal;
                    label.VerticalAlignment = VerticalAlignment.Center;
                    strip.Title = "";
                    strip.Content = label;
                }
                layout.Children.Insert(0, strip);
                window.SetTitleBar(strip);
            }
            else if (pin is not null)
            {
                layout.Children.Insert(0, pin);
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
            window.AppWindow.TitleBar.PreferredTheme = (highContrast || theme == ElementTheme.Default)
                ? TitleBarTheme.UseDefaultAppMode : dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
    }
}
