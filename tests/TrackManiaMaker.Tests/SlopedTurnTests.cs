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
    /// the band (x −1 and −2), falling away from it, from where the turn starts (z 2) to as far as
    /// the band reaches; the exit is 2 levels lower.
    /// </summary>
    [Fact]
    public void Down_RowsRunAlongTheStartHeading_BesideTheBand()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        var end = Blocks(layout, "circuit-slope-end");
        var start = Blocks(layout, "circuit-slope-start");
        Assert.All(end, b => Assert.Equal((-1, -1, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.All(start, b => Assert.Equal((-2, -2, Direction.West), (b.X, b.Y, b.Direction)));
        Assert.Equal(Enumerable.Range(2, 12), end.Select(b => b.Z).Order());
        Assert.Equal(end.Select(b => b.Z).Order(), start.Select(b => b.Z).Order());
        Assert.Equal(-2, layout.Shape.Connectors[1].Cell.Y);
    }

    /// <summary>
    /// Where the turn starts, the band before runs on beside the top row: its end there gets a flat
    /// border at the upper level (as in the user's maps), the lower rows their side borders; at the
    /// far end every row gets its side borders, and no floor runs into one.
    /// </summary>
    [Fact]
    public void Down_TopRowEndsAtAFlatBorder()
    {
        var layout = Lay(2, 1, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 14, Slope: AreaSlopeWay.Down, Rows: 2), new AreaStep(AreaTurn.Straight, 2));

        Assert.Contains(new GridCell(-1, 0, 1), layout.Ring);
        var borders = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal)).Select(b => (b.X, b.Z, b.Block.Id)).Order().ToList();
        Assert.Equal([(-2, 1, "circuit-border-slope-start-left"), (-2, 14, "circuit-border-slope-start-right"), (-1, 14, "circuit-border-slope-end-right")], borders);
    }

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
