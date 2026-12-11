using System.Globalization;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.SKCharts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using SkiaSharp;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace Esti.WinUI;

internal static class WorkspaceCharts
{
    private static readonly Lazy<SKTypeface> ChartTypeface = new(() =>
        SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "IBMPlexSans-Regular.ttf")) ?? SKTypeface.Default);

    public static Expander Columns(string title, IReadOnlyList<(string Label, decimal Amount)> points)
    {
        var host = new ContentControl
        {
            Style = (Style)CarbonDesktop.Resources["WorkspaceChartSurface"],
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsTabStop = false
        };
        var expander = new Expander
        {
            Header = title, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = host
        };
        var values = points.Select(point => (double)point.Amount).ToArray();
        var labels = points.Select(point => point.Label).ToArray();
        var image = new Image { Height = 220, HorizontalAlignment = HorizontalAlignment.Center };
        AutomationProperties.SetName(image, title);
        AutomationProperties.SetHelpText(image, "Exact values are also available as text on this page.");
        host.Content = image;
        var renderQueued = false;
        var reveal = false;

        void Render()
        {
            renderQueued = false;
            if (!expander.IsLoaded || !expander.IsExpanded || expander.ActualWidth <= WorkspaceSpacing.Major) return;
            var width = (int)Math.Min(960, expander.ActualWidth - WorkspaceSpacing.Major);
            var ink = Paint(host.Foreground);
            ink.SKTypeface = ChartTypeface.Value;
            var chart = new SKCartesianChart
            {
                Width = width, Height = 220,
                Background = SKColors.Transparent,
                Series = [new ColumnSeries<double> { Values = values, Fill = Paint((Brush)host.Tag), Stroke = null, MaxBarWidth = 48 }],
                XAxes = [new Axis { Labels = labels, LabelsPaint = ink, TextSize = 12 }],
                YAxes = [new Axis
                {
                    LabelsPaint = ink, SeparatorsPaint = Paint(host.BorderBrush), TextSize = 12,
                    MinLimit = Math.Min(values.Min(), 0), MaxLimit = values.Max() < 0 ? 0 : null,
                    Labeler = value => value.ToString("N0", CultureInfo.CurrentCulture)
                }]
            };
            using var png = new MemoryStream();
            chart.SaveImage(png, SKEncodedImageFormat.Png, 100);
            png.Position = 0;
            using var stream = png.AsRandomAccessStream();
            var bitmap = new BitmapImage();
            bitmap.SetSource(stream);
            image.Width = width;
            image.Source = bitmap;
            if (reveal && new UISettings().AnimationsEnabled && !new AccessibilitySettings().HighContrast)
                FadeIn(image);
            reveal = false;
        }

        void QueueRender()
        {
            if (renderQueued || !expander.IsExpanded) return;
            renderQueued = host.DispatcherQueue.TryEnqueue(Render);
        }

        expander.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width != args.PreviousSize.Width) QueueRender();
        };
        image.Loaded += (_, _) => QueueRender();
        host.RegisterPropertyChangedCallback(Control.ForegroundProperty, (_, _) => QueueRender());
        host.RegisterPropertyChangedCallback(Control.BorderBrushProperty, (_, _) => QueueRender());
        host.RegisterPropertyChangedCallback(FrameworkElement.TagProperty, (_, _) => QueueRender());
        expander.RegisterPropertyChangedCallback(Expander.IsExpandedProperty, (_, _) =>
        {
            if (!expander.IsExpanded) return;
            reveal = true;
            QueueRender();
        });
        return expander;
    }

    private static SolidColorPaint Paint(Brush brush)
    {
        var color = ((SolidColorBrush)brush).Color;
        return new SolidColorPaint(new SKColor(color.R, color.G, color.B, color.A));
    }

    private static void FadeIn(UIElement element)
    {
        var fade = new DoubleAnimationUsingKeyFrames
        {
            KeyFrames =
            {
                new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = 0 },
                new SplineDoubleKeyFrame
                {
                    KeyTime = KeyTime.FromTimeSpan(CarbonMotion.FastFade), Value = 1,
                    KeySpline = new KeySpline
                    {
                        ControlPoint1 = new Point(CarbonMotion.EntranceStart.X, CarbonMotion.EntranceStart.Y),
                        ControlPoint2 = new Point(CarbonMotion.EntranceEnd.X, CarbonMotion.EntranceEnd.Y)
                    }
                }
            }
        };
        Storyboard.SetTarget(fade, element);
        Storyboard.SetTargetProperty(fade, nameof(UIElement.Opacity));
        var animation = new Storyboard { FillBehavior = FillBehavior.Stop, Children = { fade } };
        animation.Begin();
    }
}
