using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ByloProjectFileTests
{
    [Fact]
    public async Task SavesMetadataAndIndependentAuthorityDrafts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{ByloProjectFile.Extension}");
        try
        {
            var details = new ByloProjectDetails("Test site", "Synthetic client", "00123", "05", "Market", "Kalaburagi", "Test village");
            var project = new ByloProjectFile(ByloProjectFile.CurrentVersion, details, "kalaburagi", new()
            {
                ["kalaburagi"] = new(new Dictionary<string, string> { ["north.width"] = "12.5" }),
                ["hospet"] = new(new Dictionary<string, string> { ["northSouth"] = "20" })
            });
            await project.SaveAsync(path);
            var loaded = await ByloProjectFile.LoadAsync(path);
            Assert.Equal(details, loaded.Details);
            Assert.Equal("kalaburagi", loaded.Authority);
            Assert.Equal("12.5", loaded.Forms["kalaburagi"].Values["north.width"]);
            Assert.Equal("20", loaded.Forms["hospet"].Values["northSouth"]);
            await (loaded with { Authority = "hospet", Details = details with { Ward = "06" } }).SaveAsync(path);
            Assert.Equal("06", (await ByloProjectFile.LoadAsync(path)).Details.Ward);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task RefusesUnsupportedFileVersion()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{ByloProjectFile.Extension}");
        try
        {
            await File.WriteAllTextAsync(path, """{"version":99,"details":{},"authority":"","forms":{}}""");
            await Assert.ThrowsAsync<InvalidDataException>(() => ByloProjectFile.LoadAsync(path));
        }
        finally { File.Delete(path); }
    }
}
