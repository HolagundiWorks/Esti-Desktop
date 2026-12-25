using System.Text;
using SkiaSharp;

namespace Esti.Infrastructure.Reports;

/// <summary>
/// Measures and draws report text. Noto Sans has no arrows or comparison signs and only some scripts, so a text with a
/// character that the report font lacks is set in an installed font that has it.
/// </summary>
internal static class ReportText
{
    public static float WidthOf(this SKFont font, string text)
    {
        using var other = Fallback(font, text);
        return (other ?? font).MeasureText(text);
    }

    public static void Write(this SKCanvas canvas, string text, float x, float y, SKTextAlign align, SKFont font, SKPaint paint)
    {
        using var other = Fallback(font, text);
        canvas.DrawText(text, x, y, align, other ?? font, paint);
    }

    internal static SKFont? Fallback(SKFont font, string text)
    {
        if (Ascii.IsValid(text) || font.ContainsGlyphs(text)) return null;
        var missing = text.EnumerateRunes().First(rune => !font.ContainsGlyph(rune.Value));
        var style = font.Typeface?.FontStyle ?? SKFontStyle.Normal;
        return SKFontManager.Default.MatchCharacter(null, style, null, missing.Value) is { } face ? new SKFont(face, font.Size) : null;
    }
}
