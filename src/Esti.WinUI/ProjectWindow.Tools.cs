using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private SorReferenceWindow? sorReference;
    private CalculatorWindow? calculator;

    /// <summary>
    /// Set while an editable estimate's Measurements page is shown: adds an SOR work at a rate version
    /// and returns a message for the reference window. Cleared whenever another page is shown.
    /// </summary>
    private Func<RateCardRow, string, Task<string>>? sorTarget;
    private string? sorTargetVersion;

    private void OpenSorReference(object sender, RoutedEventArgs args)
    {
        if (sorReference is null)
        {
            var versions = rates.Versions().Where(RateCard.IsMainVersion).ToArray();
            if (versions.Length == 0) { ReportStatus("No SOR rate versions are available."); return; }
            sorReference = new SorReferenceWindow(rates, versions, sorTargetVersion ?? versions[^1], ShellRoot.ActualTheme, AddFromReference);
            sorReference.Closed += (_, _) => sorReference = null;
        }
        sorReference.Activate();
    }

    private void OpenCalculator(object sender, RoutedEventArgs args)
    {
        if (calculator is null)
        {
            calculator = new CalculatorWindow(ShellRoot.ActualTheme);
            calculator.Closed += (_, _) => calculator = null;
        }
        calculator.Activate();
    }

    private async Task<string> AddFromReference(RateCardRow row, string version)
    {
        if (sorTarget is not { } target)
            return project is null
                ? "Open a project and an estimate's Measurements page in ESTI, then double-click the item again."
                : "Open an estimate's Measurements page in ESTI (Estimates → Open estimate), then double-click the item again.";
        var message = "";
        await Run(async () => message = await target(row, version));
        Activate();
        return message.Length > 0 ? message : Status.Text;
    }

    /// <summary>Closes the tool windows with the main window.</summary>
    private void CloseToolWindows()
    {
        sorReference?.Close();
        calculator?.Close();
    }
}
