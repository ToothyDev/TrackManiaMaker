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
        new(AreaTurn.Left, 3, Wall: 4, RunIn: 3, RunOut: 3),
        new(AreaTurn.Straight, 4),
    ];

    /// <summary>
    /// A left walled turn of size 3 on a 2-wide band (the extra cell on the left): the line turns at
    /// (3, 4); along its outside (the right, East = −X, then North) quarter pipes facing the floor
    /// with a 4-high wall on each, from 3 cells beside the straight before to 3 beside the one after;
    /// the radius-3 corner wall on the pipes' height (5) over the last two ring cells of each side and
    /// the diagonal one, as in the user's maps. The floor is two lanes along the pipes that don't
    /// meet: lane A ends at its last pipe, lane B starts after the corner, and their whole crossing
    /// square and the turn's inside are empty, without a border (user, session 43, decision 145).
    /// </summary>
    [Fact]
    public void WalledTurn_LinesItsOutsideWithQuarterPipesAndACorner()
    {
        var layout = Lay(2, LeftCorner);

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        var sideA = pipes.Where(b => b.X == -1).OrderBy(b => b.Z).ToList();
        Assert.Equal([1, 2, 3, 4], sideA.Select(b => b.Z));
        Assert.All(sideA, b => Assert.Equal((0, Direction.West), (b.Y, b.Direction)));
        var sideB = pipes.Where(b => b.Z == 7).OrderBy(b => b.X).ToList();
        Assert.Equal([2, 3, 4, 5], sideB.Select(b => b.X));
        Assert.All(sideB, b => Assert.Equal((0, Direction.South), (b.Y, b.Direction)));
        Assert.Equal(8, pipes.Count);

        var walls = Blocks(layout, "platform-wall-h4");
        Assert.Equal(pipes.Select(p => (p.X, 5, p.Z, p.Direction)).Order(), walls.Select(w => (w.X, w.Y, w.Z, w.Direction)).Order());

        var corner = Assert.Single(Blocks(layout, "platform-wall-curve3-h4"));
        Assert.Equal(5, corner.Y);
        var cells = corner.Block.Cells.Select(Core.Geometry.Placement.Transform(corner.Block.Cells, corner.X, corner.Y, corner.Z, corner.Direction))
            .Select(c => (c.X, c.Z)).Distinct().Order();
        Assert.Equal([(-1, 5), (-1, 6), (-1, 7), (0, 7), (1, 7)], cells);

        // The lanes: x 0–1 up to z 4 (side A's last pipe) beside side A, z 5–6 from x 2 on beside side B;
        // their crossing square x 0–1, z 5–6 and the turn's inside (2, 4) are empty, and get no border.
        var floor = layout.Floor.Where(c => c.Z >= 4 && c.X <= 2).Select(c => (c.X, c.Z)).Order();
        Assert.Equal([(0, 4), (1, 4), (2, 5), (2, 6)], floor);
        Assert.DoesNotContain(layout.Ring, c => (c.X, c.Z) is (0, 5) or (0, 6) or (1, 5) or (1, 6));
        // Nothing is built under the corner or on the pipes: the shape holds their columns up to the wall's top.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 0, 6));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 8, 2));
        // The line knows where the car rides the wall, and whose physics applies (the quarter pipe's).
        var wall = Assert.Single(layout.Variant.LineWalls!);
        Assert.Equal("circuit-quarter-pipe", wall.Block);
        Assert.True(wall.From < wall.To);
    }

    /// <summary>A right walled turn is the left one mirrored (its extra cell on the right): the pipes stand beside the band on its left (West, x = 1), then North.</summary>
    [Fact]
    public void WalledRightTurn_IsTheMirrorImage()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Right, 3, Wall: 4, RunIn: 3, RunOut: 3), new AreaStep(AreaTurn.Straight, 4));

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        Assert.All(pipes.Where(b => b.Z < 7), b => Assert.Equal((1, Direction.East), (b.X, b.Direction)));
        Assert.All(pipes.Where(b => b.Z == 7), b => Assert.Equal(Direction.South, b.Direction));
        Assert.Equal(8, pipes.Count);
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
    /// corners stack to, a flat straight long enough for its run.
    /// </summary>
    [Theory]
    [InlineData(2, 3, 0, null)]
    [InlineData(3, 3, 0, null)]
    [InlineData(8, 0, 0, null)]
    [InlineData(1, 0, 0, "at least 2 levels high")]
    [InlineData(4, 5, 0, "runIn 5 needs a flat straight step of at least 5 cells")]
    [InlineData(4, 0, 5, "runOut 5 needs a flat straight step of at least 5 cells")]
    [InlineData(4, -1, 0, "runIn is 0 or more")]
    public void WalledTurn_IsChecked(int wall, int runIn, int runOut, string? error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Left, 3, Wall: wall, RunIn: runIn, RunOut: runOut), new AreaStep(AreaTurn.Straight, 4)]);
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
    private static SpeedProfile Run(bool walled, double startKmh)
    {
        var a = Lay(2, new AreaStep(AreaTurn.Straight, 8), new AreaStep(AreaTurn.Left, 3, Wall: walled ? 4 : null), new AreaStep(AreaTurn.Straight, 8));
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
    /// The demo sent for the in-game test (task 10.5): a loop-end corner, a thin-wall corner and a
    /// U-turn of a Wall4 and an advert-wall corner, all fast enough; valid, and built with their blocks.
    /// </summary>
    [Fact]
    public void WallrideDemo_IsValid_AndBuildsItsWalls()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "wallride-demo.spec.json")));
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

        var result = TrackValidator.Validate(spec, Stadium, prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Equal(4, spec.Pieces.Sum(p => p.Path?.Count(s => s.Wall is not null) ?? 0));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, prefabs);
        Assert.Equal(6, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve3Wall", StringComparison.Ordinal)));
        Assert.Equal(30, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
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
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Left, 3, Wall: height, RunIn: 3, RunOut: 3), new AreaStep(AreaTurn.Straight, 4));

        var stunt = layout.Variant.Blocks.Where(b => b.X == -1 && b.Z == 2).OrderBy(b => b.Y).ToList();
        Assert.Equal(["circuit-quarter-pipe", .. walls], stunt.Select(b => b.Block.Id));
        Assert.Equal(5, stunt[1].Y);
        Assert.Equal(5 + AreaStunt.Height(stunt[1].Block), stunt[2].Y);
        var corner = layout.Variant.Blocks.Where(b => b.Block.Id.StartsWith("platform-wall-curve3", StringComparison.Ordinal)).OrderBy(b => b.Y).ToList();
        Assert.Equal(corners, corner.Select(b => b.Block.Id));
        Assert.Equal(5 + AreaStunt.Height(corner[0].Block), corner[1].Y);
        Assert.Single(corner.Select(b => (b.X, b.Z, b.Direction)).Distinct());
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 4 + height, 2));
        Assert.DoesNotContain(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 5 + height, 2));
    }

    /// <summary>The spec reads and writes a walled turn (the wall's height); wall only on a turn, runIn/runOut only with a wall.</summary>
    [Theory]
    [InlineData("""{"left":3,"wall":4,"runIn":6,"runOut":2}""", null)]
    [InlineData("""{"straight":3,"wall":4}""", "/wall")]
    [InlineData("""{"left":9,"bank":3,"wall":4}""", "/wall")]
    [InlineData("""{"left":3,"runIn":2}""", "/runIn")]
    [InlineData("""{"left":3,"wall":"platform-wall-h4"}""", "/wall")]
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
            return;
        }
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Equal("/pieces/0/path/0" + errorPath, e.Path);
    }
}
