using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>A pipe row into a road loop (issue #68, decision 227): up a row of quarter pipes, over into a road loop half across its end.</summary>
public class PipeRowIntoLoopTests
{
    private const string FromRoad = "pipe-row-into-loop", FromPlatform = "pipe-row-into-loop-from-platform";

    private static PrefabVariant Variant(string id, string side) =>
        Prefabs.Find(id)!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side }).Variant!;

    /// <summary>The variant's blocks (game name, cell, direction) driven towards <paramref name="direction"/>, moved so its loop half stands at (x, y, z).</summary>
    private static HashSet<(string, int, int, int, Direction)> At(string id, string side, Direction direction, int x, int y, int z)
    {
        var piece = new SpecPiece { Prefab = id, X = 0, Y = 0, Z = 0, Direction = direction, Params = new Dictionary<string, ParamValue> { ["side"] = side } };
        var placed = PrefabExpansion.Expand(0, piece, Variant(id, side)).ToList();
        var half = placed.Single(b => b.Block.GameName.StartsWith("StadiumLoop", StringComparison.Ordinal));
        return [.. placed.Select(b => (b.Block.GameName, b.X - half.X + x, b.Y - half.Y + y, b.Z - half.Z + z, b.Direction))];
    }

    /// <summary>Block for block as Standortfaktor builds it (driven South, back on the left): 7 pipes, loop ends on the far 5 and one past them.</summary>
    [Fact]
    public void FromARoad_IsBuiltAsStandortfaktor() =>
        Assert.Equal<(string, int, int, int, Direction)>(Standortfaktor, At(FromRoad, "left", Direction.South, 19, 13, 3));

    /// <summary>The row, loop ends and half block for block as нσяızση builds them (driven East), on 4 cells of plain floor.</summary>
    [Fact]
    public void FromAPlatform_HasTheRowOfNorizon()
    {
        var blocks = At(FromPlatform, "left", Direction.East, 3, 12, 12);

        Assert.Equal(4, blocks.Count(b => b.Item1 == "StadiumCircuitBase"));
        Assert.Equal<(string, int, int, int, Direction)>(Norizon, blocks.Where(b => b.Item1 != "StadiumCircuitBase").ToHashSet());
    }

    /// <summary>The build's blocks, read from the map.</summary>
    private static readonly HashSet<(string, int, int, int, Direction)> Standortfaktor =
    [
        ("StadiumLoopRight", 19, 13, 3, Direction.South),
        ("StadiumPlatformLoopStart", 22, 16, 10, Direction.East),
        ("StadiumPlatformLoopStart", 22, 16, 9, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 8, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 7, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 9, Direction.East),
        ("StadiumPlatformLoopStart", 22, 16, 11, Direction.East),
        ("StadiumPlatformLoopStart", 22, 16, 12, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 10, Direction.East),
        ("StadiumPlatformToRoad2Mirror", 21, 16, 11, Direction.South),
        ("StadiumPlatformLoopStart", 22, 16, 8, Direction.East),
        ("StadiumPlatformLoopStart", 22, 16, 7, Direction.East),
        ("StadiumPlatformLoopStart", 22, 16, 6, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 6, Direction.East),
        ("StadiumPlatformLoopEnd", 22, 20, 5, Direction.East),
    ];

    /// <summary>The build's blocks, read from the map.</summary>
    private static readonly HashSet<(string, int, int, int, Direction)> Norizon =
    [
        ("StadiumLoopRight", 3, 12, 12, Direction.East),
        ("StadiumCircuitLoopStart", 12, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 13, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 11, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 10, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 9, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 8, 14, 11, Direction.North),
        ("StadiumCircuitLoopStart", 7, 14, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 9, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 10, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 11, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 12, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 8, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 7, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 6, 19, 11, Direction.North),
        ("StadiumPlatformLoopEnd", 5, 19, 11, Direction.North),
    ];

    public static TheoryData<string, string> Every => new() { { FromRoad, "left" }, { FromRoad, "right" }, { FromPlatform, "left" }, { FromPlatform, "right" } };

    /// <summary>
    /// Either side: the loop ends' top 11 levels over the loop half's road, no two blocks in one cell, the exit beside the way in,
    /// heading back two lanes to the side and 3 levels down (a platform's floor lies a level below its road), the line from the
    /// entry's edge to the exit's inside the shape, its last part the ride on the loop half's <c>pipeRow</c> physics.
    /// </summary>
    [Theory]
    [MemberData(nameof(Every))]
    public void EverySide_FitsTheLoopHalf(string id, string side)
    {
        var v = Variant(id, side);
        var half = v.Blocks[v.ConnectorBlocks[1]];
        var tops = v.Blocks.Where(b => b.Block.Id == "platform-loop-end").ToList();
        Assert.All(tops, top => Assert.Equal(half.Y + RoadPipeLoops.LoopTop - 1, top.Cells.Max(c => c.Y)));
        var cells = v.Blocks.SelectMany(b => b.Cells).ToList();
        Assert.Equal(cells.Count, cells.Distinct().Count());

        var (entry, exit) = (v.Shape.Connectors[0], v.Shape.Connectors[1]);
        Assert.Equal((Direction.South, Direction.South), (entry.Side, exit.Side));
        Assert.Equal(side == "left" ? 2 : -2, exit.Cell.X - entry.Cell.X);
        Assert.Equal(id == FromPlatform ? -2 : -3, exit.Cell.Y - entry.Cell.Y);

        var line = v.Line!;
        Assert.Equal((entry.Cell.X + 0.5, (double)entry.Cell.Z), line[0]);
        Assert.Equal(exit.Cell.X + 0.5, line[^1].X, 9);
        Assert.Equal(exit.Cell.Z, line[^1].Z, 9);
        var columns = v.Shape.Cells.Select(c => (c.X, c.Z)).ToHashSet();
        Assert.All(line.Skip(1).SkipLast(1), p => Assert.Contains(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), columns));
        var (from, to, physics) = Assert.Single(v.LineWalls!);
        Assert.Equal((line.Count - 1, half.Block.Id + BlockPhysics.PipeRowSuffix), (to, physics));
        Assert.Equal(exit.Cell.Z - 8, line[from].Z, 9);
    }

    /// <summary>
    /// The demo (from a road, back on the left; from a platform, back on the right) is valid: the car doesn't brake for the rows
    /// and rides each as the replays (432 m, 0.96 of its speed kept).
    /// </summary>
    [Fact]
    public void Demo_IsValid_AndRidesAsTheReplays()
    {
        var spec = ReadSpec("pipe-row-into-loop-demo.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        AssertValid(result);
        var pieces = result.Profile!.Pieces;
        var rows = Enumerable.Range(0, spec.Pieces.Count).Where(i => spec.Pieces[i].Prefab is not null).ToList();
        Assert.Equal([FromRoad, FromPlatform], rows.Select(i => spec.Pieces[i].Prefab));
        foreach (var (i, metres) in rows.Zip([432, 432 + 32]))
        {
            Assert.True(pieces[i].EntryKmh >= pieces[i - 1].ExitKmh - 1, $"braked before row {i}");
            Assert.InRange(pieces[i].Metres, metres - 3, metres + 3);
            Assert.InRange(pieces[i].ExitKmh / pieces[i].EntryKmh, 0.95, 0.98);
        }
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name is "StadiumLoopLeft" or "StadiumLoopRight"));
    }

    /// <summary>Without its turbos the car doesn't reach the first row's entry speed (418 km/h × 1.1).</summary>
    [Fact]
    public void TooSlow_IsAPhysicsError()
    {
        var spec = ReadSpec("pipe-row-into-loop-demo.spec.json");
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        Assert.Contains(result.ErrorsOf("physics.min-speed"), e => e.PieceIndex == 10 && e.Message.Contains("459.8", StringComparison.Ordinal));
    }

    /// <summary>
    /// The generator lays them, entered fast enough (the tracks are valid). Untyped tracks are rarely that fast, so searched in a
    /// test-only fullspeed type that weighs them.
    /// </summary>
    [Theory]
    [InlineData(FromRoad)]
    [InlineData(FromPlatform)]
    public void GeneratedTrack_GetsPipeRowsIntoLoops(string prefab)
    {
        // (the 432 m on the road-level row break fullspeed's platform share, so it goes; a fast run-up: ~5 and 8 in 10 seeds)
        var type = prefab == FromPlatform
            ? GeneratedTracks.Fullspeed.With((prefab, 1000))
            : GeneratedTracks.Fullspeed.With((prefab, 10000), ("road-turbo", 5000)) with { MinShare = null };
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(p => p.Prefab == prefab), type);

        AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));
    }
}
