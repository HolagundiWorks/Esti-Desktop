using System.Globalization;
using System.Text;

namespace Esti.Infrastructure;

/// <summary>
/// A small local diagnostic log: one file per day under the app data folder, at most <see cref="MaxBytesPerFile"/>
/// per file and <see cref="KeepFiles"/> files. It records operations, timings and errors for troubleshooting. It never
/// leaves the computer, and the user profile path is masked so exported logs do not reveal the account name.
/// </summary>
public sealed class DiagnosticLog
{
    public const long MaxBytesPerFile = 1024 * 1024;
    public const int KeepFiles = 7;

    private readonly string folder;
    private readonly object gate = new();
    private readonly Func<DateTimeOffset> clock;
    private static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public DiagnosticLog(string folder, Func<DateTimeOffset>? clock = null)
    {
        this.folder = folder;
        this.clock = clock ?? (() => DateTimeOffset.Now);
    }

    public string Folder => folder;

    public void Info(string category, string message) => Write("INFO", category, message);

    public void Timing(string operation, TimeSpan elapsed, string detail = "") =>
        Write("TIME", operation, $"{elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture)} ms{(detail.Length > 0 ? $" · {detail}" : "")}");

    public void Error(string category, Exception error) =>
        Write("ERROR", category, $"{error.GetType().FullName}: {error.Message}{Environment.NewLine}{error.StackTrace}");

    /// <summary>Log files, newest first.</summary>
    public IReadOnlyList<string> Files() => Directory.Exists(folder)
        ? Directory.GetFiles(folder, "esti-*.log").OrderByDescending(file => file, StringComparer.Ordinal).ToArray()
        : [];

    private void Write(string level, string category, string message)
    {
        try
        {
            lock (gate)
            {
                Directory.CreateDirectory(folder);
                var now = clock();
                var file = Path.Combine(folder, $"esti-{now:yyyyMMdd}.log");
                if (File.Exists(file) && new FileInfo(file).Length >= MaxBytesPerFile) return;
                var line = $"{now:yyyy-MM-ddTHH:mm:ss.fffzzz} {level} [{category}] {Mask(message)}{Environment.NewLine}";
                File.AppendAllText(file, line, Encoding.UTF8);
                Prune();
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void Prune()
    {
        foreach (var old in Files().Skip(KeepFiles))
        {
            try { File.Delete(old); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string Mask(string text) =>
        Profile.Length > 3 ? text.Replace(Profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase) : text;
}
