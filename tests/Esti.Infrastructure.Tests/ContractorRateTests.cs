using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ContractorRateTests
{
    [Fact]
    public void RateListsKeepEveryVersionAndRejectStaleOrInvalidPublishing()
    {
        var root = Directory.CreateTempSubdirectory("esti-contractor-rates-");
        try
        {
            var store = new ContractorRateStore(Path.Combine(root.FullName, "rates.json"));
            Assert.Empty(store.Versions("c1"));
            ContractorRateLine[] lines = [new("1.1", "Earthwork", "cum", 250m, "row-1"), new("=2", "Plaster", "sqm", 310.5m)];
            Assert.Equal(1, store.Publish("c1", "Offer", lines, 0).Number);
            Assert.Equal(2, store.Publish("c1", "", [lines[0] with { Rate = 260m }], 1).Number);
            Assert.Throws<InvalidOperationException>(() => store.Publish("c1", "", lines, 1));
            Assert.Throws<ArgumentException>(() => store.Publish("c1", "", [lines[0], lines[0]], 2));
            Assert.Throws<ArgumentException>(() => store.Publish("c1", "", [lines[0] with { Rate = -1 }], 2));
            Assert.Throws<ArgumentException>(() => store.Publish("", "", lines, 0));
            var versions = store.Versions("c1");
            Assert.Equal([250m, 260m], versions.Select(version => version.Lines[0].Rate));
            Assert.Empty(store.Versions("c2"));

            var csv = Path.Combine(root.FullName, "rates.csv");
            ContractorRateStore.ExportCsv(csv, lines.Select(line => (line.Code, line.Description, line.Unit, (decimal?)line.Rate, line.ItemId))
                .Append(("3", "Blank", "m", null, "")));
            Assert.Equal(lines, ContractorRateStore.ReadCsv(csv));

            var work = new AgreementWork("row-1", "9.9", "Earthwork", "cum", "SOR", [], 200m, null);
            Assert.True(lines[0].Prices(work));
            Assert.False(lines[1].Prices(work));
            Assert.True(lines[1].Prices(work with { SourceId = "x", Code = "=2", Unit = "SQM" }));
        }
        finally { root.Delete(true); }
    }
}
