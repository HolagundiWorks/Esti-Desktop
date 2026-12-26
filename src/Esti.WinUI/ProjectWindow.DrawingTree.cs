using System.Diagnostics;
using Esti.Domain;
using Esti.Infrastructure;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The drawing tree that ARTO Sheets keeps, and sending its drawings with a transmittal.</summary>
public sealed partial class ProjectWindow
{
    /// <summary>The tree of the linked project folder, or an explanation of what is needed first.</summary>
    private DrawingRegister Register()
    {
        var owner = project ?? throw new ArgumentException("Open a project first.");
        var link = owner.Details.Profile.Sync
            ?? throw new ArgumentException("Link the project folder first: Project details, Files and backups, Live sync.");
        return DrawingRegister.Read(link.File, owner.Details.Profile.Transmittals);
    }

    private static void OpenFile(string path)
    {
        using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })) { }
    }

    private void ShowDrawingTree()
    {
        if (project is null || projectPath is null) return;
        var page = Show("drawing-tree", "Drawing tree", [.. ProjectBreadcrumbs(), new("Transmittals", ShowTransmittals)]);
        DrawingRegister register;
        try { register = Register(); }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or IOException or Microsoft.Data.Sqlite.SqliteException)
        {
            page.Children.Add(EmptyState("documentation", error.Message));
            return;
        }
        if (register.Sheets.Count == 0)
        {
            page.Children.Add(EmptyState("documentation", "No sheets yet. Make and issue them in ARTO Sheets on this project folder."));
            return;
        }
        var list = new ListView { ItemsSource = register.Sheets, MaxHeight = 480, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Drawing tree");
        AsTable(list, Column<RegisteredSheet>("Group", 1.4, item => item.Group), Column<RegisteredSheet>("Number", 1, item => item.Number),
            Column<RegisteredSheet>("Title", 3, item => item.Title), Column<RegisteredSheet>("Revision", 0.8, item => item.Revision),
            Column<RegisteredSheet>("Issued", 1.2, item => item.Date), Column<RegisteredSheet>("Sent in", 1.6, item => item.SentIn));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open drawing", () =>
        {
            if (list.SelectedItem is not RegisteredSheet sheet) throw new ArgumentException("Select a drawing.");
            OpenFile(register.Pdf(sheet.Number, sheet.Revision)
                ?? throw new ArgumentException("That drawing has no issued PDF in the project folder."));
            return Task.CompletedTask;
        })));
    }

    /// <summary>Lets the user tick issued drawings, and gives them as transmittal documents.</summary>
    private async Task<IReadOnlyList<TransmittalDocument>> PickDrawings()
    {
        var register = Register();
        var issued = register.Sheets.Where(s => register.Pdf(s.Number, s.Revision) is not null).ToList();
        if (issued.Count == 0) throw new ArgumentException("The drawing tree has no issued drawings. Issue them in ARTO Sheets.");
        var boxes = issued.Select(s => (Sheet: s, Box: new CheckBox
        {
            Content = $"{s.Number}  {s.Title}  {s.Revision}" + (s.SentIn.Length > 0 ? $"  (sent in {s.SentIn})" : "")
        })).ToList();
        var panel = new StackPanel();
        foreach (var (_, box) in boxes) panel.Children.Add(box);
        var dialog = new ContentDialog
        {
            Title = "Add drawings", Content = new ScrollViewer { Content = panel, MaxHeight = 440 },
            PrimaryButtonText = "Add", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary,
            XamlRoot = Content.XamlRoot
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return [];
        return boxes.Where(b => b.Box.IsChecked == true)
            .Select(b => new TransmittalDocument(b.Sheet.Number, b.Sheet.Title, b.Sheet.Revision, 1)).ToList();
    }

    /// <summary>Writes the transmittal and its drawings into the project folder, ready to send.</summary>
    private async Task SendTransmittal(Transmittal transmittal)
    {
        var owner = project ?? throw new ArgumentException("Open a project first.");
        if (transmittal.Direction != "Sent") throw new ArgumentException("Only a transmittal that is sent takes drawings with it.");
        var register = Register();
        var cover = ProjectReports.Transmittal(owner.Details, transmittal);
        TransmittalPackage? package = null;
        await Working("Writing the transmittal…", () => package = register.Send(transmittal, cover));
        if (package is null) return;
        ReportStatus($"{transmittal.Reference}: transmittal and {package.Drawings} drawing(s) in {package.Folder}."
            + (package.Missing.Count > 0 ? $" No issued PDF for {string.Join(", ", package.Missing)}." : ""));
        OpenFile(package.Folder);
    }
}
