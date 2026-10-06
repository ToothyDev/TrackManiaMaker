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
    /// A gap loop up from a road onto a platform climbing 4 (Iron Monkey, Underground Racer, …: the platform areas' build,
    /// decision 157, entered from a road): the road-to-pipe piece under the exit pipe; the front pipe facing back at it,
    /// a 1-high wall, the dead-end road at level 5 facing back, a level of air, a 2-high wall and the loop end; the exit pipe
    /// on its own dead-end road at level 5 over the entry, facing on. The exit is the front column's far side at level 4,
    /// a platform surface: the floor the car lands on is the next piece.
    /// </summary>
    [Fact]
    public void GapUpOntoAPlatform_IsBuiltAsTheUsersMaps()
    {
        var v = Prefabs.Find("road-gap-loop-to-platform")!.Resolve(new Dictionary<string, ParamValue> { ["climb"] = 4 }).Variant!;

        Assert.Equal([("road-to-pipe", 0), ("road-dead-end", 5), ("platform-quarter-pipe", 5), ("platform-loop-end", 9)], Column(v, 0, 0));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h1", 4), ("road-dead-end", 5), ("platform-wall-h2", 7), ("platform-loop-end", 9)], Column(v, 0, 1));
        Assert.All(v.Blocks.Where(b => b.Z == 1), b => Assert.Equal(Direction.South, b.Direction));
        Assert.All(v.Blocks.Where(b => b.Z == 0 && b.Y > 0), b => Assert.Equal(Direction.North, b.Direction));
        Assert.Equal((new GridCell(0, 4, 1), Direction.North, "platform-surface"), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side, v.Shape.Connectors[1].Type));
        Assert.Contains(new GridCell(0, 6, 1), v.Shape.Cells);
        Assert.Equal((0, v.Line!.Count - 1, "platform-quarter-pipe"), Assert.Single(v.LineWalls!));
    }

    /// <summary>Its demo (three road turbos, the gap loop onto a platform 4 up, a platform turbo, back onto a road) is valid and builds.</summary>
    [Fact]
    public void GapUpOntoAPlatform_Demo_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-gap-loop-platform-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumRoadMain" && b.Variant == 1));
    }

    /// <summary>
    /// Lane-swap loops between a platform and a road (52 and 30 rides in the user's maps): the platform's lane has the
    /// platform's own quarter pipe (5 high) on a platform floor cell, a level below a road at the same height, so at climb
    /// 0 the four loop ends are level with no walls; from a platform climbing 2 the circuit pipe carries a 2-high wall and
    /// the road-level pipe stands 3 levels over its floor.
    /// </summary>
    [Fact]
    public void LaneSwap_BetweenPlatformAndRoad_IsBuiltAsTheUsersMaps()
    {
        PrefabVariant V(string id, string side, int climb) =>
            Prefabs.Find(id)!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side, ["climb"] = climb }).Variant!;

        var to = V("road-lane-swap-loop-to-platform", "left", 0);
        Assert.Equal([("road-to-pipe", 1), ("platform-loop-end", 5)], Column(to, 0, 0));
        Assert.Equal([("platform-quarter-pipe", 1), ("platform-loop-end", 5)], Column(to, 0, 1));
        Assert.Equal([("circuit-quarter-pipe", 0), ("platform-loop-end", 5)], Column(to, 1, 0));
        Assert.Equal([("circuit-base", 0), ("platform-loop-end", 5)], Column(to, 1, 1));
        Assert.Equal(("StadiumRoadMainClip", "platform-surface"), (to.Shape.Connectors[0].Type, to.Shape.Connectors[1].Type));

        var from = V("road-lane-swap-loop-from-platform", "right", 2);
        Assert.Equal([("circuit-base", 0), ("platform-loop-end", 7)], Column(from, 1, 0));
        Assert.Equal([("circuit-quarter-pipe", 0), ("platform-wall-h2", 5), ("platform-loop-end", 7)], Column(from, 1, 1));
        Assert.Equal([("platform-quarter-pipe", 3), ("platform-loop-end", 7)], Column(from, 0, 0));
        Assert.Equal([("road-to-pipe", 3), ("platform-loop-end", 7)], Column(from, 0, 1));
        Assert.Equal(("platform-surface", "StadiumRoadMainClip"), (from.Shape.Connectors[0].Type, from.Shape.Connectors[1].Type));
    }

    /// <summary>Their demo (onto a platform level, two platform turbos, back onto a road 2 up) is valid and builds the circuit pipes.</summary>
    [Fact]
    public void LaneSwap_BetweenPlatformAndRoad_Demo_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-platform-swap-loop-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumPlatformLoopStart"));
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
    /// 60 s untyped tracks get road pipe loops (task 10.7d, decision 159; generator 0.53.0, seeds 0–159: 17 lane-swap loops on
    /// roads, 22 from a platform onto a road, 15 back, 5 gap loops on roads and 8 onto a platform to 34 road wallrides; the
    /// user's replays: 41, 52, 30, 9 and 9 to 85): seed 47 a lane-swap loop from a platform and one on roads, 53 a lane-swap
    /// loop and a road wallride, 7 a gap loop up, 50 two gap loops onto a platform, 59 lane-swap loops onto a platform and
    /// back. (None is driven down in seeds 0–319: it needs 477 km/h, seldom reached on plain roads.)
    /// </summary>
    [Theory]
    [InlineData(47, new[] { "road-lane-swap-loop-from-platform", "road-lane-swap-loop" })]
    [InlineData(53, new[] { "road-lane-swap-loop", "road-wallride" })]
    [InlineData(7, new[] { "road-gap-loop" })]
    [InlineData(50, new[] { "road-gap-loop-to-platform", "road-gap-loop-to-platform" })]
    [InlineData(59, new[] { "road-lane-swap-loop-to-platform", "road-lane-swap-loop-from-platform" })]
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
