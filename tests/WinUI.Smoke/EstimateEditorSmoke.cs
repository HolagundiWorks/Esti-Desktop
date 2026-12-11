using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Appearance = Esti.Infrastructure.SqliteProjectHistory.Appearance;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    internal async Task RunEstimateUiSmoke(string report)
    {
        var reportLines = new List<string>();
        int code = 1;
        try
        {
            await Until(() => ShellRoot.XamlRoot is not null && ShellRoot.ActualWidth > 0, "window layout");
            Require(File.Exists(Path.Combine(AppContext.BaseDirectory, "ESTI.portable")), "isolated portable profile");
            var fixture = Path.Combine(Path.GetDirectoryName(report)!, "estimate-editor-fixture.esti");
            workbook.Create(fixture, new ProjectDetails("SMOKE", "Synthetic estimate UI project", "", ""));
            Open(fixture, false);
            ShowEstimates();

            var register = (StackPanel)((ScrollViewer)Workspace.Content).Content;
            var routes = register.Children.OfType<Expander>().Single();
            routes.IsExpanded = true;
            var manual = ((Panel)routes.Content).Children.OfType<Button>()
                .Single(b => AutomationProperties.GetName(b) == "New manual estimate" ||
                             Equals(b.Content, "New manual estimate"));
            await Until(() => manual.IsLoaded && manual.ActualWidth > 0, "manual estimate command");
            Invoke(manual);
            await Until(() => Editor() is { ActualWidth: > 0 }, "estimate editor");
            var editor = Editor()!;
            var name = (TextBox)editor.FindName("NameField");
            var type = (ComboBox)editor.FindName("TypeField");
            var purpose = (TextBox)editor.FindName("PurposeField");
            var viewport = (Grid)editor.FindName("Viewport");

            Invoke(Commands().Last());
            await Until(() => name.Description is not null && Status.Text == "Enter an estimate name.", "required-name feedback");
            Require(workbook.OpenReadOnly(fixture).Estimates.Count == 0, "invalid entry makes no write");
            reportLines.Add("PASS: native create command validates a blank estimate name without writing.");

            name.Text = "Synthetic estimate";
            type.SelectedItem = EstimateType.Civil;
            purpose.Text = "CI construction estimate";
            await Until(() => name.Description is null, "clear required-name feedback");

            Resize(1120);
            await Until(() => viewport.ActualWidth >= 672 && Position(type).X > Position(name).X &&
                             Math.Abs(Position(type).Y - Position(name).Y) < 2, "wide viewport pairs name and type");
            Resize(560);
            await Until(() => viewport.ActualWidth is > 0 and < 672 && Position(type).Y > Position(name).Y &&
                             Math.Abs(Position(type).X - Position(name).X) < 2, "compact viewport stacks fields");
            Require(editor.Read() == new EstimateDetails("Synthetic estimate", EstimateType.Civil, "CI construction estimate"),
                "resize preserves field values");
            reportLines.Add("PASS: actual wide and compact WinUI layouts pair and stack fields without losing values.");

            appearance = Appearance.Light;
            ApplyAppearance();
            await Until(() => HasBackground(viewport, 0xf4), "Gray 10 background");
            appearance = Appearance.Dark;
            ApplyAppearance();
            await Until(() => HasBackground(viewport, 0x16), "Gray 100 background");
            reportLines.Add("PASS: live Light and Dark preferences resolve the shared Carbon backgrounds.");

            Invoke(Commands().Last());
            await Until(() => workbook.OpenReadOnly(fixture).Estimates.Count == 1, "new estimate write");
            var created = workbook.OpenReadOnly(fixture).Estimates.Single();
            Require(created.Details == new EstimateDetails("Synthetic estimate", EstimateType.Civil, "CI construction estimate"),
                "three saved create fields");

            Open(fixture, false);
            ShowEstimates(created.Id);
            var editRegister = (StackPanel)((ScrollViewer)Workspace.Content).Content;
            var edit = FindButton(editRegister, "Edit estimate");
            await Until(() => edit.IsLoaded && edit.IsEnabled, "registered estimate can be edited");
            Invoke(edit);
            await Until(() => Editor() is { ActualWidth: > 0 }, "reopened estimate editor");
            var reopened = Editor()!;
            Require(reopened.Read() == created.Details, "opened form reads all saved values");
            ((TextBox)reopened.FindName("PurposeField")).Text = "Edited purpose";
            Invoke(Commands().Last());
            await Until(() => workbook.OpenReadOnly(fixture).Estimates.Single().Details.Purpose == "Edited purpose",
                "edit persisted");
            var modified = workbook.OpenReadOnly(fixture).Estimates.Single();
            EditEstimate(modified);
            await Until(() => Editor() is { ActualWidth: > 0 }, "editor before cancel");
            ((TextBox)Editor()!.FindName("PurposeField")).Text = "Cancelled purpose";
            Invoke(Commands().First());
            await Until(() => Editor() is null, "cancel returns to register");
            Require(workbook.OpenReadOnly(fixture).Estimates.Single() == modified, "cancel does not write");
            reportLines.Add("PASS: create, reopen, edit and cancel preserve the expected workbook state.");
            reportLines.Add("NOT COVERED: physical keyboard shortcuts, Windows High Contrast, scaling and other estimate creation routes.");
            code = 0;

            Point Position(FrameworkElement field) => field.TransformToVisual(editor).TransformPoint(new Point(0, 0));
        }
        catch (Exception error)
        {
            reportLines.Add("FAIL: " + error);
            reportLines.Add("STATUS: " + Status.Text);
        }
        finally
        {
            File.WriteAllLines(report, reportLines);
            Environment.Exit(code);
        }
    }

    private EstimateDetailsForm? Editor() => (Workspace.Content as ScrollViewer)?.Content as EstimateDetailsForm;

    private IEnumerable<Button> Commands() => ((Panel)FormCommands.Content).Children.OfType<Button>();

    private static Button FindButton(DependencyObject container, string name)
    {
        return Search(container) ?? throw new InvalidOperationException("Missing button: " + name);
        Button? Search(DependencyObject node)
        {
            if (node is Button b && (AutomationProperties.GetName(b) == name || Equals(b.Content, name))) return b;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                if (Search(VisualTreeHelper.GetChild(node, i)) is { } button) return button;
            return null;
        }
    }

    private void Resize(double dip)
    {
        var scale = ShellRoot.XamlRoot.RasterizationScale;
        AppWindow.Resize(new SizeInt32((int)(dip * scale), (int)(720 * scale)));
    }

    private static bool HasBackground(Grid element, byte expected) => element.Background is SolidColorBrush brush &&
        brush.Color.R == expected && brush.Color.G == expected && brush.Color.B == expected;

    private static void Invoke(Button button)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(button) ?? FrameworkElementAutomationPeer.CreatePeerForElement(button);
        if (peer?.GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke)
            throw new InvalidOperationException("The native command does not expose an Invoke provider.");
        invoke.Invoke();
    }

    private static async Task Until(Func<bool> ready, string checkpoint)
    {
        for (int i = 0; i < 100; i++)
        {
            if (ready()) return;
            await Task.Delay(100);
        }
        throw new InvalidOperationException("Timed out at " + checkpoint);
    }

    private static void Require(bool condition, string checkpoint)
    {
        if (!condition) throw new InvalidOperationException("Assertion failed: " + checkpoint);
    }
}
