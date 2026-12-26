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
        "Open as read-only…" or "Open project read-only…" or "Read only" => "view",
        "Back up company…" => "save",
        "Choose backup folder…" => "folder--open",
        "Add existing project…" => "folder--open",
        // Not the cross that closes the page beside it.
        "Cancel order…" => "trash-can",
        "Set up agreement" => "add",
        "Quick start" => "help",
        "Excel…" => "xls",
        "PDF…" or "Export PDF…" => "document--pdf",
        "Blank template…" or "Blank worksheet…" => "download",
        "Quote request…" => "document",
        "Restore project package…" => "box",
        "Paste rows" => "copy",
        "Add assembly" or "Edit assembly" => "layers",
        "Calculate all" => "list--checked",
        "Mapped items" => "category",
        "Linked quantities" => "link",
        "Work calendar" => "settings",
        "Pricing and issue" => "money",
        "Split by trade" => "tools",
        "Estimate register" => "list",
        "Measured elements" => "ruler",
        "Specifications" or "Specification library" or "Browse specifications" => "book",
        "Building and levels" => "building",
        "Licences" => "license",
        "Report a problem" => "help",
        "Enter measurements" or "Drawing takeoff" => "ruler",
        "Call for tender…" or "Call for tender" => "partnership",
        _ => text.Split(' ', 2)[0].TrimEnd('…') switch
        {
            "New" or "Create" or "Add" or "Generate" => "add",
            "Open" => "folder--open",
            "Choose" or "Browse" => "catalog",
            "Save" => "save",
            "Close" or "Cancel" or "Clear" or "Disconnect" or "Stop" => "close",
            "Edit" or "Change" or "Adjust" or "Update" or "Set" => "edit",
            "Back" => "arrow--left",
            "Previous" => "chevron--left",
            "Next" or "Continue" => "chevron--right",
            "Undo" => "undo",
            "Redo" => "redo",
            "Export" => "download",
            "Import" or "Restore" or "Publish" => "upload",
            "Remove" or "Discard" or "Delete" => "trash-can",
            "Link" or "Unlink" => "link",
            "Apply" or "Approve" or "Confirm" or "Finalise" or "Freeze" or "Submit" or "Complete" or "Release" or "Receive" => "checkmark",
            "View" or "Review" or "Preview" => "view",
            "Duplicate" => "copy",
            "Calculate" or "Price" => "calculator",
            "Select" or "Assign" => "list--checked",
            "Manage" => "settings",
            "Lock" => "license",
            "Exit" => "logout",
            "Refresh" => "redo",
            _ => null
        }
    };

    /// <summary>
    /// A button with a known action shows its Carbon icon alone; the label stays as its accessible name and tooltip.
    /// Returns false, keeping the text, when no icon stands for the action.
    /// </summary>
    public static bool SetLabel(Button button, string text)
    {
        if (NameFor(text) is not { } name)
        {
            button.Content = text;
            return false;
        }

        button.Content = Create(name, button);
        button.MinWidth = 0;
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
