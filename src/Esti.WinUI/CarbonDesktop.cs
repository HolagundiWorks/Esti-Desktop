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
    public const double CommandGap = 16;
    public const double CompactControlHeight = 24;
    public static readonly Thickness CellPadding = new(WorkspaceSpacing.Related, WorkspaceSpacing.Micro,
        WorkspaceSpacing.Related, WorkspaceSpacing.Micro);
    public static readonly Thickness ControlPadding = new(WorkspaceSpacing.Related, WorkspaceSpacing.Fine,
        WorkspaceSpacing.Related, WorkspaceSpacing.Fine);
    public static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static IDictionary<object, object> ThemeDictionaries => Resources.MergedDictionaries
        .Single(dictionary => dictionary.Source?.AbsolutePath == "/Carbon.WinUI.xaml").ThemeDictionaries;
    public static double BodySize => (double)Resources["EstiBodySize"];
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Carbon small (32) pairs with 32 epx inputs; Comfortable uses medium (40). Table rows keep extra small (24).</summary>
    public double ControlHeight { get; private set; } = 32;

    public void ApplyDensity(Density density)
    {
        ControlHeight = density == Density.Comfortable ? 40 : 32;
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
        var themes = ThemeDictionaries;
        var white = appearance == Appearance.White;
        var gray90 = appearance == Appearance.Gray90;
        // Keep the existing brush instances so visible controls refresh even when the native light/dark mode is unchanged.
        Apply((ResourceDictionary)themes["Light"], white ? ("White", "Gray10", "Gray30") : ("Gray10", "White", "Gray20"));
        Apply((ResourceDictionary)themes["Default"], gray90 ? ("Gray90", "Gray80", "Gray70") : ("Gray100", "Gray90", "Gray80"));

        static void Apply(ResourceDictionary theme, (string Background, string Layer, string Border) colors)
        {
            ((SolidColorBrush)theme["EstiBackground"]).Color = (Color)Resources["Carbon" + colors.Background];
            ((SolidColorBrush)theme["EstiLayer"]).Color = (Color)Resources["Carbon" + colors.Layer];
            ((SolidColorBrush)theme["EstiBorder"]).Color = (Color)Resources["Carbon" + colors.Border];
        }
    }

}
