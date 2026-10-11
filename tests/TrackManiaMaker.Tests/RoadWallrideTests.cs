using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Road wallrides (task 10.5c, decision 151): the road-level quarter pipes beside a road, built by a prefab layout.</summary>
public class RoadWallrideTests
{
    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    private static PrefabVariant Variant(string turn, int wall = 4, int runIn = 7, int runOut = 7, string id = "road-wallride") =>
        Prefabs.Find(id)!.Resolve(new Dictionary<string, ParamValue> { ["turn"] = turn, ["wall"] = wall, ["run-in"] = runIn, ["run-out"] = runOut }).Variant!;

    private static List<PrefabBlock> Blocks(PrefabVariant v, string id) => [.. v.Blocks.Where(b => b.Block.Id == id)];

    /// <summary>
    /// A right road wallride, 7 pipes before and after the corner, 4 high (the frame: entered from the South into
    /// x 8, driving North): the road runs into the flat road-to-platform piece in front of row A's first two pipes
    /// (the pipes on its left), row A's pipes at x 9 facing the lane, the radius-3 corner wall on the pipes' top (+4)
    /// over x 7–9, z 7–9, row B's pipes at z 9 facing the lane z 8, and the mirror piece in front of row B's last two
    /// pipes, its road end facing East: as the user's maps build them, with no floor in between.
    /// </summary>
    [Fact]
    public void RightWallride_IsBuiltAsTheUsersMaps()
    {
        var v = Variant("right");

        Assert.Equal(new PrefabBlock(Stadium.Find("platform-to-road2")!, 8, 0, 0, Direction.North), v.Blocks[0]);
        Assert.Equal(new PrefabBlock(Stadium.Find("platform-to-road2-mirror")!, 0, 0, 8, Direction.West), v.Blocks[^1]);
        var pipes = Blocks(v, "platform-quarter-pipe");
        Assert.Equal(Enumerable.Range(0, 7).Select(z => (9, z, Direction.East)), pipes.Where(b => b.X == 9).Select(b => (b.X, b.Z, b.Direction)));
        Assert.Equal(Enumerable.Range(0, 7).Select(x => (x, 9, Direction.South)), pipes.Where(b => b.Z == 9).OrderBy(b => b.X).Select(b => (b.X, b.Z, b.Direction)));
        Assert.Equal(14, pipes.Count);
        var corner = Assert.Single(v.Blocks, b => b.Block.Id.StartsWith("platform-wall-curve3", StringComparison.Ordinal));
        Assert.Equal("platform-wall-curve3-h4", corner.Block.Id);
        Assert.Equal(4, corner.Y);
        Assert.Equal(new[] { (7, 9), (8, 9), (9, 7), (9, 8), (9, 9) }, corner.Cells.Select(c => (c.X, c.Z)).Distinct().Order());
        // The walls step down one level per pipe away from the corner to a bare pipe (decision 146).
        int Height(int x, int z) => v.Blocks.Where(b => (b.X, b.Z) == (x, z) && b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)).Sum(b => AreaStunt.Height(b.Block));
        Assert.Equal([0, 1, 2, 3, 4, 4, 4], Enumerable.Range(0, 7).Select(z => Height(9, z)));
        Assert.Equal([0, 1, 2, 3, 4, 4, 4], Enumerable.Range(0, 7).Select(x => Height(x, 9)));
        Assert.All(v.Blocks.Where(b => b.Block.Id.StartsWith("platform-wall-h", StringComparison.Ordinal)), b => Assert.True(b.Y >= 4));
        // No floor between the road-to-platform pieces: the lanes in front of the other pipes are empty.
        Assert.DoesNotContain(v.Blocks, b => b.Y == 0 && b.Cells.Any(c => (c.X == 8 && c.Z is > 1 and < 9) || (c.Z == 8 && c.X is > 1 and < 8)));
        Assert.Equal((new GridCell(8, 0, 0), Direction.South), (v.Shape.Connectors[0].Cell, v.Shape.Connectors[0].Side));
        Assert.Equal((new GridCell(0, 0, 8), Direction.East), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
    }

