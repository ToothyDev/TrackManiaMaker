using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.AreaTestData;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Platform areas (task 8.5, decision 94): layout, spec format, validation, building.</summary>
public class AreaTests
{
    private static List<(int X, int Z)> Floor(AreaLayout layout) =>
        [.. layout.Variant.Blocks.Where(b => b.Block.Id == "circuit-base").Select(b => (b.X, b.Z)).Order()];

    /// <summary>An area placed so that its grid is the world's (North, smallest x/z where they are).</summary>
    private static SpecPiece At(AreaLayout layout, int dx = 0, int dz = 0) => new()
    {
        Area = layout.Area.Id, Width = layout.Width, Shift = layout.Shift, Path = layout.Path, Direction = Direction.North,
        X = layout.Shape.Cells.Min(c => c.X) + dx, Y = 1, Z = layout.Shape.Cells.Min(c => c.Z) + dz,
    };

    /// <summary>
    /// The border of one area on its own, with both ends taken (as if other pieces joined there), in
    /// the area's grid (placed 10 cells in from the map's edge, so that cells behind the ring are free).
    /// </summary>
    private static List<PrefabBlock> Border(AreaLayout layout)
    {
        var taken = layout.Ends.SelectMany(c => new[] { new GridCell(c.X + 10, 1, c.Z + 10), new GridCell(c.X + 10, 2, c.Z + 10) }).ToHashSet();
        return [.. AreaBorders.Place([(0, layout, At(layout, 10, 10))], taken, Stadium.Grid).Select(b => new PrefabBlock(b.Block, b.X - 10, b.Y - 1, b.Z - 10, b.Direction))];
    }

    [Fact]
    public void Catalog_HasThePlatformArea()
    {
        Assert.Equal("circuit-base", Platform.Floor.Id);
        Assert.Equal("platform-surface", Platform.ConnectorType);
        Assert.Equal(1, Platform.Clearance);
        Assert.Equal(3, Platform.WidthWeights.MaxBy(w => w.Value).Key);
    }

