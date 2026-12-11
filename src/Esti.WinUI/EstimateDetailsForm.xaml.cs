using Aorms.Ui.Productive;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class EstimateDetailsForm : UserControl
{
    private ContentGridMetrics? layout;

    internal EstimateDetailsForm(string heading, EstimateDetails initial, bool showScopeNote)
    {
        InitializeComponent();
        TitleText.Text = heading;
        NameField.Text = initial.Name ?? "";
        TypeField.ItemsSource = Enum.GetValues<EstimateType>();
        TypeField.SelectedItem = initial.Type;
        PurposeField.Text = initial.Purpose ?? "";
        ScopeNote.Visibility = showScopeNote ? Visibility.Visible : Visibility.Collapsed;
        ApplyLayout(0);
        Viewport.SizeChanged += (_, args) => ApplyLayout(args.NewSize.Width);
    }

    internal TextBox NameInput => NameField;

    internal EstimateDetails Read() => new(NameField.Text, (EstimateType)TypeField.SelectedItem, PurposeField.Text);

    internal TextBlock ValidationMessage(string text) => new()
    {
        Text = text,
        Style = (Style)Resources["EstimateValidationStyle"]
    };

    internal static void ApplyPrimaryActionTheme(Button action)
    {
        // Scope the native AccentButton lookups to this button, not the rest of the shell.
        action.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Design/Aorms/ProductiveColors.xaml")
        });
    }

    private void ApplyLayout(double availableWidth)
    {
        var next = ContentGridMetrics.ForWidth(availableWidth);
        if (layout == next) return;
        layout = next;
        ContentStack.Padding = new Thickness(next.Margin);
        var paired = next.Columns >= 8;
        // Reposition existing controls, leaving their values, focus and keyboard order intact.
        Grid.SetRow(TypeField, paired ? 0 : 1);
        Grid.SetColumn(TypeField, paired ? 1 : 0);
        SecondColumn.Width = paired ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        SecondRow.Height = paired ? new GridLength(0) : GridLength.Auto;
        IdentityFields.ColumnSpacing = paired ? next.Gutter : 0;
        IdentityFields.RowSpacing = paired ? 0 : ProductiveMetrics.FieldGap;
    }
}
