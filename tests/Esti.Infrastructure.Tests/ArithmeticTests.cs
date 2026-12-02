using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class ArithmeticTests
{
    [Theory]
    [InlineData("2 + 3 × 4", "14")]
    [InlineData("(2 + 3) * 4", "20")]
    [InlineData("12 × 1.8 × 1.8 × 1.5", "58.320")]
    [InlineData("10 ÷ 4", "2.5")]
    [InlineData("0.1 + 0.2", "0.3")]
    [InlineData("-3 − -2", "-1")]
    [InlineData("200 × 18%", "36")]
    [InlineData("ROUND(10 / 3, 2)", "3.33")]
    [InlineData("round(2.345, 2)", "2.35")]
    public void EvaluatesInDecimal(string expression, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), Arithmetic.Evaluate(expression));

    [Theory]
    [InlineData("")]
    [InlineData("2 +")]
    [InlineData("(2 + 3")]
    [InlineData("2 3")]
    [InlineData("1.2.3")]
    [InlineData("ROUND(1, 2.5)")]
    [InlineData("A + 1")]
    public void RejectsMalformedExpressions(string expression) =>
        Assert.Throws<FormatException>(() => Arithmetic.Evaluate(expression));

    [Fact]
    public void RejectsDivisionByZeroAndOverflow()
    {
        Assert.Throws<DivideByZeroException>(() => Arithmetic.Evaluate("1 / (2 - 2)"));
        Assert.Throws<OverflowException>(() => Arithmetic.Evaluate("79228162514264337593543950335 * 10"));
    }
}
