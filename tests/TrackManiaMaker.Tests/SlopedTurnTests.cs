using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Turns that go down (or up) while turning, in platform areas (task 8.16).</summary>
public class SlopedTurnTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, int shift, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path, shift);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<PrefabBlock> Blocks(AreaLayout layout, string id) => [.. layout.Variant.Blocks.Where(b => b.Block.Id == id)];

    /// <summary>
    /// A right turn of size 14 going down 2 rows, the band shifted to the turn's outside: the
    /// slope end and slope start run along the heading the turn starts with (North), right beside
    /// the band (x −1 and −2), falling away from it, each as far as the band reaches in it (task
    /// 8.19), the lower row starting later, as the band crosses it; the top row runs back beside the
    /// floor before the turn to the area's start (z 0) and on as far as the row below (z 13,
    /// decision 116); the exit is 2 levels lower.
    /// </summary>
    [Fact]
    public void Down_RowsRunAlongTheStartHeading_BesideTheBand()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        var end = Blocks(layout, "circuit-slope-end");
        var start = Blocks(layout, "circuit-slope-start");
        Assert.All(end, b => Assert.Equal((-1, -1, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.All(start, b => Assert.Equal((-2, -2, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.Equal(Enumerable.Range(0, 14), end.Select(b => b.Z).Order());
        Assert.Equal(Enumerable.Range(7, 7), start.Select(b => b.Z).Order());
        Assert.Equal(-2, layout.Shape.Connectors[1].Cell.Y);
    }

    /// <summary>
    /// Where the turn starts, the top row runs back beside the floor before it to the area's start,
    /// so the floor ends where the row ends and the row's own side border closes it (the user's
    /// walled maps, decision 116; no flat border). The slope start, shorter there, has no side
    /// border at that end: the bottom wall under the slope end runs on over its end cell, closed by a
    /// diagonal outer corner (session 24: the side border left a gap). At the far end both rows end
    /// together in their side borders, and no floor runs into one.
    /// </summary>
    [Fact]
    public void Down_TopRowRunsBackBesideTheFloor_AndEndsInItsSideBorder()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        Assert.DoesNotContain(layout.Ring, c => c.X == -1);
        var borders = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal))
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-2, -1, -2, "diag-out-left-bottom"), (-2, 0, -2, "straight-bottom"), (-2, 1, -2, "straight-bottom"), (-2, 2, -2, "straight-bottom"), (-2, 3, -2, "straight-bottom"),
            (-2, 4, -2, "straight-bottom"), (-2, 5, -2, "straight-bottom"), (-2, 6, -2, "straight-bottom"), (-2, 14, -2, "start-right"),
            (-1, -1, -1, "end-left"), (-1, 14, -1, "end-right"),
        ], borders);
    }

    /// <summary>
    /// Four rows (slope end, two straights, slope start): the steps between the rows are closed as
    /// in the user's maps (decisions 115, 116). Where the turn starts (the upper rows longer, Bottom
    /// pieces): a square inner corner under the slope end (which runs back to the area's start, 7
    /// cells longer; its bottom wall and an outer corner under the slope end's open edge), a diagonal
    /// pair between the straights (1 cell), under the lower straight (2 cells longer than the slope
    /// start) its bottom wall over the slope start's end cell and the next, and a diagonal outer
    /// corner. Where it ends (the lower rows longer, Top pieces): the slope end as long as the
    /// straight below, both in their side borders, then two diagonal pairs.
    /// </summary>
    [Fact]
    public void Down_StepsBetweenRows_AreClosedWithTheStepPieces()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 4), new AreaStep(AreaTurn.Straight, 2));

        Assert.Equal((0, 12), Span(layout, "circuit-slope-end"));
        Assert.Equal([(7, 12), (8, 13)], Blocks(layout, "circuit-slope-straight").GroupBy(b => b.X).OrderByDescending(g => g.Key).Select(g => (g.Min(b => b.Z), g.Max(b => b.Z))));
        Assert.Equal((10, 14), Span(layout, "circuit-slope-start"));
        var pieces = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal))
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-4, 7, -6, "diag-out-left-bottom"), (-4, 8, -6, "straight-bottom"), (-4, 9, -6, "straight-bottom"), (-4, 15, -6, "start-right"),
            (-3, 6, -4, "diag-out-left-bottom"), (-3, 7, -5, "diag-in-left-bottom"), (-3, 14, -5, "diag-in-right-top"), (-3, 15, -5, "diag-out-right-top"),
            (-2, -1, -2, "corner-out-left-bottom"), (-2, 0, -2, "straight-bottom"), (-2, 1, -2, "straight-bottom"), (-2, 2, -2, "straight-bottom"), (-2, 3, -2, "straight-bottom"),
            (-2, 4, -2, "straight-bottom"), (-2, 5, -2, "straight-bottom"), (-2, 6, -3, "corner-in-left-bottom"), (-2, 13, -3, "diag-in-right-top"), (-2, 14, -3, "diag-out-right-top"),
            (-1, -1, -1, "end-left"), (-1, 13, -1, "end-right"),
        ], pieces);
        Assert.All(layout.Variant.Blocks.Where(b => b.Block.Id.Contains("slope", StringComparison.Ordinal)), b => Assert.Equal(Direction.West, b.Direction));
    }

    /// <summary>
    /// A tight turn (size 5, 3 rows): the slope straight and the slope start below it start flush,
    /// 4 cells after the slope end. One curved inner piece (task 8.20, decision 117) closes both
    /// steps: the straight's end cell, the next cell of the bottom wall under the slope end and the
    /// slope start's end cell, 2 levels below the straight; the bottom wall and the outer corner go
    /// on as before, the slope start has no side border there.
    /// </summary>
    [Fact]
    public void Down_FlushRowsUnderALongerRow_GetACurvedPiece()
    {
        var layout = Lay(2, 0, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 5, Slope: AreaSlopeWay.Down, Rows: 3), new AreaStep(AreaTurn.Straight, 2));

        var curve = Assert.Single(layout.Variant.Blocks, b => b.Block.Id.Contains("curve", StringComparison.Ordinal));
        Assert.Equal(("circuit-border-slope-curve-in-left-bottom", -5, Direction.West), (curve.Block.Id, curve.Y, curve.Direction));
        var toWorld = TrackManiaMaker.Core.Geometry.Placement.Transform(curve.Block.Cells, curve.X, curve.Y, curve.Z, curve.Direction);
        Assert.Equal([(-4, 3), (-3, 2), (-3, 3)], curve.Block.Cells.Select(toWorld).Select(c => (c.X, c.Z)).Distinct().Order());
        var pieces = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal) && b != curve)
            .Select(b => (b.X, b.Z, b.Y, b.Block.Id["circuit-border-slope-".Length..])).Order().ToList();
        Assert.Equal(
        [
            (-4, 7, -4, "start-right"),
            (-3, -1, -2, "corner-out-left-bottom"), (-3, 0, -2, "straight-bottom"), (-3, 1, -2, "straight-bottom"), (-3, 7, -3, "straight-right"),
            (-2, -1, -1, "end-left"), (-2, 7, -1, "end-right"),
        ], pieces);
    }

    private static (int, int) Span(AreaLayout layout, string id) => (Blocks(layout, id).Min(b => b.Z), Blocks(layout, id).Max(b => b.Z));

    /// <summary>
    /// The line crosses the slope end (0 → −1, a crest) almost along it where the turn has barely
    /// begun, then the slope start more steeply, as the user's fast runs do (decision 113).
    /// </summary>
    [Fact]
    public void Down_TheLineCrossesTheCrestAlmostAlongIt()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));
        var rows = layout.Variant.LineRows!;

        var crossing = rows.Where(r => r.Level0 != r.Level1).ToList();
        Assert.Equal([(0, 0, -1, -1), (-1, -1, -2, 0)], crossing.Select(r => (r.Level0, r.Grade0, r.Level1, r.Grade1)).Distinct());
        Assert.InRange(crossing[0].Rate, 0.2, 0.35);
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
        var layout = Lay(1, 0, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 12, Slope: AreaSlopeWay.Up, Rows: 3), new AreaStep(AreaTurn.Straight, 1));

        Assert.All(Blocks(layout, "circuit-slope-end"), b => Assert.Equal((11, 3, Direction.North), (b.Z, b.Y, b.Direction)));
        Assert.All(Blocks(layout, "circuit-slope-straight"), b => Assert.Equal((10, 1), (b.Z, b.Y)));
        Assert.All(Blocks(layout, "circuit-slope-start"), b => Assert.Equal((9, 0), (b.Z, b.Y)));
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

    /// <summary>The line must cross every row within the turn: rows + the band's extra cells on the inside + 1 ≤ size.</summary>
    [Fact]
    public void TooTightForItsRows_IsRefused() =>
        Assert.Contains("use size 5 or more", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Right, 4, Slope: AreaSlopeWay.Down, Rows: 3)]).Error);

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
    /// The demo (hand-made): two turbos, then a right turn of size 22 going down 3 rows (4 levels)
    /// at 400+ km/h, a launch into the finish. Valid, no warnings, the car stays on the floor.
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndTheCarStaysOnTheFloor()
    {
        var spec = ReadSpec("sloped-turn-test.spec.json");

        var result = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table);

        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Slope is not null && s.Turn != AreaTurn.Straight) == true);
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Area is not null);
        Assert.True(result.Profile.Pieces[2].ExitKmh > 500, $"{result.Profile.Pieces[2].ExitKmh} km/h");
    }

    /// <summary>
    /// The stepped demo (task 8.19, hand-made): the same turn going down 5 rows (6 levels). The rows
    /// follow the curve, so their steps are closed with the step pieces: square corners, bottom and
    /// top walls, diagonal pairs, the bottom wall over the slope start's end and a diagonal outer
    /// corner beside it (decision 116). Valid, no warnings, the car stays on the floor.
    /// </summary>
    [Fact]
    public void SteppedDemo_IsValid_AndUsesTheStepPieces()
    {
        var spec = ReadSpec("stepped-slope-test.spec.json");

        var result = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table);

        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Area is not null);
        var area = spec.Pieces[2];
        var (layout, error) = AreaLayouts.Lay(Stadium.FindArea(area.Area!)!, area.Width!.Value, area.Path!, area.Shift ?? 0);
        Assert.True(layout is not null, error);
        var ids = layout.Variant.Blocks.Select(b => b.Block.Id).ToHashSet();
        Assert.Superset(ids.Where(id => id.Contains("slope") && (id.Contains("-in-") || id.Contains("-out-") || id.EndsWith("-bottom") || id.EndsWith("-top"))).ToHashSet(),
            new HashSet<string> { "circuit-border-slope-corner-in-left-bottom", "circuit-border-slope-corner-out-left-bottom", "circuit-border-slope-straight-bottom", "circuit-border-slope-diag-out-left-bottom",
                "circuit-border-slope-corner-in-right-top", "circuit-border-slope-corner-out-right-top", "circuit-border-slope-diag-in-right-top", "circuit-border-slope-diag-out-right-top",
                "circuit-border-slope-straight-top" });
    }

    /// <summary>
    /// The crest angle matters: the same turn with its band centred (an extra cell on the inside
    /// moves the rows one cell further in, crossed more steeply) throws the car off at that speed.
    /// </summary>
    [Fact]
    public void Demo_WithTheRowsOneCellFurtherIn_TakesOff()
    {
        var spec = ReadSpec("sloped-turn-test.spec.json");
        var steeper = spec with { Pieces = [.. spec.Pieces.Select(p => p.Area is null ? p : p with { Shift = 0 })] };

        var errors = TrackValidator.Validate(steeper, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table).Errors;

        Assert.Contains(errors, e => (e.CheckId, e.PieceIndex) == ("physics.area-takeoff", 2));
    }

    [Fact]
    public void Demo_BuildsTheRowsAndTheirBorders()
    {
        var blocks = TrackBuilder.ToBlocks(ReadSpec("sloped-turn-test.spec.json"), Stadium, TrackTypeTestsData.Prefabs);

        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeEnd");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeStraight");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeStart");
        Assert.Contains(blocks, b => b.Name.StartsWith("StadiumCircuitBorderSlopeStart", StringComparison.Ordinal));
        Assert.Equal(blocks.Count, blocks.Select(b => (b.X, b.Y, b.Z)).Distinct().Count());
    }
}
