using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Data.Common;
using Esti.Infrastructure;

namespace Esti.Desktop;

public partial class MainWindow : Window
{
    private sealed record WorkspaceEntry(WorkspaceView View, TaskCompletionSource<bool> Completion, IInputElement? PreviousFocus);
    private readonly Stack<WorkspaceEntry> workspaces = new();
    private readonly RateCard? rateCard;
    private ProjectViewModel ProjectModel => (ProjectViewModel)DataContext;

    public MainWindow(ProjectViewModel viewModel, RateCard? rateCard = null)
    {
        this.rateCard = rateCard;
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => { if (Keyboard.FocusedElement is null) ProjectWorkspace.Focus(); };
        PreviewKeyDown += (_, args) =>
        {
            if (args.SystemKey != Key.Left || Keyboard.Modifiers != ModifierKeys.Alt ||
                !workspaces.TryPeek(out var entry)) return;
            PopWorkspace(entry.View, false);
            args.Handled = true;
        };
        Closing += (_, args) => args.Cancel = workspaces.Any(entry => !entry.View.CanLeave()) || !viewModel.ConfirmDiscard();
    }

    internal Task<bool> PushWorkspace(WorkspaceView view)
    {
        var entry = new WorkspaceEntry(view, new(TaskCreationOptions.RunContinuationsAsynchronously), Keyboard.FocusedElement);
        workspaces.Push(entry);
        ShowWorkspace();
        BackButton.Focus();
        return entry.Completion.Task;
    }

    internal void PopWorkspace(WorkspaceView view, bool result)
    {
        if (!workspaces.TryPeek(out var entry) || entry.View != view || !view.CanLeave()) return;
        workspaces.Pop();
        ShowWorkspace();
        if (entry.PreviousFocus is { } focus)
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => Keyboard.Focus(focus)));
        else if (workspaces.Count > 0)
            BackButton.Focus();
        else
            ProjectWorkspace.Focus();
        entry.Completion.SetResult(result);
    }

    private void Back(object sender, RoutedEventArgs args)
    {
        if (workspaces.TryPeek(out var entry)) PopWorkspace(entry.View, false);
    }

    private void SelectProjectPage(object sender, RoutedEventArgs args)
    {
        if (sender is Button { Tag: string index } && int.TryParse(index, out var page))
            ProjectModel.SelectedProjectTab = page;
    }

    private void CompanySettings(object sender, RoutedEventArgs args) => OpenOffice("Company settings");
    private void Clients(object sender, RoutedEventArgs args) => OpenOffice("Clients");
    private void Contractors(object sender, RoutedEventArgs args) => OpenOffice("Contractors");

    private void OpenOffice(string section) => _ = PushWorkspace(new OfficeWorkspace(ProjectModel.Office, section));

    private void ShowRateCard(object sender, RoutedEventArgs args)
    {
        if (rateCard is null) return;
        try
        {
            _ = PushWorkspace(new RateCardWorkspace(rateCard, () => ProjectModel.BrowseResourcesCommand.Execute(null),
                ProjectModel.ReadAgreements(), ProjectModel.RateCardPin()));
        }
        catch (Exception error) when (RateCardWorkspace.IsRateError(error) || error is DbException)
        {
            MessageBox.Show(this, error.Message, "ESTI", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ShowAgreement(object sender, RoutedEventArgs args)
    {
        if (rateCard is not null) ProjectModel.OpenAgreement(rateCard);
    }

    private void ShowWorkspace()
    {
        workspaces.TryPeek(out var entry);
        WorkspaceContent.Content = entry?.View;
        WorkspaceTitle.Text = entry?.View.Title ?? "";
        WorkflowWorkspace.Visibility = entry is null ? Visibility.Collapsed : Visibility.Visible;
        ProjectWorkspace.Visibility = entry is null ? Visibility.Visible : Visibility.Collapsed;
        ProjectsMenu.IsEnabled = entry is null;
    }
}
