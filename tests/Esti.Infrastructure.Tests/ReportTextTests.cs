using Esti.Infrastructure.Reports;
using Xunit;
using SkiaSharp;

namespace Esti.Infrastructure.Tests;

public sealed class ReportTextTests
{
    [Theory]
    [InlineData("Slump ≤ 100 mm → pumped")]
    [InlineData("ಕಾಂಕ್ರೀಟ್")]
    public void TextTheReportFontLacksIsSetInAnInstalledFont(string text)
    {
        // The Skia build for other systems cannot look up installed fonts.
        if (!OperatingSystem.IsWindows()) return;
        using var face = SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "NotoSans-Regular.ttf"));
        using var font = new SKFont(face, 8.5f);
        Assert.False(font.ContainsGlyphs(text));
        using var other = ReportText.Fallback(font, text);
        Assert.NotNull(other);
        Assert.True(other.ContainsGlyphs(text));
        Assert.Equal(font.Size, other.Size);
    }

    [Theory]
    [InlineData("Plain text")]
    [InlineData("₹ 1,234.50 per m³ – 20 × 40 ± ½ °C φ")]
    public void OrdinaryReportTextStaysInNotoSans(string text)
    {
        using var face = SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "NotoSans-Regular.ttf"));
        using var font = new SKFont(face, 8.5f);
        Assert.Null(ReportText.Fallback(font, text));
    }
}