    /// <summary>A left road wallride is the mirror image: the mirror piece in, the plain one out, the exit facing West.</summary>
    [Fact]
    public void LeftWallride_IsTheMirrorImage()
    {
        var (right, left) = (Variant("right"), Variant("left"));
        var width = right.Shape.Cells.Max(c => c.X);

        Assert.Equal(right.Blocks.Count, left.Blocks.Count);
        Assert.Equal("platform-to-road2-mirror", left.Blocks[0].Block.Id);
        Assert.Equal("platform-to-road2", left.Blocks[^1].Block.Id);
        Assert.Equal(right.Shape.Cells.Select(c => (width - c.X, c.Y, c.Z)).Order(), left.Shape.Cells.Select(c => (c.X, c.Y, c.Z)).Order());
        Assert.Equal(Direction.West, left.Shape.Connectors[1].Side);
        Assert.Equal(right.Line!.Select(p => (Math.Round(width + 1 - p.X, 6), Math.Round(p.Z, 6))), left.Line!.Select(p => (Math.Round(p.X, 6), Math.Round(p.Z, 6))));
    }

    /// <summary>
    /// The line runs from the entry's middle to the exit's, in the lane (1.5 cells off the pipes' outer side) where it
    /// starts and ends, and rides the wall in between as the platform wallride does (decision 149): 0.04 cells off the
    /// face round the corner, at radius 2.96 about the corner square's inner corner (7, 7). The wall stretch is the
    /// quarter pipe's (its physics), and room after it is straight road (decision 150): 8.8 cells − the row's 7 → 2.
    /// </summary>
    [Fact]
    public void Line_RidesTheWall()
    {
        var v = Variant("right");
        var line = v.Line!;

        Assert.Equal((8.5, 0), (Math.Round(line[0].X, 6), Math.Round(line[0].Z, 6)));
        Assert.Equal((0, 8.5), (Math.Round(line[^1].X, 6), Math.Round(line[^1].Z, 6)));
        var mid = line.Where(p => p.X > 7 && p.Z > 7).MinBy(p => Math.Abs(Math.Atan2(p.Z - 7, p.X - 7) - Math.PI / 4))!;
        Assert.Equal(2.96, Math.Sqrt((mid.X - 7) * (mid.X - 7) + (mid.Z - 7) * (mid.Z - 7)), 2);
        var (from, to, block) = Assert.Single(v.LineWalls!);
        Assert.Equal("platform-wall-curve3-h1", block); // the corner's physics (decision 152)
        Assert.InRange(line[from].Z, 1, 6); // up the pipe a few cells before the curved wall (z 7)
        Assert.InRange(line[to].X, 1, 6);
        Assert.Equal((2, (string?)null), v.Departure);
        Assert.Null(Variant("right", runOut: 9).Departure);
    }

