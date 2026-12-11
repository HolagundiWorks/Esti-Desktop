using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private SorReferenceWindow? sorReference;
    private CalculatorWindow? calculator;

    private void ToggleSorReference(object sender, RoutedEventArgs args)
    {
        if (sorReference?.AppWindow.IsVisible == true)
        {
            sorReference.AppWindow.Hide();
            return;
        }

        if (sorReference is null)
        {
            var versions = rates.Versions().Where(RateCard.IsMainVersion).ToArray();
            if (versions.Length == 0) { ReportStatus("No SOR rate versions are available."); return; }
            sorReference = new SorReferenceWindow(rates, versions, versions[^1], ShellRoot.ActualTheme);
            sorReference.Closed += (_, _) => sorReference = null;
        }
        sorReference.Activate();
    }

    private void ToggleCalculator(object sender, RoutedEventArgs args)
    {
        if (calculator?.AppWindow.IsVisible == true)
        {
            calculator.AppWindow.Hide();
            return;
        }

        if (calculator is null)
        {
            calculator = new CalculatorWindow(ShellRoot.ActualTheme);
            calculator.Closed += (_, _) => calculator = null;
        }
        calculator.Activate();
    }

    /// <summary>Closes the tool windows with the main window.</summary>
    private void CloseToolWindows()
    {
        sorReference?.Close();
        calculator?.Close();
    }
}
