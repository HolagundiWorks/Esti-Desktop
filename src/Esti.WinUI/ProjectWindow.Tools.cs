using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private SorReferenceWindow? sorReference;
    private CalculatorWindow? calculator;

    private Func<ProjectSpecification, bool>? addReferenceSpecification;

    private void OpenSorReference(object sender, RoutedEventArgs args)
    {
        if (sorReference is null)
        {
            var versions = rates.Versions().Where(RateCard.IsMainVersion).ToArray();
            if (versions.Length == 0) { ReportStatus("No SOR rate versions are available."); return; }
            sorReference = new SorReferenceWindow(rates, versions, versions[^1], ShellRoot.ActualTheme, AddFromReference);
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
        if (project is null || projectPath is null) return "Open a project to add a specification.";
        if (readOnly) return "The project is open read-only.";
        if (project.Details.Profile.SpecificationsFrozenAt is not null) return "The project specifications are frozen.";
        if (MeasurementTemplate.ForRateUnit(row.Get("unit")).Count == 0)
            return $"The unit for {row.Code} is unsupported for measurement.";
        if (addReferenceSpecification is null && hasPendingEdit?.Invoke() == true)
            return "Finish editing or return to specification selection, then add the SOR item again.";

        var message = "";
        await Run(() =>
        {
            var specification = ToSpecification(row, version);
            if (addReferenceSpecification is null) ShowSpecifications();
            var added = addReferenceSpecification?.Invoke(specification) == true;
            message = activeSection == "elements"
                ? added ? $"Selected {row.Code}. Save family specifications to retain it."
                    : $"{row.Code} is already selected or its unit is incompatible with this family."
                : added ? $"Added {row.Code} to project specifications. Save the list to retain it."
                    : $"{row.Code} is already in project specifications.";
            ReportStatus(message);
            return Task.CompletedTask;
        });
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
