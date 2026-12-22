using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private bool dialogOpen;

    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        if (dialogOpen) return ContentDialogResult.None;
        dialog.XamlRoot ??= ShellRoot.XamlRoot;
        // The content leaves the dialog before the scroller takes it. An element held by both at once ends the process
        // with a stowed exception when the dialog closes.
        var content = dialog.Content;
        dialog.Content = null;
        // A message given as a string must wrap; inside the scroller it would otherwise be cut off at the edge.
        if (content is string message) content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap };
        var body = content is null ? null : new ScrollViewer
        {
            Content = content,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        dialog.Content = body;
        dialog.FontFamily = CarbonDesktop.Font;
        dialog.FontSize = CarbonDesktop.BodySize;
        if (dialog.PrimaryButtonText is "Remove" or "Discard" or "Delete")
            dialog.PrimaryButtonStyle = (Style)CarbonDesktop.Resources["DangerConfirmationButton"];

        void FitBody()
        {
            dialog.Resources["ContentDialogMaxWidth"] = Math.Clamp(ShellRoot.ActualWidth - WorkspaceSpacing.Major, 1, 480);
            if (body is null) return;
            // Leave room for the title, native padding, and confirmation buttons.
            body.MaxHeight = Math.Clamp(ShellRoot.ActualHeight - 180, 32, 320);
            body.MinHeight = Math.Min(56, body.MaxHeight);
        }
        void FitOnResize(object sender, SizeChangedEventArgs args) => FitBody();

        FitBody();
        ShellRoot.SizeChanged += FitOnResize;
        dialogOpen = true;
        try { return await dialog.ShowAsync(); }
        finally
        {
            dialogOpen = false;
            ShellRoot.SizeChanged -= FitOnResize;
        }
    }
}
