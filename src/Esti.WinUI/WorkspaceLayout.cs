using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Esti.WinUI;

internal enum WorkspaceComposition { FullWidth, Paired, Collection, MainAndAside, ListDetail, EditorInspector }

internal sealed class WorkspaceGrid(WorkspaceComposition composition, double rowSpacing = WorkspaceSpacing.Section,
    double compactThreshold = 600) : Panel
{
    private double measuredWidth = double.NaN;

    protected override Size MeasureOverride(Size availableSize)
    {
        measuredWidth = availableSize.Width;
        return Layout(measuredWidth, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // A presenter can arrange at a different width, for example after a scrollbar appears.
        if (finalSize.Width != measuredWidth)
            Layout(finalSize.Width, arrange: false);
        Layout(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size Layout(double width, bool arrange)
    {
        var columns = width switch { var size when size < compactThreshold => 4, < 840 => 8, _ when double.IsFinite(width) => 16, _ => 4 };
        var columnWidth = double.IsFinite(width) ? Math.Max(0, (width - (columns - 1) * WorkspaceSpacing.Gutter) / columns) : width;
        var position = 0;
        var index = 0;
        var y = 0d;
        var rowHeight = 0d;
        var contentWidth = 0d;
        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            var span = composition switch
            {
                WorkspaceComposition.Paired when columns > 4 => columns / 2,
                WorkspaceComposition.Collection => 4,
                WorkspaceComposition.MainAndAside or WorkspaceComposition.EditorInspector when columns == 16
                    => index % 2 == 0 ? 10 : 6,
                WorkspaceComposition.ListDetail when columns == 16 => index % 2 == 0 ? 6 : 10,
                WorkspaceComposition.ListDetail when columns == 8 => 4,
                _ => columns
            };
            if (position + span > columns)
            {
                position = 0;
                y += rowHeight + rowSpacing;
                rowHeight = 0;
            }
            var cellWidth = span == columns ? width : span * columnWidth + (span - 1) * WorkspaceSpacing.Gutter;
            var x = position == 0 ? 0 : position * (columnWidth + WorkspaceSpacing.Gutter);
            if (arrange) child.Arrange(new Rect(x, y, cellWidth, child.DesiredSize.Height));
            else child.Measure(new Size(cellWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            contentWidth = Math.Max(contentWidth, x + child.DesiredSize.Width);
            position += span;
            index++;
        }
        return new Size(double.IsFinite(width) ? width : contentWidth, y + rowHeight);
    }
}
