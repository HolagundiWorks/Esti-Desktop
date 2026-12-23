using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static readonly string ProductVersion = typeof(App).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "Development build";
    private static readonly (string Title, string File)[] HelpTopics =
    [
        ("ESTI-Builder guide", "builder.md"), ("Quick start", "quick-start.md"), ("User manual", "manual.md"),
        ("Keyboard shortcuts", "desktop-ux.md"), ("Install and migrate", "installation.md"),
        ("Backup and recovery", "backup-and-recovery.md"), ("Troubleshooting", "troubleshooting.md"),
        ("Support policy", "SUPPORT.md"), ("What's new", "CHANGELOG.md"), ("Privacy", "PRIVACY.md"),
        ("Apache 2.0 licence", "LICENSE"), ("Attribution and NOTICE", "NOTICE"),
        ("Third-party notices", "THIRD-PARTY-NOTICES.md"), ("Contributors", "AUTHORS.md")
    ];

    private void ShowSupport(string? initial = null)
    {
        helpTopic = initial;
        var page = Show("support", "Support and help");
        var logo = new Image { Height = 56, HorizontalAlignment = HorizontalAlignment.Left,
            Style = (Style)CarbonDesktop.Resources["WorkspaceBrandImage"] };
        AutomationProperties.SetName(logo, $"{ProductName} logo");
        page.Children.Add(logo);
        page.Children.Add(SectionHeading($"About {ProductName}"));
        page.Children.Add(Label($"Developed by {ToolWindows.DeveloperName}"));
        page.Children.Add(Label(ToolWindows.DeveloperEmail));
        page.Children.Add(Actions(Action("Developer GitHub", () => Launch(ToolWindows.DeveloperGitHub)),
            Action("Email developer", () => Launch($"mailto:{ToolWindows.DeveloperEmail}"))));
        page.Children.Add(Label($"Version {ProductVersion}"));
        page.Children.Add(Label($"{RuntimeInformation.OSDescription} · {RuntimeInformation.ProcessArchitecture} · {RuntimeInformation.FrameworkDescription}"));
        page.Children.Add(Actions(Action("Export diagnostics…", ExportDiagnostics),
            Action("Verify update checksum…", VerifyUpdateChecksum),
            Action("Open release page", () => Launch("https://github.com/HolagundiWorks/Esti-Desktop/releases")),
            Action("Report a problem", () => Launch("https://github.com/HolagundiWorks/Esti-Desktop/issues/new/choose"))));
        if (Directory.Exists(Path.Combine(AppContext.BaseDirectory, "licenses")))
            page.Children.Add(Action("Licences", () =>
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "licenses"))
                    { UseShellExecute = true });
                return Task.CompletedTask;
            }));
        var title = initial ?? (IsBuilder ? "ESTI-Builder guide" : "Quick start");
        var picker = AddChoice(page, "Offline help topic", title, HelpTopics.Select(topic => topic.Title));
        var contents = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Header = "Documentation", HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 280 };
        page.Children.Add(contents);
        void Display()
        {
            var file = HelpTopics.FirstOrDefault(topic => topic.Title == picker.SelectedItem as string).File;
            if (file is null) { contents.Text = ""; return; }
            try
            {
                var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Help", file));
                contents.Text = file.EndsWith(".md", StringComparison.Ordinal) ? ReadableText(text) : text;
            }
            catch (IOException) { contents.Text = "This topic is missing from the installation. Repair the app to restore offline help."; }
            catch (UnauthorizedAccessException) { contents.Text = "Windows denied access to this help file."; }
        }
        picker.SelectionChanged += (_, _) => Display();
        Display();
    }

    /// <summary>Help topics are Markdown files; the reader is a text box, so the markup characters are taken out.</summary>
    private static string ReadableText(string markdown)
    {
        var text = Regex.Replace(markdown, @"\[([^\]]+)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"^#{1,6}[ \t]+", "", RegexOptions.Multiline);
        text = Regex.Replace(text, @"^[ \t]*\|?[ \t]*:?-{3,}[-| :\t]*\r?\n", "", RegexOptions.Multiline);
        return text.Replace("**", "").Replace("`", "");
    }

    private async void OpenContextHelp(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (dialogOpen) return;
        args.Handled = true;
        await Run(async () =>
        {
            if (await CanLeave()) ShowSupport(IsBuilder ? "ESTI-Builder guide" : activeSection == "projects" ? "Quick start" : "User manual");
        });
    }

    private static async Task Launch(string url)
    {
        if (!await Windows.System.Launcher.LaunchUriAsync(new Uri(url)))
            throw new InvalidOperationException("Windows could not open the browser.");
    }

    private async Task VerifyUpdateChecksum()
    {
        var artifact = await PickOpen(".exe", ".zip");
        if (artifact is null) return;
        var checksumFile = await PickOpen(".sha256");
        if (checksumFile is null) return;
        if (new FileInfo(checksumFile).Length > 4096) throw new InvalidDataException("Choose the checksum sidecar for this package.");
        var expected = (await File.ReadAllTextAsync(checksumFile)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (expected is null || expected.Length != 64 || !expected.All(Uri.IsHexDigit))
            throw new InvalidDataException("The checksum file does not contain a SHA-256 value.");
        await using var stream = File.OpenRead(artifact);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream));
        ReportStatus(actual.Equals(expected, StringComparison.OrdinalIgnoreCase)
            ? "Checksum matches. Verify the publisher signature separately before installation."
            : "Checksum mismatch. Do not install this package.");
    }

    private async Task ExportDiagnostics()
    {
        var path = await PickSave(".zip", "ESTI diagnostics", "ESTI-diagnostics");
        if (path is null) return;
        var information = new
        {
            Version = ProductVersion, Windows = RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.ProcessArchitecture.ToString(), Runtime = RuntimeInformation.FrameworkDescription,
            Portable = File.Exists(Path.Combine(AppContext.BaseDirectory, "ESTI.portable")),
            DiagnosticFileCount = App.Log.Files().Count
        };
        await Working("Exporting diagnostics…", () =>
        {
            var staging = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var zip = ZipFile.Open(staging, ZipArchiveMode.Create))
                using (var report = zip.CreateEntry("system-information.json").Open())
                    JsonSerializer.Serialize(report, information, new JsonSerializerOptions { WriteIndented = true });
                File.Move(staging, path, overwrite: true);
            }
            finally { if (File.Exists(staging)) File.Delete(staging); }
        });
        ReportStatus("Diagnostics saved. Review the bundle before sharing.");
    }
}
