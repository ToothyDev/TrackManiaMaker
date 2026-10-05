using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Walled turns (wallrides) in platform areas (task 10.5, decisions 142 and 144).</summary>
public class WallrideTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<PrefabBlock> Blocks(AreaLayout layout, string id) => [.. layout.Variant.Blocks.Where(b => b.Block.Id == id)];

    private static readonly AreaStep[] LeftCorner =
    [
        new(AreaTurn.Straight, 4),
        new(AreaTurn.Left, 3, Wall: 4, RunIn: 4, RunOut: 4),
        new(AreaTurn.Straight, 8),
    ];

    /// <summary>
    /// A left walled turn of size 3 on a 2-wide band (the extra cell on the left): the line turns at
    /// (3, 4); along its outside (the right, East = −X, then North) quarter pipes facing the floor
    /// with a wall on each, from 4 cells beside the straight before to 4 beside the one after, 4 high
    /// beside the corner and stepping down one level per pipe to a bare pipe at each row's end (task 10.5d);
    /// the radius-3 corner wall on the pipes' height (5) over the last two ring cells of each side and
    /// the diagonal one, as in the user's maps. The floor is two lanes along the pipes that don't
    /// meet: lane A ends a row before its last pipe, lane B starts a row after the corner, and their whole
    /// crossing square and the inside cell between their ends are empty, without a border (user, session 43,
    /// decision 145; task 10.5d: no floor or border joins the lanes).
    /// </summary>
    [Fact]
    public void WalledTurn_LinesItsOutsideWithQuarterPipesAndACorner()
    {
        var layout = Lay(2, LeftCorner);

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        var sideA = pipes.Where(b => b.X == -1).OrderBy(b => b.Z).ToList();
        Assert.Equal([0, 1, 2, 3, 4], sideA.Select(b => b.Z));
        Assert.All(sideA, b => Assert.Equal((0, Direction.West), (b.Y, b.Direction)));
        var sideB = pipes.Where(b => b.Z == 7).OrderBy(b => b.X).ToList();
        Assert.Equal([2, 3, 4, 5, 6], sideB.Select(b => b.X));
        Assert.All(sideB, b => Assert.Equal((0, Direction.South), (b.Y, b.Direction)));
        Assert.Equal(10, pipes.Count);

        // The walls: 4 high beside the corner, then 3 (Wall2 + Wall1), 2, 1, and a bare pipe at each row's far end.
        int Height(int x, int z) => layout.Variant.Blocks.Where(b => (b.X, b.Z) == (x, z) && b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)).Sum(b => AreaStunt.Height(b.Block));
        Assert.Equal([0, 1, 2, 3, 4], sideA.Select(b => Height(b.X, b.Z)));
        Assert.Equal([4, 3, 2, 1, 0], sideB.Select(b => Height(b.X, b.Z)));
        Assert.All(layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)), w => Assert.Contains(pipes, p => (p.X, p.Z, p.Direction) == (w.X, w.Z, w.Direction)));

        var corner = Assert.Single(Blocks(layout, "platform-wall-curve3-h4"));
        Assert.Equal(5, corner.Y);
        var cells = corner.Block.Cells.Select(Core.Geometry.Placement.Transform(corner.Block.Cells, corner.X, corner.Y, corner.Z, corner.Direction))
            .Select(c => (c.X, c.Z)).Distinct().Order();
        Assert.Equal([(-1, 5), (-1, 6), (-1, 7), (0, 7), (1, 7)], cells);

        // The lanes: x 0–1 up to z 3 (a row before side A's last pipe) beside side A, z 5–6 from x 3 on beside
        // side B; the rows and columns between them (x 0–2, z 4–6) are empty and get no border, so neither the
        // floor nor a border piece joins the lanes (task 10.5d).
        var floor = layout.Floor.Where(c => c.Z >= 3 && c.X <= 3).Select(c => (c.X, c.Z)).Order();
        Assert.Equal([(0, 3), (1, 3), (3, 5), (3, 6)], floor);
        Assert.DoesNotContain(layout.Ring, c => c.X >= 0 && c.X <= 2 && c.Z >= 4 && c.Z <= 6);
        // Nothing is built under the corner or on the pipes: the shape holds their columns up to the wall's top.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 0, 6));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 8, 4));
        Assert.DoesNotContain(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 7, 2));
        // The line knows where the car rides the wall, and whose physics applies (the quarter pipe's).
        var wall = Assert.Single(layout.Variant.LineWalls!);
        Assert.Equal("circuit-quarter-pipe", wall.Block);
        Assert.True(wall.From < wall.To);
    }

    /// <summary>
    /// A radius-2 walled corner (task 10.5f, decision 153): the same left turn as <see cref="LeftCorner"/>, its corner wall the
    /// radius-2 one (an L of 3 cells round a 2 × 2 square) at the pipes' height, so each row runs one pipe closer to the
    /// corner (facing air: the lanes stop where they do at radius 3, else they would touch); the rows step down as before.
    /// Its wall physics are the radius-2 corner's.
    /// </summary>
    [Fact]
    public void WalledTurn_OfRadius2_HasTheSmallerCornerWall()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 4, RunOut: 4, Radius: 2), new AreaStep(AreaTurn.Straight, 8));

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        var sideA = pipes.Where(b => b.X == -1).OrderBy(b => b.Z).ToList();
        Assert.Equal([0, 1, 2, 3, 4, 5], sideA.Select(b => b.Z));
        var sideB = pipes.Where(b => b.Z == 7).OrderBy(b => b.X).ToList();
        Assert.Equal([1, 2, 3, 4, 5, 6], sideB.Select(b => b.X));
        Assert.Equal(12, pipes.Count);
        int Height(int x, int z) => layout.Variant.Blocks.Where(b => (b.X, b.Z) == (x, z) && b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)).Sum(b => AreaStunt.Height(b.Block));
        Assert.Equal([0, 1, 2, 3, 4, 4], sideA.Select(b => Height(b.X, b.Z)));
        Assert.Equal([4, 4, 3, 2, 1, 0], sideB.Select(b => Height(b.X, b.Z)));

        var corner = Assert.Single(Blocks(layout, "platform-wall-curve2-h4"));
        Assert.Equal(5, corner.Y);
        var cells = corner.Block.Cells.Select(Core.Geometry.Placement.Transform(corner.Block.Cells, corner.X, corner.Y, corner.Z, corner.Direction))
            .Select(c => (c.X, c.Z)).Distinct().Order();
        Assert.Equal([(-1, 6), (-1, 7), (0, 7)], cells);
        Assert.Empty(Blocks(layout, "platform-wall-curve3-h4"));

        // The lanes as at radius 3: lane A up to z 3, lane B from x 3; the two pipes nearest the corner on each side face air.
        var floor = layout.Floor.Where(c => c.Z >= 3 && c.X <= 3).Select(c => (c.X, c.Z)).Order();
        Assert.Equal([(0, 3), (1, 3), (3, 5), (3, 6)], floor);
        Assert.Equal("platform-wall-curve2-h1", Assert.Single(layout.Variant.LineWalls!).Block);
    }

    /// <summary>The car rides a radius-2 corner wall 0.04 cells off its face (task 10.5f): 1.96 cells about the corner square's inner corner, (1, 14) here.</summary>
    [Fact]
    public void WalledTurn_OfRadius2_LineRidesTheSmallerWall()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 12), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 8, RunOut: 8, Radius: 2), new AreaStep(AreaTurn.Straight, 12));
        var line = layout.Variant.Line!;

        var round = line.Where(p => p.X < 1 && p.Z > 14).ToList();
        Assert.NotEmpty(round);
        Assert.All(round, p => Assert.InRange(Math.Sqrt((p.X - 1) * (p.X - 1) + (p.Z - 14) * (p.Z - 14)), 1.95, 1.97));
        Assert.Equal(14.5, line[^1].Z, 9);
    }

    /// <summary>A radius the area has no corner walls of is refused (task 10.5f).</summary>
    [Theory]
    [InlineData(4, false, "has no corner walls of radius 4")]
    public void WalledTurn_Radius_IsChecked(int radius, bool uturn, string error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 6, RunOut: 6, UTurn: uturn ? true : null, Radius: radius), new AreaStep(AreaTurn.Straight, 9)]);
        Assert.Null(layout);
        Assert.Contains(error, message);
    }

    /// <summary>A right walled turn is the left one mirrored (its extra cell on the right): the pipes stand beside the band on its left (West, x = 1), then North.</summary>
    /// <summary>
    /// The car's line round a walled corner (task 10.5d, decision 149): it comes over from its lane to the pipes,
    /// rides the corner wall 0.04 cells off its face (radius 3 about the corner square's inner corner, here (2, 13);
    /// the faces are x = -1 and z = 16) and goes back to its lane after it. The wall run lies over the pipes and the
    /// wall, inside the ride; the line still starts and ends on its lane.
    /// </summary>
    [Fact]
    public void WalledTurn_LineRidesTheWall()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 12), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 8, RunOut: 8), new AreaStep(AreaTurn.Straight, 12));
        var line = layout.Variant.Line!;

        var round = line.Where(p => p.X < 2 && p.Z > 13).ToList();
        Assert.NotEmpty(round);
        Assert.All(round, p => Assert.InRange(Math.Sqrt((p.X - 2) * (p.X - 2) + (p.Z - 13) * (p.Z - 13)), 2.95, 2.97));
        Assert.Equal((0.5, 0.0), line[0]);
        Assert.Equal(14.5, line[^1].Z, 9);

        var (from, to, _) = Assert.Single(layout.Variant.LineWalls!);
        var (rideFrom, rideTo) = Assert.Single(layout.Variant.LineRides!);
        Assert.True(rideFrom < from && to < rideTo, $"ride {rideFrom}-{rideTo}, wall {from}-{to}");
        // On the wall run the car is over the pipes or on the wall: within a cell of a face.
        Assert.All(line.Skip(from).Take(to - from + 1), p => Assert.True(Math.Min(p.X + 1, 16 - p.Z) < 1.001, $"{p}"));
        // Before and after the ride it keeps to its lane.
        Assert.All(line.Take(rideFrom), p => Assert.Equal(0.5, p.X, 9));
        Assert.All(line.Skip(rideTo + 1), p => Assert.Equal(14.5, p.Z, 9));
    }

    [Fact]
    public void WalledRightTurn_IsTheMirrorImage()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Right, 3, Wall: 4, RunIn: 4, RunOut: 4), new AreaStep(AreaTurn.Straight, 8));

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        Assert.All(pipes.Where(b => b.Z < 7), b => Assert.Equal((1, Direction.East), (b.X, b.Direction)));
        Assert.All(pipes.Where(b => b.Z == 7), b => Assert.Equal(Direction.South, b.Direction));
        Assert.Equal(10, pipes.Count);
        Assert.Single(Blocks(layout, "platform-wall-curve3-h4"));
    }

    /// <summary>A walled turn needs a 2-wide band (decision 145): wider, its lanes would end short of the pipes; narrower, the straight before reaches beside the corner wall.</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void WalledTurn_NeedsATwoWideBand(int width, int size)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, width, [new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Left, size, Wall: 4), new AreaStep(AreaTurn.Straight, 4)]);
        Assert.Null(layout);
        Assert.Contains("lanes are 2 cells wide", message);
    }

    /// <summary>
    /// What a walled turn needs: the area's stunt parts, a wall at least 2 high that its walls and
    /// corners stack to, a flat straight long enough for its run, and rows of pipes long enough to step
    /// down to a bare pipe (one more pipe than the wall is high; a left turn's row holds one pipe beside the turn).
    /// </summary>
    [Theory]
    [InlineData(2, 2, 2, null)]
    [InlineData(3, 3, 3, null)]
    [InlineData(8, 8, 8, null)]
    [InlineData(1, 1, 1, "at least 2 levels high")]
    [InlineData(4, 9, 4, "runIn 9 needs a flat straight step of at least 9 cells")]
    [InlineData(4, 4, 9, "runOut 9 needs a flat straight step of at least 9 cells")]
    [InlineData(4, -1, 4, "runIn is 0 or more")]
    [InlineData(4, 3, 4, "before the corner steps down to a bare pipe, so it needs 5 pipes for a wall 4 high, not 4")]
    [InlineData(4, 4, 0, "after the corner steps down to a bare pipe, so it needs 5 pipes for a wall 4 high, not 1")]
    public void WalledTurn_IsChecked(int wall, int runIn, int runOut, string? error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: wall, RunIn: runIn, RunOut: runOut), new AreaStep(AreaTurn.Straight, 8)]);
        if (error is null)
        {
            Assert.True(layout is not null, message);
            return;
        }
        Assert.Null(layout);
        Assert.Contains(error, message);
    }

    /// <summary>
    /// The run through an area (straight 8, a left turn of size 3, straight 8) and a short area after
    /// it, entered at <paramref name="startKmh"/>; the turn walled or not.
    /// </summary>
    private static SpeedProfile Run(bool walled, double startKmh, int? radius = null)
    {
        var a = Lay(2, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: walled ? 4 : null, RunIn: walled ? 4 : null, RunOut: walled ? 4 : null, Radius: radius), new AreaStep(AreaTurn.Straight, 8));
        var b = Lay(2, new AreaStep(AreaTurn.Straight, 4));
        var first = new SpecPiece { Area = Platform.Id, Width = 2, Path = a.Path, X = 20, Y = 3, Z = 20, Direction = Direction.North };
        var placedA = Placement.Place(a.Shape, first);
        var exit = placedA.Connectors[1];
        // The second area where its entry meets the first one's exit.
        var (second, placedB) = (from x in Enumerable.Range(0, 60) from z in Enumerable.Range(0, 60) from d in Enum.GetValues<Direction>()
                                 let piece = new SpecPiece { Area = Platform.Id, Width = 2, Path = b.Path, X = x, Y = 3, Z = z, Direction = d }
                                 let placed = Placement.Place(b.Shape, piece)
                                 where placed.Connectors[0].Cell == exit.Target && placed.Connectors[0].Side == Placement.Opposite(exit.Side)
                                 select (piece, placed)).First();
        return TrackPhysics.Simulate([a.Shape, b.Shape], [(placedA.Connectors[0], exit), (placedB.Connectors[0], placedB.Connectors[1])], PhysicsTestData.Table,
            startKmh, [AreaLayouts.Place(a, first), AreaLayouts.Place(b, second)]);
    }

    /// <summary>
    /// Task 10.5 (decision 142): round a walled corner the car keeps the typical 95 % of its speed (no
    /// grip limit, the wall holds it); the same turn unwalled needs braking to the flat corner's speed.
    /// Entered slower than the measured minimum (399 km/h and the margin) the corner is a min-speed problem.
    /// </summary>
    [Fact]
    public void WalledTurn_KeepsTheMeasuredShareOfItsSpeed()
    {
        var walled = Run(true, 550);
        Assert.Empty(walled.Problems);
        Assert.InRange(walled.Pieces[0].MinKmh, 0.94 * 550, 550);

        var flat = Run(false, 550);
        Assert.True(flat.Pieces[0].MinKmh < 300, $"flat corner at {flat.Pieces[0].MinKmh:F0} km/h");
        Assert.True(walled.Seconds < flat.Seconds);

        var slow = Run(true, 300);
        var problem = Assert.Single(slow.Problems);
        Assert.Equal(("min-speed", 0), (problem.Kind, problem.PieceIndex));
        Assert.Equal(399 * PhysicsTestData.Table.Margins.MinSpeed.Value, problem.LimitKmh, 3);
    }

    /// <summary>
    /// A radius-2 walled corner (task 10.5f) has the radius-2 corner's physics (decision 152): fine at 350 km/h, where the
    /// radius-3 one is too slow (399 and the margin), and only below 292 and the margin a min-speed problem.
    /// </summary>
    [Fact]
    public void WalledTurn_OfRadius2_IsTakenSlower()
    {
        Assert.Empty(Run(true, 350, radius: 2).Problems);
        Assert.Contains(Run(true, 350).Problems, p => p.Kind == "min-speed");
        var problem = Assert.Single(Run(true, 250, radius: 2).Problems);
        Assert.Equal(292 * PhysicsTestData.Table.Margins.MinSpeed.Value, problem.LimitKmh, 3);
    }

    /// <summary>
    /// The wallride demo (task 10.5d): a 4-high corner, a 3-high corner and a smooth 180° of two 4-high
    /// corner walls side by side, their rows stepping down to bare pipes, all fast enough, each with room after it
    /// to drift back into its lane (step 4); valid, and built with their blocks.
    /// </summary>
    [Fact]
    public void WallrideDemo_IsValid_AndBuildsItsWalls()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "wallride-demo.spec.json")));
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

        var result = TrackValidator.Validate(spec, Stadium, prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Equal(3, spec.Pieces.Sum(p => p.Path?.Count(s => s.Wall is not null) ?? 0));
        Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.UTurn == true) == true);
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, prefabs);
        Assert.Equal(5, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve3Wall", StringComparison.Ordinal)));
        Assert.Equal(34, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
    }

    /// <summary>
    /// The radius-2 wallride demo (task 10.5f): the wallride demo with radius-2 corner walls at its two corners (4 and
    /// 3 high: Wall4, Wall2 + Wall1), one more pipe beside each corner on each side, the smooth 180° still radius 3; valid.
    /// </summary>
    [Fact]
    public void Radius2WallrideDemo_IsValid_AndBuildsItsWalls()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "wallride-r2-demo.spec.json")));
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

        var result = TrackValidator.Validate(spec, Stadium, prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Equal(2, spec.Pieces.Sum(p => p.Path?.Count(s => s.Radius == 2) ?? 0));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, prefabs);
        Assert.Equal(3, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve2Wall", StringComparison.Ordinal)));
        Assert.Equal(2, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve3Wall", StringComparison.Ordinal)));
        Assert.Equal(38, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
    }

    /// <summary>The radius-2 smooth 180° demo (task 10.5g): a run-up, the U-turn on a 1-wide band, a turn away from its entry lane; valid.</summary>
    [Fact]
    public void Radius2UTurnDemo_IsValid_AndBuildsItsWalls()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "wallride-r2-uturn-demo.spec.json")));
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

        var result = TrackValidator.Validate(spec, Stadium, prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.UTurn == true && s.Radius == 2) == true);
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumPlatformGTCurve2Wall4"));
    }

    /// <summary>
    /// A wall is stacked from the area's walls, the highest first, the corner the same (task 10.5b,
    /// as in the user's maps: Wall4 + Wall2, Wall2 + Wall1); the shape holds the columns to the top.
    /// </summary>
    [Theory]
    [InlineData(3, new[] { "platform-wall-h2", "platform-wall-h1" }, new[] { "platform-wall-curve3-h2", "platform-wall-curve3-h1" })]
    [InlineData(6, new[] { "platform-wall-h4", "platform-wall-h2" }, new[] { "platform-wall-curve3-h4", "platform-wall-curve3-h2" })]
    [InlineData(8, new[] { "platform-wall-h4", "platform-wall-h4" }, new[] { "platform-wall-curve3-h4", "platform-wall-curve3-h4" })]
    public void WalledTurn_StacksItsWall(int height, string[] walls, string[] corners)
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: height, RunIn: height, RunOut: height), new AreaStep(AreaTurn.Straight, 8));

        // The pipe beside the corner (the rows step down away from it).
        var stunt = layout.Variant.Blocks.Where(b => b.X == -1 && b.Z == 8).OrderBy(b => b.Y).ToList();
        Assert.Equal(["circuit-quarter-pipe", .. walls], stunt.Select(b => b.Block.Id));
        Assert.Equal(5, stunt[1].Y);
        Assert.Equal(5 + AreaStunt.Height(stunt[1].Block), stunt[2].Y);
        var corner = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("platform-wall-curve3", StringComparison.Ordinal)).OrderBy(b => b.Y).ToList();
        Assert.Equal(corners, corner.Select(b => b.Block.Id));
        Assert.Equal(5 + AreaStunt.Height(corner[0].Block), corner[1].Y);
        Assert.Single(corner.Select(b => (b.X, b.Z, b.Direction)).Distinct());
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 4 + height, 8));
        Assert.DoesNotContain(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 5 + height, 8));
    }

    /// <summary>
    /// A walled U-turn (two walled turns the same way, the first one's runOut filling the straight
    /// between): the middle row is one wall shared by both corners, full height, no taper (task 10.5d);
    /// the free rows before and after step down as usual.
    /// </summary>
    [Fact]
    public void WalledUTurn_KeepsItsMiddleWallFullHeight()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 4, RunOut: 2),
            new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunOut: 4), new AreaStep(AreaTurn.Straight, 8));

        var heights = layout.Variant.Blocks.Where(b => b.Block.Id == "circuit-quarter-pipe").GroupBy(b => b.Direction).ToDictionary(g => g.Key,
            g => g.Select(p => layout.Variant.Blocks.Where(b => (b.X, b.Z) == (p.X, p.Z) && b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)).Sum(b => AreaStunt.Height(b.Block))).Order().ToList());
        Assert.Equal(3, heights.Count);
        var middle = heights.Values.Single(h => h.Min() == 4);
        Assert.True(middle.Count >= 4, string.Join(" ", middle));
        Assert.All(heights.Values.Where(h => h != middle), h => Assert.Equal([0, 1, 2, 3, 4], h));
    }

    /// <summary>
    /// A smooth 180° (task 10.5d; the user: "this is better"): the line comes back on a lane right beside
    /// the one it went in on; each lane's outside lined with pipes stepping down away from the U; past the
    /// lanes' end two corner walls side by side (no wall between), the 2 × 4 cells inside them empty. The
    /// lanes' inner cells are border walls back to back, so the floor is one cell beside each row of pipes
    /// (task 10.5d; the user's maps: pipe, floor, border, border, floor, pipe).
    /// </summary>
    [Fact]
    public void SmoothUTurn_TwoCornerWallsSideBySide()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Right, 3, Wall: 4, RunIn: 5, RunOut: 5, UTurn: true), new AreaStep(AreaTurn.Straight, 9));

        // The lanes: x 0 north (the line), x -3 back south, up to z 7; x -1 and -2 between them border walls.
        Assert.All(Enumerable.Range(0, 8), z => Assert.Equal([-3, 0], layout.Floor.Where(c => c.Z == z).Select(c => c.X).Order()));
        Assert.All(Enumerable.Range(0, 8), z => Assert.Equal([-2, -1], layout.Ring.Where(c => c.Z == z && c.X is > -3 and < 0).Select(c => c.X).Order()));
        Assert.DoesNotContain(layout.Floor, c => c.Z >= 8);
        Assert.DoesNotContain(layout.Ring, c => c.Z >= 8);
        // Pipes on both outsides, z 3–7, stepping down from 4 beside the U to a bare pipe.
        int Height(int x, int z) => layout.Variant.Blocks.Where(b => (b.X, b.Z) == (x, z) && b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)).Sum(b => AreaStunt.Height(b.Block));
        foreach (var x in new[] { 1, -4 })
        {
            Assert.Equal([3, 4, 5, 6, 7], Blocks(layout, "circuit-quarter-pipe").Where(b => b.X == x).Select(b => b.Z).Order());
            Assert.Equal([0, 1, 2, 3, 4], Enumerable.Range(3, 5).Select(z => Height(x, z)));
        }
        var corners = Blocks(layout, "platform-wall-curve3-h4");
        Assert.Equal(2, corners.Count);
        var cells = corners.SelectMany(c => c.Block.Cells.Select(Core.Geometry.Placement.Transform(c.Block.Cells, c.X, c.Y, c.Z, c.Direction)).Select(k => (k.X, k.Z))).Distinct().Order();
        Assert.Equal([(-4, 8), (-4, 9), (-4, 10), (-3, 10), (-2, 10), (-1, 10), (0, 10), (1, 8), (1, 9), (1, 10)], cells);
        // The car rides the walls all the way round, 0.04 cells off them (radius 3 about the middle of the U's end,
        // (-1, 8), decision 149); the line ends heading back south.
        Assert.Single(layout.Variant.LineWalls!);
        var round = layout.Variant.Line!.Where(p => p.Z > 8).ToList();
        Assert.NotEmpty(round);
        Assert.All(round, p => Assert.InRange(Math.Sqrt((p.X + 1) * (p.X + 1) + (p.Z - 8) * (p.Z - 8)), 2.95, 2.97));
        Assert.True(layout.Variant.Line![^1].Z < layout.Variant.Line[^2].Z);
    }

    /// <summary>
    /// A radius-2 smooth 180° (task 10.5g, as the user's maps CCP#21): a 1-wide band, the two 1-cell lanes side by side and
    /// touching (the user: they're rare, and riding round is faster than turning on the floor), pipes on both outsides, two
    /// radius-2 corner walls side by side past the lanes' end; the car rides round at 1.96 cells about the U's middle.
    /// </summary>
    [Fact]
    public void SmoothUTurn_OfRadius2_HasTouchingLanes()
    {
        var layout = Lay(1, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Right, 2, Wall: 4, RunIn: 5, RunOut: 5, UTurn: true, Radius: 2), new AreaStep(AreaTurn.Straight, 9));

        Assert.All(Enumerable.Range(0, 8), z => Assert.Equal([-1, 0], layout.Floor.Where(c => c.Z == z).Select(c => c.X).Order()));
        Assert.DoesNotContain(layout.Floor, c => c.Z >= 8);
        foreach (var x in new[] { 1, -2 })
            Assert.Equal([3, 4, 5, 6, 7], Blocks(layout, "circuit-quarter-pipe").Where(b => b.X == x).Select(b => b.Z).Order());
        var corners = Blocks(layout, "platform-wall-curve2-h4");
        Assert.Equal(2, corners.Count);
        var cells = corners.SelectMany(c => c.Block.Cells.Select(Core.Geometry.Placement.Transform(c.Block.Cells, c.X, c.Y, c.Z, c.Direction)).Select(k => (k.X, k.Z))).Distinct().Order();
        Assert.Equal([(-2, 8), (-2, 9), (-1, 9), (0, 9), (1, 8), (1, 9)], cells);
        Assert.Equal("platform-wall-curve2-h1", Assert.Single(layout.Variant.LineWalls!).Block);
        var round = layout.Variant.Line!.Where(p => p.Z > 8).ToList();
        Assert.NotEmpty(round);
        Assert.All(round, p => Assert.InRange(Math.Sqrt(p.X * p.X + (p.Z - 8) * (p.Z - 8)), 1.95, 1.97));
    }

    /// <summary>A radius-2 smooth 180° is size 2 on a 1-wide band; a radius-3 one keeps its 2-wide lanes (task 10.5g).</summary>
    [Theory]
    [InlineData(2, 2, 2, "lanes are 1 cell wide")]
    [InlineData(1, 3, 2, "size is its corner walls' size, 2, not 3")]
    [InlineData(1, 3, 3, "lanes are 2 cells wide")]
    public void SmoothUTurn_Radius_IsChecked(int width, int size, int radius, string error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, width,
            [new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Right, size, Wall: 4, RunIn: 5, RunOut: 5, UTurn: true, Radius: radius), new AreaStep(AreaTurn.Straight, 9)]);
        Assert.Null(layout);
        Assert.Contains(error, message);
    }

    /// <summary>
    /// A wallride can't be driven round on the floor (task 10.5d; the user: no platform area may connect the
    /// entry and exit, and the border pieces are drivable too): a smooth 180° whose band's extra cell lies on
    /// the other side (the line would run on the border walls between the lanes), and a path that comes back
    /// over its own entry lane after the wallride, are refused.
    /// </summary>
    [Fact]
    public void Wallride_CantBeDrivenRound()
    {
        AreaStep[] uturn = [new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 5, RunOut: 5, UTurn: true), new AreaStep(AreaTurn.Straight, 9)];
        var (min, max) = AreaLayouts.ShiftRange(2, uturn);
        var tries = new[] { min, max }.Select(shift => AreaLayouts.Lay(Platform, 2, uturn, shift)).ToList();
        Assert.Single(tries, t => t.Layout is not null);
        Assert.Contains("second cell on the side it turns to", Assert.Single(tries, t => t.Layout is null).Error);

        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 14), new AreaStep(AreaTurn.Right, 3, Wall: 2, RunIn: 3, RunOut: 3, UTurn: true), new AreaStep(AreaTurn.Straight, 9),
             new AreaStep(AreaTurn.Right, 3), new AreaStep(AreaTurn.Straight, 5)]);
        Assert.Null(layout);
        Assert.Contains("can be driven round", message);
    }

    [Theory]
    [InlineData(4, 5, 3, "needs 5 pipes for a wall 4 high, not 4")]
    [InlineData(5, 5, 4, "a U-turn's size is its corner walls' size, 3, not 4")]
    public void SmoothUTurn_IsChecked(int runIn, int runOut, int size, string error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, size, Wall: 4, RunIn: runIn, RunOut: runOut, UTurn: true), new AreaStep(AreaTurn.Straight, 8)]);
        Assert.Null(layout);
        Assert.Contains(error, message);
    }

    /// <summary>The spec reads and writes a walled turn (the wall's height); wall only on a turn, runIn/runOut only with a wall.</summary>
    [Theory]
    [InlineData("""{"left":3,"wall":4,"runIn":6,"runOut":2}""", null)]
    [InlineData("""{"straight":3,"wall":4}""", "/wall")]
    [InlineData("""{"left":9,"bank":3,"wall":4}""", "/wall")]
    [InlineData("""{"left":3,"runIn":2}""", "/runIn")]
    [InlineData("""{"left":3,"wall":"platform-wall-h4"}""", "/wall")]
    [InlineData("""{"left":3,"uturn":true}""", "/uturn")]
    [InlineData("""{"left":3,"radius":2}""", "/radius")]
    public void WalledTurn_InTheSpec(string step, string? errorPath)
    {
        var json = $$"""
            {"formatVersion":1,"environment":"Stadium","pieces":[
              {"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":2,"path":[{{step}}]}]}
            """;
        if (errorPath is null)
        {
            var spec = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.Equal(new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 6, RunOut: 2), spec.Pieces[0].Path![0]);
            Assert.Contains("\"wall\": 4", System.Text.Encoding.UTF8.GetString(SpecJson.Write(spec)));
            var radius = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json.Replace("\"runOut\":2", "\"runOut\":2,\"radius\":2")));
            Assert.Equal(2, radius.Pieces[0].Path![0].Radius);
            Assert.Contains("\"radius\": 2", System.Text.Encoding.UTF8.GetString(SpecJson.Write(radius)));
            return;
        }
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Equal("/pieces/0/path/0" + errorPath, e.Path);
    }
}
