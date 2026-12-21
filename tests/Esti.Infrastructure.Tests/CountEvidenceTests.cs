using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CountEvidenceTests
{
    private static readonly BuildingSetup Setup = new(0, [new("house", "House", [new("base", "Base", -1m, null), new("upper", "Upper", 3m, "base")])]);

    private static DrawingEvidence Count(int points) => new("drawing", "hash", 1, "Count", "each", 1m,
        Enumerable.Range(0, points).Select(index => new DrawingPoint(index, index)).ToArray());

    private static MeasuredElement Column(int count, DrawingEvidence? evidence) =>
        new("column", "C1", MeasuredElementKind.RectangularColumn, "house", "base", null, 3m, .3m, .45m, count, 0, "Fixture")
        { CountEvidence = evidence };

    [Fact]
    public void ACountMatchingItsCalibratedEvidenceMultipliesTheQuantity()
    {
        var single = MeasuredElementQuantities.Calculate(Column(1, null), Setup, null);
        var linked = MeasuredElementQuantities.Calculate(Column(6, Count(6)), Setup, null);

        Assert.Equal(single.Net * 6, linked.Net);
    }

    [Fact]
    public void ACountThatDiffersFromItsEvidenceIsRejected()
    {
        var error = Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Column(5, Count(6)), Setup, null));
        Assert.Contains("count", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OnlyCountEvidenceInEachUnitsCanBeLinkedAsACount()
    {
        var length = new DrawingEvidence("drawing", "hash", 1, "Length", "m", 1m, [new(0, 0), new(6, 0)]);
        Assert.Throws<ArgumentException>(() => MeasuredElementQuantities.Calculate(Column(6, length), Setup, null));
    }

    [Fact]
    public void LinkedCountEvidenceTravelsWithTheEstimateDraftRow()
    {
        var profile = new ProjectProfile
        {
            BuildingSetup = Setup,
            ElementSetup = new ElementSetup("esti-elements", 1, [new("rcc-vertical", true, null)]),
            MeasuredElements = [Column(6, Count(6))]
        };
        var project = new Project("p", new ProjectDetails("N", "Synthetic", "", "") { Profile = profile }, 1);

        var (_, items) = ElementEstimateDraft.Build(project);

        var drawing = items.Select(item => item.SourceDrawing).OfType<DrawingEvidence>().First();
        Assert.Equal("Count", drawing.Mode);
        Assert.Equal(6m, drawing.Quantity());
    }
}
