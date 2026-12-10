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
    public const double CommandGap = WorkspaceSpacing.Micro;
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
        var system = appearance == Appearance.System;
        // Keep the existing brush instances so visible controls refresh even when the native light/dark mode is unchanged.
        Apply((ResourceDictionary)themes["Light"], system
            ? (0xf7f9ffu, 0xedf2fcu, 0xcfd9eau)
            : white ? (0xffffffu, 0xf4f4f4u, 0xc6c6c6u) : (0xf4f4f4u, 0xffffffu, 0xe0e0e0u));
        Apply((ResourceDictionary)themes["Default"], system
            ? (0x141923u, 0x1d2533u, 0x3d4a5eu)
            : gray90 ? (0x262626u, 0x393939u, 0x525252u) : (0x161616u, 0x262626u, 0x393939u));

        static void Apply(ResourceDictionary theme, (uint Background, uint Layer, uint Border) colors)
        {
            ((SolidColorBrush)theme["EstiBackground"]).Color = ColorOf(colors.Background);
            ((SolidColorBrush)theme["EstiLayer"]).Color = ColorOf(colors.Layer);
            ((SolidColorBrush)theme["EstiBorder"]).Color = ColorOf(colors.Border);
        }
    }

    public static Color ColorOf(uint value) => Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