    [Fact]
    public void Straight_IsWidthCellsAcross_WithTheCellsAboveKeptFree()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 4));

        Assert.Equal([.. from x in new[] { -1, 0, 1 } from z in Enumerable.Range(0, 4) select (x, z)], Floor(layout).Order());
        Assert.Equal(new CatalogConnector(new GridCell(0, 0, 0), Direction.South, "platform-surface", ConnectorFlow.In), layout.Shape.Connectors[0]);
        Assert.Equal(new CatalogConnector(new GridCell(0, 0, 3), Direction.North, "platform-surface", ConnectorFlow.Out), layout.Shape.Connectors[1]);
        Assert.All(layout.Variant.Blocks, b => Assert.Equal(0, b.Y));
        Assert.Equal(12, layout.Variant.Blocks.Count);
        // Floor and border, each with the level above kept free (clearance 1).
        Assert.Equal(12 + 8, layout.Shape.Cells.Count(c => c.Y == 1));
    }

    /// <summary>Task 8.6: a straight border piece beside each side of the floor, facing it; the ends stay open.</summary>
    [Fact]
    public void Straight_HasBorderPiecesAlongBothSides_NotAtTheEnds()
    {
        var border = Border(Lay(3, new AreaStep(AreaTurn.Straight, 4)))
            .Select(b => (b.Block.Id, b.X, b.Z, b.Direction)).Order().ToList();
        // The straight piece has the floor on its North side: on the East (−X) of the floor it faces West.
        Assert.Equal([.. Enumerable.Range(0, 4).Select(z => ("circuit-border-straight", -2, z, Direction.West))
            .Concat(Enumerable.Range(0, 4).Select(z => ("circuit-border-straight", 2, z, Direction.East))).Order()], border);
    }

    /// <summary>
    /// Around a turn: every cell beside the floor (not at the ends) is covered by a piece that fits
    /// it, facing the floor; along the 45° stair steps the diagonal pieces (task 8.10, decision 120).
    /// </summary>
    [Theory]
    [InlineData(3, 1, 4, "circuit-border-diag-in", "circuit-border-diag-out")]
    [InlineData(3, 3, 3, "circuit-border-curve-gt4", "circuit-border-curve-gt2-out")]
    [InlineData(2, 3, 5, "circuit-border-curve-gt2", "circuit-border-curve-gt3-out")]
    [InlineData(2, 3, 10, "circuit-border-diag-in", "circuit-border-curve-gt4-out")]
    public void Turn_IsRingedByBorderPieces_ThatFitTheFloor(int width, int straight, int size, string inside, string outside)
    {
        var layout = Lay(width, new AreaStep(AreaTurn.Straight, straight), new AreaStep(AreaTurn.Left, size), new AreaStep(AreaTurn.Straight, straight));
        var floor = Floor(layout).ToHashSet();
        var border = Border(layout);
        bool IsFloor(GridCell c) => floor.Contains((c.X, c.Z));
        GridCell At(PrefabBlock b) => new(b.X, 0, b.Z);
        List<GridCell> CellsOf(PrefabBlock b) => [.. Placement.Place(b.Block, b.X, 0, b.Z, b.Direction).Cells.Where(c => c.Y == 0)];

        var covered = border.SelectMany(CellsOf).ToList();
        Assert.Equal(covered.Count, covered.Distinct().Count());
        Assert.DoesNotContain(covered, IsFloor);
        foreach (var b in border)
        {
            var ahead = Placement.Neighbour(At(b), b.Direction);
            var right = Placement.Turn(b.Direction, 1);
            var leftSide = Placement.Turn(b.Direction, 3);
            switch (b.Block.Id)
            {
                case "circuit-border-straight":
                    Assert.True(IsFloor(ahead) && !IsFloor(Placement.Neighbour(At(b), leftSide)) && !IsFloor(Placement.Neighbour(At(b), right)), $"{b}");
                    break;
                case "circuit-border-corner-in" or "circuit-border-diag-in":
                    Assert.True(IsFloor(ahead) && IsFloor(Placement.Neighbour(At(b), leftSide)), $"{b}");
                    break;
                case "circuit-border-corner-out" or "circuit-border-diag-out":
                    Assert.True(!IsFloor(ahead) && IsFloor(Placement.Neighbour(ahead, right)), $"{b}");
                    break;
                default:
                    // A curve: the floor around it as measured in real maps.
                    var curve = Platform.Border!.Curves!.Single(c => c.Block.Id == b.Block.Id);
                    var toWorld = Placement.Transform(curve.Block.Cells, b.X, 0, b.Z, b.Direction);
                    Assert.All(curve.Floor, l => Assert.True(IsFloor(toWorld(new GridCell(l.X, 0, l.Z))), $"{b}: {l}"));
                    Assert.All(curve.Open, l => Assert.False(IsFloor(toWorld(new GridCell(l.X, 0, l.Z))), $"{b}: {l}"));
                    break;
            }
        }
        // Every cell touching the floor has a piece, except behind the entry and beyond the exit.
        var exit = layout.Shape.Connectors[1];
        var beyond = Placement.Neighbour(exit.Cell, exit.Side);
        var ringCells = covered.Select(c => (c.X, c.Z)).ToHashSet();
        var touching = floor.SelectMany(c => from dx in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } select (X: c.X + dx, Z: c.Z + dz))
            .Where(c => !floor.Contains(c)).Distinct();
        Assert.All(touching, c => Assert.True(ringCells.Contains(c) || c.Z == -1 || c.X == beyond.X, $"{c}"));
        Assert.Contains(border, b => b.Block.Id == inside);
        Assert.Contains(border, b => b.Block.Id == outside);
    }

    /// <summary>
    /// Where a much wider area goes on into a 2-wide one, the square corners between the wider end
    /// and the narrow sides are rounded with the inner curves (task 8.10, decision 120): 2 cells
    /// of overhang on each side take the 2 × 2 curve, 3 cells the 3 × 3 one.
    /// </summary>
    [Theory]
    [InlineData(6, "circuit-border-curve-gt2")]
    [InlineData(8, "circuit-border-curve-gt3")]
    public void Seam_FromAMuchWiderArea_IsRounded(int width, string curve)
    {
        var a = Lay(width, new AreaStep(AreaTurn.Straight, 3));
        var b = Lay(2, new AreaStep(AreaTurn.Straight, 5));
        var (pa, pb) = (At(a, 10, 10), At(b, 10, 13));
        var pieces = new[] { pa, pb };
        var occupied = new[] { a, b }.SelectMany((l, i) => Placement.Place(l.Shape, pieces[i]).Cells).ToHashSet();
        var blocks = AreaBorders.Place([(0, a, pa), (1, b, pb)], occupied, Stadium.Grid);

        Assert.Equal(2, blocks.Count(x => x.Block.Id == curve));
        Assert.DoesNotContain(blocks, x => x.Block.Id is "circuit-border-corner-in" or "circuit-border-diag-in");
    }

    /// <summary>
    /// The border walls demo (task 8.10): turns and seams of every kind the smoother pieces need, so
    /// every flat border piece of the catalog stands in it, none overlapping another block.
    /// </summary>
    [Fact]
    public void BorderWallsDemo_UsesEveryFlatBorderPiece()
    {
        var spec = ReadSpec("border-walls-test.spec.json");
        Assert.True(ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs).Valid);
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, FixedWallridePrefabs);

        var border = Platform.Border!;
        var pieces = new[] { border.Straight, border.InnerCorner, border.OuterCorner, border.DiagIn!, border.DiagOut! }.Concat(border.Curves!.Select(c => c.Block));
        Assert.All(pieces, p => Assert.Contains(blocks, b => b.Name == p.GameName));
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
    }

    /// <summary>Where a 4-wide area goes on into a 2-wide one, the wider end is closed and the corners fit across the seam.</summary>
    [Fact]
    public void Seam_BetweenWidths_IsClosed()
    {
        var a = Lay(4, new AreaStep(AreaTurn.Straight, 3));
        var b = Lay(2, new AreaStep(AreaTurn.Straight, 3));
        // b's entry cell (0, 0) lies right beyond a's exit cell (0, 2), both placed on the world grid.
        var (pa, pb) = (At(a, 10, 10), At(b, 10, 13));
        var pieces = new[] { pa, pb };
        var occupied = new[] { a, b }.SelectMany((l, i) => Placement.Place(l.Shape, pieces[i]).Cells).ToHashSet();
        var blocks = AreaBorders.Place([(0, a, pa), (1, b, pb)], occupied, Stadium.Grid);

        GridCell World(AreaLayout l, SpecPiece p, GridCell c) => Placement.Transform(l.Shape.Cells, p.X, p.Y, p.Z, p.Direction)(c);
        var floor = a.Floor.Select(c => World(a, pa, c)).Concat(b.Floor.Select(c => World(b, pb, c))).Select(c => (c.X, c.Z)).ToHashSet();
        var border = blocks.Select(x => (x.X, x.Z)).ToHashSet();
        var openEnds = a.Ends.Where(c => c.Z == -1).Select(c => World(a, pa, c)).Concat(b.Ends.Where(c => c.Z > 0).Select(c => World(b, pb, c)))
            .Select(c => (c.X, c.Z)).ToHashSet();
        var touching = floor.SelectMany(c => from dx in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } select (c.X + dx, c.Z + dz))
            .Where(c => !floor.Contains(c)).Distinct();
        Assert.All(touching, c => Assert.True(border.Contains(c) || openEnds.Contains(c), $"{c}"));
        // The cells beside b's first row, in front of a's wider last row: inner corners (floor behind and
        // beside), diagonal ones since the wall turns again right beside them (decision 120).
        Assert.Equal(2, blocks.Count(x => x.Block.Id == "circuit-border-diag-in" && x.Z == 13));
    }

    /// <summary>Decision 97: a straight step with a floor block is a strip of it across the whole width, facing the driving direction.</summary>
    [Fact]
    public void Strip_CoversTheWholeWidth()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Right, 3), new AreaStep(AreaTurn.Straight, 1, "circuit-turbo"), new AreaStep(AreaTurn.Straight, 2));
        var turbos = layout.Variant.Blocks.Where(b => b.Block.Id == "circuit-turbo").ToList();

        Assert.Equal(3, turbos.Count);
        // After the right turn the line heads East (−X): one column of cells, across the band.
        Assert.Single(turbos.Select(b => b.X).Distinct());
        Assert.All(turbos, b => Assert.Equal(Direction.East, b.Direction));
        Assert.Equal(layout.Floor.Count, layout.Variant.Blocks.Count);
        var effect = Assert.Single(layout.Variant.LineEffects!);
        Assert.Equal("circuit-turbo", effect.Block);
        // The effect starts where the line reaches the strip: in its column.
        Assert.Equal(turbos[0].X, (int)Math.Floor(layout.Variant.Line![effect.Point].X));
    }

    /// <summary>Decision 122: a strip one cell across lies on the line, in every row of its step, the turbo starting again in each.</summary>
    [Fact]
    public void Strip_OneCellAcross_LiesOnTheLine()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Straight, 3, "circuit-turbo", Across: 1), new AreaStep(AreaTurn.Straight, 1));
        var turbos = layout.Variant.Blocks.Where(b => b.Block.Id == "circuit-turbo").OrderBy(b => b.Z).ToList();

        Assert.Equal([1, 2, 3], turbos.Select(b => b.Z));
        var effects = layout.Variant.LineEffects!;
        Assert.Equal(3, effects.Count);
        for (var k = 0; k < 3; k++)
        {
            var point = layout.Variant.Line![effects[k].Point];
            Assert.Equal((turbos[k].X, turbos[k].Z), ((int)Math.Floor(point.X), (int)Math.Round(point.Z)));
        }
        Assert.Equal(layout.Floor.Count, layout.Variant.Blocks.Count);
    }

    /// <summary>Two cells across: the line's own and one beside it, on the side with more of the band.</summary>
    [Fact]
    public void Strip_TwoCellsAcross_IncludeTheLine()
    {
        var layout = Lay(4, new AreaStep(AreaTurn.Straight, 1, "circuit-turbo", Across: 2), new AreaStep(AreaTurn.Straight, 1));
        var turbos = layout.Variant.Blocks.Where(b => b.Block.Id == "circuit-turbo").Select(b => b.X).Order().ToList();

        Assert.Equal(2, turbos.Count);
        Assert.Equal(1, turbos[1] - turbos[0]);
        Assert.Contains((int)Math.Floor(layout.Variant.Line![0].X), turbos);
    }

    [Fact]
    public void Strip_WiderThanTheBand_IsRefused() =>
        Assert.Contains("1 to 2 cells across", AreaLayouts.Lay(Platform, 2, [new AreaStep(AreaTurn.Straight, 1, "circuit-turbo", Across: 3)]).Error);

    [Fact]
    public void Strip_MustBeAStripBlockOfTheArea() =>
        Assert.Contains("not a strip block", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Straight, 1, "circuit-base")]).Error);

    /// <summary>The car gets the strip's turbo: without the strip the same track is slower from there on.</summary>
    [Fact]
    public void Strip_BoostsTheCar()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        var i = spec.Pieces.Select((p, k) => (p, k)).First(x => x.p.Path?.Any(s => s.Floor is not null) == true).k;
        var plain = spec.With(i, spec.Pieces[i] with { Path = [.. spec.Pieces[i].Path!.Select(s => s with { Floor = null })] });

        double Top(TrackSpec s) => ValidateWithPhysics(s, prefabs: FixedWallridePrefabs).Profile!.Pieces[i + 1].MaxKmh;
        Assert.True(Top(spec) > Top(plain) + 10, $"{Top(spec)} vs {Top(plain)} km/h");
    }

    /// <summary>A slope up (decision 101): rows of slope start, straight, end across the whole width, borders beside each row.</summary>
    [Fact]
    public void SlopeUp_SpansTheWholeWidth_WithTransitionsAndBorders()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Straight, 3, Slope: AreaSlopeWay.Up), new AreaStep(AreaTurn.Straight, 1));
        List<(int X, int Y, string Id, Direction Direction)> Row(int z, string kind) =>
            [.. layout.Variant.Blocks.Where(b => b.Z == z && b.Block.Id.StartsWith(kind, StringComparison.Ordinal)).Select(b => (b.X, b.Y, b.Block.Id, b.Direction)).Order()];

        // Rows 1–3: start (flat → up, 1 level), straight (2 levels), end (1 level): 4 levels up in all.
        Assert.Equal([(-1, 0, "circuit-slope-start", Direction.North), (0, 0, "circuit-slope-start", Direction.North), (1, 0, "circuit-slope-start", Direction.North)], Row(1, "circuit-slope"));
        Assert.All(Row(2, "circuit-slope"), b => Assert.Equal((1, "circuit-slope-straight"), (b.Y, b.Id)));
        Assert.All(Row(3, "circuit-slope"), b => Assert.Equal((3, "circuit-slope-end"), (b.Y, b.Id)));
        Assert.Equal(3, Row(3, "circuit-slope").Count);
        // Flat floor before and after, the exit 4 levels up.
        Assert.All(Row(0, "circuit-base"), b => Assert.Equal(0, b.Y));
        Assert.All(Row(4, "circuit-base"), b => Assert.Equal(4, b.Y));
        Assert.Equal(new GridCell(0, 4, 4), layout.Shape.Connectors[1].Cell);
        // The borders beside each row: the left one on the left looking uphill (+X), at the row's y, facing the same way.
        Assert.Equal([(-2, 0, "circuit-border-slope-start-right", Direction.North), (2, 0, "circuit-border-slope-start-left", Direction.North)], Row(1, "circuit-border-slope"));
        Assert.Equal([(-2, 1, "circuit-border-slope-straight-right", Direction.North), (2, 1, "circuit-border-slope-straight-left", Direction.North)], Row(2, "circuit-border-slope"));
        Assert.Equal([(-2, 3, "circuit-border-slope-end-right", Direction.North), (2, 3, "circuit-border-slope-end-left", Direction.North)], Row(3, "circuit-border-slope"));
        // The flat ring stays beside the flat rows only, each at its floor's level.
        Assert.DoesNotContain(layout.Ring, c => c.Z is >= 1 and <= 3);
        Assert.Contains(new GridCell(2, 0, 0), layout.Ring);
        Assert.Contains(new GridCell(2, 4, 4), layout.Ring);
        // The shape keeps the level above every slope and border free (clearance), no cell twice.
        Assert.Contains(new GridCell(0, 3, 2), layout.Shape.Cells);
        Assert.Contains(new GridCell(2, 4, 2), layout.Shape.Cells);
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        // The line's levels at the row boundaries.
        Assert.Equal([(0, Incline.Flat), (1, Incline.Up), (3, Incline.Up), (4, Incline.Flat)], layout.Variant.LineKnots!.Select(k => (k.Level, k.Incline)));
        Assert.All(layout.Variant.LineKnots!, (k, i) => Assert.Equal(1 + i, layout.Variant.Line![k.Point].Z, 6));
    }

    [Fact]
    public void SlopeDown_IsTheSlopeTurnedRound()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 2, Slope: AreaSlopeWay.Down));
        var slopes = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-slope", StringComparison.Ordinal)).ToList();

        // Downhill: the end first (its flat top at the entry), then the start; both face back uphill.
        Assert.Equal([("circuit-slope-end", 0, -1), ("circuit-slope-start", 1, -2)], slopes.Select(b => (b.Block.Id, b.Z, b.Y)).Distinct().OrderBy(b => b.Z));
        Assert.All(slopes, b => Assert.Equal(Direction.South, b.Direction));
        Assert.Equal(new GridCell(0, -2, 1), layout.Shape.Connectors[1].Cell);
        // Looking uphill (South) the left is −X: the left border stands on the driving right.
        var borders = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("circuit-border-slope", StringComparison.Ordinal) && b.Z == 0).OrderBy(b => b.X).ToList();
        Assert.Equal(["circuit-border-slope-end-left", "circuit-border-slope-end-right"], borders.Select(b => b.Block.Id));
        Assert.Equal([(0, -1, Incline.Down), (1, -2, Incline.Flat)], layout.Variant.LineKnots!.Skip(1).Select(k => ((int)Math.Floor(layout.Variant.Line![k.Point].Z) - 1, k.Level, k.Incline)));
    }

    [Theory]
    [InlineData(1, "at least 2 cells")]
    [InlineData(2, null)]
    public void Slope_NeedsStartAndEnd(int cells, string? error)
    {
        var e = AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Straight, cells, Slope: AreaSlopeWay.Up)]).Error;
        if (error is null)
            Assert.Null(e);
        else
            Assert.Contains(error, e);
    }

    /// <summary>
    /// The in-game-tested sloped demo: its climb passes; its straight-on down slope throws the
    /// car off the floor (user: "flies a long way", decision 105), and its platform-to-road
    /// launches the car over the GT curve right after it. (From decision 183 until flights had air drag, decision 191, the
    /// flight off the down slope also landed too close to what follows for the car to settle; it now comes down 6 m sooner.)
    /// </summary>
    [Fact]
    public void SlopedDemo_OnlyTheDownhillAndTheLaunchAreRefused()
    {
        var spec = ReadSpec("sloped-area-test.spec.json");
        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        var down = spec.Pieces.Select((p, k) => (p, k)).First(x => x.p.Path?.Any(s => s.Slope == AreaSlopeWay.Down) == true).k;
        var launch = spec.Pieces.Select((p, k) => (p, k)).Last(x => x.p.Block == "platform-to-road").k;
        Assert.Equal([(down, "physics.area-takeoff"), (launch, "physics.landing"), (launch + 3, "physics.landing")],
            result.Errors.Select(e => (e.PieceIndex ?? -1, e.CheckId)).ToList());
        Assert.Empty(result.Warnings);
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Slope == AreaSlopeWay.Up) == true);
        Assert.Contains(spec.Pieces, p => p.Path?.Any(s => s.Slope == AreaSlopeWay.Down) == true);
        // No one-cell slope pieces between areas any more.
        Assert.DoesNotContain(spec.Pieces, p => p.Block?.StartsWith("circuit-slope", StringComparison.Ordinal) == true || p.Block == "platform-slope-start");
    }

    /// <summary>
    /// The demos of sessions 17 and 18 (user: braked hard before the launch, then hit the wall;
    /// "launched into orbit"): taken at full speed (task 8.14: no braking before a launch), the
    /// platform-to-road throws the car into what follows, and the validator now says so.
    /// </summary>
    [Theory]
    [InlineData("launch-test.spec.json", "physics.landing")]
    [InlineData("platform-first-test.spec.json", "physics.landing")]
    public void LaunchDemos_AreTakenAtFullSpeed_AndRefused(string file, string check)
    {
        var spec = ReadSpec(file);
        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        var launch = spec.Pieces.Select((p, k) => (p, k)).Last(x => x.p.Block == "platform-to-road").k;
        Assert.Equal((launch, check), result.Errors.Select(e => (e.PieceIndex ?? -1, e.CheckId)).First());
        var pieces = result.Profile!.Pieces;
        Assert.True(pieces[launch].MinKmh >= pieces[launch].EntryKmh - SpeedSimulation.ToleranceKmh, "no braking on the launching block");
        var flight = result.Profile.Flights.First(f => f.TakeoffPiece == launch);
        // (launch-test takes off at ~570 since the platform turn before it is taken without drifting, decision 211)
        Assert.True(flight.SpeedKmh > 550, $"{flight.SpeedKmh} km/h");
    }

    /// <summary>Too slow to fly, the car on the same track brakes before the platform-to-road as for any road (task 8.14): no landing problems.</summary>
    [Fact]
    public void LaunchDemo_TooSlowToFly_LandsNowhere()
    {
        var spec = ReadSpec("launch-test.spec.json");
        var slow = PhysicsTestData.Table with { MaxSpeed = new PhysicsValue(200, "estimate") };

        var result = ValidateWithPhysics(spec, slow, FixedWallridePrefabs);

        Assert.DoesNotContain(result.Errors, e => e.CheckId.StartsWith("physics.landing", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Profile!.Flights, f => spec.Pieces[f.TakeoffPiece].Block == "platform-to-road");
    }

    /// <summary>A car slow enough at the top goes down the same slope on the floor (decision 105: the crest takes off from about 130 km/h).</summary>
    [Fact]
    public void DownSlope_Passes_WhenTheCarIsSlow()
    {
        var spec = ReadSpec("sloped-area-test.spec.json");
        var slow = PhysicsTestData.Table with { MaxSpeed = new PhysicsValue(110, "estimate") };

        var result = ValidateWithPhysics(spec, slow, FixedWallridePrefabs);

        Assert.DoesNotContain(result.Errors, e => e.CheckId == "physics.area-takeoff");
    }

    [Fact]
    public void Builder_LaysTheSlopesAndTheirBorders()
    {
        var blocks = TrackBuilder.ToBlocks(ReadSpec("sloped-area-test.spec.json"), Stadium, FixedWallridePrefabs);

        Assert.Contains(blocks, b => b.Name == "StadiumCircuitSlopeStart");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderSlopeStraightLeft");
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderSlopeEndRight");
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
    }

    /// <summary>
    /// Task 8.11 (user's in-game test): the sloped demo as it was, its 3-wide downhill slope one
    /// cell off the 2-wide area before it. The area's outer floor cell ran into the end of the
    /// slope's side wall, and the car could drive off behind it.
    /// </summary>
    [Fact]
    public void FloorRunningIntoASlopeWall_IsAnOpenEdge()
    {
        var spec = ReadSpec("sloped-area-test.spec.json");
        var pieces = spec.Pieces.ToList();
        pieces[4] = pieces[4] with { X = pieces[4].X + 1, Shift = 1 };
        var result = TrackValidator.Validate(spec with { Pieces = pieces }, Stadium, FixedWallridePrefabs);

        var error = Assert.Single(result.Errors);
        Assert.Equal(("geometry.open-edge", 4), (error.CheckId, error.PieceIndex));
        Assert.Equal([15, 11, 9, 3, 4], new[] { "x", "y", "z", "floorPiece", "wallPiece" }.Select(k => (int)error.Actual![k]!));
    }

    /// <summary>Task 8.11: in the built demo maps every side of every floor cell has a block beside it at its level, and never the side of a slope wall.</summary>
    [Theory]
    [InlineData("sloped-area-test.spec.json")]
    [InlineData("platform-area-test.spec.json")]
    [InlineData("area-checkpoint-test.spec.json")]
    [InlineData("banked-area-test.spec.json")]
    public void BuiltAreas_LeaveNoFloorEdgeOpen(string file)
    {
        var blocks = TrackBuilder.ToBlocks(ReadSpec(file), Stadium, FixedWallridePrefabs);
        var floorNames = Stadium.Areas.SelectMany(a => a.Strips.Concat(a.Checkpoints).Prepend(a.Floor)).Select(b => b.GameName).ToHashSet();
        var at = blocks.SelectMany(b => BuiltBlocks.Cells(b, Stadium).Select(c => (Cell: c, Block: b))).ToLookup(p => p.Cell, p => p.Block);

        foreach (var f in blocks.Where(b => floorNames.Contains(b.Name)))
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var beside = at[new GridCell(f.X + dx, f.Y, f.Z + dz)].ToList();
                Assert.True(beside.Count > 0 && !beside.Any(b => b.Name.StartsWith("StadiumCircuitBorderSlope", StringComparison.Ordinal)),
                    $"Floor ({f.X}, {f.Y}, {f.Z}) is open towards ({f.X + dx}, {f.Z + dz}): {string.Join(", ", beside.Select(b => b.Name))}");
            }
    }

    [Theory]
    [InlineData(2, 0, -1, 0)] // even width: the extra cell on the right (−X) on a straight
    [InlineData(3, 1, 0, 2)] // shifted left: all extra cells on the left (+X)
    [InlineData(3, -1, -2, 0)]
    public void Width_AndShift_PlaceTheBand(int width, int shift, int minX, int maxX)
    {
        var floor = Floor(LayShifted(width, shift, new AreaStep(AreaTurn.Straight, 2)));
        Assert.Equal(minX, floor.Min(c => c.X));
        Assert.Equal(maxX, floor.Max(c => c.X));
    }

    [Fact]
    public void QuarterTurn_EndsInTheMiddleOfACellSide()
    {
        // Left turn of size 4 (radius 3.5 cells) after 1 straight cell: the line goes from
        // (0.5, 0) to (0.5 + 3.5, 1 + 3.5), then 1 cell West (+X).
        var layout = Lay(3, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 4), new AreaStep(AreaTurn.Straight, 1));

        Assert.Equal(new CatalogConnector(new GridCell(4, 0, 4), Direction.West, "platform-surface", ConnectorFlow.Out), layout.Shape.Connectors[1]);
        var line = layout.Variant.Line!;
        Assert.Equal((0.5, 0.0), line[0]);
        Assert.Equal(5.0, line[^1].X, 9);
        Assert.Equal(4.5, line[^1].Z, 9);
        Assert.True(layout.Turns);
        // Every point of the line lies on the floor.
        var floor = Floor(layout).ToHashSet();
        Assert.All(line.Skip(1).SkipLast(1), p => Assert.Contains(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), floor));
    }

    [Theory]
    [InlineData(0, 2, "An area is 1 to")]
    [InlineData(3, 2, "too tight")] // 1 extra cell inside a size-2 turn (radius 1.5)
    [InlineData(3, 3, null)]
    public void Turn_MustBeWiderThanTheBandInside(int width, int size, string? error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, width, [new AreaStep(AreaTurn.Left, size)]);
        if (error is null)
            Assert.NotNull(layout);
        else
            Assert.Contains(error, message);
    }

    [Fact]
    public void Shift_OffTheLine_IsRejected() =>
        Assert.Contains("A shift of 2", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Straight, 2)], 2).Error);

    [Fact]
    public void Spec_RoundTripsAnAreaPiece()
    {
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces = [new SpecPiece { Area = "platform-area", X = 3, Y = 2, Z = 4, Direction = Direction.East, Width = 3, Shift = -1, Path = [new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 5), new AreaStep(AreaTurn.Straight, 1, "circuit-turbo"), new AreaStep(AreaTurn.Straight, 3, Slope: AreaSlopeWay.Down), new AreaStep(AreaTurn.Straight, 1, Checkpoint: "platform-checkpoint"), new AreaStep(AreaTurn.Straight, 2, "circuit-turbo", Across: 1)] }],
        };
        var json = SpecJson.WriteString(spec);
        Assert.Contains("\"checkpoint\": \"platform-checkpoint\"", json);
        Assert.Contains("\"slope\": \"down\"", json);
        Assert.Contains("\"right\": 5", json);
        Assert.Contains("\"floor\": \"circuit-turbo\"", json);
        Assert.Contains("\"across\": 1", json);
        var read = SpecJson.Read(json).Pieces[0];
        Assert.Equal(("platform-area", 3, -1), (read.Area, read.Width, read.Shift));
        Assert.Equal(spec.Pieces[0].Path, read.Path);
        Assert.Equal(json, SpecJson.WriteString(SpecJson.Read(json)));
    }

    [Theory]
    [InlineData("""{"block":"road-straight","x":0,"y":1,"z":0,"direction":"North","width":3}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","path":[{"straight":1}]}""", "spec.missing-field")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"left":2}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"up":1}]}""", "spec.unknown-field")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"left":3,"floor":"circuit-turbo"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"floor":"circuit-turbo"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"floor":3}]}""", "spec.wrong-type")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"left":3,"slope":"up"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":3,"slope":"sideways"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":3,"slope":"up","floor":"circuit-turbo"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"params":{},"path":[{"straight":1}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","block":"road-straight","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"left":3,"checkpoint":"platform-checkpoint"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"floor":"circuit-turbo","checkpoint":"platform-checkpoint"}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"checkpoint":true}]}""", "spec.wrong-type")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"across":1}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"left":9,"bank":3,"checkpoint":"platform-checkpoint-left","across":1}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"floor":"circuit-turbo","along":2}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"left":9,"bank":3,"checkpoint":"platform-checkpoint-left","along":2}]}""", "spec.invalid-value")]
    public void Spec_RejectsBadAreaPieces(string piece, string checkId)
    {
        var json = """{"formatVersion":1,"environment":"Stadium","pieces":[""" + piece + "]}";
        Assert.Equal(checkId, Assert.Throws<SpecFormatException>(() => SpecJson.Read(json)).CheckId);
    }

    /// <summary>A generated fullspeed track (seed 1, 30 s): up onto the platform, four areas (one with a turbo strip), off again.</summary>
    [Fact]
    public void AreaTrack_DrivesAlongTheAreasLines()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        // Its only fault since decision 105: the last platform-to-road launches the car over the GT curve behind it;
        // taken at full speed (decision 108) the car is still too fast at the slope end three pieces on. And (decision 183) the
        // crest at piece 9 lands too close to what follows for the car to settle.
        Assert.Equal([(9, "physics.landing"), (17, "physics.landing"), (20, "physics.landing")], result.Errors.Select(e => (e.PieceIndex ?? -1, e.CheckId)).ToList());
        Assert.Empty(result.Warnings);
        var areas = spec.Pieces.Select((p, i) => (p, i)).Where(x => x.p.Area is not null).Select(x => x.i).ToList();
        Assert.Equal(4, areas.Count);
        // An area is driven along its own line (straights n cells, turns a quarter circle of radius n − ½), at full-speed.
        double LineMetres(SpecPiece p) => 32 * p.Path!.Sum(s => s.Turn == AreaTurn.Straight ? s.Cells : (s.Cells - 0.5) * Math.PI / 2);
        // (the line is a polyline of 4 m steps, so turns come out slightly short).
        Assert.All(areas, i => Assert.InRange(result.Profile!.Pieces[i].Metres, 0.98 * LineMetres(spec.Pieces[i]), LineMetres(spec.Pieces[i]) + 0.5));
        // The first area comes right after a climb of 10 levels, which costs speed (decision 102).
        Assert.All(areas, i => Assert.True(result.Profile!.Pieces[i].MinKmh > 120, $"piece {i}: {result.Profile.Pieces[i].MinKmh} km/h"));
    }

    [Fact]
    public void Builder_PutsTheFloorBlockOnEveryAreaCell()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, FixedWallridePrefabs);

        var cells = spec.Pieces.Where(p => p.Area is not null)
            .Sum(p => AreaLayouts.Resolve(p, Stadium).Layout!.Variant.Blocks.Count(b => b.Block.Id == "circuit-base"));
        // Every area cell, plus the odd notch where two areas meet (filled across the seam).
        Assert.InRange(blocks.Count(b => b.Name == "StadiumCircuitBase"), cells, cells + 5);
        Assert.Contains(blocks, b => b.Name == "StadiumCircuitBorderStraight");
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
    }

    [Theory]
    [InlineData("no-such-area", 3, "spec.unknown-area", "/pieces/8/area")]
    [InlineData("platform-area", 0, "spec.invalid-area", "/pieces/8/width")]
    public void Validator_ReportsBadAreas(string area, int width, string checkId, string path)
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        spec = spec.With(8, spec.Pieces[8] with { Area = area, Width = width });

        // The first error; the checkpoint after the broken piece is then unreachable too.
        var error = TrackValidator.Validate(spec, Stadium, FixedWallridePrefabs).Errors[0];
        Assert.Equal((checkId, path, 8), (error.CheckId, error.Path, error.PieceIndex));
    }

    [Fact]
    public void Validator_ReportsAnAreaOverlappingTheTrack()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        // Widen the first area so its band reaches over the road that leads onto the platform.
        spec = spec.With(8, spec.Pieces[8] with { Width = 12, Shift = 0 });

        Assert.Contains(TrackValidator.Validate(spec, Stadium, FixedWallridePrefabs).Errors, e => e.PieceIndex == 8 || e.CheckId.StartsWith("track.", StringComparison.Ordinal));
    }

    /// <summary>Decision 104: a checkpoint replaces the floor on the one cell of its row the line passes, facing the driving direction.</summary>
    [Fact]
    public void Checkpoint_ReplacesTheFloorCellOnTheLine()
    {
        var layout = Lay(3, new AreaStep(AreaTurn.Right, 3), new AreaStep(AreaTurn.Straight, 1, Checkpoint: "platform-checkpoint"), new AreaStep(AreaTurn.Straight, 2));
        var gate = Assert.Single(layout.Variant.Blocks, b => b.Block.Id == "platform-checkpoint");

        // After the right turn the line heads East (−X); the gate sits in the line's own cell.
        Assert.Equal(Direction.East, gate.Direction);
        Assert.Equal(layout.Floor.Count, layout.Variant.Blocks.Count);
        var (from, to, block) = Assert.Single(layout.Variant.LineGates!);
        Assert.Equal("platform-checkpoint", block);
        var line = layout.Variant.Line!;
        for (var i = from; i <= to; i++)
        {
            Assert.InRange(line[i].X, gate.X, gate.X + 1);
            Assert.InRange(line[i].Z, gate.Z, gate.Z + 1);
        }
        Assert.Equal(1, Math.Abs(line[to].X - line[from].X), 6);
        // The rest of its row stays floor: the band is 3 wide there.
        Assert.Equal(2, layout.Variant.Blocks.Count(b => b.X == gate.X && b.Block.Id == "circuit-base"));
        // The gate is 3 levels tall: its cells above the floor are part of the shape.
        Assert.Equal(3, layout.Shape.Cells.Count(c => c.X == gate.X && c.Z == gate.Z));
    }

    [Fact]
    public void Checkpoint_MustBeACheckpointOfTheArea() =>
        Assert.Contains("not a checkpoint block", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Straight, 1, Checkpoint: "road-checkpoint")]).Error);

    /// <summary>The demo: the sloped area track with its two one-cell checkpoints moved into the areas.</summary>
    [Fact]
    public void AreaCheckpointTrack_BuildsTheGates()
    {
        var spec = ReadSpec("area-checkpoint-test.spec.json");
        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        // Its only faults since decision 105, as in the sloped track it came from: the down slope and the last platform-to-road
        // (and, taken at full speed since decision 108, the slope end behind it). (From decision 183 until flights had air
        // drag, decision 191, the down slope's flight also landed too close to what follows to settle.)
        Assert.Equal([(4, "physics.area-takeoff"), (7, "physics.landing"), (10, "physics.landing")], result.Errors.Select(e => (e.PieceIndex ?? -1, e.CheckId)).ToList());
        Assert.Empty(result.Warnings);
        Assert.DoesNotContain(spec.Pieces, p => p.Block == "platform-checkpoint");
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, FixedWallridePrefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumPlatformCheckpoint"));
        // Same cells driven as the sloped area track, which had them as one-cell pieces: same time.
        var before = ValidateWithPhysics(ReadSpec("sloped-area-test.spec.json"), prefabs: FixedWallridePrefabs);
        Assert.Equal(before.Profile!.Seconds, result.Profile!.Seconds, 1);
    }

    /// <summary>The physics sees an area's checkpoint as a gate: its points span the gate's cell (32 m).</summary>
    [Fact]
    public void Checkpoint_IsAGateOnTheDrivingLine()
    {
        var spec = ReadSpec("area-checkpoint-test.spec.json");
        var variants = spec.Pieces.Select(p => p.Area is null ? null : AreaLayouts.Resolve(p, Stadium).Variant).ToList();
        var blocks = spec.Pieces.Select(p => p.Area is null ? Stadium.Find(p.Block!)! : AreaLayouts.Resolve(p, Stadium).Layout!.Shape).ToList();
        var placed = blocks.Select((b, i) => (Core.Geometry.PlacedBlock?)Core.Geometry.Placement.Place(b, spec.Pieces[i])).ToList();
        var path = TrackPath.Follow(placed);
        var line = Core.Physics.DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], PhysicsTestData.Table,
            [.. variants.Select(v => v?.Line)], [.. variants.Select(v => v?.LineEffects)], [.. variants.Select(v => v?.LineKnots)], [.. variants.Select(v => v?.LineGates)]);

        var areaGates = line.Gates.Where(g => spec.Pieces[g.Piece].Area is not null).ToList();
        Assert.Equal([5, 6], areaGates.Select(g => g.Piece));
        Assert.All(areaGates, g => Assert.InRange(line.Points[g.Last].S - line.Points[g.First].S, 28, 34));
        Assert.Contains(line.Gates, g => g.Piece == spec.Pieces.Count - 1); // the finish
    }

    [Fact]
    public void Checkpoint_InAnAreaCutOff_IsUnreachable()
    {
        var spec = ReadSpec("area-checkpoint-test.spec.json");
        // Lift the piece before the first area with a checkpoint: the road breaks before it.
        spec = spec.With(4, spec.Pieces[4] with { Y = spec.Pieces[4].Y + 3 });

        Assert.Contains(TrackValidator.Validate(spec, Stadium, FixedWallridePrefabs).Errors,
            e => e.CheckId == "track.checkpoint-unreachable" && e.PieceIndex == 5);
    }

    /// <summary>
    /// Areas following each other keep about the same width (decision 213): a floor area at most a cell off the one before
    /// it, or back up to the usual width; a stunt's narrow lanes not right after a wide area, unless the car turns back.
    /// </summary>
    [Fact]
    public void GeneratedAreas_ChangeWidthGradually()
    {
        var usual = Platform.WidthWeights.MaxBy(w => w.Value).Key;
        var compared = 0;
        foreach (var (seed, spec) in GeneratedTracks.First(5, GeneratedTracks.Fullspeed))
        {
            var areas = spec.Pieces.Where(p => p.Area is not null).ToList();
            foreach (var (before, area) in areas.Zip(areas.Skip(1)))
            {
                int from = before.Width!.Value, to = area.Width!.Value;
                var where = $"seed {seed}: {from} → {to} cells wide";
                var stunt = area.Path!.Any(s => s.Loop is not null || s.Turnaround is not null || (s.Wall is not null && s.Pipe is null));
                if (!stunt)
                    Assert.True(to >= from - 1 && to <= Math.Max(from + 1, usual), where);
                else if (!area.Path!.Any(s => s.UTurn == true || s.Turnaround is not null))
                    Assert.True(from <= usual + 1, where);
                compared++;
            }
        }
        Assert.True(compared >= 5, $"only {compared} areas follow another");
    }
}
