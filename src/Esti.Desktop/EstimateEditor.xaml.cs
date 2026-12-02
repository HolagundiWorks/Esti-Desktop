using System.Windows;
using Esti.Domain;

namespace Esti.Desktop;

public partial class EstimateEditor : WorkspaceView
{
    private readonly Func<Window, EstimateDetails, bool> save;

    public EstimateEditor(EstimateDetails? details, Func<Window, EstimateDetails, bool> save)
    {
        InitializeComponent();
        this.save = save;
        Title = details is null ? "New estimate" : "Edit estimate";
        details ??= new EstimateDetails("", EstimateType.Detailed, "");
        NameInput.Text = details.Name;
        TypeInput.ItemsSource = Enum.GetValues<EstimateType>();
        TypeInput.SelectedItem = details.Type;
        PurposeInput.Text = details.Purpose;
    }

    private void SaveEstimate(object sender, RoutedEventArgs args)
    {
        try
        {
            var type = TypeInput.SelectedItem is EstimateType selected ? selected : default;
            var details = new EstimateDetails(NameInput.Text, type, PurposeInput.Text).Validated();
            ValidationMessage.Text = "";
            if (save(Shell, details))
                Finish(true);
        }
        catch (ArgumentException error)
        {
            ValidationMessage.Text = error.Message;
            NameInput.Focus();
        }
    }

    private void Cancel(object sender, RoutedEventArgs args) => Finish();
}
