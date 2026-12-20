using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    // Standard pattern for a saved record that is edited in place: it opens read-only, the Edit command sits at the top
    // of the page, and choosing it unlocks the inputs and shows the bottom-right action bar with Cancel before Save.
    // Call this after the page has set its form actions, which it takes over until Edit is chosen.
    private Button? UseViewMode(FrameworkElement content, string editLabel, Func<Task> reload)
    {
        if (readOnly || FormCommands.Content is not Panel actions) return null;
        var restore = LockInputs(content);
        FormCommandBand.Visibility = Visibility.Collapsed;
        Button? edit = null;
        edit = Action(editLabel, () =>
        {
            restore();
            edit!.Visibility = Visibility.Collapsed;
            actions.Children.Insert(0, Action("Cancel", async () => { if (await CanLeave()) await reload(); }));
            FormCommandBand.Visibility = Visibility.Visible;
            return Task.CompletedTask;
        }, true);
        return edit;
    }
    // Locks every input below the element and returns a function that restores each control's previous state.
    private static Action LockInputs(DependencyObject root)
    {
        var undo = new List<Action>();
        Walk(root);
        return () => undo.ForEach(action => action());

        void Walk(DependencyObject node)
        {
            switch (node)
            {
                case TextBox box:
                    var wasReadOnly = box.IsReadOnly;
                    box.IsReadOnly = true;
                    undo.Add(() => box.IsReadOnly = wasReadOnly);
                    return;
                case ComboBox or CheckBox or RadioButton or ToggleSwitch or NumberBox or CalendarDatePicker or DatePicker or Slider:
                    var control = (Control)node;
                    var wasEnabled = control.IsEnabled;
                    control.IsEnabled = false;
                    undo.Add(() => control.IsEnabled = wasEnabled);
                    return;
            }
            switch (node)
            {
                case Panel panel: foreach (var child in panel.Children) Walk(child); break;
                case Border { Child: { } child }: Walk(child); break;
                case TabView tabs: foreach (var tab in tabs.TabItems.OfType<DependencyObject>()) Walk(tab); break;
                case ContentControl { Content: DependencyObject child }: Walk(child); break;
                case ItemsControl items: foreach (var item in items.Items.OfType<DependencyObject>()) Walk(item); break;
            }
        }
    }
}