    /// <summary>
    /// A radius-2 road wallride (decision 152) is laid out the same way, one cell tighter: the 2 × 2 corner on the pipes'
    /// top right after row A (x 8, z 7–8, and x 7, z 8), row B's pipes at z 8, and the car rides round 1.96 cells about
    /// (7, 7), as in the replays; its wall physics are the radius-2 corner's.
    /// </summary>
    [Fact]
    public void RadiusTwoWallride_IsOneCellTighter()
    {
        var v = Variant("right", id: "road-wallride-r2");

        var corner = Assert.Single(v.Blocks, b => b.Block.Id.StartsWith("platform-wall-curve2", StringComparison.Ordinal));
        Assert.Equal(new[] { (7, 8), (8, 7), (8, 8) }, corner.Cells.Select(c => (c.X, c.Z)).Distinct().Order());
        Assert.Equal(Enumerable.Range(0, 7), Blocks(v, "platform-quarter-pipe").Where(b => b.Z == 8).Select(b => b.X).Order());
        Assert.Equal((new GridCell(0, 0, 7), Direction.East), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        var mid = v.Line!.Where(p => p.X > 7 && p.Z > 7).MinBy(p => Math.Abs(Math.Atan2(p.Z - 7, p.X - 7) - Math.PI / 4))!;
        Assert.Equal(1.96, Math.Sqrt((mid.X - 7) * (mid.X - 7) + (mid.Z - 7) * (mid.Z - 7)), 2);
        Assert.Equal("platform-wall-curve2-h1", Assert.Single(v.LineWalls!).Block);
    }

    /// <summary>
    /// A right smooth 180° (decision 152; 7 pipes in, 6 out): two radius-3 corner walls side by side at the U's end
    /// (x 0–5, z 7–9), row A's pipes at x 5, row B's at x 0 from z 6 down to 1, the lanes x 4 and x 1 with nothing
    /// between them, the mirror piece in front of row B's last two pipes and its road end South at (1, 1); the car
    /// rides one half circle 2.96 cells about (3, 7).
    /// </summary>
    [Fact]
    public void SmoothUTurn_TwoCornerWallsSideBySide()
    {
        var v = Variant("right", runOut: 6, id: "road-wallride-uturn");

        var corners = v.Blocks.Where(b => b.Block.Id == "platform-wall-curve3-h4").ToList();
        Assert.Equal(2, corners.Count);
        Assert.Equal(Enumerable.Range(0, 6).SelectMany(x => new[] { (x, 9) }).Concat([(0, 7), (0, 8), (5, 7), (5, 8)]).Order(),
            corners.SelectMany(b => b.Cells).Select(c => (c.X, c.Z)).Distinct().Order());
        var pipes = Blocks(v, "platform-quarter-pipe");
        Assert.Equal(Enumerable.Range(0, 7), pipes.Where(b => b.X == 5).Select(b => b.Z).Order());
        Assert.Equal(Enumerable.Range(1, 6), pipes.Where(b => b.X == 0).Select(b => b.Z).Order());
        Assert.Equal(new PrefabBlock(Stadium.Find("platform-to-road2-mirror")!, 1, 0, 1, Direction.North), v.Blocks[^1]);
        Assert.Equal((new GridCell(1, 0, 1), Direction.South), (v.Shape.Connectors[1].Cell, v.Shape.Connectors[1].Side));
        Assert.DoesNotContain(v.Blocks, b => b.Y == 0 && b.Cells.Any(c => c.X is 2 or 3));
        var top = v.Line!.MaxBy(p => p.Z);
        Assert.Equal((3, 7 + 2.96), (Math.Round(top.X, 1), Math.Round(top.Z, 2)));
        Assert.Equal((1.5, 1), (Math.Round(v.Line![^1].X, 6), Math.Round(v.Line![^1].Z, 6)));
    }

    /// <summary>The U-turn demo (a left smooth 180°, then a right radius-2 corner) is valid and builds its corner walls.</summary>
    [Fact]
    public void UTurnDemo_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-wallride-uturn-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumPlatformGTCurve3Wall4"));
        Assert.Equal(2, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve2Wall", StringComparison.Ordinal)));
    }

    /// <summary>The road-to-quarter-pipe demo (both turns) (a 4-high right corner, a 3-high left one: Wall2 + Wall1 corner pieces) is valid, fast enough for its walls, and builds its blocks.</summary>
    [Fact]
    public void Demo_IsValid_AndBuildsItsWallrides()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-wallride-demo.spec.json")));

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(3, blocks.Count(b => b.Name.StartsWith("StadiumPlatformGTCurve3Wall", StringComparison.Ordinal)));
        Assert.Equal(25, blocks.Count(b => b.Name == "StadiumPlatformLoopStart"));
    }

    /// <summary>Without its turbos the car doesn't reach the wall's measured entry speed (374 km/h × 1.1).</summary>
    [Fact]
    public void TooSlow_IsAPhysicsError()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-wallride-demo.spec.json")));
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.Contains(result.Errors, e => e.CheckId == "physics.min-speed" && e.PieceIndex == 11 && e.Message.Contains("411", StringComparison.Ordinal));
    }

    /// <summary>
    /// 60 s untyped tracks get road wallrides about as often as the user's maps (task 10.5e, decision 152; generator
    /// 0.46.0: 21 in seeds 0–79, one per ~3.8 minutes; the replays: ~3.7; with road pipe loops, task 10.7d, decision 159:
    /// 34 in seeds 0–159; generator 0.55.0, decision 161: 44; generator 0.60.0, decision 167: 47 in seeds 0–199; generator
    /// 0.62.0, decision 183: 43, none a smooth 180°; generator 0.64.0, decision 188: 52, one a smooth 180°; generator 0.65.0, decision
    /// 189: 40, one a smooth 180°): seed 44 a radius-2 and a radius-3 one, seed 3 a radius-2 one.
    /// </summary>
    [Theory]
    [InlineData(44, new[] { "road-wallride-r2", "road-wallride" })]
    [InlineData(3, new[] { "road-wallride-r2" })]
    public void UntypedTrack_GetsRoadWallrides(int seed, string[] prefabs)
    {
        var spec = RandomGenerator.Generate(Stadium, PhysicsTestData.Table, seed, 60, Prefabs);

        Assert.Equal(prefabs, spec.Pieces.Where(p => p.Prefab?.StartsWith("road-wallride", StringComparison.Ordinal) == true).Select(p => p.Prefab));
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>A layout builds the variants: a prefab may not list its own as well, nor name an unknown layout.</summary>
    [Theory]
    [InlineData("\"kind\": \"road-wallride\"", "\"kind\": \"loop\"", "Unknown layout kind")]
    [InlineData("\"layout\": {", "\"variants\": [], \"layout\": {", "has no variants")]
    [InlineData("\"name\": \"run-out\"", "\"name\": \"runout\"", "takes the parameters")]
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
