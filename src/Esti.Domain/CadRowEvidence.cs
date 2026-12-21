namespace Esti.Domain;

/// <summary>
/// The Esti CAD Kit takeoff row a measured element's length or count was taken from. It identifies the drawing, the instance mark
/// and the geometry hash the kit recorded, so a changed drawing can be told apart from the one that was measured.
/// </summary>
public sealed record CadRowEvidence(string DrawingId, string Mark, string Unit, decimal Quantity, string GeometryHash,
    string FileHash, string Source)
{
    public const string LengthUnit = "m";
    public const string CountUnit = "nr";
    public const string AreaUnit = "m2";

    public string Key => $"{DrawingId}|{Mark.Trim()}".ToUpperInvariant();

    /// <summary>Throws unless the evidence is a complete row measured in <paramref name="unit"/> with a positive quantity.</summary>
    public CadRowEvidence Validated(string unit)
    {
        if (!Guid.TryParseExact(DrawingId, "D", out var id) || id == Guid.Empty || string.IsNullOrWhiteSpace(Mark) ||
            string.IsNullOrWhiteSpace(Source) || !IsHash(GeometryHash) || !IsHash(FileHash))
            throw new ArgumentException("The CAD row needs a drawing identity, mark, source and SHA-256 hashes.");
        if (Unit != unit || Quantity <= 0)
            throw new ArgumentException($"The CAD row must be a positive quantity in {unit}.");
        if (unit == CountUnit && Quantity != decimal.Truncate(Quantity))
            throw new ArgumentException("A CAD count must be a whole number.");
        return this;
    }

    public string Describe() => $"CAD {Mark} · drawing {DrawingId} · source {Source} · geometry SHA-256 {GeometryHash}";

    private static bool IsHash(string value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
}
