using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private void ShowComponentGallery()
    {
        var page = Show("settings", "Component gallery", [new("Settings", ShowAppearance)], showProjectTabs: false);
        var result = Label("Use Tab to check focus and Space to activate a focused button.");
        AutomationProperties.SetLiveSetting(result, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var primary = Action("Primary action", () =>
        {
            result.Text = "Primary action activated.";
            return Task.CompletedTask;
        }, primary: true);
        var secondary = Action("Secondary action", () =>
        {
            result.Text = "Secondary action activated.";
            return Task.CompletedTask;
        });
        var disabled = new Button { Content = "Disabled action", IsEnabled = false };
        carbonDesktop.StyleButton(disabled);
        var commands = new StackPanel { Spacing = WorkspaceSpacing.Related, Children =
        {
            SectionHeading("Commands"), ToolWindows.Divider(), Actions(primary, secondary, disabled), result
        } };

        var reference = new TextBox { Header = "Item reference" };
        var unit = new ComboBox { Header = "Unit", ItemsSource = new[] { "m", "m²", "m³" }, SelectedIndex = 0 };
        var include = new CheckBox { Content = "Include in estimate", IsChecked = true };
        var quantities = new ToggleSwitch { Header = "Show quantities" };
        var disableFields = new CheckBox { Content = "Disable sample fields" };
        void UpdateFieldStates()
        {
            var enabled = disableFields.IsChecked != true;
            reference.IsEnabled = unit.IsEnabled = include.IsEnabled = quantities.IsEnabled = enabled;
        }
        disableFields.Checked += (_, _) => UpdateFieldStates();
        disableFields.Unchecked += (_, _) => UpdateFieldStates();
        var validation = new InfoBar
        {
            Title = "Item reference is required",
            Severity = InfoBarSeverity.Error,
            IsClosable = false
        };
        var validate = Action("Validate fields", () =>
        {
            validation.IsOpen = string.IsNullOrWhiteSpace(reference.Text);
            if (validation.IsOpen) reference.Focus(FocusState.Programmatic);
            return Task.CompletedTask;
        });
        reference.TextChanged += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(reference.Text)) validation.IsOpen = false;
        };
        var inputs = new StackPanel { Spacing = WorkspaceSpacing.Related, Children =
        {
            SectionHeading("Fields and selection"), ToolWindows.Divider(), disableFields, reference, unit,
            include, quantities,
            new TextBox { Header = "Read-only reference", Text = "ESTI-001", IsReadOnly = true },
            validate, validation
        } };

        var feedback = new StackPanel { Spacing = WorkspaceSpacing.Related, Children =
        {
            SectionHeading("Feedback"), ToolWindows.Divider()
        } };
        foreach (var (severity, title) in new[]
        {
            (InfoBarSeverity.Informational, "Information"),
            (InfoBarSeverity.Success, "Success"),
            (InfoBarSeverity.Warning, "Warning"),
            (InfoBarSeverity.Error, "Error")
        })
            feedback.Children.Add(new InfoBar { Severity = severity, Title = title, IsOpen = true, IsClosable = false });

        page.Children.Add(Compose(WorkspaceComposition.Paired, commands, inputs));
        page.Children.Add(feedback);
        page.Children.Add(WorkspaceCharts.Columns("Sample bill amounts (INR)",
            [("RA 1", 12000m), ("RA 2", 18500m), ("RA 3", 14250m)]));
        page.Children.Add(Label("Sample amounts (INR) · RA 1 12,000.00 · RA 2 18,500.00 · RA 3 14,250.00"));
    }
}
