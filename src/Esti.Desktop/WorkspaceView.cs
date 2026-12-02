using System.Windows;
using System.Windows.Controls;

namespace Esti.Desktop;

public class WorkspaceView : UserControl
{
    public string Title { get; set; } = "";
    protected MainWindow Shell => (MainWindow)System.Windows.Application.Current.MainWindow;
    internal virtual bool CanLeave() => true;

    public Task<bool> ShowInWorkspace() =>
        ((MainWindow)System.Windows.Application.Current.MainWindow).PushWorkspace(this);

    protected void Finish(bool result = false) => Shell.PopWorkspace(this, result);
}
