using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Appearance = Esti.Infrastructure.SqliteProjectHistory.Appearance;
using Density = Esti.Infrastructure.SqliteProjectHistory.Density;

namespace Esti.WinUI;

internal sealed class CarbonDesktop : INotifyPropertyChanged
{
    public const double SectionGap = 12;
    public const double CommandGap = 4;
    public const double CompactControlHeight = 24;
    public static readonly Thickness CellPadding = new(8, 4, 8, 4);
    public static readonly Thickness ControlPadding = new(8, 2, 8, 2);
    public static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static double BodySize => (double)Resources["EstiBodySize"];
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];

    public event PropertyChangedEventHandler? PropertyChanged;
    public double ControlHeight { get; private set; } = 28;

    public void ApplyDensity(Density density)
    {
        ControlHeight = density switch { Density.Standard => 28, Density.Comfortable => 32, _ => CompactControlHeight };
        PropertyChanged?.Invoke(this, new(nameof(ControlHeight)));
    }

    public void StyleButton(Button button)
    {
        button.FontFamily = Font;
        button.FontSize = BodySize;
        button.Padding = ControlPadding;
        button.SetBinding(FrameworkElement.MinHeightProperty, new Binding { Source = this, Path = new(nameof(ControlHeight)) });
    }

    public static void ApplyPalette(Appearance appearance)
    {
        var themes = Resources.ThemeDictionaries;
        var white = appearance == Appearance.White;
        var gray90 = appearance == Appearance.Gray90;
        // Keep the existing brush instances so visible controls refresh even when the native light/dark mode is unchanged.
        Apply((ResourceDictionary)themes["Light"], white ? 0xffffffu : 0xf4f4f4u,
            white ? 0xf4f4f4u : 0xffffffu, white ? 0xc6c6c6u : 0xe0e0e0u);
        Apply((ResourceDictionary)themes["Default"], gray90 ? 0x262626u : 0x161616u,
            gray90 ? 0x393939u : 0x262626u, gray90 ? 0x525252u : 0x393939u);

        static void Apply(ResourceDictionary theme, uint background, uint layer, uint border)
        {
            ((SolidColorBrush)theme["EstiBackground"]).Color = ColorOf(background);
            ((SolidColorBrush)theme["EstiLayer"]).Color = ColorOf(layer);
            ((SolidColorBrush)theme["EstiBorder"]).Color = ColorOf(border);
        }
    }

    public static Color ColorOf(uint value) => Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
