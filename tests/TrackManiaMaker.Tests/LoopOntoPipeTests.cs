using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>A road loop onto a pipe (issue #26, decision 210): up a road loop half, down a quarter pipe of a row behind its open top.</summary>
public class LoopOntoPipeTests
{
    private const string ToRoad = "loop-onto-pipe", ToPlatform = "loop-onto-pipe-to-platform";

    private static PrefabVariant Variant(string id, string side, int climb) =>
        Prefabs.Find(id)!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side, ["climb"] = climb }).Variant!;

    /// <summary>The variant's blocks (game name, cell, direction), driven North, moved so its loop half stands at (x, y, z).</summary>
    private static HashSet<(string, int, int, int, Direction)> At(string id, string side, int climb, int x, int y, int z)
    {
        var blocks = Variant(id, side, climb).Blocks;
        var half = blocks.Single(b => b.Block.GameName.StartsWith("StadiumLoop", StringComparison.Ordinal));
        return [.. blocks.Select(b => (b.Block.GameName, b.X - half.X + x, b.Y - half.Y + y, b.Z - half.Z + z, b.Direction))];
    }

    /// <summary>Block for block as "qanturah" builds it onto a road, 3 levels up on the right: the road-to-pipe piece only in the outer lane.</summary>
    [Fact]
    public void OntoARoad_IsBuiltAsQanturah()
    {
        Assert.Equal<(string, int, int, int, Direction)>(
            [
                ("StadiumLoopRight", 19, 5, 26, Direction.North),
                ("StadiumPlatformLoopStart", 19, 8, 25, Direction.North),
                ("StadiumPlatformLoopEnd", 19, 12, 25, Direction.North),
                ("StadiumPlatformLoopStart", 18, 8, 25, Direction.North),
                ("StadiumPlatformLoopEnd", 18, 12, 25, Direction.North),
                ("StadiumPlatformToRoad", 18, 8, 26, Direction.North),
            ],
            At(ToRoad, "right", 3, 19, 5, 26));
    }

    /// <summary>Block for block as "Deep #1" builds it onto a platform (its floor pieces all turned North here), 3 levels up on the right.</summary>
    [Fact]
    public void OntoAPlatform_IsBuiltAsDeep1()
    {
        Assert.Equal<(string, int, int, int, Direction)>(
            [
                ("StadiumLoopRight", 24, 1, 12, Direction.North),
                ("StadiumCircuitLoopStart", 24, 3, 11, Direction.North),
                ("StadiumPlatformLoopEnd", 24, 8, 11, Direction.North),
                ("StadiumCircuitLoopStart", 23, 3, 11, Direction.North),
                ("StadiumPlatformLoopEnd", 23, 8, 11, Direction.North),
                ("StadiumCircuitBase", 24, 3, 12, Direction.North),
                ("StadiumCircuitBase", 23, 3, 12, Direction.North),
            ],
            At(ToPlatform, "right", 3, 24, 1, 12));
    }

    public static TheoryData<string, string> Every => new() { { ToRoad, "left" }, { ToRoad, "right" }, { ToPlatform, "left" }, { ToPlatform, "right" } };

    /// <summary>
    /// At every climb: the loop ends' top 11 levels over the loop half's road, no two blocks in one cell, the exit three lanes to
    /// the side, the line from the entry's edge to the exit's inside the shape, all of it the ride on the loop half's
    /// <c>ontoPipe</c> physics.
    /// </summary>
    [Theory]
    [MemberData(nameof(Every))]
    public void EveryClimb_FitsTheLoopHalf(string id, string side)
    {
        for (var climb = 1; climb <= 3; climb++)
        {
            var v = Variant(id, side, climb);
            var half = v.Blocks[v.ConnectorBlocks[0]];
            var tops = v.Blocks.Where(b => b.Block.Id == "platform-loop-end").ToList();
            Assert.Equal(2, tops.Count);
            Assert.All(tops, top => Assert.Equal(half.Y + RoadPipeLoops.LoopTop - 1, top.Cells.Max(c => c.Y)));
            var cells = v.Blocks.SelectMany(b => b.Cells).ToList();
            Assert.Equal(cells.Count, cells.Distinct().Count());

            var (entry, exit) = (v.Shape.Connectors[0], v.Shape.Connectors[1]);
            Assert.Equal((Direction.South, Direction.North), (entry.Side, exit.Side));
            Assert.Equal((side == "left" ? 3 : -3, entry.Cell.Z), (exit.Cell.X - entry.Cell.X, exit.Cell.Z));
            Assert.Equal(climb - (id == ToPlatform ? 1 : 0), exit.Cell.Y - entry.Cell.Y);

            var line = v.Line!;
            Assert.Equal(entry.Cell.X + 0.5, line[0].X, 9);
            Assert.Equal(entry.Cell.Z, line[0].Z, 9);
            Assert.Equal(exit.Cell.X + 0.5, line[^1].X, 9);
            Assert.Equal(exit.Cell.Z + 1, line[^1].Z, 9);
            var columns = v.Shape.Cells.Select(c => (c.X, c.Z)).ToHashSet();
            Assert.All(line.Skip(1).SkipLast(1), p => Assert.Contains(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), columns));
            Assert.Equal((0, line.Count - 1, half.Block.Id + BlockPhysics.OntoPipeSuffix), Assert.Single(v.LineWalls!));
        }
    }

    /// <summary>
    /// The demo (onto a road out left 3 levels up, out right 1 up, onto a platform out left 3 up) is valid: the car doesn't brake
    /// for its loops and rides each as the replays (282 m, 0.85 of its speed kept).
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndRidesAsTheReplays()
    {
        var spec = ReadSpec("loop-onto-pipe-demo.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        AssertValid(result);
        var pieces = result.Profile!.Pieces;
        var loops = Enumerable.Range(0, spec.Pieces.Count).Where(i => spec.Pieces[i].Prefab is not null).ToList();
        Assert.Equal([ToRoad, ToRoad, ToPlatform], loops.Select(i => spec.Pieces[i].Prefab));
        foreach (var i in loops)
        {
            Assert.True(pieces[i].EntryKmh >= pieces[i - 1].ExitKmh - 1, $"braked before loop {i}");
            Assert.InRange(pieces[i].Metres, 279, 285);
            Assert.InRange(pieces[i].ExitKmh / pieces[i].EntryKmh, 0.84, 0.86);
        }
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(3, blocks.Count(b => b.Name is "StadiumLoopLeft" or "StadiumLoopRight"));
    }

    /// <summary>Without its turbos the car doesn't reach the first loop's measured entry speed (425 km/h × 1.1).</summary>
    [Fact]
    public void TooSlow_IsAPhysicsError()
    {
        var spec = ReadSpec("loop-onto-pipe-demo.spec.json");
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        Assert.Contains(result.ErrorsOf("physics.min-speed"), e => e.PieceIndex == 10 && e.Message.Contains("467.5", StringComparison.Ordinal));
    }

    /// <summary>
    /// The generator lays them, entered fast enough (the tracks are valid). Untyped tracks are rarely that fast, so searched in a
    /// test-only fullspeed type that weighs them.
    /// </summary>
    [Theory]
    [InlineData(ToRoad)]
    [InlineData(ToPlatform)]
    public void GeneratedTrack_GetsLoopsOntoPipes(string prefab)
    {
        // (a launch off a platform takes most of the road before it, decision 212: a fast run-up makes them common, 5-7 in 10 seeds)
        var type = GeneratedTracks.Fullspeed.With((prefab, 40000), ("road-turbo", 10000));
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(p => p.Prefab == prefab), type, budget: 20);

        AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));
    }
}
