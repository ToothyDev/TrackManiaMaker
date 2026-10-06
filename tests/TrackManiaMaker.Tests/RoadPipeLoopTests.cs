using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Road pipe loops (task 10.7d, decision 159): the platform's pipe loops built from roads, by prefab layouts.</summary>
public class RoadPipeLoopTests
{
    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    private static PrefabVariant Swap(string side, int climb) =>
        Prefabs.Find("road-lane-swap-loop")!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side, ["climb"] = climb }).Variant!;

    private static PrefabVariant Gap(int climb) =>
        Prefabs.Find("road-gap-loop")!.Resolve(new Dictionary<string, ParamValue> { ["climb"] = climb }).Variant!;

    private static PrefabBlock Block(string id, int x, int y, int z, Direction d) => new(Stadium.Find(id)!, x, y, z, d);

    /// <summary>The column at (x, z), bottom to top: each block's id and level.</summary>
    private static List<(string Id, int Y)> Column(PrefabVariant v, int x, int z) =>
        [.. v.Blocks.Where(b => (b.X, b.Z) == (x, z)).OrderBy(b => b.Y).Select(b => (b.Block.Id, b.Y))];

    /// <summary>
    /// A lane-swap loop to the right climbing 2 (frame: entered from the South into x 1, driving North): the road-to-pipe
    /// piece, the entry pipe facing back at it with a 2-high wall and the loop end on it; one cell back in the lane to the
    /// right (x 0) the exit pipe 2 levels up facing on, its loop end, the road-to-pipe piece past it; a lone loop end over
    /// each road-to-pipe piece facing as the other lane's pipe: one roof 2 × 2 at level 6, as the user's road builds.
    /// </summary>
    [Fact]
    public void LaneSwap_IsBuiltAsTheUsersMaps()
    {
        var v = Swap("right", 2);

        Assert.Equal(Block("road-to-pipe", 1, 0, 0, Direction.South), v.Blocks[0]);
        Assert.Equal(Block("road-to-pipe", 0, 2, 1, Direction.North), v.Blocks[v.ConnectorBlocks[1]]);
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h2", 4), ("platform-loop-end", 6)], Column(v, 1, 1));
        Assert.All(v.Blocks.Where(b => (b.X, b.Z) == (1, 1)), b => Assert.Equal(Direction.South, b.Direction));
        Assert.Equal([("platform-quarter-pipe", 2), ("platform-loop-end", 6)], Column(v, 0, 0));
        Assert.All(v.Blocks.Where(b => (b.X, b.Z) == (0, 0)), b => Assert.Equal(Direction.North, b.Direction));
        Assert.Contains(Block("platform-loop-end", 1, 6, 0, Direction.North), v.Blocks);
        Assert.Contains(Block("platform-loop-end", 0, 6, 1, Direction.South), v.Blocks);
        Assert.Equal(4, v.Blocks.Count(b => b.Block.Id == "platform-loop-end" && b.Y == 6));
        Assert.Equal((new GridCell(1, 0, 0), Direction.South), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Side));
        Assert.Equal((new GridCell(0, 2, 1), Direction.North), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        // The car rides the loop over both cells (the loop end's physics), and the line ends in the exit lane.
        Assert.Equal((0, v.Line!.Count - 1, "platform-loop-end"), Assert.Single(v.LineWalls!));
        Assert.Equal((1.5, 0.0), v.Line[0]);
        Assert.Equal((0.5, 2.0), v.Line[^1]);
    }

    /// <summary>Dropping, the wall stands under the exit pipe's loop end, the roof level with the entry pipe's; to the left the exit lane is +X.</summary>
    [Fact]
    public void LaneSwap_Dropping_WallsTheExitPipe()
    {
        var v = Swap("left", -2);

        Assert.Equal(Block("road-to-pipe", 0, 2, 0, Direction.South), v.Blocks[0]);
        Assert.Equal([("platform-quarter-pipe", 2), ("platform-loop-end", 6)], Column(v, 0, 1));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h2", 4), ("platform-loop-end", 6)], Column(v, 1, 0));
        Assert.Equal((new GridCell(1, 0, 1), Direction.North), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
    }

    /// <summary>
    /// A gap loop climbing 5 (as Nadeo's E01-Obstacle and the user's maps build it from roads): the road-to-pipe piece
    /// under the exit pipe, the front pipe facing back at it with a 1-high wall, two levels of air (the gap), 3 levels of
    /// wall and the loop end; the exit pipe at level 6 over the entry facing on, its loop end level with the front one;
    /// the landing road-to-pipe piece past the front column at level 5.
    /// </summary>
    [Fact]
    public void GapUp_IsBuiltAsTheUsersMaps()
    {
        var v = Gap(5);

        Assert.Equal([("road-to-pipe", 0), ("platform-quarter-pipe", 6), ("platform-loop-end", 10)], Column(v, 0, 0));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h1", 4), ("platform-wall-h2", 7), ("platform-wall-h1", 9), ("platform-loop-end", 10)], Column(v, 0, 1));
        Assert.Equal([("road-to-pipe", 5)], Column(v, 0, 2));
        Assert.All(v.Blocks.Where(b => b.Z == 1), b => Assert.Equal(Direction.South, b.Direction));
        Assert.All(v.Blocks.Where(b => b.Z != 1 && b.Y > 0), b => Assert.Equal(Direction.North, b.Direction));
        Assert.Equal((new GridCell(0, 5, 2), Direction.North), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        // The gap is air in the shape (the car flies through it).
        Assert.Contains(new GridCell(0, 5, 1), v.Shape.Cells);
        Assert.Contains(new GridCell(0, 6, 1), v.Shape.Cells);
        Assert.Equal("platform-quarter-pipe", Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// A gap loop driven down 5 (Moon Light, Route, 4our): the road-to-pipe piece on the upper level, the front column's
    /// dead-end road at that level on a 1-high wall on the front pipe (facing on), two levels of air, a 1-high wall and the
    /// loop end; one cell on, the pipe standing at the upper level facing back over the road-to-pipe piece on the lower level.
    /// </summary>
    [Fact]
    public void GapDown_IsBuiltAsTheUsersMaps()
    {
        var v = Gap(-5);

        Assert.Equal([("road-to-pipe", 5)], Column(v, 0, 0));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h1", 4), ("road-dead-end", 5), ("platform-wall-h1", 8), ("platform-loop-end", 9)], Column(v, 0, 1));
        Assert.All(v.Blocks.Where(b => b.Z == 1), b => Assert.Equal(Direction.North, b.Direction));
        Assert.Equal([("road-to-pipe", 0), ("platform-quarter-pipe", 5), ("platform-loop-end", 9)], Column(v, 0, 2));
        Assert.Equal((new GridCell(0, 5, 0), Direction.South), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Side));
        Assert.Equal((new GridCell(0, 0, 2), Direction.North), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        Assert.Equal("platform-quarter-pipe" + BlockPhysics.DownSuffix, Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// The demo (a lane-swap loop to the right climbing 2, a gap loop up 5, a gap loop down 5) is valid, fast enough for its
    /// loops, takes about as long through them as the replays, and builds its blocks.
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndBuildsItsLoops()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-pipe-loop-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(6, blocks.Count(b => b.Name == "StadiumPlatformToRoad"));
        Assert.Equal(6, blocks.Count(b => b.Name == "StadiumPlatformLoopStart"));
        Assert.Equal(8, blocks.Count(b => b.Name == "StadiumPlatformLoopEnd"));
        // (the car doesn't brake on the straight road before the lane-swap loop for the line's move into the next lane)
        Assert.InRange(result.Profile!.Seconds, 16, 17.5);
    }

    /// <summary>Without its turbos the car doesn't reach the lane-swap loop's measured entry speed (304 km/h × 1.1).</summary>
    [Fact]
    public void TooSlow_IsAPhysicsError()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-pipe-loop-demo.spec.json")));
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.Contains(result.Errors, e => e.CheckId == "physics.min-speed" && e.PieceIndex == 9 && e.Message.Contains("334", StringComparison.Ordinal));
    }

    /// <summary>
    /// 60 s untyped tracks get road pipe loops (task 10.7d, decision 159; generator 0.53.0, seeds 0–159: 15 lane-swap and 3 gap
    /// loops to 41 road wallrides; the user's replays: 41 and 9 rides to 85): seed 26 two lane-swap loops, 98 a radius-2 road
    /// wallride and a lane-swap loop, 117 a gap loop up, 102 one driven down.
    /// </summary>
    [Theory]
    [InlineData(26, new[] { "road-lane-swap-loop", "road-lane-swap-loop" })]
    [InlineData(98, new[] { "road-wallride-r2", "road-lane-swap-loop" })]
    [InlineData(117, new[] { "road-gap-loop" })]
    [InlineData(102, new[] { "road-gap-loop" })]
    public void UntypedTrack_GetsRoadPipeLoops(int seed, string[] prefabs)
    {
        var spec = RandomGenerator.Generate(Stadium, PhysicsTestData.Table, seed, 60, Prefabs);

        Assert.Equal(prefabs, spec.Pieces.Where(p => p.Prefab is not null && p.Prefab != "loop").Select(p => p.Prefab));
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>A loop layout takes its own parameters, and a gap loop driven down needs its dead-end road.</summary>
    [Theory]
    [InlineData("\"name\": \"climb\",\n          \"options\": [\n            -2", "\"name\": \"rise\",\n          \"options\": [\n            -2", "takes the parameters")]
    [InlineData(",\n        \"road\": \"road-dead-end\"", "", "dead-end road")]
    public void BadLayout_IsAnError(string find, string replace, string message)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "prefabs", "Stadium.json"));
        var at = json.IndexOf(find, StringComparison.Ordinal);
        Assert.True(at >= 0, find);
        json = json[..at] + replace + json[(at + find.Length)..];

        var e = Assert.Throws<PrefabFormatException>(() => PrefabJson.Read(json, Stadium));
        Assert.Contains(message, e.Message, StringComparison.Ordinal);
    }
}
