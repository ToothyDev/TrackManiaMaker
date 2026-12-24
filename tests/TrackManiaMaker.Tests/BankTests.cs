using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Validation;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.AreaTestData;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Banked turns and sideways slopes in platform areas (task 8.9, decision 110).</summary>
public class BankTests
{
    /// <summary>
    /// A hairpin (two left quarter turns of size 9) banked with 3 rows: where the turns meet, the
    /// band's outer edge and the two rows inside it are a slope start and two slope straights
    /// rising outwards (North), as wide as the floor below reaches; the top wall beyond; the
    /// slope's side borders at the rows' ends, their low ends against the flat ring.
    /// </summary>
    [Fact]
    public void BankedHairpin_IsARowOfSlopesAcrossItsEnd()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 9, Bank: 3), new AreaStep(AreaTurn.Left, 9), new AreaStep(AreaTurn.Straight, 1));

        // The turns meet heading West at z = 9.5: the line's row is z = 9, the band's outer cell z = 10.
        var start = Blocks(layout, "circuit-slope-start");
        var straight = Blocks(layout, "circuit-slope-straight");
        Assert.All(start, b => Assert.Equal((8, 0, Direction.North), (b.Z, b.Y, b.Direction)));
        Assert.Equal([(9, 1), (10, 3)], straight.Select(b => (b.Z, b.Y)).Distinct().Order());
        // As wide as the floor in the row below: both legs and the hairpin's end between them.
        var floorBelow = layout.Variant.Blocks.Where(b => b.Z == 7 && b.Block.Id == "circuit-base").Select(b => b.X).ToList();
        Assert.Equal((floorBelow.Min(), floorBelow.Max()), (start.Min(b => b.X), start.Max(b => b.X)));
        Assert.All(new[] { 9, 10 }, z => Assert.Equal(start.Select(b => b.X).Order(), straight.Where(b => b.Z == z).Select(b => b.X).Order()));
        // The top wall beyond the top row, 2 levels above it; the rows' side borders, Left on the left looking uphill (+X).
        var wall = Blocks(layout, "circuit-border-slope-straight-top");
        Assert.Equal(start.Count, wall.Count);
        Assert.All(wall, b => Assert.Equal((11, 5, Direction.North), (b.Z, b.Y, b.Direction)));
        var (minX, maxX) = (start.Min(b => b.X), start.Max(b => b.X));
        Assert.Equal([(minX - 1, "circuit-border-slope-start-right"), (maxX + 1, "circuit-border-slope-start-left")],
            layout.Variant.Blocks.Where(b => b.Z == 8 && b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal)).Select(b => (b.X, b.Block.Id)).Order());
        // The top wall's ends: the diagonal corners beside them (task 8.17), at its level, Left on the left.
        Assert.Equal([(minX - 1, 11, 5, Direction.North, "circuit-border-slope-diag-out-right-top"), (maxX + 1, 11, 5, Direction.North, "circuit-border-slope-diag-out-left-top")],
            layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope-diag", StringComparison.Ordinal)).Select(b => (b.X, b.Z, b.Y, b.Direction, b.Block.Id)).Order());
        // Below the side borders' low ends: the flat ring; none beside the bank's rows or its top wall.
        Assert.Contains(new GridCell(minX - 1, 0, 7), layout.Ring);
        Assert.Contains(new GridCell(maxX + 1, 0, 7), layout.Ring);
        Assert.DoesNotContain(layout.Ring, c => c.Z >= 8);
        // The level stays: the exit is at the entry's level.
        Assert.Equal(0, layout.Shape.Connectors[1].Cell.Y);
    }

    /// <summary>
    /// The line crosses the bank as it turns: up the slope start (flat → slope) and into the
    /// middle of the first straight at the apex, where it runs along the row, and down again.
    /// </summary>
    [Fact]
    public void BankedHairpin_TheLineRidesUpAndDown()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 9, Bank: 3), new AreaStep(AreaTurn.Left, 9), new AreaStep(AreaTurn.Straight, 1));
        var rows = layout.Variant.LineRows!;
        var line = layout.Variant.Line!;

        Assert.Null(layout.Variant.LineKnots);
        Assert.Equal(line.Count, rows.Count);
        var onBank = rows.Select((r, i) => (r, i)).Where(x => x.r.Level1 != x.r.Level0).ToList();
        Assert.NotEmpty(onBank);
        // Up the start row (0 → 1 level, flat → sloped), then the straight (1 → 3); moving outwards, then inwards.
        Assert.Equal([(0, 0, 1, 1), (1, 1, 3, 1)], onBank.Select(x => (x.r.Level0, x.r.Grade0, x.r.Level1, x.r.Grade1)).Distinct());
        Assert.True(onBank[0].r.Rate > 0.3 && onBank[^1].r.Rate < -0.3);
        // At the apex (the line's point farthest North) the line runs along the straight's middle.
        var apex = Enumerable.Range(0, line.Count).MaxBy(i => line[i].Z);
        Assert.Equal((1, 0.5, 0.0), (rows[apex].Level0, Math.Round(rows[apex].T, 2), Math.Round(rows[apex].Rate, 2)));
    }

    [Theory]
    [InlineData(1, "2 to 6 rows")]
    [InlineData(7, "2 to 6 rows")]
    public void Bank_HasTwoToSixRows(int rows, string error) =>
        Assert.Contains(error, AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Left, 9, Bank: rows), new AreaStep(AreaTurn.Left, 9)]).Error);

    /// <summary>A bank whose rows would run on beside flat floor (the band goes on along them) and end at its exit is refused.</summary>
    [Fact]
    public void Bank_MustNotCoverTheExit() =>
        Assert.Contains("must not lie on a bank", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Left, 9, Bank: 3), new AreaStep(AreaTurn.Straight, 2)]).Error);

    /// <summary>
    /// Generated banked hairpins as drivers take them (decision 214): both quarter turns the same size, the band centred on
    /// the line, a turbo or checkpoint on the first slope straight, and no braking for the turn.
    /// </summary>
    [Fact]
    public void GeneratedBanks_AreLowAndDrivenWithoutBraking()
    {
        var type = GeneratedTracks.Fullspeed.With(("circuit-border-slope-straight-top", 30), ("circuit-turbo-left", 5), ("circuit-turbo-right", 5),
            ("platform-checkpoint-left", 5), ("platform-checkpoint-right", 5));
        var banked = GeneratedTracks.First(8, type).SelectMany(t => t.Spec.Pieces.Select((p, i) => (Piece: p, Index: i, t.Spec))
            .Where(x => x.Piece.Path?.Any(s => s.Bank is not null) == true)).ToList();

        Assert.NotEmpty(banked);
        Assert.All(banked, x =>
        {
            var turns = x.Piece.Path!.Where(s => s.Turn != AreaTurn.Straight).Take(2).ToList();
            Assert.Equal((turns[0].Turn, turns[0].Cells), (turns[1].Turn, turns[1].Cells));
            Assert.Equal(0, x.Piece.Shift ?? 0);
            // The line's row above the slope start: the bank's rows less the start and those of the band's outside.
            Assert.InRange(turns[0].Bank!.Value - 1 - (x.Piece.Width!.Value - 1) / 2, 1, turns[0].Floor is null && turns[0].Checkpoint is null ? 2 : 1);
            var speed = TrackValidator.Validate(x.Spec, Stadium, Prefabs, Table).Profile!.Pieces[x.Index];
            Assert.True(speed.MinKmh >= speed.EntryKmh - 1, $"brakes from {speed.EntryKmh:0} to {speed.MinKmh:0} km/h");
        });
    }

    /// <summary>
    /// A slope down to the right, laid sideways (2 rows): the band and a shoulder at the entry's
    /// level, the slope end and slope start falling away to the right, then a shoulder and a band
    /// as wide 2 levels lower; the line changes lanes over them.
    /// </summary>
    [Fact]
    public void SidewaysSlope_CrossesToABandAtTheOtherLevel()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Straight, 10, Slope: AreaSlopeWay.Down, Side: AreaSide.Right, Rows: 2), new AreaStep(AreaTurn.Straight, 2));
        List<(int X, int Y)> Row(int z) => [.. layout.Variant.Blocks.Where(b => b.Z == z && b.Block.Id.StartsWith("circuit-", StringComparison.Ordinal) && !b.Block.Id.Contains("border", StringComparison.Ordinal)).Select(b => (b.X, b.Y)).OrderByDescending(b => b.X)];

        // Across the step (z = 1..10), from the left: band (x 0, −1), shoulder (−2), end (−3), start (−4), shoulder (−5), band (−6, −7).
        Assert.Equal([(0, 0), (-1, 0), (-2, 0), (-3, -1), (-4, -2), (-5, -2), (-6, -2), (-7, -2)], Row(5));
        Assert.All(Blocks(layout, "circuit-slope-end").Concat(Blocks(layout, "circuit-slope-start")), b => Assert.Equal(Direction.West, b.Direction));
        // The exit: the lower band's line, 2 levels down, 6 cells to the right.
        Assert.Equal(new GridCell(-6, -2, 12), layout.Shape.Connectors[1].Cell);
        // Side borders at both ends of each row; the band before and after keeps its own ring.
        Assert.Equal(4, layout.Variant.Blocks.Count(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal)));
        Assert.Contains(new GridCell(-2, 0, 0), layout.Ring);
        // The line crosses the end row (a crest) then the start row, falling to the right.
        var rows = layout.Variant.LineRows!;
        Assert.Equal([(0, 0, -1, -1), (-1, -1, -2, 0)], rows.Where(r => r.Level0 != r.Level1).Select(r => (r.Level0, r.Grade0, r.Level1, r.Grade1)).Distinct());
    }

    [Fact]
    public void SidewaysSlope_UpIsTheSlopeRisingAway()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 8, Slope: AreaSlopeWay.Up, Side: AreaSide.Left, Rows: 3));

        Assert.Equal(["circuit-slope-start", "circuit-slope-straight", "circuit-slope-end"],
            layout.Variant.Blocks.Where(b => b.Z == 3 && b.Block.Id.StartsWith("circuit-slope", StringComparison.Ordinal)).OrderBy(b => b.X).Select(b => b.Block.Id));
        Assert.Equal(new GridCell(8, 4, 7), layout.Shape.Connectors[1].Cell);
    }

    [Fact]
    public void Spec_RoundTripsBanksAndSidewaysSlopes()
    {
        var path = new[] { new AreaStep(AreaTurn.Left, 9, Bank: 3), new AreaStep(AreaTurn.Left, 9), new AreaStep(AreaTurn.Straight, 12, Slope: AreaSlopeWay.Down, Side: AreaSide.Right, Rows: 2) };
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [new SpecPiece { Area = "platform-area", X = 3, Y = 2, Z = 4, Direction = Direction.East, Width = 3, Path = path }] };

        var json = SpecJson.WriteString(spec);

        Assert.Contains("\"bank\": 3", json);
        Assert.Contains("\"side\": \"right\"", json);
        Assert.Contains("\"rows\": 2", json);
        Assert.Equal(path, SpecJson.Read(json).Pieces[0].Path);
    }

    [Theory]
    [InlineData("""{"straight":4,"bank":3}""")]
    [InlineData("""{"left":9,"bank":"left"}""")]
    [InlineData("""{"straight":8,"side":"left","rows":2}""")]
    [InlineData("""{"straight":8,"slope":"up","side":"left"}""")]
    [InlineData("""{"straight":8,"slope":"up","rows":2}""")]
    [InlineData("""{"straight":8,"slope":"up","side":"up","rows":2}""")]
    public void Spec_RejectsBadBanksAndSidewaysSlopes(string step)
    {
        var json = """{"formatVersion":1,"environment":"Stadium","pieces":[{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[""" + step + "]}]}";
        Assert.IsAssignableFrom<SpecFormatException>(Record.Exception(() => SpecJson.Read(json)));
    }

    /// <summary>
    /// The demo (hand-made): from the start down a slope laid sideways (2 levels, 18 cells: the
    /// car speeds up to ~400 km/h over it and stays on the floor), then a banked hairpin taken at
    /// 400–520 km/h, then a launch into the finish. Valid, no warnings.
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndTheCarStaysOnTheFloor()
    {
        var spec = ReadSpec("banked-area-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        AssertValid(result, noWarnings: true);
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Side is not null) == true);
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Bank is not null) == true);
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Area is not null);
        Assert.True(result.Profile.Pieces[3].MinKmh > 350, $"{result.Profile.Pieces[3].MinKmh} km/h in the hairpin");
    }

    /// <summary>
    /// The slope end crossed sideways is still a crest: with a third of the gravity (the car
    /// stays on far less) it throws the car off the floor there; the bank (planes and a valley) doesn't.
    /// </summary>
    [Fact]
    public void SidewaysSlopeDown_IsACrest_TheBankIsNot()
    {
        var spec = ReadSpec("banked-area-test.spec.json");
        var light = PhysicsTestData.Table with { Gravity = new Core.Physics.PhysicsValue(8, "estimate") };

        var errors = ValidateWithPhysics(spec, light, FixedWallridePrefabs).Errors;

        Assert.Contains(errors, e => (e.CheckId, e.PieceIndex) == ("physics.area-takeoff", 2));
        Assert.DoesNotContain(errors, e => (e.CheckId, e.PieceIndex) == ("physics.area-takeoff", 3));
    }

    [Fact]
    public void Demo_BuildsTheBankAndItsWalls()
    {
        var blocks = TrackBuilder.ToBlocks(ReadSpec("banked-area-test.spec.json"), Stadium, FixedWallridePrefabs);

        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderSlopeStraightTop");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeEnd");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderSlopeStartLeft");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderSlopeDiagOutLeftTop");
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
    }
}
