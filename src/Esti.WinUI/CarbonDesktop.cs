using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Density = Esti.Infrastructure.SqliteProjectHistory.Density;

namespace Esti.WinUI;

internal sealed class CarbonDesktop : INotifyPropertyChanged
{
    public const double CommandGap = 8;
    /// <summary>Buttons, inputs and table rows. The size.button token.</summary>
    public const double CommandHeight = 28;
    public const double CompactControlHeight = 24;
    public static readonly Thickness CellPadding = new(WorkspaceSpacing.Related, WorkspaceSpacing.Micro,
        WorkspaceSpacing.Related, WorkspaceSpacing.Micro);
    public static readonly Thickness ControlPadding = new(WorkspaceSpacing.Related, WorkspaceSpacing.Fine,
        WorkspaceSpacing.Related, WorkspaceSpacing.Fine);
    public static ResourceDictionary Resources => Microsoft.UI.Xaml.Application.Current.Resources;
    public static double BodySize => (double)Resources["EstiBodySize"];
    public static FontFamily Font => (FontFamily)Resources["EstiFont"];

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Compact is the standard for every app. Standard and Comfortable are larger targets for those who need them.</summary>
    public double ControlHeight { get; private set; } = CommandHeight;

    public void ApplyDensity(Density density)
    {
        ControlHeight = density switch { Density.Comfortable => 40, Density.Standard => 32, _ => CommandHeight };
        PropertyChanged?.Invoke(this, new(nameof(ControlHeight)));
    }

    public void StyleButton(Button button)
    {
        button.FontFamily = Font;
        button.FontSize = BodySize;
        button.Padding = ControlPadding;
        button.SetBinding(FrameworkElement.MinHeightProperty, new Binding { Source = this, Path = new(nameof(ControlHeight)) });
    }
}
