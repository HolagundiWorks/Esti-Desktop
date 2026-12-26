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
            sorReference = new SorReferenceWindow(rates, versions, versions[^1]);
            sorReference.Closed += (_, _) => sorReference = null;
        }
        sorReference.Activate();
    }

    private TakeoffWindow? takeoff;
    private string? measuredEstimate;

    /// <summary>Opens the drawing takeoff window on the open project, at the estimate shown.</summary>
    private Task OpenTakeoff()
    {
        if (projectPath is not { } path || project is null) return Task.CompletedTask;
        if (readOnly) throw new InvalidOperationException("This project is open read-only, so it cannot be measured.");
        // Measurements saved there would make this page's own changes out of date.
        if (hasPendingEdit?.Invoke() == true) throw new InvalidOperationException("Save or cancel your changes before measuring a drawing.");
        if (takeoff is null)
        {
            takeoff = new TakeoffWindow(path, tabEstimate?.Id, estimate => measuredEstimate = estimate);
            takeoff.Closed += (_, _) => takeoff = null;
        }
        takeoff.Activate();
        return Task.CompletedTask;
    }

    // The takeoff window belongs to one project that may be changed; it goes when that is no longer the open one.
    private void CloseTakeoffOfOtherProject()
    {
        if (takeoff is { } window && (readOnly || project is null || window.ProjectPath != projectPath)) window.Close();
    }

    /// <summary>Shows measurements saved in the takeoff window once this window is used again.</summary>
    private void ShowMeasured(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated || busy || dialogOpen || measuredEstimate is not { } changed) return;
        measuredEstimate = null;
        if (tabEstimate is not { } estimate || estimate.Id != changed || hasPendingEdit?.Invoke() == true) return;
        try
        {
            if (activeSection == "draft") ShowDraft(estimate);
            else if (activeSection == "price") ShowPrice(estimate);
            else return;
            ReportStatus("Updated with the measurements from the drawing.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Data.Common.DbException or InvalidDataException)
        {
            App.Log.Error("takeoff update", error);
            ReportStatus(error.Message);
        }
    }

}
