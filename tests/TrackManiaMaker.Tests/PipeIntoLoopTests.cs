using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>A pipe into a road loop (issue #24, decision 207): up a quarter pipe column hit head-on, down a road loop half.</summary>
public class PipeIntoLoopTests
{
    private const string FromRoad = "pipe-into-loop", FromPlatform = "pipe-into-loop-from-platform";

    private static PrefabVariant Variant(string id, string side, int climb) =>
        Prefabs.Find(id)!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side, ["climb"] = climb }).Variant!;

    /// <summary>The variant's blocks (game name, cell, direction) turned to <paramref name="direction"/> and moved so its loop half stands at (x, y, z).</summary>
    private static HashSet<(string, int, int, int, Direction)> At(PrefabVariant v, string id, string side, int climb, Direction direction, int x, int y, int z)
    {
        var piece = new SpecPiece { Prefab = id, X = 0, Y = 0, Z = 0, Direction = direction, Params = new Dictionary<string, ParamValue> { ["side"] = side, ["climb"] = climb } };
        var placed = PrefabExpansion.Expand(0, piece, v).ToList();
        var half = placed.Single(b => b.Block.GameName.StartsWith("StadiumLoop", StringComparison.Ordinal));
        return [.. placed.Select(b => (b.Block.GameName, b.X - half.X + x, b.Y - half.Y + y, b.Z - half.Z + z, b.Direction))];
    }

    /// <summary>
    /// Block for block as "Race to Big Apple" builds it from a road (driven West, out a level down on the left): the road-to-pipe
    /// piece, the road-level pipe, a 2-high sign wall, the loop end 11 levels over the road of the loop half beside.
    /// </summary>
    [Fact]
    public void FromARoad_IsBuiltAsRaceToBigApple()
    {
        Assert.Equal<(string, int, int, int, Direction)>(
            [
                ("StadiumPlatformToRoad", 13, 10, 14, Direction.East),
                ("StadiumPlatformLoopStart", 14, 10, 14, Direction.East),
                ("StadiumPlatformWallPub2", 14, 14, 14, Direction.East),
                ("StadiumPlatformLoopEnd", 14, 16, 14, Direction.East),
                ("StadiumLoopLeft", 12, 9, 12, Direction.East),
            ],
            At(Variant(FromRoad, "left", -1), FromRoad, "left", -1, Direction.West, 12, 9, 12));
    }

    /// <summary>
    /// Block for block as "Country the Wheels...." builds it from a platform (driven East, out 3 levels down on the right): the
    /// platform's floor and circuit pipe with the loop end right on it.
    /// </summary>
    [Fact]
    public void FromAPlatform_IsBuiltAsCountryTheWheels()
    {
        Assert.Equal<(string, int, int, int, Direction)>(
            [
                ("StadiumCircuitBase", 13, 6, 30, Direction.West),
                ("StadiumCircuitLoopStart", 12, 6, 30, Direction.West),
                ("StadiumPlatformLoopEnd", 12, 11, 30, Direction.West),
                ("StadiumLoopRight", 13, 4, 28, Direction.West),
            ],
            At(Variant(FromPlatform, "right", -3), FromPlatform, "right", -3, Direction.East, 13, 4, 28));
    }

    public static TheoryData<string, string> Every => new() { { FromRoad, "left" }, { FromRoad, "right" }, { FromPlatform, "left" }, { FromPlatform, "right" } };

    /// <summary>
    /// At every climb: the loop end's top 11 levels over the loop half's road, no two blocks in one cell, the exit two lanes to
    /// the side, the line from the entry's edge to the exit's inside the shape, all of it the ride on the loop half's
    /// <c>pipe</c> physics.
    /// </summary>
    [Theory]
    [MemberData(nameof(Every))]
    public void EveryClimb_FitsTheLoopHalf(string id, string side)
    {
        for (var climb = -3; climb <= 2; climb++)
        {
            var v = Variant(id, side, climb);
            var half = v.Blocks[v.ConnectorBlocks[1]];
            var top = v.Blocks.Single(b => b.Block.Id == "platform-loop-end");
            Assert.Equal(half.Y + RoadPipeLoops.LoopTop - 1, top.Cells.Max(c => c.Y));
            var cells = v.Blocks.SelectMany(b => b.Cells).ToList();
            Assert.Equal(cells.Count, cells.Distinct().Count());

            var (entry, exit) = (v.Shape.Connectors[0], v.Shape.Connectors[1]);
            Assert.Equal((Direction.South, Direction.North), (entry.Side, exit.Side));
            Assert.Equal((side == "left" ? 2 : -2, entry.Cell.Z), (exit.Cell.X - entry.Cell.X, exit.Cell.Z));
            Assert.Equal(climb - (id == FromPlatform ? -1 : 0), exit.Cell.Y - entry.Cell.Y);

            var line = v.Line!;
            Assert.Equal((entry.Cell.X + 0.5, (double)entry.Cell.Z), line[0]);
            Assert.Equal(exit.Cell.X + 0.5, line[^1].X, 9);
            Assert.Equal(exit.Cell.Z + 1, line[^1].Z, 9);
            var columns = v.Shape.Cells.Select(c => (c.X, c.Z)).ToHashSet();
            Assert.All(line.Skip(1).SkipLast(1), p => Assert.Contains(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), columns));
            Assert.Equal((0, line.Count - 1, half.Block.Id + BlockPhysics.PipeSuffix), Assert.Single(v.LineWalls!));
        }
    }

    /// <summary>The wall is climb + 3 high; where a sign fits it stands at its foot, its arrow to the side the car comes out on.</summary>
    [Theory]
    [InlineData("left", -3, null)]
    [InlineData("left", -2, null)]
    [InlineData("left", -1, "SignLeft.bik")]
    [InlineData("right", 1, "SignRight.bik")]
    public void Sign_PointsToTheExit(string side, int climb, string? skin)
    {
        var signs = Variant(FromRoad, side, climb).Blocks.Where(b => b.Skin is not null).ToList();
        if (skin is null)
            Assert.Empty(signs);
        else
            Assert.EndsWith(skin, Assert.Single(signs).Skin, StringComparison.Ordinal);
    }

    /// <summary>
    /// The demo (from a road out left a level down, out right 3 down, from a platform out left 3 down) is valid: the car doesn't
    /// brake for its loops and rides each as the replays (280 m, 0.88 of its speed kept).
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndRidesAsTheReplays()
    {
        var spec = ReadSpec("pipe-into-loop-demo.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        AssertValid(result);
        var pieces = result.Profile!.Pieces;
        var loops = Enumerable.Range(0, spec.Pieces.Count).Where(i => spec.Pieces[i].Prefab is not null).ToList();
        Assert.Equal([FromRoad, FromRoad, FromPlatform], loops.Select(i => spec.Pieces[i].Prefab));
        foreach (var i in loops)
        {
            Assert.True(pieces[i].EntryKmh >= pieces[i - 1].ExitKmh - 1, $"braked before loop {i}");
            Assert.InRange(pieces[i].Metres, 277, 283);
            Assert.InRange(pieces[i].ExitKmh / pieces[i].EntryKmh, 0.87, 0.89);
        }
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(3, blocks.Count(b => b.Name is "StadiumLoopLeft" or "StadiumLoopRight"));
    }

    /// <summary>Without its turbos the car doesn't reach the first loop's measured entry speed (418 km/h × 1.1).</summary>
    [Fact]
    public void TooSlow_IsAPhysicsError()
    {
        var spec = ReadSpec("pipe-into-loop-demo.spec.json");
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        Assert.Contains(result.ErrorsOf("physics.min-speed"), e => e.PieceIndex == 10 && e.Message.Contains("459.8", StringComparison.Ordinal));
    }

    /// <summary>60 s untyped tracks get them, entered fast enough (the tracks are valid). Rare in a single track, so searched with them weighed 500.</summary>
    [Fact]
    public void UntypedTrack_GetsPipesIntoLoops()
    {
        var prefabs = GeneratedTracks.Boost(FromRoad);
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(p => p.Prefab == FromRoad), prefabs: prefabs, seconds: 60, budget: 20);

        AssertValid(ValidateWithPhysics(spec, prefabs: prefabs));
    }

    /// <summary>The one from a platform, on a fullspeed type that weighs it: untyped tracks are seldom on a platform fast enough (1 in 40, even weighed 500).</summary>
    [Fact]
    public void TrackOnPlatforms_GetsPipesIntoLoopsFromThem()
    {
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(p => p.Prefab == FromPlatform), GeneratedTracks.Fullspeed.With((FromPlatform, 500)));

        AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));
    }
}
