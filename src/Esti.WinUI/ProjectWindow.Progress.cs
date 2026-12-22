using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Runs file work off the UI thread. Work that takes a moment shows a Carbon loading dialog that blocks input.</summary>
public sealed partial class ProjectWindow
{
    private async Task<T> Working<T>(string title, Func<T> work)
    {
        var task = Task.Run(work);
        // Quick work finishes without a flash of progress.
        if (await Task.WhenAny(task, Task.Delay(300)) == task || dialogOpen) return await task;
        var dialog = new ContentDialog
        {
            Title = title, XamlRoot = ShellRoot.XamlRoot,
            Content = new ProgressBar { IsIndeterminate = true, MinWidth = 320 }
        };
        dialog.Closing += (_, args) => args.Cancel = !task.IsCompleted;
        var shown = ShowDialogAsync(dialog);
        try { return await task; }
        finally
        {
            dialog.Hide();
            await shown;
        }
    }

    private Task Working(string title, Action work) => Working(title, () => { work(); return true; });
}
