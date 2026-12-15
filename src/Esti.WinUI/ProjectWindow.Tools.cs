using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private SorReferenceWindow? sorReference;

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

}
