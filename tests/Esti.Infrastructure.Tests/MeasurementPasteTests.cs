using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class MeasurementPasteTests
{
    [Fact]
    public void ReadsSpreadsheetRowsInTableOrder()
    {
        var result = MeasurementPaste.Parse("Footing F1\tno\t4\t1.2\t1.2\t0.45\r\nOpening\tYes\t\t1\t\t2.1\r\n");
        Assert.Null(result.Error);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(["1.2", "1.2", "0.45"], result.Rows[0].Dimensions);
        Assert.True(result.Rows[1].Deduct);
        Assert.Equal("1", result.Rows[1].Count);
        Assert.Equal(["1", "", "2.1"], result.Rows[1].Dimensions);
    }

    [Fact]
    public void ShortLinesAndBlankLinesAreAccepted()
    {
        var result = MeasurementPaste.Parse("Hall\n\n\tTrue\t2\n");
        Assert.Null(result.Error);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Hall", result.Rows[0].Description);
        Assert.Equal("1", result.Rows[0].Count);
        Assert.True(result.Rows[1].Deduct);
        Assert.Equal("2", result.Rows[1].Count);
    }

    [Fact]
    public void QuotedFieldsKeepTabsAndLineBreaks()
    {
        var result = MeasurementPaste.Parse("\"North wall\r\nground \"\"floor\"\"\"\t\t1\t3");
        Assert.Null(result.Error);
        Assert.Equal("North wall\nground \"floor\"", result.Rows[0].Description);
        Assert.Equal("3", result.Rows[0].Dimensions[0]);
    }

    [Theory]
    [InlineData("", "nothing to paste")]
    [InlineData("  \n\t\n", "nothing to paste")]
    [InlineData("A\tmaybe", "line 1: Deduct")]
    [InlineData("A\tno\t1\t1\t1\t1\textra", "at most 6 columns")]
    [InlineData("ok\n\"open", "invalid quoted field")]
    public void RejectsInvalidInputWithTheLineNumber(string text, string expected)
    {
        var result = MeasurementPaste.Parse(text);
        Assert.Empty(result.Rows);
        Assert.Contains(expected, result.Error);
    }

    [Fact]
    public void RejectsOversizedPastes()
    {
        Assert.Contains("256,000", MeasurementPaste.Parse(new string('a', 256_001)).Error);
        Assert.Contains("500 rows", MeasurementPaste.Parse(string.Join('\n', Enumerable.Repeat("x", 501))).Error);
    }
}
