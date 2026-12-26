using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class LinkedQuantitiesTests
{
    private static MeasurementRow Row(string id, string nos, string a, string b, string c, bool deduct = false) =>
        new(id, id, deduct, nos, a, b, c, "", "");

    private static DraftItem Item(string id, string template, params MeasurementRow[] rows) =>
        new(id, "", "", id, template, null, null, rows);

    // 10 × 3 m wall with a small vent (0.36 m²), a door (1.89 m²) and a large opening (4 m²).
    private static DraftItem Wall() => Item("wall", "masonry", Row("w", "1", "10", "0.23", "3"),
        Row("vent", "1", "0.6", "0.23", "0.6", true), Row("door", "1", "0.9", "0.23", "2.1", true),
        Row("big", "1", "2", "0.23", "2", true));

    private static decimal Net(IReadOnlyList<DraftItem> items, string id) =>
        MeasurementCalculator.Calculate(items.Single(item => item.Id == id)).Net!.Value;

    [Theory]
    [InlineData(1, LinkOpenings.ThisFace, 24.11)]
    [InlineData(1, LinkOpenings.OtherFace, 26.00)]
    [InlineData(1, LinkOpenings.Half, 25.055)]
    [InlineData(1, LinkOpenings.Full, 23.75)]
    [InlineData(2, LinkOpenings.ThisFace, 50.11)]
    [InlineData(2, LinkOpenings.Full, 47.50)]
    public void PlasterFollowsTheWallWithTheOpeningRuleAndPaintFollowsPlaster(int faces, LinkOpenings openings, double expected)
    {
        var items = LinkedQuantities.Apply([Wall(),
            Item("paint", "wall") with { Link = new("plaster") },
            Item("plaster", "area") with { Link = new("wall", faces, openings) }]);
        Assert.Equal((decimal)expected, Net(items, "plaster"));
        Assert.Equal((decimal)expected, Net(items, "paint"));
        // Applying again changes nothing.
        Assert.Equal((decimal)expected, Net(LinkedQuantities.Apply(items), "paint"));
    }

    [Fact]
    public void ChangingTheWallMovesTheChainAndTypedRowsStay()
    {
        var items = LinkedQuantities.Apply([Wall(),
            Item("plaster", "wall", Row("extra", "1", "1", "1", "")) with { Link = new("wall", 1, LinkOpenings.Full) }]);
        var longer = items.Select(item => item.Id == "wall"
            ? item with { Rows = item.Rows.Select(row => row.Id == "w" ? row with { A = "12" } : row).ToArray() } : item).ToArray();
        Assert.Equal(30.75m, Net(LinkedQuantities.Apply(longer), "plaster"));

        var unlinked = LinkedQuantities.Apply(longer.Where(item => item.Id != "wall").ToArray()).Single();
        Assert.Null(unlinked.Link);
        Assert.All(unlinked.Rows, row => Assert.Null(row.LinkedFrom));
    }

    [Fact]
    public void FlooringAndCeilingFollowASlabWithItsCutOutsDeducted()
    {
        var slab = Item("slab", "slab", Row("s", "2", "5", "4", "0.15"), Row("duct", "2", "0.5", "0.5", "0.15", true));
        var items = LinkedQuantities.Apply([slab, Item("floor", "floor") with { Link = new("slab", 1, LinkOpenings.Full) },
            Item("both", "area") with { Link = new("slab", 2) }, Item("paint", "floor") with { Link = new("floor") }]);
        // 2 × (5 × 4) less 2 × 0.25: no small-opening rule applies on plan, whatever the link was saved with.
        Assert.Equal([39.5m, 79m, 39.5m], new[] { "floor", "both", "paint" }.Select(id => Net(items, id)));

        DrawingEvidence Drawn(string mode, string parameter, decimal[] factors, params DrawingPoint[] points) =>
            new("d", "h", 1, mode, "m³", 0.001m, points) { Factors = factors, Parameter = parameter };
        DraftItem From(DrawingEvidence evidence) => Item("slab", "slab", Row("s", "1", "", "", "") with { Evidence = evidence });
        decimal Floor(DrawingEvidence evidence) => Net(LinkedQuantities.Apply([From(evidence), Item("floor", "floor") with { Link = new("slab") }]), "floor");
        Assert.Equal(12m, Floor(Drawn("Area", "Area", [0.15m], new(0, 0), new(4000, 0), new(4000, 3000), new(0, 3000))));
        Assert.Equal(12m, Floor(Drawn("Length", "Length", [3m, 0.15m], new(0, 0), new(4000, 0))));
        Assert.Throws<InvalidOperationException>(() => Floor(Drawn("Length", "Length", [3m], new(0, 0), new(4000, 0))));
    }

    [Fact]
    public void ASavedChainGivesAnotherWallTheSameFinishes()
    {
        DraftItem[] items = [Wall(), Item("inside", "wall") with { Link = new("wall") },
            Item("paint", "area") with { Link = new("inside") }, Item("outside", "wall") with { Link = new("wall", 1, LinkOpenings.OtherFace) }];
        var chain = LinkChain.From(" Finishes ", items, "wall");
        Assert.Equal(["inside", "outside", "paint"], chain.Items.Select(item => item.Description));

        var second = Wall() with { Id = "second" };
        var added = LinkedQuantities.Apply(chain.AddTo([.. items, second], "second"));
        Assert.Equal(8, added.Count);
        Assert.Equal([24.11m, 26m, 24.11m], added.Skip(5).Select(item => Net(added, item.Id)));

        Assert.Throws<ArgumentException>(() => LinkChain.From("x", items, "inside"));
        Assert.Throws<ArgumentException>(() => LinkChain.From("x", [Wall()], "wall"));
        Assert.Throws<ArgumentException>(() => chain.AddTo([Item("slab", "slab")], "slab"));
        Assert.Throws<ArgumentException>(() => LinkChain.Checked(chain with { Items = [chain.Items[0] with { Follows = 0 }] }));

        var folder = Directory.CreateTempSubdirectory("esti-chains").FullName;
        try
        {
            var file = Path.Combine(folder, "link-chains.json");
            var store = new LinkChainStore(file);
            store.Save(chain);
            Assert.Throws<ArgumentException>(() => store.Save(chain with { Name = "FINISHES" }));
            Assert.Equal(chain.Items, Assert.Single(store.Read()).Items);
            store.Delete(chain.Name);
            Assert.Empty(store.Read());
            File.WriteAllText(file, "[{}]");
            Assert.Throws<InvalidDataException>(() => store.Read());
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void DrawingWallGivesFaceAreaAndCirclesAreRefused()
    {
        var evidence = new DrawingEvidence("d", "h", 1, "Length", "m³", 0.001m, [new(0, 0), new(4000, 0)]) { Factors = [0.23m, 3m] };
        var wall = Item("wall", "masonry", Row("w", "1", "", "", "") with { Evidence = evidence });
        var items = LinkedQuantities.Apply([wall, Item("plaster", "area") with { Link = new("wall", 2) }]);
        Assert.Equal(24m, Net(items, "plaster"));
        Assert.Throws<ArgumentException>(() => LinkedQuantities.Apply(
            [Item("a", "area") with { Link = new("b") }, Item("b", "area") with { Link = new("a") }]));
    }
}
