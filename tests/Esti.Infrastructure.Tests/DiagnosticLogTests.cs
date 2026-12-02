using Esti.Infrastructure;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class DiagnosticLogTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("esti-log-").FullName;

    [Fact]
    public void WritesTimingsAndErrorsWithTheProfilePathMasked()
    {
        var log = new DiagnosticLog(folder);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        log.Timing("page draft", TimeSpan.FromMilliseconds(1655), "500 items");
        log.Error("unhandled", new IOException($"Cannot open {Path.Combine(profile, "Documents", "client.esti")}"));
        var text = File.ReadAllText(Assert.Single(log.Files()));
        Assert.Contains("TIME [page draft] 1655 ms · 500 items", text);
        Assert.Contains("ERROR [unhandled] System.IO.IOException", text);
        Assert.Contains("%USERPROFILE%", text);
        Assert.DoesNotContain(profile, text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StopsAtTheSizeCapAndKeepsOnlyRecentDays()
    {
        var day = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var log = new DiagnosticLog(folder, () => day);
        var line = new string('x', 10_000);
        for (var index = 0; index < 200; index++) log.Info("bulk", line);
        Assert.InRange(new FileInfo(Assert.Single(log.Files())).Length, DiagnosticLog.MaxBytesPerFile, DiagnosticLog.MaxBytesPerFile + 20_000);

        for (var offset = 1; offset <= 10; offset++)
        {
            day = day.AddDays(1);
            log.Info("day", $"{offset}");
        }
        var files = log.Files();
        Assert.Equal(DiagnosticLog.KeepFiles, files.Count);
        Assert.EndsWith("esti-20261211.log", files[0]);
    }

    [Fact]
    public void AnUnwritableFolderNeverThrows()
    {
        var blocked = Path.Combine(folder, "blocked");
        File.WriteAllText(blocked, "a file where the log folder should be");
        new DiagnosticLog(blocked).Info("test", "ignored");
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}
