using Esti.Domain;
using Xunit;

namespace Esti.Domain.Tests;

/// <summary>
/// Sweeps each calculator across dimensions, heights, roads and uses. A calculator may reject an input with an
/// <see cref="ArgumentException"/>, but it must never throw anything else or return a negative or impossible value.
/// </summary>
public sealed class RoadAndInputSweepTests
{
    private static readonly decimal[] Dimensions = [1, 3, 6, 6.01m, 9, 9.01m, 12, 18, 24.5m, 40, 100];
    private static readonly decimal[] Heights = [0.5m, 3, 7, 9.5m, 11.5m, 12, 15, 15.01m, 18, 24, 55, 120];
    private static readonly decimal[] Widths = [1, 3, 4.5m, 6, 7.5m, 9, 9.01m, 11.5m, 12, 15, 18, 24, 30, 45, 60, 100];
    private static readonly HospetSide[] Sides = Enum.GetValues<HospetSide>();

    private static void Probe(List<string> problems, string label, Action action)
    {
        try { action(); }
        catch (ArgumentException) { }
        catch (Exception error) { problems.Add($"{label}: {error.GetType().Name} {error.Message}"); }
    }

    private static HospetSide Rotate(HospetSide side, int quarterTurns) => (HospetSide)(((int)side + quarterTurns) % 4);

    // ---- Hospet -----------------------------------------------------------------------------------------------

