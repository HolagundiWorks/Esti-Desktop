using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Esti.WinUI;

internal sealed class ActionRow : Panel
{
    private const double Gap = CarbonDesktop.CommandGap;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return Layout(availableSize.Width, arrange: false);
    }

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
            var buttonWidth = Math.Min(size.Width, width);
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
