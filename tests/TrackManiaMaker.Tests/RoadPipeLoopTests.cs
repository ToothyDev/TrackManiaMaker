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
    /// each road-to-pipe piece facing as the other lane's pipe: one roof 2 × 2 at level 6, as the user's road builds. The entry
    /// pipe's wall is the sign, its arrow pointing right (task 10.7f, decision 164).
    /// </summary>
    [Fact]
    public void LaneSwap_IsBuiltAsTheUsersMaps()
    {
        var v = Swap("right", 2);

        Assert.Equal(Block("road-to-pipe", 1, 0, 0, Direction.South), v.Blocks[0]);
        Assert.Equal(Block("road-to-pipe", 0, 2, 1, Direction.North), v.Blocks[v.ConnectorBlocks[1]]);
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-pub-h2", 4), ("platform-loop-end", 6)], Column(v, 1, 1));
        Assert.Equal(@"Skins\Any\Advertisement\SignRight.bik", Assert.Single(v.Blocks, b => b.Skin is not null).Skin);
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

    /// <summary>
    /// Dropping, the wall stands under the exit pipe's loop end, the roof level with the entry pipe's; to the left the exit lane is +X.
    /// No sign: the car doesn't drive at that column (and real maps' dropping swaps have none, decision 164).
    /// </summary>
    [Fact]
    public void LaneSwap_Dropping_WallsTheExitPipe()
    {
        var v = Swap("left", -2);

        Assert.Equal(Block("road-to-pipe", 0, 2, 0, Direction.South), v.Blocks[0]);
        Assert.Equal([("platform-quarter-pipe", 2), ("platform-loop-end", 6)], Column(v, 0, 1));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h2", 4), ("platform-loop-end", 6)], Column(v, 1, 0));
        Assert.Equal((new GridCell(1, 0, 1), Direction.North), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        Assert.DoesNotContain(v.Blocks, b => b.Skin is not null);
    }

    /// <summary>
    /// The sign stands at the foot of the entry pipe's wall, the rest stacked above as the walls stack (real maps, decision 164):
    /// climbing 4 a sign and a 2-high wall (not the plain 4-high wall), 3 a sign and a 1-high wall, 1 no sign (too low); to the
    /// left its arrow points left.
    /// </summary>
    [Fact]
    public void LaneSwap_SignAtTheFootOfTheWall()
    {
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-pub-h2", 4), ("platform-wall-h2", 6), ("platform-loop-end", 8)], Column(Swap("left", 4), 0, 1));
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-pub-h2", 4), ("platform-wall-h1", 6), ("platform-loop-end", 7)], Column(Swap("left", 3), 0, 1));
        Assert.Equal(@"Skins\Any\Advertisement\SignLeft.bik", Assert.Single(Swap("left", 4).Blocks, b => b.Skin is not null).Skin);
        Assert.DoesNotContain(Swap("left", 1).Blocks, b => b.Skin is not null);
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

    /// <summary>
    /// A gap loop up from a platform onto a road climbing 5 (task 10.7h, decision 161; XS): the platform floor, over it the
    /// platform's circuit pipe standing at the road's level facing on with its loop end; the front column the circuit pipe on
    /// the platform floor facing back, a 1-high wall, two levels of air (the gap, at the road's level), walls and the loop end;
    /// the road-to-pipe piece past it. The platform floor lies a level below a road at the same height (all one level up here).
    /// </summary>
    [Fact]
    public void GapUpFromAPlatform_IsBuiltAsTheUsersMaps()
    {
        var v = Prefabs.Find("road-gap-loop-from-platform")!.Resolve(new Dictionary<string, ParamValue> { ["climb"] = 5 }).Variant!;

        Assert.Equal([("circuit-base", 0), ("circuit-quarter-pipe", 6), ("platform-loop-end", 11)], Column(v, 0, 0));
        Assert.Equal([("circuit-quarter-pipe", 0), ("platform-wall-h1", 5), ("platform-wall-h2", 8), ("platform-wall-h1", 10), ("platform-loop-end", 11)], Column(v, 0, 1));
        Assert.Equal([("road-to-pipe", 6)], Column(v, 0, 2));
        Assert.Equal((new GridCell(0, 0, 0), "platform-surface"), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Type));
        Assert.Equal((new GridCell(0, 6, 2), "StadiumRoadMainClip"), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Type));
        Assert.Contains(new GridCell(0, 7, 1), v.Shape.Cells);
        Assert.Equal("platform-quarter-pipe", Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// A gap loop driven down from a platform onto a road dropping 6 (FunSpeed): the ramp on the platform at level 5 (entered
    /// from behind); the front column the road-level pipe facing on, a 2-high wall up to the platform's level, two levels of
    /// air, a 2-high wall and the loop end; one cell on the circuit pipe standing on the platform's level facing back with its
    /// loop end, the road-to-pipe piece under it facing on. Its physics are the gap loop driven down's.
    /// </summary>
    [Fact]
    public void GapDownFromAPlatform_IsBuiltAsTheUsersMaps()
    {
        var v = Prefabs.Find("road-gap-loop-from-platform")!.Resolve(new Dictionary<string, ParamValue> { ["climb"] = -6 }).Variant!;

        Assert.Equal([("circuit-ramp-small-1x1", 5)], Column(v, 0, 0));
        Assert.Equal(Direction.South, v.Blocks[0].Direction);
        Assert.Equal([("platform-quarter-pipe", 0), ("platform-wall-h2", 4), ("platform-wall-h2", 8), ("platform-loop-end", 10)], Column(v, 0, 1));
        Assert.Equal([("road-to-pipe", 0), ("circuit-quarter-pipe", 5), ("platform-loop-end", 10)], Column(v, 0, 2));
        Assert.Equal((new GridCell(0, 5, 0), "platform-surface"), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Type));
        Assert.Equal((new GridCell(0, 0, 2), "StadiumRoadMainClip"), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Type));
        Assert.Equal("platform-quarter-pipe" + BlockPhysics.DownSuffix, Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// A gap loop driven down from a road onto a platform dropping 5 (Route): the road-to-pipe piece at the upper level; the
    /// front column the platform's circuit pipe on the platform floor facing on, a 1-high wall, the dead-end road at the upper
    /// level, two levels of air, a 1-high wall and the loop end; one cell on the road-level pipe standing at the upper level,
    /// the platform floor under it.
    /// </summary>
    [Fact]
    public void GapDownOntoAPlatform_IsBuiltAsTheUsersMaps()
    {
        var v = Prefabs.Find("road-gap-loop-to-platform")!.Resolve(new Dictionary<string, ParamValue> { ["climb"] = -5 }).Variant!;

        Assert.Equal([("road-to-pipe", 6)], Column(v, 0, 0));
        Assert.Equal([("circuit-quarter-pipe", 0), ("platform-wall-h1", 5), ("road-dead-end", 6), ("platform-wall-h1", 9), ("platform-loop-end", 10)], Column(v, 0, 1));
        Assert.Equal([("circuit-base", 0), ("platform-quarter-pipe", 6), ("platform-loop-end", 10)], Column(v, 0, 2));
        Assert.Equal((new GridCell(0, 6, 0), "StadiumRoadMainClip"), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Type));
        Assert.Equal((new GridCell(0, 0, 2), "platform-surface"), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Type));
        Assert.Equal("platform-quarter-pipe" + BlockPhysics.DownSuffix, Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// The variants demo (task 10.7h): a road lane-swap loop climbing 7 and a road gap loop up 8 (neither in the user's
    /// replays), a gap loop driven down from a road onto a platform (5), one up from the platform onto a road (5) and one
    /// driven down from a platform onto a road (6): valid, every prefab built, and as fast as the user's replay of it
    /// (27.64 s, decision 161) now that a climbing loop's path counts along its sloped line (task 10.7g; was 30.8 s). Since
    /// decision 183 the road gap loop up (15) is refused: the car comes out of it through the air, lands about 6° sideways and
    /// needs 69 m to settle, and the GT3 curve (17) comes after 64 m (the user's replay: a bouncy 1.6 s landing into it).
    /// </summary>
    [Fact]
    public void VariantsDemo_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "pipe-loop-variants-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        var error = Assert.Single(result.Errors);
        Assert.Equal((15, "physics.ride-landing"), (error.PieceIndex, error.CheckId));
        Assert.Empty(result.Warnings);
        Assert.Equal(["road-lane-swap-loop", "road-gap-loop", "road-gap-loop-to-platform", "road-gap-loop-from-platform", "road-gap-loop-from-platform"],
            spec.Pieces.Where(p => p.Prefab is not null).Select(p => p.Prefab));
        Assert.InRange(result.Profile!.Seconds, 26.6, 28.6);
    }

    /// <summary>
    /// The loop timing demo (task 10.7g): one straight with a flat lane-swap loop, one climbing 4, a gap loop up 6 and one
    /// driven down 6, for a replay to read each loop's time against the simulation: valid, without warnings, and as fast as the
    /// user's clean run of it (17.57 s, decision 162), both lane swaps 2.31 s like the run's now that their path grows with the
    /// climb (task 10.7j, decision 163).
    /// </summary>
    [Fact]
    public void LoopTimingDemo_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "loop-timing-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
        Assert.Equal(["road-lane-swap-loop", "road-lane-swap-loop", "road-gap-loop", "road-gap-loop"],
            spec.Pieces.Where(p => p.Prefab is not null).Select(p => p.Prefab));
        Assert.All(spec.Pieces, p => Assert.Equal(Direction.North, p.Direction));
        Assert.InRange(result.Profile!.Seconds, 17.1, 18.1);
        var swaps = result.Profile.Pieces.Where(p => spec.Pieces[p.PieceIndex].Prefab == "road-lane-swap-loop").ToList();
        Assert.All(swaps, p => Assert.InRange(p.Seconds, 2.21, 2.41));
    }

    /// <summary>The road loops weigh their climbs by the user's replay rides (task 10.7h, decision 161): unseen ones 1.</summary>
    [Fact]
    public void Climbs_AreWeighedByTheReplays()
    {
        var swap = Prefabs.Find("road-lane-swap-loop")!;
        var climb = swap.Params.Single(p => p.Name == "climb");
        Assert.Equal(Enumerable.Range(-10, 21).Select(c => (ParamValue)c), climb.Options);
        Assert.Equal(36, climb.Weight(2));
        Assert.Equal(1, climb.Weight(9));
        Assert.Equal(36, swap.VariantWeight(Swap("left", 2)));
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
        Assert.Equal([("circuit-quarter-pipe", 0), ("platform-wall-pub-h2", 5), ("platform-loop-end", 7)], Column(from, 1, 1));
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
        Assert.InRange(result.Profile!.Seconds, 15, 16.5);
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
    /// 60 s untyped tracks get road pipe loops (task 10.7d, decision 159; generator 0.60.0, decision 167, seeds 0–199: 84
    /// road pipe loops to 47 road wallrides and 40 road loops; the user's replays: 203 pipe loop rides from roads to ~85
    /// road wallride runs and 80 loop rides). Generator 0.62.0 (decision 183; seeds 0–199: 64 road pipe loops, none a gap loop up
    /// from a platform, whose exit landing needs ~69 m of road to settle). Generator 0.64.0 (decision 188): seed 173 a lane-swap
    /// loop from a platform, road wallrides and a lane-swap loop on roads, 91 a lane-swap loop from a platform and a radius-2
    /// road wallride, 169 a gap loop on roads, 108 gap loops onto a platform and back, 43 lane-swap loops onto a platform and back.
    /// </summary>
    [Theory]
    [InlineData(173, new[] { "road-lane-swap-loop-from-platform", "road-wallride-r2", "road-wallride", "road-lane-swap-loop" })]
    [InlineData(91, new[] { "road-lane-swap-loop-from-platform", "road-wallride-r2" })]
    [InlineData(169, new[] { "road-gap-loop" })]
    [InlineData(108, new[] { "road-gap-loop-to-platform", "road-gap-loop-from-platform" })]
    [InlineData(43, new[] { "road-lane-swap-loop-to-platform", "road-lane-swap-loop-from-platform" })]
    public void UntypedTrack_GetsRoadPipeLoops(int seed, string[] prefabs)
    {
        var spec = RandomGenerator.Generate(Stadium, PhysicsTestData.Table, seed, 60, Prefabs);

        Assert.Equal(prefabs, spec.Pieces.Where(p => p.Prefab is not null && p.Prefab != "loop").Select(p => p.Prefab));
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>A loop layout takes its own parameters, and a gap loop driven down needs its dead-end road.</summary>
    [Theory]
    [InlineData("\"name\": \"climb\",\n          \"options\": [\n            -10", "\"name\": \"rise\",\n          \"options\": [\n            -10", "takes the parameters")]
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
