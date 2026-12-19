using System.Text;
using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class TenderCsvTests
{
    [Fact]
    public void ReadsRatesWithBomQuotesAndBlankLines()
    {
        var rates = TenderCsv.Read(new MemoryStream(Encoding.UTF8.GetBytes("\uFEFFitemid, RATE\r\nwork,200\r\n\"extra, 1\",1.50\r\n\r\n")));
        Assert.Equal([new TenderRate("work", 200m), new TenderRate("extra, 1", 1.5m)], rates);
    }

    [Theory]
    [InlineData("", "ItemId,Rate")]
    [InlineData("Id,Rate\n", "ItemId,Rate")]
    [InlineData("ItemId,Rate\na,x\n", "line 2")]
    [InlineData("ItemId,Rate\na,1,2\n", "line 2")]
    [InlineData("ItemId,Rate\n,5\n", "line 2")]
    [InlineData("ItemId,Rate\na,1\nb,1e3\n", "line 3")]
    [InlineData("ItemId,Rate\na,\"1\n", "unclosed quote")]
    public void RejectsMalformedReturns(string text, string expected) =>
        Assert.Contains(expected, Assert.Throws<InvalidDataException>(() => TenderCsv.Parse(text)).Message);

    [Fact]
    public void RejectsOversizedFiles() =>
        Assert.Contains("4 MiB", Assert.Throws<InvalidDataException>(() =>
            TenderCsv.Read(new MemoryStream(new byte[TenderCsv.MaximumBytes + 1]))).Message);
}
