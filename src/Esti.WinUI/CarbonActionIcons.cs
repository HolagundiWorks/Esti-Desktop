using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Shapes;

namespace Esti.WinUI;

internal static class CarbonActionIcons
{
    private enum Kind { Add, Back, Cancel, Confirm, Copy, Edit, Export, Help, Import, Link, Open, Remove, Save, View }

    // Carbon source geometry. Transparent viewport markers are omitted.
    private static readonly Dictionary<Kind, (int Size, string Data)> Source = new()
    {
        [Kind.Add] = (32, "M 17,15 17,8 15,8 15,15 8,15 8,17 15,17 15,24 17,24 17,17 24,17 24,15 Z"),
        [Kind.Edit] = (32, "M2,26 h28 v2 h-28 Z M25.4,9c0.8-0.8,0.8-2,0-2.8c0,0,0,0,0,0l-3.6-3.6c-0.8-0.8-2-0.8-2.8,0c0,0,0,0,0,0l-15,15V24h6.4L25.4,9z M20.4,4L24,7.6 l-3,3L17.4,7L20.4,4z M6,22v-3.6l10-10l3.6,3.6l-10,10H6z"),
        [Kind.Save] = (16, "M13.9,4.6l-2.5-2.5C11.3,2.1,11.1,2,11,2H3C2.4,2,2,2.4,2,3v10c0,0.6,0.4,1,1,1h10c0.6,0,1-0.4,1-1V5 C14,4.9,13.9,4.7,13.9,4.6z M6,3h4v2H6V3z M10,13H6V9h4V13z M11,13V9c0-0.6-0.4-1-1-1H6C5.4,8,5,8.4,5,9v4H3V3h2v2c0,0.6,0.4,1,1,1 h4c0.6,0,1-0.4,1-1V3.2l2,2V13H11z"),
        [Kind.Open] = (32, "M28,8H20.8284L17.4143,4.5859A2,2,0,0,0,16,4H4A2,2,0,0,0,2,6V26a2,2,0,0,0,2,2H28a2,2,0,0,0,2-2V10A2,2,0,0,0,28,8ZM8,26V14h8v6.17l-2.59-2.58L12,19l5,5,5-5-1.41-1.41L18,20.17V14a2.0025,2.0025,0,0,0-2-2H8a2.0025,2.0025,0,0,0-2,2V26H4V6H16l4,4h8v2H22v2h6V26Z"),
        [Kind.Cancel] = (32, "M 17.4141 16 24 9.4141 22.5859 8 16 14.5859 9.4143 8 8 9.4141 14.5859 16 8 22.5859 9.4143 24 16 17.4141 22.5859 24 24 22.5859 17.4141 16 Z"),
        [Kind.Confirm] = (32, "M 13 24 4 15 5.414 13.586 13 21.171 26.586 7.586 28 9 13 24 Z"),
        [Kind.Remove] = (32, "M12,12 h2 v12 h-2 Z M18,12 h2 v12 h-2 Z M4,6V8H6V28a2,2,0,0,0,2,2H24a2,2,0,0,0,2-2V8h2V6ZM8,28V8H24V28Z M12,2 h8 v2 h-8 Z"),
        [Kind.Link] = (32, "M29.25,6.76a6,6,0,0,0-8.5,0l1.42,1.42a4,4,0,1,1,5.67,5.67l-8,8a4,4,0,1,1-5.67-5.66l1.41-1.42-1.41-1.42-1.42,1.42a6,6,0,0,0,0,8.5A6,6,0,0,0,17,25a6,6,0,0,0,4.27-1.76l8-8A6,6,0,0,0,29.25,6.76Z M4.19,24.82a4,4,0,0,1,0-5.67l8-8a4,4,0,0,1,5.67,0A3.94,3.94,0,0,1,19,14a4,4,0,0,1-1.17,2.85L15.71,19l1.42,1.42,2.12-2.12a6,6,0,0,0-8.51-8.51l-8,8a6,6,0,0,0,0,8.51A6,6,0,0,0,7,28a6.07,6.07,0,0,0,4.28-1.76L9.86,24.82A4,4,0,0,1,4.19,24.82Z"),
        [Kind.Copy] = (32, "M28,10V28H10V10H28m0-2H10a2,2,0,0,0-2,2V28a2,2,0,0,0,2,2H28a2,2,0,0,0,2-2V10a2,2,0,0,0-2-2Z M4,18H2V4A2,2,0,0,1,4,2H18V4H4Z"),
        [Kind.Export] = (16, "M 13,7 12.3,6.3 8.5,10.1 8.5,1 7.5,1 7.5,10.1 3.7,6.3 3,7 8,12 Z M13,12v2H3v-2H2v2l0,0c0,0.6,0.4,1,1,1h10c0.6,0,1-0.4,1-1l0,0v-2H13z"),
        [Kind.Back] = (16, "M 6.7,12.3 2.9,8.5 15,8.5 15,7.5 2.9,7.5 6.7,3.7 6,3 1,8 6,13 Z"),
        [Kind.Import] = (16, "M 3,9 3.7,9.7 7.5,5.9 7.5,15 8.5,15 8.5,5.9 12.3,9.7 13,9 8,4 Z M3,4V2h10v2h1V2c0-0.6-0.4-1-1-1H3C2.4,1,2,1.4,2,2v2H3z"),
        [Kind.Help] = (16, "M8,1C4.1,1,1,4.1,1,8s3.1,7,7,7s7-3.1,7-7S11.9,1,8,1z M8,14c-3.3,0-6-2.7-6-6s2.7-6,6-6s6,2.7,6,6S11.3,14,8,14z M7.2,11.8 a0.8,0.8 0 1 0 1.6,0 a0.8,0.8 0 1 0 -1.6,0 Z M8.5,4H7.8C6.5,4,5.5,5,5.5,6.2c0,0,0,0,0,0v0.2h1V6.2C6.5,5.6,7.1,5,7.8,5h0.8c0.7,0,1.2,0.6,1.2,1.2S9.2,7.5,8.5,7.5h-1 v2.2h1V8.5c1.2,0,2.2-1,2.2-2.2S9.7,4,8.5,4z"),
        [Kind.View] = (16, "M15.5,7.8C14.3,4.7,11.3,2.6,8,2.5C4.7,2.6,1.7,4.7,0.5,7.8c0,0.1,0,0.2,0,0.3c1.2,3.1,4.1,5.2,7.5,5.3 c3.3-0.1,6.3-2.2,7.5-5.3C15.5,8.1,15.5,7.9,15.5,7.8z M8,12.5c-2.7,0-5.4-2-6.5-4.5c1-2.5,3.8-4.5,6.5-4.5s5.4,2,6.5,4.5 C13.4,10.5,10.6,12.5,8,12.5z M8,5C6.3,5,5,6.3,5,8s1.3,3,3,3s3-1.3,3-3S9.7,5,8,5z M8,10c-1.1,0-2-0.9-2-2s0.9-2,2-2s2,0.9,2,2S9.1,10,8,10z"),
    };
    private static readonly Dictionary<Kind, DataTemplate> Templates = [];