    [Fact]
    public void HospetSetbacksNeverThrowUnexpectedlyOrGoNegative()
    {
        var problems = new List<string>();
        foreach (var use in Enum.GetValues<HospetUse>())
        foreach (var height in Heights)
        foreach (var ns in Dimensions)
        foreach (var ew in Dimensions)
        foreach (var side in Sides)
        foreach (var width in Widths)
        foreach (var line in Enum.GetValues<HospetRoadLine>())
        {
            var label = $"{use} h={height} {ns}x{ew} {side} {width} m {line}";
            Probe(problems, label, () =>
            {
                var result = HospetZoning.SiteSetbacks(use, ns, ew, height, [new(side, width, line)]);
                if (result.Length != 4 || result.Select(b => b.Side).Distinct().Count() != 4) problems.Add($"{label}: not four sides");
                if (result.Count(b => b.Role == "Front") != 1) problems.Add($"{label}: front count");
                foreach (var b in result)
                {
                    if (b.Setback < 0 || b.EffectiveSetback < b.Setback) problems.Add($"{label}: {b.Side} {b.Setback}/{b.EffectiveSetback}");
                    if (b.BuildingLine is null && b.EffectiveSetback != b.Setback) problems.Add($"{label}: unexplained increase on {b.Side}");
                }
            });
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void HospetResultsDoNotDependOnWhichCompassSideTheRoadIsOn()
    {
        var problems = new List<string>();
        foreach (var use in Enum.GetValues<HospetUse>())
        foreach (var height in new[] { 3m, 9.5m, 15m, 24m })
        foreach (var ns in new[] { 5m, 9m, 20m })
        foreach (var ew in new[] { 6m, 12m, 30m })
        foreach (var width in new[] { 6m, 9m, 13m, 18m, 21m, 30m })
        foreach (var line in new[] { HospetRoadLine.ByWidth, HospetRoadLine.State21, HospetRoadLine.District13 })
        {
            if (!HospetZoning.LinesFor(width).Contains(line)) continue;
            var baseline = HospetZoning.SiteSetbacks(use, ns, ew, height, [new(HospetSide.North, width, line)]);
            for (var turn = 1; turn < 4; turn++)
            {
                // Quarter turns swap the plot's two dimensions.
                var (n2, e2) = turn % 2 == 1 ? (ew, ns) : (ns, ew);
                var rotated = HospetZoning.SiteSetbacks(use, n2, e2, height, [new(Rotate(HospetSide.North, turn), width, line)]);
                foreach (var b in baseline)
                {
                    var match = rotated.Single(r => r.Side == Rotate(b.Side, turn));
                    if (match.Role != b.Role || match.EffectiveSetback != b.EffectiveSetback)
                        problems.Add($"{use} h={height} {ns}x{ew} {width} {line} turn {turn}: {b.Side} {b.Role} {b.EffectiveSetback} vs {match.Role} {match.EffectiveSetback}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void HospetTwoRoadCombinationsAcceptOrRejectCleanly()
    {
        var problems = new List<string>();
        foreach (var first in Sides)
        foreach (var second in Sides)
        foreach (var w1 in new[] { 6m, 9m, 12m, 30m })
        foreach (var w2 in new[] { 6m, 9m, 12m, 30m })
        foreach (HospetSide? tie in new HospetSide?[] { null, first, second })
        {
            var label = $"{first}:{w1} {second}:{w2} tie={tie}";
            Probe(problems, label, () =>
            {
                var result = HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10, [new(first, w1), new(second, w2)], tie);
                var front = result.Single(b => b.Role == "Front").Side;
                var widest = Math.Max(w1, w2);
                var expectedWidths = new[] { (first, w1), (second, w2) }.Where(r => r.Item2 == widest).Select(r => r.Item1).ToArray();
                if (!expectedWidths.Contains(front)) problems.Add($"{label}: front {front} is not a widest road");
            });
            if (first == second) continue;
            if (w1 == w2 && tie is null)
            {
                var error = Record.Exception(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10, [new(first, w1), new(second, w2)]));
                if (error is not ArgumentException) problems.Add($"{label}: tied roads without a chosen front were accepted");
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void HospetRejectsDuplicateSidesAndNonPositiveWidths()
    {
        Assert.Throws<ArgumentException>(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10,
            [new(HospetSide.North, 9), new(HospetSide.North, 12)]));
        Assert.Throws<ArgumentException>(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10, [new(HospetSide.North, 0)]));
        Assert.Throws<ArgumentException>(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10, [new(HospetSide.North, -3)]));
        Assert.Throws<ArgumentException>(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10, []));
        Assert.Throws<ArgumentException>(() => HospetZoning.SiteSetbacks(HospetUse.Residential, 20, 12, 10,
            [new(HospetSide.North, 9, HospetRoadLine.ByWidth, 0)]));
    }

    [Fact]
    public void HospetFarNeverFallsWhenTheRoadOrPlotGrows()
    {
        var problems = new List<string>();
        foreach (var use in Enum.GetValues<HospetUse>())
        {
            foreach (var area in new[] { 100m, 240m, 240.01m, 500m, 500.01m, 750m, 750.01m, 1000m, 1000.01m, 5000m })
            {
                var previous = 0m;
                foreach (var width in Widths.OrderBy(w => w))
                {
                    var far = HospetZoning.Development(use, area, width).Far;
                    if (far < previous) problems.Add($"{use} area {area}: FAR fell from {previous} to {far} at road {width}");
                    previous = far;
                }
            }
            foreach (var width in new[] { 6m, 9m, 12m, 18m, 30m })
            {
                var previous = 0m;
                foreach (var area in new[] { 100m, 240m, 240.01m, 500m, 500.01m, 750m, 750.01m, 1000m, 1000.01m, 5000m })
                {
                    var far = HospetZoning.Development(use, area, width).Far;
                    if (far < previous) problems.Add($"{use} road {width}: FAR fell from {previous} to {far} at area {area}");
                    previous = far;
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void HospetDevelopmentStaysWithinPlausibleLimits()
    {
        foreach (var use in Enum.GetValues<HospetUse>())
        foreach (var area in new[] { 1m, 240m, 750m, 1000m, 1000000m })
        foreach (var width in Widths)
        {
            var d = HospetZoning.Development(use, area, width);
            Assert.InRange(d.CoveragePercent, 1, 100);
            Assert.InRange(d.Far, 0.5m, 4m);
            Assert.Equal(area * d.Far, d.FloorArea);
            Assert.True(d.Footprint <= area);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void HospetRejectsNonPositiveInputs(double value)
    {
        var v = (decimal)value;
        Assert.ThrowsAny<ArgumentException>(() => HospetZoning.Development(HospetUse.Residential, v, 9));
        Assert.ThrowsAny<ArgumentException>(() => HospetZoning.Development(HospetUse.Residential, 100, v));
        Assert.ThrowsAny<ArgumentException>(() => HospetZoning.Setbacks(HospetUse.Residential, v, 9, 9));
        Assert.ThrowsAny<ArgumentException>(() => HospetZoning.Setbacks(HospetUse.Residential, 9, v, 9));
        Assert.ThrowsAny<ArgumentException>(() => HospetZoning.Setbacks(HospetUse.Residential, 9, 9, v));
    }

    [Fact]
    public void HospetBuildingLineMovesTheSetbackOnlyWhenItExceedsTheTableValue()
    {
        // A 21 m state-highway line on a 21 m centred road needs 21 - 10.5 = 10.5 m. A surveyed boundary 2 m
        // from the centreline raises that to 19 m. A boundary 15 m from the centreline lowers it to 6 m.
        var centred = HospetZoning.SiteSetbacks(HospetUse.Residential, 30, 20, 10, [new(HospetSide.North, 21, HospetRoadLine.State21)]);
        var near = HospetZoning.SiteSetbacks(HospetUse.Residential, 30, 20, 10, [new(HospetSide.North, 21, HospetRoadLine.State21, 2)]);
        var far = HospetZoning.SiteSetbacks(HospetUse.Residential, 30, 20, 10, [new(HospetSide.North, 21, HospetRoadLine.State21, 15)]);
        Assert.Equal(10.5m, centred.Single(b => b.Side == HospetSide.North).EffectiveSetback);
        Assert.True(centred.Single(b => b.Side == HospetSide.North).AssumesCentredRoad);
        Assert.Equal(19m, near.Single(b => b.Side == HospetSide.North).EffectiveSetback);
        Assert.False(near.Single(b => b.Side == HospetSide.North).AssumesCentredRoad);
        Assert.Equal(6m, far.Single(b => b.Side == HospetSide.North).EffectiveSetback);
    }

    [Fact]
    public void HospetWidthBasedLinesApplyOnlyToTheListedWidths()
    {
        foreach (var width in Widths)
        {
            var road = new HospetRoad(HospetSide.North, width);
            var expected = width switch { 18 => 11m, 24 => 15m, 30 => 21m, _ => (decimal?)null };
            Assert.Equal(expected, HospetZoning.BuildingLine(road));
        }
        Assert.Equal(13m, HospetZoning.BuildingLine(new(HospetSide.North, 20)));
    }

    // ---- Karnataka General and Kalaburagi -----------------------------------------------------------------------

    private static IEnumerable<KarnatakaRoad[]> RoadSets()
    {
        foreach (var side in Sides)
        foreach (var width in new[] { 3m, 6m, 9m, 12m, 18m, 30m })
        foreach (var line in new[] { 0m, 3m, 12m })
            yield return [new(side, width, line)];
        foreach (var a in Sides)
        foreach (var b in Sides.Where(s => s != a))
        foreach (var (wa, wb) in new[] { (9m, 6m), (12m, 12m), (18m, 9m) })
            yield return [new(a, wa, 0), new(b, wb, 2)];
        yield return [new(HospetSide.North, 12, 0), new(HospetSide.East, 9, 0), new(HospetSide.South, 9, 0)];
    }

    [Fact]
    public void KalaburagiSweepNeverThrowsUnexpectedlyOrReturnsImpossibleValues()
    {
        var problems = new List<string>();
        foreach (var use in Enum.GetValues<KalaburagiUse>())
        foreach (var height in new[] { 3m, 9.5m, 15m, 15.01m, 18m, 55m })
        foreach (var (ns, ew) in new[] { (5m, 5m), (12m, 12m), (20m, 12m), (30m, 40m), (80m, 80m), (200m, 200m) })
        foreach (var roads in RoadSets())
        foreach (HospetSide? front in new HospetSide?[] { null, roads[0].Side })
        {
            var label = $"{use} h={height} {ns}x{ew} roads={string.Join(",", roads.Select(r => $"{r.Side}{r.Width}/{r.BuildingLine}"))} front={front}";
            Probe(problems, label, () =>
            {
                var r = KalaburagiZoning.Calculate(use, ns, ew, height, roads, front, 100, 0);
                if (r.Setbacks.Count != 4 || r.Setbacks.Values.Any(v => v < 0)) problems.Add($"{label}: setbacks {string.Join(",", r.Setbacks)}");
                if (r.Envelope < 0 || r.Envelope > ns * ew) problems.Add($"{label}: envelope {r.Envelope}");
                if (r.Far is <= 0) problems.Add($"{label}: FAR {r.Far}");
                if (r.Corridor <= 0) problems.Add($"{label}: corridor {r.Corridor}");
                if (!roads.Any(x => x.Side == r.Front)) problems.Add($"{label}: front {r.Front} has no road");
            });
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void KarnatakaGeneralSweepNeverThrowsUnexpectedlyOrReturnsImpossibleValues()
    {
        var problems = new List<string>();
        foreach (var use in Enum.GetValues<KarnatakaBuildingUse>())
        foreach (var height in new[] { 3m, 9.5m, 14.99m, 15m, 18m, 55m, 80m })
        foreach (var (ns, ew) in new[] { (5m, 5m), (12m, 12m), (20m, 12m), (30m, 40m), (80m, 80m), (200m, 200m) })
        foreach (var roads in RoadSets())
        {
            var label = $"{use} h={height} {ns}x{ew} roads={string.Join(",", roads.Select(r => $"{r.Side}{r.Width}/{r.BuildingLine}"))}";
            Probe(problems, label, () =>
            {
                var r = KarnatakaZoning.Calculate(true, use, ns, ew, height, roads, roads[0].Side, 100, null);
                if (r.Setbacks.Values.Any(v => v < 0)) problems.Add($"{label}: negative setback");
                if (r.Envelope < 0 || r.Envelope > ns * ew) problems.Add($"{label}: envelope {r.Envelope}");
                if (r.Far is <= 0) problems.Add($"{label}: FAR {r.Far}");
                if (r.Coverage is <= 0 or > 100) problems.Add($"{label}: coverage {r.Coverage}");
            });
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void KalaburagiAndKarnatakaIgnoreWhichCompassSideTheRoadIsOn()
    {
        var problems = new List<string>();
        foreach (var height in new[] { 7m, 9.5m, 20m })
        foreach (var (ns, ew) in new[] { (10m, 15m), (20m, 12m), (30m, 40m) })
        foreach (var width in new[] { 6m, 9m, 12m, 18m })
        foreach (var line in new[] { 0m, 4m })
        {
            var baseKal = KalaburagiZoning.Calculate(KalaburagiUse.House, ns, ew, height, [new(HospetSide.North, width, line)], null, null, null);
            var baseKar = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, ns, ew, height,
                [new(HospetSide.North, width, line)], null, null, null);
            for (var turn = 1; turn < 4; turn++)
            {
                var (n2, e2) = turn % 2 == 1 ? (ew, ns) : (ns, ew);
                var road = new KarnatakaRoad(Rotate(HospetSide.North, turn), width, line);
                var kal = KalaburagiZoning.Calculate(KalaburagiUse.House, n2, e2, height, [road], null, null, null);
                var kar = KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, n2, e2, height, [road], null, null, null);
                if (kal.Far != baseKal.Far || kal.Envelope != baseKal.Envelope)
                    problems.Add($"Kalaburagi h={height} {ns}x{ew} {width}/{line} turn {turn}: FAR {baseKal.Far}->{kal.Far}, envelope {baseKal.Envelope}->{kal.Envelope}");
                if (kar.Far != baseKar.Far || kar.Envelope != baseKar.Envelope)
                    problems.Add($"Karnataka h={height} {ns}x{ew} {width}/{line} turn {turn}: FAR {baseKar.Far}->{kar.Far}, envelope {baseKar.Envelope}->{kar.Envelope}");
                foreach (var side in Sides)
                {
                    if (kal.Setbacks[Rotate(side, turn)] != baseKal.Setbacks[side])
                        problems.Add($"Kalaburagi h={height} {ns}x{ew} {width}/{line} turn {turn}: {side} {baseKal.Setbacks[side]} -> {kal.Setbacks[Rotate(side, turn)]}");
                    if (kar.Setbacks[Rotate(side, turn)] != baseKar.Setbacks[side])
                        problems.Add($"Karnataka h={height} {ns}x{ew} {width}/{line} turn {turn}: {side} {baseKar.Setbacks[side]} -> {kar.Setbacks[Rotate(side, turn)]}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void KalaburagiBuildingLineRaisesTheFrontSetbackOnlyWhenItIsLarger()
    {
        var plain = KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 12, 9, [new(HospetSide.North, 12, 0)], null, null, null);
        var line = KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 12, 9, [new(HospetSide.North, 12, 9)], null, null, null);
        var small = KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 12, 9, [new(HospetSide.North, 12, .1m)], null, null, null);
        Assert.Equal(9, line.Setbacks[HospetSide.North]);
        Assert.Equal(plain.Setbacks[HospetSide.North], small.Setbacks[HospetSide.North]);
        Assert.True(line.Envelope < plain.Envelope);
    }

    [Fact]
    public void KalaburagiRoadLineHonoursTheSurveyedOffset()
    {
        foreach (var stretch in KalaburagiRoadLines.DraftTable17)
        {
            Assert.Equal(stretch.FromCentre, KalaburagiRoadLines.FromBoundary(stretch, 0));
            Assert.Equal(0, KalaburagiRoadLines.FromBoundary(stretch, stretch.FromCentre));
            Assert.Equal(0, KalaburagiRoadLines.FromBoundary(stretch, stretch.FromCentre + 50));
            Assert.Throws<ArgumentOutOfRangeException>(() => KalaburagiRoadLines.FromBoundary(stretch, -0.01m));
        }
        Assert.Equal(KalaburagiRoadLines.DraftTable17.Count, KalaburagiRoadLines.DraftTable17.Select(s => s.Stretch).Distinct().Count());
    }

    [Fact]
    public void KalaburagiAndKarnatakaRejectTiedWidestRoadsWithoutAChosenFront()
    {
        KarnatakaRoad[] tied = [new(HospetSide.North, 12, 0), new(HospetSide.East, 12, 0)];
        Assert.Throws<ArgumentException>(() => KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 12, 9, tied, null, null, null));
        Assert.Throws<ArgumentException>(() => KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 20, 12, 9, tied, null, null, null));
        Assert.Equal(HospetSide.East, KalaburagiZoning.Calculate(KalaburagiUse.House, 20, 12, 9, tied, HospetSide.East, null, null).Front);
        Assert.Throws<ArgumentException>(() => KarnatakaZoning.Calculate(true, KarnatakaBuildingUse.SingleDwelling, 20, 12, 9, tied, HospetSide.South, null, null));
    }

    // ---- Remaining calculators ----------------------------------------------------------------------------------

    [Fact]
    public void CityDwellingProfilesSweepCleanly()
    {
        var problems = new List<string>();
        foreach (var profile in Enum.GetValues<CityDwellingProfile>())
        foreach (var (depth, frontage) in new[] { (4m, 4m), (6m, 6m), (9m, 12m), (20m, 12m), (30m, 40m), (80m, 80m) })
        foreach (var height in new[] { 3m, 7m, 9.5m, 11.5m, 12m, 15m, 15.01m, 21m, 60m })
        foreach (var road in new[] { 3m, 6m, 7.5m, 9m, 12m, 18m, 24m, 30m, 60m })
        foreach (var line in new[] { 0m, 4m })
        foreach (var floor in new[] { 50m, 100m, 150m, 260m })
        {
            var proposed = profile == CityDwellingProfile.Mangaluru
                ? CityDwellingZoning.MangaluruProposedWidths().Where(w => w >= road && w < 2 * road).DefaultIfEmpty(road).First()
                : road;
            var label = $"{profile} {depth}x{frontage} h={height} road={road}/{proposed} line={line} floor={floor}";
            Probe(problems, label, () =>
            {
                var r = CityDwellingZoning.Calculate(profile, depth, frontage, height, road, proposed, floor, line);
                if (r.Far <= 0 || r.Far > 4) problems.Add($"{label}: FAR {r.Far}");
                if (new[] { r.Front, r.Rear, r.Left, r.Right }.Any(v => v < 0)) problems.Add($"{label}: negative setback");
                if (r.Coverage is <= 0 or > 100) problems.Add($"{label}: coverage {r.Coverage}");
                var env = r.Envelope(depth, frontage);
                if (env < 0 || env > depth * frontage) problems.Add($"{label}: envelope {env}");
                if (r.Footprint(depth, frontage) is decimal footprint && (footprint < 0 || footprint > env + 0.0001m)) problems.Add($"{label}: footprint {footprint} vs envelope {env}");
                if (r.Front < line) problems.Add($"{label}: front {r.Front} below building line {line}");
                if (r.ParkingSpaces < 0) problems.Add($"{label}: parking {r.ParkingSpaces}");
            });
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void CityDwellingProfilesRejectNonPositiveInputs()
    {
        foreach (var profile in Enum.GetValues<CityDwellingProfile>())
        {
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 0, 12, 9, 9, 9, 100, 0));
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 20, -1, 9, 9, 9, 100, 0));
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 20, 12, 0, 9, 9, 100, 0));
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 20, 12, 9, 0, 9, 100, 0));
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 20, 12, 9, 9, 9, 100, -1));
            Assert.Throws<ArgumentException>(() => CityDwellingZoning.Calculate(profile, 20, 12, 9, 9, 9, 100, 0, surveyedNetArea: 0));
        }
    }

    [Fact]
    public void RegionalSweepNeverThrowsUnexpectedly()
    {
        var problems = new List<string>();
        foreach (var city in Enum.GetValues<RegionalPlanningArea>())
        foreach (var use in Enum.GetValues<RegionalBuildingUse>())
        foreach (var primary in new[] { true, false })
        foreach (var (depth, width) in new[] { (5m, 5m), (9m, 12m), (20m, 12m), (30m, 40m), (80m, 80m) })
        foreach (var height in new[] { 3m, 9.5m, 12m, 12.01m, 15m, 18m, 55m })
        foreach (var road in new[] { 3m, 6m, 9m, 12m, 15m, 18m, 30m })
        foreach (var line in new[] { 0m, 5m })
        {
            var area = depth * width;
            var label = $"{city} {use} primary={primary} {depth}x{width} h={height} road={road} line={line}";
            Probe(problems, label, () =>
            {
                var r = RegionalZoning.Calculate(city, use, primary, area, depth, width, road, height, line, 200, 4, 6, 1);
                if (r.Far <= 0 || r.Far > 5) problems.Add($"{label}: FAR {r.Far}");
                if (r.Coverage is <= 0 or > 100) problems.Add($"{label}: coverage {r.Coverage}");
                var s = r.Setbacks;
                if (new[] { s.Front, s.Rear, s.Left, s.Right }.Any(v => v < 0)) problems.Add($"{label}: negative setback");
                if (s.Front < line) problems.Add($"{label}: front {s.Front} below building line {line}");
                if (r.CarSpaces < 0) problems.Add($"{label}: parking {r.CarSpaces}");
            });
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void BengaluruSweepNeverThrowsUnexpectedly()
    {
        var problems = new List<string>();
        foreach (var (depth, width) in new[] { (5m, 5m), (9m, 12m), (20m, 12m), (30m, 40m), (80m, 80m), (200m, 40m) })
        foreach (var height in new[] { 3m, 9.5m, 12m, 12.01m, 15m, 15.01m, 55m })
        foreach (var stilt in new[] { 0m, 2.4m, 3m, 3.01m })
        foreach (var left in new[] { true, false })
        foreach (var line in new[] { 0m, 5m })
        {
            var area = depth * width;
            var label = $"BBMP {depth}x{width} h={height} stilt={stilt} left={left} line={line}";
            Probe(problems, label, () =>
            {
                var s = BengaluruZoning.Setbacks(area, depth, width, height, stilt, left, line);
                if (new[] { s.Front, s.Rear, s.Left, s.Right }.Any(v => v < 0)) problems.Add($"{label}: negative setback");
                if (s.Front < line) problems.Add($"{label}: front {s.Front} below building line {line}");
            });
        }
        foreach (var zone in Enum.GetValues<BengaluruZone>())
        foreach (var area in new[] { 1m, 60m, 150m, 250m, 360m, 1000m, 2000m, 4000m, 4001m })
        foreach (var road in Widths)
            Probe(problems, $"BBMP FAR {zone} {area} {road}", () =>
            {
                var far = BengaluruZoning.BaseFar(zone, area, road);
                if (far is <= 0) problems.Add($"BBMP FAR {zone} {area} {road}: {far}");
            });
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void BengaluruFarNeverFallsWhenTheRoadGrows()
    {
        var problems = new List<string>();
        foreach (var zone in new[] { BengaluruZone.ResidentialMain, BengaluruZone.ResidentialMixed, BengaluruZone.CommercialBusiness })
        foreach (var area in new[] { 100m, 360m, 1000m, 3000m })
        {
            var previous = 0m;
            foreach (var road in Widths.OrderBy(w => w))
            {
                var far = BengaluruZoning.BaseFar(zone, area, road);
                if (far is null) continue;
                if (far < previous) problems.Add($"{zone} area {area}: FAR fell {previous} -> {far} at road {road}");
                previous = far.Value;
            }
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }

    [Fact]
    public void HampiSweepNeverThrowsUnexpectedly()
    {
        var problems = new List<string>();
        foreach (var group in Enum.GetValues<HampiBuildingGroup>())
        foreach (var depth in Dimensions)
        foreach (var width in Dimensions)
        foreach (var garage in new[] { true, false })
            Probe(problems, $"Hampi setbacks {group} {depth}x{width}", () =>
            {
                var s = HampiZoning.Setbacks(group, depth, width, garage);
                if (new[] { s.Front, s.Rear, s.Left, s.Right }.Any(v => v < 0)) problems.Add($"Hampi {group} {depth}x{width}: negative");
                if (garage && s.Right < 3) problems.Add($"Hampi {group} {depth}x{width}: garage side {s.Right}");
            });
        foreach (var village in HampiZoning.Villages)
        foreach (var area in HampiZoning.Areas(village))
        foreach (var land in Enum.GetValues<HampiLandUse>())
        foreach (var plot in new[] { 50m, 240m, 500m, 750m, 1000m, 5000m })
        foreach (var road in new[] { 3m, 6m, 9m, 12m, 18m, 30m })
            Probe(problems, $"Hampi {village}/{area}/{land}", () =>
            {
                var uses = HampiZoning.EligibleUses(village, area, land, HampiControl.Ordinary, plot, 10, null);
                foreach (var use in uses)
                {
                    var l = HampiZoning.Limits(use, area, plot, road, null);
                    if (l.Far is <= 0 || l.Coverage is <= 0 or > 100 || l.Height <= 0)
                        problems.Add($"Hampi {village}/{area}/{use.Name} plot {plot} road {road}: {l}");
                    HampiZoning.Parking(use, 40, 0);
                }
            });
        foreach (var road in Enum.GetValues<HampiRoadClass>())
            Assert.True(HampiZoning.BuildingLine(road) is null or > 0);
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Take(25)));
    }
}

public sealed class SweepCoverageTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly HospetSide[] Sides = Enum.GetValues<HospetSide>();

    [Fact]
    public void SweepsAcceptAMeaningfulShareOfInputs()
    {
        int ok = 0, rejected = 0;
        void Try(Action a) { try { a(); ok++; } catch (ArgumentException) { rejected++; } }
        var results = new Dictionary<string, (int Ok, int Rejected)>();
        void Record(string name, Action body)
        {
            ok = rejected = 0; body(); results[name] = (ok, rejected);
        }

        Record("Kalaburagi", () =>
        {
            foreach (var use in Enum.GetValues<KalaburagiUse>())
            foreach (var height in new[] { 3m, 9.5m, 18m })
            foreach (var width in new[] { 6m, 9m, 12m, 18m })
            foreach (var (ns, ew) in new[] { (12m, 12m), (20m, 12m), (30m, 40m) })
                Try(() => KalaburagiZoning.Calculate(use, ns, ew, height, [new(HospetSide.North, width, 0)], null, 100, 0));
        });
        Record("Karnataka", () =>
        {
            foreach (var use in Enum.GetValues<KarnatakaBuildingUse>())
            foreach (var height in new[] { 3m, 9.5m, 18m })
            foreach (var width in new[] { 6m, 9m, 12m, 18m })
            foreach (var (ns, ew) in new[] { (12m, 12m), (20m, 12m), (30m, 40m) })
                Try(() => KarnatakaZoning.Calculate(true, use, ns, ew, height, [new(HospetSide.North, width, 0)], null, 100, null));
        });
        Record("CityDwelling", () =>
        {
            foreach (var profile in Enum.GetValues<CityDwellingProfile>())
            foreach (var height in new[] { 3m, 9.5m, 18m })
            foreach (var road in new[] { 6m, 9m, 12m, 18m })
            foreach (var (d, f) in new[] { (12m, 12m), (20m, 12m), (30m, 40m) })
                Try(() => CityDwellingZoning.Calculate(profile, d, f, height, road, road, 100, 0));
        });
        Record("Regional", () =>
        {
            foreach (var city in Enum.GetValues<RegionalPlanningArea>())
            foreach (var use in Enum.GetValues<RegionalBuildingUse>())
            foreach (var height in new[] { 3m, 9.5m, 18m })
            foreach (var road in new[] { 6m, 9m, 12m, 18m })
            foreach (var (d, w) in new[] { (12m, 12m), (20m, 12m), (30m, 40m) })
                Try(() => RegionalZoning.Calculate(city, use, true, d * w, d, w, road, height, 0, 200, 4, 6, 1));
        });
        foreach (var (name, (accepted, refused)) in results)
        {
            output.WriteLine($"{name}: accepted {accepted}, rejected {refused}");
            Assert.True(accepted > (accepted + refused) / 5, $"{name} accepted only {accepted} of {accepted + refused}");
        }
    }
}
