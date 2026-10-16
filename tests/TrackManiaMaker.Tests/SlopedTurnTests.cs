using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.AreaTestData;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Turns that go down (or up) while turning, in platform areas (task 8.16).</summary>
public class SlopedTurnTests
{
    /// <summary>
    /// A right turn of size 14 going down 2 rows, the band shifted to the turn's outside: the
    /// slope end and slope start run along the heading the turn starts with (North), a cell beyond
    /// the band (x −2 and −3, decision 198), falling away from it, each as far as the band reaches in
    /// it (task 8.19); the top row starts 3 cells before the line reaches it (z 5) and runs on as far
    /// as the row below (z 13), the slope start as far back as the row above it (task 8.22); the exit
    /// is 2 levels lower.
    /// </summary>
    [Fact]
    public void Down_RowsRunAlongTheStartHeading_ACellBeyondTheBand()
    {
        var layout = LayShifted(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        var end = Blocks(layout, "circuit-slope-end");
        var start = Blocks(layout, "circuit-slope-start");
        Assert.All(end, b => Assert.Equal((-2, -1, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.All(start, b => Assert.Equal((-3, -2, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.Equal(Enumerable.Range(5, 9), end.Select(b => b.Z).Order());
        Assert.Equal(Enumerable.Range(5, 9), start.Select(b => b.Z).Order());
        Assert.Equal(-2, layout.Shape.Connectors[1].Cell.Y);
    }

    /// <summary>
    /// Where the turn starts (the user's layout, decision 198): the floor before the turn keeps its
    /// width, its border running on beside it (x −1) up to a square flat inner corner beside the top
    /// row's end (z 4, never the diagonal piece); the row's own side border closes the row there, and
    /// the floor beside the row starts with it (z 5). The slope start runs back with it and ends in its
    /// own side border (task 8.22). At the far end both rows end together in their side borders.
    /// </summary>
    [Fact]
    public void Down_TopRowStartsBesideASquareCorner_InItsSideBorder()
    {
        var layout = LayShifted(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        Assert.Equal(Enumerable.Range(0, 5), layout.Ring.Where(c => c.X == -1 && c.Z < 5).Select(c => c.Z).Order());
        Assert.Equal(5, layout.Floor.Where(c => c.X == -1).Min(c => c.Z));
        Assert.Equal([new GridCell(-1, 0, 4)], layout.Square);
        var borders = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal))
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-3, 4, -2, "start-left"), (-3, 14, -2, "start-right"), (-2, 4, -1, "end-left"), (-2, 14, -1, "end-right"),
        ], borders);
    }

    /// <summary>
    /// Four rows (slope end, two straights, slope start): the steps between the rows are closed as
    /// in the user's maps (decision 115). Where the turn starts (the upper rows longer, Bottom
    /// pieces): a square inner corner under the slope end (3 cells longer; its bottom wall and an
    /// outer corner under the slope end's open edge), a square pair between the straights (2 cells),
    /// the slope start as far back as the straight above it, in its side border (task 8.22). Where it
    /// ends (the lower rows longer, Top pieces): the slope end as long as the straight below, both in
    /// their side borders, then a square step (2 cells) to the slope start.
    /// </summary>
    [Fact]
    public void Down_StepsBetweenRows_AreClosedWithTheStepPieces()
    {
        var layout = LayShifted(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 4), new AreaStep(AreaTurn.Straight, 2));

        Assert.Equal((5, 13), Span(layout, "circuit-slope-end"));
        Assert.Equal([(8, 13), (10, 13)], Blocks(layout, "circuit-slope-straight").GroupBy(b => b.X).OrderByDescending(g => g.Key).Select(g => (g.Min(b => b.Z), g.Max(b => b.Z))));
        Assert.Equal((10, 15), Span(layout, "circuit-slope-start"));
        var pieces = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal))
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-5, 9, -6, "start-left"), (-5, 16, -6, "start-right"),
            (-4, 7, -4, "corner-out-left-bottom"), (-4, 8, -4, "straight-bottom"), (-4, 9, -5, "corner-in-left-bottom"), (-4, 14, -5, "corner-in-right-top"), (-4, 15, -5, "straight-top"), (-4, 16, -5, "corner-out-right-top"),
            (-3, 4, -2, "corner-out-left-bottom"), (-3, 5, -2, "straight-bottom"), (-3, 6, -2, "straight-bottom"), (-3, 7, -3, "corner-in-left-bottom"), (-3, 14, -3, "straight-right"),
            (-2, 4, -1, "end-left"), (-2, 14, -1, "end-right"),
        ], pieces);
        Assert.All(layout.Variant.Blocks.Where(b => b.Block.Id.Contains("slope", StringComparison.Ordinal)), b => Assert.Equal(Direction.West, b.Direction));
    }

    /// <summary>
    /// A tight turn (size 6, 3 rows): the slope straight and the slope start below it start flush,
    /// 2 cells after the slope end. Not the curved piece of decision 117 (over a slope start it
    /// clashes with the start's rise: the user's in-game test, decision 119) but, as the user fixed
    /// it, the square inner corner in the straight's end cell, the bottom wall under the slope end
    /// on to its outer corner, and the slope start's own side border.
    /// </summary>
    [Fact]
    public void Down_FlushRowsUnderALongerRow_GetTheSquarePieces()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 6, Slope: AreaSlopeWay.Down, Rows: 3), new AreaStep(AreaTurn.Straight, 2));

        Assert.DoesNotContain(layout.Variant.Blocks, b => b.Block.Id.Contains("curve", StringComparison.Ordinal));
        var pieces = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal))
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-5, 4, -4, "start-left"), (-5, 8, -4, "start-right"),
            (-4, 2, -2, "corner-out-left-bottom"), (-4, 3, -2, "straight-bottom"),
            (-4, 4, -3, "corner-in-left-bottom"), (-4, 8, -3, "straight-right"),
            (-3, 2, -1, "end-left"), (-3, 8, -1, "end-right"),
        ], pieces);
    }

    /// <summary>
    /// Five rows (slope end, three straights, slope start), size 22 (task 9.16, decision 131; the
    /// rows a cell beyond the band since decision 198). Where the turn starts, the middle straight is
    /// 2+ cells shorter than the straight above it: the straight below runs back flush with it and
    /// one curved inner Bottom piece rounds both steps, at the lower straight's y. Where the turn
    /// ends, the middle straight is 2+ cells shorter than the straight below it: the straight above
    /// runs on flush with it and a curved inner Top piece rounds both, at the middle straight's y.
    /// Neither is laid beside the slope end or start (the user's maps: always three straights).
    /// </summary>
    [Fact]
    public void Down_FiveRows_CurvedPiecesBetweenThreeStraights()
    {
        var layout = Lay(1, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Right, 22, Slope: AreaSlopeWay.Down, Rows: 5), new AreaStep(AreaTurn.Straight, 1));

        var straights = Blocks(layout, "circuit-slope-straight").GroupBy(b => b.X).OrderByDescending(g => g.Key).Select(g => (g.Key, g.Min(b => b.Z), g.Max(b => b.Z), g.First().Y)).ToList();
        var curves = layout.Variant.Blocks.Where(b => b.Block.Id.Contains("curve", StringComparison.Ordinal)).Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(3, straights.Count);
        var (upper, middle, lower) = (straights[0], straights[1], straights[2]);
        Assert.True(middle.Item2 - upper.Item2 >= 2 && lower.Item2 == middle.Item2, $"{upper} {middle} {lower}");
        Assert.True(lower.Item3 - middle.Item3 >= 2 && upper.Item3 == middle.Item3, $"{upper} {middle} {lower}");
        Assert.Equal(
        [
            (lower.Key, middle.Item2 - 2, lower.Item4, "curve-in-left-bottom"), (middle.Key, middle.Item3 + 1, middle.Item4, "curve-in-right-top"),
        ], curves);
    }

    /// <summary>
    /// The curved outer pieces (task 9.16, decision 131; the user's in-game check): a 1-cell step
    /// between two straights next to a walled step (2+ cells) gets one curved piece in place of the
    /// diagonal pair and the wall's corner — Top where the turn ends (size 20), Bottom where it
    /// starts (size 19), both turn ways. It covers three cells no other block stands in.
    /// </summary>
    [Theory]
    [InlineData(AreaTurn.Left, 20, "curve-out-left-top")]
    [InlineData(AreaTurn.Right, 20, "curve-out-right-top")]
    [InlineData(AreaTurn.Left, 19, "curve-out-right-bottom")]
    [InlineData(AreaTurn.Right, 19, "curve-out-left-bottom")]
    public void Down_FiveRows_CurvedOuterPieces(AreaTurn turn, int size, string piece)
    {
        var layout = Lay(1, new AreaStep(AreaTurn.Straight, 1), new AreaStep(turn, size, Slope: AreaSlopeWay.Down, Rows: 5), new AreaStep(AreaTurn.Straight, 1));

        var curve = Assert.Single(layout.Variant.Blocks, b => b.Block.Id == "circuit-border-slope-" + piece);
        var cells = Placement.Transform(curve.Block.Cells, curve.X, 0, curve.Z, curve.Direction) is var toWorld
            ? curve.Block.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet() : [];
        Assert.Equal(3, cells.Count);
        var others = layout.Variant.Blocks.Where(b => b != curve)
            .SelectMany(b => Placement.Transform(b.Block.Cells, b.X, 0, b.Z, b.Direction) is var tf ? b.Block.Cells.Select(c => tf(c)).Select(c => (c.X, c.Z)) : []);
        Assert.DoesNotContain(others, cells.Contains);
    }

    /// <summary>
    /// Four rows (slope end, two straights, slope start): the only steps a curved piece could close
    /// lie beside the slope end or start, where the user's maps never put one; the square and
    /// diagonal pieces close them (task 9.16, decision 131).
    /// </summary>
    [Fact]
    public void Down_FourRows_NoCurvedPieceBesideTheSlopeEndOrStart()
    {
        foreach (var size in new[] { 10, 14, 20 })
            foreach (var turn in new[] { AreaTurn.Left, AreaTurn.Right })
            {
                var layout = Lay(1, new AreaStep(AreaTurn.Straight, 1), new AreaStep(turn, size, Slope: AreaSlopeWay.Down, Rows: 4), new AreaStep(AreaTurn.Straight, 1));
                Assert.DoesNotContain(layout.Variant.Blocks, b => b.Block.Id.Contains("curve", StringComparison.Ordinal));
            }
    }

    private static (int, int) Span(AreaLayout layout, string id) => (Blocks(layout, id).Min(b => b.Z), Blocks(layout, id).Max(b => b.Z));

    /// <summary>
    /// The line crosses the slope end (0 → −1, a crest) almost along it where the turn has barely
    /// begun, then the slope start more steeply, as the user's fast runs do (decision 113); the car
    /// starts the turn a quarter cell from the edge (decision 121): about 11° at size 14.
    /// </summary>
    [Fact]
    public void Down_TheLineCrossesTheCrestAlmostAlongIt()
    {
        var layout = LayShifted(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));
        var rows = layout.Variant.LineRows!;

        var crossing = rows.Where(r => r.Level0 != r.Level1).ToList();
        Assert.Equal([(0, 0, -1, -1), (-1, -1, -2, 0)], crossing.Select(r => (r.Level0, r.Grade0, r.Level1, r.Grade1)).Distinct());
        Assert.InRange(crossing[0].Rate, 0.15, 0.25);
        Assert.True(crossing[^1].Rate > crossing[0].Rate);
        Assert.Equal(LineRow.Flat(-2), rows[^1]);
    }

    /// <summary>
    /// Going up is the same turn driven the other way: the rows run along the heading the turn
    /// ends with (West), the line climbs the slope start first and crosses the slope end last,
    /// almost along it; the exit is 4 levels higher (3 rows).
    /// </summary>
    [Fact]
    public void Up_RowsRunAlongTheEndHeading()
    {
        var layout = Lay(1, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 12, Slope: AreaSlopeWay.Up, Rows: 3), new AreaStep(AreaTurn.Straight, 1));

        Assert.All(Blocks(layout, "circuit-slope-end"), b => Assert.Equal((10, 3, Direction.North), (b.Z, b.Y, b.Direction)));
        Assert.All(Blocks(layout, "circuit-slope-straight"), b => Assert.Equal((9, 1), (b.Z, b.Y)));
        Assert.All(Blocks(layout, "circuit-slope-start"), b => Assert.Equal((8, 0), (b.Z, b.Y)));
        Assert.Equal(new GridCell(12, 4, 12), layout.Shape.Connectors[1].Cell);
        var crossing = layout.Variant.LineRows!.Where(r => r.Level0 != r.Level1).ToList();
        Assert.Equal([0, 1, 3], crossing.Select(r => r.Level1).Distinct().Order());
        Assert.True(crossing[0].Rate < crossing[^1].Rate && crossing[^1].Rate < 0);
    }

    [Theory]
    [InlineData(1, "2 to 6 rows")]
    [InlineData(7, "2 to 6 rows")]
    public void HasTwoToSixRows(int rows, string error) =>
        Assert.Contains(error, AreaLayouts.Lay(Platform, 1, [new AreaStep(AreaTurn.Right, 20, Slope: AreaSlopeWay.Down, Rows: rows)]).Error);

    /// <summary>The line must cross every row within the turn: rows + the band's extra cells on the inside + 2 ≤ size (decision 198).</summary>
    [Fact]
    public void TooTightForItsRows_IsRefused() =>
        Assert.Contains("use size 6 or more", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Right, 4, Slope: AreaSlopeWay.Down, Rows: 3)]).Error);

    [Fact]
    public void ABankedTurnDoesNotSlope() =>
        Assert.Contains("no side, bank, floor or checkpoint", AreaLayouts.Lay(Platform, 1, [new AreaStep(AreaTurn.Right, 12, Slope: AreaSlopeWay.Down, Bank: 3, Rows: 2)]).Error);

    [Fact]
    public void Spec_RoundTripsSlopedTurns()
    {
        var path = new[] { new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Right, 22, Slope: AreaSlopeWay.Down, Rows: 3) };
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [new SpecPiece { Area = "platform-area", X = 3, Y = 2, Z = 4, Direction = Direction.East, Width = 2, Path = path }] };

        Assert.Equal(path, SpecJson.Read(SpecJson.WriteString(spec)).Pieces[0].Path);
    }

    [Theory]
    [InlineData("""{"right":20,"slope":"down"}""")]
    [InlineData("""{"right":20,"rows":2}""")]
    public void Spec_RejectsTurnsWithASlopeOrRowsAlone(string step)
    {
        var json = """{"formatVersion":1,"environment":"Stadium","pieces":[{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":2,"path":[""" + step + "]}]}";
        Assert.IsAssignableFrom<SpecFormatException>(Record.Exception(() => SpecJson.Read(json)));
    }

    /// <summary>
    /// The demo (hand-made): two turbos, then a right turn of size 16 going down 3 rows (4 levels)
    /// at 400+ km/h, a launch into the finish. Valid, no warnings, the car stays on the floor.
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndTheCarStaysOnTheFloor()
    {
        var spec = ReadSpec("sloped-turn-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        AssertValid(result, noWarnings: true);
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Slope is not null && s.Turn != AreaTurn.Straight) == true);
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Area is not null);
        Assert.True(result.Profile.Pieces[2].ExitKmh > 500, $"{result.Profile.Pieces[2].ExitKmh} km/h");
    }

    /// <summary>
    /// The stepped demo (task 8.19, hand-made): a turn of size 21 going down 5 rows (6 levels). The rows
    /// follow the curve, so their steps are closed with the step pieces: square corners, bottom and
    /// top walls, a diagonal pair, the curved inner piece between the three straights and a curved outer piece at the
    /// 1-cell step beside a walled one (task 9.16, decision 131); the slope start as far back as the straight above it, in its side border
    /// (task 8.22; the user's fixed map, decision 119). Valid, no warnings, the car stays on the floor.
    /// </summary>
    [Fact]
    public void SteppedDemo_IsValid_AndUsesTheStepPieces()
    {
        var spec = ReadSpec("stepped-slope-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        AssertValid(result, noWarnings: true);
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Area is not null);
        var area = spec.Pieces[2];
        var (layout, error) = AreaLayouts.Lay(Stadium.FindArea(area.Area!)!, area.Width!.Value, area.Path!, area.Shift ?? 0);
        Assert.True(layout is not null, error);
        var ids = layout.Variant.Blocks.Select(b => b.Block.Id).ToHashSet();
        Assert.Superset(ids.Where(id => id.Contains("slope") && (id.Contains("-in-") || id.Contains("-out-") || id.EndsWith("-bottom") || id.EndsWith("-top"))).ToHashSet(),
            new HashSet<string> { "circuit-border-slope-corner-in-left-bottom", "circuit-border-slope-corner-out-left-bottom", "circuit-border-slope-straight-bottom",
                "circuit-border-slope-corner-in-right-top", "circuit-border-slope-straight-top", "circuit-border-slope-diag-in-right-top", "circuit-border-slope-diag-out-right-top",
                "circuit-border-slope-curve-in-left-bottom", "circuit-border-slope-curve-out-right-top" });
        Assert.Contains("circuit-border-slope-start-left", ids);
    }

    /// <summary>
    /// The demo's turn is nearly the tightest the car takes there without flying (decision 121): two
    /// sizes smaller (the straights around it a cell longer each size, the exit unchanged), the slope end
    /// is crossed more steeply and the car takes off. (One size smaller took off too while gravity was 24;
    /// with 25, decision 191, the road holds the car a little longer.)
    /// </summary>
    [Fact]
    public void Demo_TwoSizesTighter_TakesOff()
    {
        var spec = ReadSpec("sloped-turn-test.spec.json");
        static IReadOnlyList<AreaStep> Tighter(IReadOnlyList<AreaStep> path)
        {
            var turn = path.ToList().FindIndex(s => s.Slope is not null);
            return [.. path.Select((s, i) => i == turn ? s with { Cells = s.Cells - 2 } : i == turn - 1 || i == turn + 1 ? s with { Cells = s.Cells + 2 } : s)];
        }
        var tighter = spec with { Pieces = [.. spec.Pieces.Select(p => p.Path is null ? p : p with { Path = Tighter(p.Path) })] };

        var errors = ValidateWithPhysics(tighter, prefabs: FixedWallridePrefabs).Errors;

        Assert.Equal([("physics.area-takeoff", 2)], errors.Select(e => (e.CheckId, e.PieceIndex)));
    }

    [Fact]
    public void Demo_BuildsTheRowsAndTheirBorders()
    {
        var blocks = TrackBuilder.ToBlocks(ReadSpec("sloped-turn-test.spec.json"), Stadium, FixedWallridePrefabs);

        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeEnd");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeStraight");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeStart");
        Assert.Contains(blocks, b => b.Name.StartsWith("StadiumCircuitBorderSlopeStart", StringComparison.Ordinal));
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
    }
}
