using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Esti.WinUI.RegionalZoningWindow;

namespace Esti.WinUI;

internal sealed class RoadWideningInputs
{
    private readonly TextBox proposed;
    private readonly TextBox cut;
    private readonly string title;

    internal RoadWideningInputs(string title, string key)
    {
        this.title = title;
        proposed = Field($"{title} proposed road width (m, optional)");
        cut = Field($"{title} road cut into site (m, optional override)");
        proposed.TextChanged += (_, _) => Changed?.Invoke();
        cut.TextChanged += (_, _) => Changed?.Invoke();
        Fields = [($"widening.{key}.proposed", proposed, true), ($"widening.{key}.cut", cut, true)];
        Panel = Pair(proposed, cut);
    }

    internal event Action? Changed;
    internal FrameworkElement Panel { get; }
    internal (string Key, Control Field, bool Numeric)[] Fields { get; }
    internal decimal? Proposed => Read(proposed);
    internal decimal? VerifiedCut => Read(cut);

    private decimal lastCut;

    internal decimal Cut(decimal? existing, decimal? planned = null)
    {
        try { return lastCut = RoadWidening.SetbackStrip(existing, planned ?? Proposed, VerifiedCut); }
        catch (ArgumentException error) { throw new ArgumentException($"{title} frontage. {error.Message}", error); }
    }

    internal (string Label, string Value)[] Report()
    {
        if (Proposed is not decimal width) return [];
        return [($"{title} proposed road width", $"{width:N2} m"),
            ($"{title} road cut into site", $"{(VerifiedCut ?? lastCut):N2} m")];
    }

    internal static (decimal NorthSouth, decimal EastWest, decimal Area) Single(decimal ns, decimal ew,
        HospetSide side, decimal cut, decimal? recordedArea = null) =>
        RoadWidening.Net(ns, ew, side == HospetSide.North ? cut : 0, side == HospetSide.East ? cut : 0,
            side == HospetSide.South ? cut : 0, side == HospetSide.West ? cut : 0, recordedArea);

    /// <summary>The net site after every road side's widening strip. Without a project it is the single front cut.</summary>
    internal static (decimal NorthSouth, decimal EastWest, decimal Area) Net(ByloFormContext? bylo, decimal ns, decimal ew,
        HospetSide side, decimal frontCut, decimal? recordedArea = null)
    {
        return Single(ns, ew, side, frontCut, recordedArea);
    }

    internal static (string Label, string Value)? AdditionalFrontage(ByloFormContext? bylo, HospetSide front) => null;

    internal static Expander Group(IEnumerable<RoadWideningInputs> roads, bool centralized = false)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        panel.Children.Add(ToolWindows.Caption("Enter the proposed width and the cut is calculated as half the added width on each side of the road centreline. Enter a surveyed cut only to override it."));
        foreach (var road in roads) panel.Children.Add(road.Panel);
        return new() { Header = "Proposed roads and surveyed cuts", Content = panel,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Visibility = centralized ? Visibility.Collapsed : Visibility.Visible };
    }

    internal static FrameworkElement Height(TextBox height, bool includesStilt = false)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Micro,
            Children = { height, ToolWindows.Caption(includesStilt
                ? "Enter the actual height and stilt separately. Setback bands use the applicable combined height."
                : "Enter the actual height, including when it exceeds 15 m. The applicable authority height band is used.") } };
        height.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => panel.Visibility = height.Visibility);
        return panel;
    }

    private static decimal? Read(TextBox field)
    {
        if (string.IsNullOrWhiteSpace(field.Text)) return null;
        return decimal.TryParse(field.Text, NumberStyles.Number & ~NumberStyles.AllowThousands,
            CultureInfo.CurrentCulture, out var value) && value >= 0 ? value :
            throw new ArgumentException($"Enter a valid value for {field.Header}.");
    }
}
