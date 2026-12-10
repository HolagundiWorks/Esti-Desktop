using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        var body = new ScrollViewer
        {
            Content = dialog.Content,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        dialog.Content = body;
        dialog.Resources["ContentDialogMaxWidth"] = 480d;
        dialog.FontFamily = CarbonDesktop.Font;
        dialog.FontSize = CarbonDesktop.BodySize;
        if (dialog.PrimaryButtonText is "Remove" or "Discard" or "Delete")
            dialog.PrimaryButtonStyle = (Style)CarbonDesktop.Resources["DangerConfirmationButton"];

        void FitBody()
        {
            // Leave room for the title, native padding, and confirmation buttons.
            body.MaxHeight = Math.Clamp(ShellRoot.ActualHeight - 180, 32, 320);
            body.MinHeight = Math.Min(56, body.MaxHeight);
        }
        void FitOnResize(object sender, SizeChangedEventArgs args) => FitBody();

        FitBody();
        ShellRoot.SizeChanged += FitOnResize;
        try { return await dialog.ShowAsync(); }
        finally { ShellRoot.SizeChanged -= FitOnResize; }
    }
}
