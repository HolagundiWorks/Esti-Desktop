using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Esti.WinUI;

/// <summary>Places the Carbon icons and pictograms of <see cref="CarbonIcons"/> in buttons, menus and empty states.</summary>
internal static class CarbonActionIcons
{
    private static readonly Dictionary<string, DataTemplate> Templates = [];

    private static string? NameFor(string text) => text switch
    {
        "Save project as…" or "Create backup…" => "copy",
        "Open as read-only…" => "view",
        "Quick start" => "help",
        "Excel…" => "xls",
        "PDF…" => "document--pdf",
        "Blank template…" or "Quote request…" or "Blank worksheet…" => "download",
        _ => text.Split(' ', 2)[0].TrimEnd('…') switch
        {
            "New" or "Create" or "Add" => "add",
            "Open" => "folder--open",
            "Save" => "save",
            "Close" or "Cancel" => "close",
            "Edit" => "edit",
            "Back" => "arrow--left",
            "Export" => "download",
            "Import" or "Restore" => "upload",
            "Remove" or "Discard" => "trash-can",
            "Link" => "link",
            "Approve" or "Finalise" or "Freeze" => "checkmark",
            _ => null
        }
    };

    public static void SetLabel(Button button, string text)
    {
        if (NameFor(text) is not { } name)
        {
            button.Content = text;
            return;
        }

        var label = new TextBlock { Text = text, FontFamily = CarbonDesktop.Font, FontSize = CarbonDesktop.BodySize,
            TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var icon = Create(name, label);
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
        var name = text switch
        {
            "Back" => "arrow--left", "Edit" => "edit", "Remove" => "trash-can", "Previous" => "chevron--left",
            "Next" => "chevron--right", "Undo" => "undo", "Redo" => "redo", _ => null
        };
        if (name is null) return false;
        button.Content = Create(name, button);
        AutomationProperties.SetName(button, text);
        ToolTipService.SetToolTip(button, text);
        return true;
    }

    public static void SetMeasurementIcon(Button button, bool remove, string label)
    {
        button.Content = Create(remove ? "trash-can" : "edit", button);
        AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
    }

    /// <summary>A 16 epx side panel icon.</summary>
    public static PathIcon NavigationIcon(string name)
    {
        var (size, data) = CarbonIcons.Icons[name];
        var icon = (PathIcon)XamlReader.Load(
            $"<PathIcon xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Data=\"{data}\" />");
        icon.Data.Transform = new ScaleTransform { ScaleX = 16d / size, ScaleY = 16d / size };
        return icon;
    }

    /// <summary>A 64 epx pictogram that follows the text colour of <paramref name="caption"/>.</summary>
    public static Viewbox Pictogram(string name, TextBlock caption) => Draw(CarbonIcons.Pictograms[name], "p:" + name, caption, 64);

    private static Viewbox Create(string name, DependencyObject foregroundSource) =>
        Draw(CarbonIcons.Icons[name], name, foregroundSource, 16);

    private static Viewbox Draw((int Size, string Data) source, string key, DependencyObject foregroundSource, double display)
    {
        if (!Templates.TryGetValue(key, out var template))
        {
            template = (DataTemplate)XamlReader.Load(
                $"<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Path Data=\"{source.Data}\" /></DataTemplate>");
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
        var icon = new Viewbox { Width = display, Height = display, VerticalAlignment = VerticalAlignment.Center,
            Child = new Canvas { Width = source.Size, Height = source.Size, Children = { shape } } };
        AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return icon;
    }
}
