using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Esti.WinUI;

/// <summary>A Carbon button group: 16 epx apart and, apart from ghost and icon buttons, as wide as the longest label.</summary>
internal sealed class ActionRow : Panel
{
    private const double Gap = CarbonDesktop.CommandGap;
    // Carbon groups hold two or three actions; a longer row keeps natural widths so it does not sprawl.
    private const int LargestEqualGroup = 3;
    private double shared;

    protected override Size MeasureOverride(Size availableSize)
    {
        // Buttons fill the slot they are given, so equal widths and 16 epx gaps are what is seen.
        foreach (var button in Children.OfType<Button>()) button.HorizontalAlignment = HorizontalAlignment.Stretch;
        foreach (var child in Children)
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var peers = Children.OfType<Button>().Where(button => button.Visibility == Visibility.Visible && SharesWidth(button)).ToArray();
        shared = peers.Length is > 1 and <= LargestEqualGroup ? peers.Max(button => button.DesiredSize.Width) : 0;
        return Layout(availableSize.Width, arrange: false);
    }

    // An icon alone keeps its compact width beside labelled buttons.
    private static bool SharesWidth(Button button) => !CarbonButtons.IsGhost(button) && button.Content is not Viewbox;

    protected override Size ArrangeOverride(Size finalSize)
    {
        Layout(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size Layout(double width, bool arrange)
    {
        var x = 0d;
        var y = 0d;
        var rowHeight = 0d;
        var contentWidth = 0d;
        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            var size = child.DesiredSize;
            var wanted = child is Button button && SharesWidth(button) ? Math.Max(size.Width, shared) : size.Width;
            var buttonWidth = Math.Min(wanted, width);
            if (x > 0 && x + buttonWidth > width)
            {
                x = 0;
                y += rowHeight + Gap;
                rowHeight = 0;
            }

            if (arrange) child.Arrange(new Rect(x, y, buttonWidth, size.Height));
            contentWidth = Math.Max(contentWidth, x + buttonWidth);
            rowHeight = Math.Max(rowHeight, size.Height);
            x += buttonWidth + Gap;
        }
        return new Size(contentWidth, y + rowHeight);
    }
}