    public static void SetLabel(Button button, string text)
    {
        var kind = text switch
        {
            "Save project as…" or "Create backup…" => Kind.Copy,
            "Open as read-only…" => Kind.View,
            "Quick start" => Kind.Help,
            "Excel…" or "PDF…" or "Blank template…" or "Quote request…" or "Blank worksheet…" => Kind.Export,
            _ => text.Split(' ', 2)[0].TrimEnd('…') switch
            {
                "New" or "Create" or "Add" => Kind.Add,
                "Open" => Kind.Open,
                "Save" => Kind.Save,
                "Close" or "Cancel" => Kind.Cancel,
                "Edit" => Kind.Edit,
                "Back" => Kind.Back,
                "Export" => Kind.Export,
                "Import" or "Restore" => Kind.Import,
                "Remove" or "Discard" => Kind.Remove,
                "Link" => Kind.Link,
                "Approve" or "Finalise" or "Freeze" => Kind.Confirm,
                _ => (Kind?)null
            }
        };
        if (kind is not { } key)
        {
            button.Content = text;
            return;
        }

        var label = new TextBlock { Text = text, FontFamily = CarbonDesktop.Font, FontSize = CarbonDesktop.BodySize,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var icon = Create(key, label);
        // Carbon places the icon after the label, at the trailing edge of a widened button.
        Grid.SetColumn(icon, 1);
        button.Content = new Grid
        {
            ColumnSpacing = CarbonDesktop.CommandGap,
            ColumnDefinitions = { new(), new() { Width = GridLength.Auto } },
            Children = { label, icon }
        };
        AutomationProperties.SetName(button, text);
    }

    /// <summary>Carbon icon-only button: the label stays as the accessible name and tooltip.</summary>
    public static bool SetIconOnly(Button button, string text)
    {
        Kind? kind = text switch { "Back" => Kind.Back, "Edit" => Kind.Edit, "Remove" => Kind.Remove, _ => null };
        if (kind is not { } key) return false;
        button.Content = Create(key, button);
        AutomationProperties.SetName(button, text);
        ToolTipService.SetToolTip(button, text);
        return true;
    }

    public static void SetMeasurementIcon(Button button, bool remove, string label)
    {
        button.Content = Create(remove ? Kind.Remove : Kind.Edit, button);
        AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
    }

    private static Viewbox Create(Kind key, DependencyObject foregroundSource)
    {
        var (size, data) = Source[key];
        if (!Templates.TryGetValue(key, out var template))
        {
            template = (DataTemplate)XamlReader.Load(
                $"<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Path Data=\"{data}\" /></DataTemplate>");
            Templates.Add(key, template);
        }
        var shape = (Microsoft.UI.Xaml.Shapes.Path)template.LoadContent();
        // Follow the inherited foreground so the glyph stays visible after theme and enabled-state changes.
        var (element, property) = foregroundSource is Control control
            ? ((FrameworkElement)control, Control.ForegroundProperty) : ((FrameworkElement)foregroundSource, TextBlock.ForegroundProperty);
        void Sync() => shape.Fill = foregroundSource is Control c ? c.Foreground : ((TextBlock)foregroundSource).Foreground;
        Sync();
        element.RegisterPropertyChangedCallback(property, (_, _) => Sync());
        element.Loaded += (_, _) => Sync();
        element.ActualThemeChanged += (_, _) => Sync();
        var icon = new Viewbox { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center,
            Child = new Canvas { Width = size, Height = size, Children = { shape } } };
        AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return icon;
    }
}
