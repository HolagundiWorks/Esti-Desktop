using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public partial class App : Microsoft.UI.Xaml.Application
{
    private Window? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new ProjectWindow();
        window.Activate();
    }
}
