using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Carbon button kinds, chosen from the role of the action so every screen uses them the same way.</summary>
internal static class CarbonButtons
{
    public enum Kind { Primary, Secondary, Tertiary, Ghost, Danger }

    public static Kind KindOf(string text, bool primary) => primary ? Kind.Primary : text.Split(' ', 2)[0] switch
    {
        // Secondary is only the way out beside a primary.
        "Cancel" or "Back" => Kind.Secondary,
        "Remove" or "Discard" or "Delete" or "Unlink" => Kind.Danger,
        "Undo" or "Redo" or "Clear" => Kind.Ghost,
        _ => Kind.Tertiary
    };

    public static void Apply(Button button, Kind kind)
    {
        var key = kind switch
        {
            Kind.Primary => "AccentButtonStyle",
            Kind.Tertiary => "EstiTertiaryButton",
            Kind.Ghost => "EstiGhostButton",
            Kind.Danger => "EstiDangerGhostButton",
            _ => null
        };
        if (key is not null) button.Style = (Style)CarbonDesktop.Resources[key];
        if (kind is Kind.Ghost or Kind.Danger) CloseIconGap(button);
        // 16 epx at the sides; a filled button without an icon keeps Carbon's wider trailing space.
        var ghost = kind is Kind.Ghost or Kind.Danger;
        var icon = button.Content is Viewbox;
        button.Padding = new Thickness(16, 0, ghost || icon ? 16 : 48, 0);
        button.HorizontalContentAlignment = icon ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
    }

    /// <summary>Ultra compact size for buttons built outside the shared command helpers.</summary>
    public static void Size(params Button[] buttons)
    {
        foreach (var button in buttons) (button.MinHeight, button.Padding) = (CarbonDesktop.CommandHeight, new Thickness(WorkspaceSpacing.Gutter, 0, WorkspaceSpacing.Gutter, 0));
    }

    /// <summary>Carbon ghost for actions inside a table row or measurement sheet.</summary>
    public static void Ghost(Button button, bool danger = false)
    {
        button.Style = (Style)CarbonDesktop.Resources[danger ? "EstiDangerGhostButton" : "EstiGhostButton"];
        CloseIconGap(button);
    }

    // A ghost button keeps its icon 8 epx from the label; filled buttons keep it at the trailing edge.
    private static void CloseIconGap(Button button)
    {
        if (button.Content is Grid content) content.ColumnSpacing = 8;
    }

    public static bool IsGhost(Button button) => button.Style is { } style
        && (style == (Style)CarbonDesktop.Resources["EstiGhostButton"] || style == (Style)CarbonDesktop.Resources["EstiDangerGhostButton"]);

    /// <summary>Reading order: full pages lead with the primary; form bars and dialogs end with it.</summary>
    public static IEnumerable<Button> Ordered(IEnumerable<Button> buttons, bool primaryLast)
    {
        var primary = (Style)CarbonDesktop.Resources["AccentButtonStyle"];
        return buttons.OrderBy(button => button.Style == primary ? (primaryLast ? 3 : 0)
            : primaryLast && (button.Tag as string) == "exit" ? 0
            : IsGhost(button) ? 2 : 1);
    }
}
