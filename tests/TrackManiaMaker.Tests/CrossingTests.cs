using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Issue #41 (decision 225): the track crosses itself on one level, or over a bridge block.</summary>
public class CrossingTests
{
    /// <summary>Blocks and areas driven one after the other from (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) North; "left:road-corner" says which way a curve turns.</summary>
    private static TrackSpec Drive(int x, int y, int z, params object[] parts)
    {
        var pieces = new List<SpecPiece>();
        var (at, heading) = (new GridCell(x, y, z), Direction.North);
        foreach (var part in parts)
        {
            var (turn, id) = part is string s ? s.Split(':') is [var t, var b] ? (t, b) : ("straight", s) : ("", "");
            var block = part is AreaStep[] path ? AreaTestData.Lay(3, path).Shape : Stadium.Find(id)!;
            var (direction, entry, exit) = (from d in block.Directions
                                            let p = Placement.Place(block, 0, 0, 0, d)
                                            from i in block.Role == BlockRole.Start ? new WorldConnector?[] { null } : (IEnumerable<WorldConnector?>)p.Connectors.Where(c => c.CanEnter && c.Side == Placement.Opposite(heading))
                                            from o in block.Role == BlockRole.Finish ? new WorldConnector?[] { null } : (IEnumerable<WorldConnector?>)TrackPath.Exits(p, i)
                                            where part is AreaStep[] ? i!.Index == 0 : i is null ? o!.Side == heading : o is null || TrackPath.TurnOf(i, o) == turn
                                            select (d, i, o)).First();
            var from = entry?.Cell ?? new GridCell(0, 0, 0);
            var to = new GridCell(at.X - from.X, at.Y - from.Y, at.Z - from.Z);
            pieces.Add(part is AreaStep[] steps
                ? new SpecPiece { Area = "platform-area", Width = 3, Path = steps, X = to.X, Y = to.Y, Z = to.Z, Direction = direction }
                : Piece(id, to.X, to.Y, to.Z, direction));
            if (exit is null)
                break;
            var last = exit.Target;
            (at, heading) = (new GridCell(last.X + to.X, last.Y + to.Y, last.Z + to.Z), exit.Side);
        }
        return Spec(pieces);
    }

    private static TrackSpec RoadLoop(string between, string second = "road-crossing") => Drive(16, 1, 10, "road-start", "road-straight", "road-crossing", "road-straight",
        "right:road-corner", between, "right:road-corner", "road-straight", "right:road-corner", "road-straight", second, "road-straight", "road-finish");

    private static void AssertNoOverlap(ValidationResult result) => Assert.Empty(result.ErrorsOf("geometry.overlap"));

    [Fact]
    public void ACrossingDrivenBothWays_IsValid_AndBuiltOnce()
    {
        var spec = RoadLoop("road-checkpoint");

        AssertValid(Validate(spec), noWarnings: true);
        var crossing = Assert.Single(TrackBuilder.ToBlocks(spec, Stadium), b => (b.X, b.Y, b.Z) == (16, 1, 12));
        Assert.Equal(("StadiumRoadMain", 5, 0), (crossing.Name, crossing.Variant, crossing.SubVariant));
    }

    [Fact]
    public void ACrossingWithoutACheckpointBetween_IsAWarning()
    {
        var warning = Assert.Single(Validate(RoadLoop("road-straight")).Warnings);

        Assert.Equal(("track.crossing-shortcut", 10, 2), (warning.CheckId, warning.PieceIndex, (int)warning.Actual!["pieceIndex"]!));
    }

    [Fact]
    public void OtherBlocksInOneCell_StillOverlap()
    {
        Assert.Single(Validate(RoadLoop("road-checkpoint", "road-straight")).ErrorsOf("geometry.overlap"));
        // Round a block and over the crossing a second time the same way.
        var twice = Drive(16, 1, 10, "road-crossing", "road-straight", "right:road-corner", "road-checkpoint", "right:road-corner", "road-straight", "road-straight",
            "road-straight", "right:road-corner", "road-straight", "right:road-corner", "road-straight", "road-crossing");
        Assert.Equal(12, Assert.Single(Validate(twice).ErrorsOf("geometry.overlap")).PieceIndex);
    }

    [Fact]
    public void ABridgeDrivenOverAndUnder_NeedsNoCheckpoint_AndIsBuiltOnce()
    {
        var spec = Drive(16, 1, 10, "dirt-high-straight", "dirt-high-bridge-high", "dirt-high-straight", "right:dirt-high-corner", "dirt-to-dirt-high",
            "right:dirt-corner", "dirt-straight", "right:dirt-corner", "dirt-straight", "dirt-high-bridge-low", "dirt-straight");
        var result = Validate(spec);

        AssertNoOverlap(result);
        Assert.Equal((1, 9), Assert.Single(Shared(spec)));
        Assert.Empty(result.Warnings);
        Assert.Single(TrackBuilder.ToBlocks(spec, Stadium), b => b.Name == "StadiumRoadDirtToRoadDirtHighBridge");
    }

    [Theory]
    [InlineData("dirt-high-straight", "dirt-high-bridge-high")]
    [InlineData("dirt-straight", "dirt-high-bridge-low")]
    public void ABridgeWithOneRoadDriven_IsAWarning(string road, string bridge)
    {
        var warning = Assert.Single(Validate(Drive(16, 1, 10, road, bridge, road)).Warnings, w => w.CheckId == "track.half-bridge");

        Assert.Equal(1, warning.PieceIndex);
    }

    private static AreaStep Go(int cells) => new(AreaTurn.Straight, cells);
    private static AreaStep Left(int cells) => new(AreaTurn.Left, cells);

    /// <summary>A platform loop to the left that crosses its first straight, a checkpoint on the way; cells (16, 5, 5…) are the first straight's line.</summary>
    private static TrackSpec PlatformLoop(params AreaStep[] first) => Drive(16, 5, 5, first, new[] { Go(1), new(AreaTurn.Straight, 1, Checkpoint: "platform-checkpoint") },
        new[] { Left(5), Go(1), Left(5) }, new[] { Go(2), Left(5), Go(12) });

    [Fact]
    public void PlatformsCross_WithOneFloorAndCornersAtTheCrossing()
    {
        var spec = PlatformLoop(Go(12));
        var result = Validate(spec);

        AssertNoOverlap(result);
        Assert.Empty(result.Warnings);
        var blocks = TrackBuilder.ToBlocks(spec, Stadium);
        BuiltBlocks.AssertNoOverlap(blocks, Stadium);
        // Where the second line goes through the first one's (x = 16): floor all across, a border piece round each of the four corners.
        var layouts = spec.Pieces.Select(p => (Piece: p, Layout: AreaLayouts.Resolve(p, Stadium).Layout!)).ToList();
        var z = Placement.Place(layouts[^1].Layout.Shape, layouts[^1].Piece).Connectors[1].Cell.Z;
        string At(int x, int zz) => blocks.Single(b => BuiltBlocks.Cells(b, Stadium).Contains(new GridCell(x, 5, zz))).Name;
        for (var a = -1; a <= 1; a++)
            for (var b = -2; b <= 2; b++)
            {
                Assert.Equal("StadiumCircuitBase", At(16 + a, z + b));
                Assert.Equal("StadiumCircuitBase", At(16 + b, z + a));
            }
        foreach (var (dx, dz) in new[] { (-2, -2), (-2, 2), (2, -2), (2, 2) })
            Assert.Contains("Border", At(16 + dx, z + dz));
    }

    [Fact]
    public void PlatformsDontCross_WhereATurboLies_OrOneTurns()
    {
        var turbo = new AreaStep(AreaTurn.Straight, 12, Floor: "circuit-turbo");
        Assert.NotEmpty(Validate(PlatformLoop(turbo)).ErrorsOf("geometry.overlap"));
        // The first straight ends where the second line comes through: it would run into the turn.
        Assert.NotEmpty(Validate(Drive(16, 5, 5, new[] { Go(3), Left(5), Go(1), Left(5), Go(2), Left(5), Go(8) }[..1], new[] { Left(5), Go(1), Left(5) }, new[] { Left(5), Go(8) }))
            .ErrorsOf("geometry.overlap"));
    }

    /// <summary>The path is followed from both ends: both must agree where a layout's straights lie, whatever its turns.</summary>
    [Fact]
    public void StraightsOfALayout_LieAlongItsStraightSteps()
    {
        foreach (var turn in new[] { AreaTurn.Left, AreaTurn.Right })
            for (var width = 1; width <= 4; width++)
            {
                var layout = AreaTestData.Lay(width, Go(4), new(turn, 6), Go(5));
                var across = layout.Straights.Where(s => !s.NorthSouth).ToList();
                var along = layout.Straights.Where(s => s.NorthSouth).ToList();

                Assert.Equal((4 * (width + 2), 5 * (width + 2)), (along.Count, across.Count));
                var exit = layout.Shape.Connectors[1].Cell;
                Assert.Contains((exit, false), across);
                Assert.Contains((new GridCell(0, 0, 0), true), along);
            }
    }

    private static List<(int First, int Second)> Shared(TrackSpec spec)
    {
        var shapes = spec.Pieces.Select(p => Placement.Place(p.Block is not null ? Stadium.Find(p.Block)! : p.Area is not null ? AreaLayouts.Resolve(p, Stadium).Variant!.Shape
            : TestData.Prefabs.Find(p.Prefab!)!.Resolve(p.Params).Variant!.Shape, p)).ToList();
        var first = new Dictionary<GridCell, int>();
        return [.. shapes.SelectMany((s, i) => s.Cells.Where(c => !first.TryAdd(c, i)).Select(c => (first[c], i))).Distinct()];
    }

    private static TrackType Aiming(string type) => TestData.Types.Find(type)! with { Crossings = 100, Bridges = type == "dirt" ? 100 : 0 };

    [Theory]
    [InlineData("tech", "road-crossing")]
    [InlineData("dirt", "crossing")]
    [InlineData("dirt", "dirt-high-bridge")]
    public void GeneratedTracks_CrossThemselves_StraightOn(string type, string block)
    {
        bool Has(TrackSpec s) => Shared(s).Any(p => s.Pieces[p.First].Block?.Contains(block) == true);
        var spec = GeneratedTracks.Find(Has, Aiming(type), budget: 20);

        AssertValid(TrackValidator.Validate(spec, Stadium, TestData.Prefabs, PhysicsTestData.Table), noWarnings: true);
        var placed = spec.Pieces.Select(p => p.Block is null ? null : Placement.Place(Stadium.Find(p.Block)!, p)).ToList();
        foreach (var (i, j) in Shared(spec))
            foreach (var k in new[] { i, j })
            {
                // The piece before, this one and the one after lie on one line (the crossing is never turned off at).
                var ends = placed[k]!.Connectors.Select(c => c.Side).ToList();
                Assert.Contains(ends, s => placed[k - 1] is not { } b || b.Connectors.Any(c => c.Target == placed[k]!.Cells[0] && c.Side == Placement.Opposite(s)));
            }
    }

    /// <summary>A bridge is only laid where the track drives both its roads, and players meet at most one crossing they could turn off at.</summary>
    [Fact]
    public void GeneratedTracks_LayNoHalfBridge_AndCrossOnOneLevelOnce()
    {
        var specs = GeneratedTracks.First(8, TestData.Types.Find("dirt")!).Concat(GeneratedTracks.First(6, Aiming("dirt"))).Select(t => t.Spec).ToList();
        Assert.Contains(specs, s => s.Pieces.Any(p => p.Block?.Contains("dirt-high-bridge") == true));
        Assert.All(specs, spec =>
        {
            Assert.DoesNotContain(TrackValidator.Validate(spec, Stadium, TestData.Prefabs, PhysicsTestData.Table).Warnings, w => w.CheckId is "track.half-bridge" or "track.crossing-shortcut");
            Assert.True(Shared(spec).Count(p => !Crossings.IsBridge(Stadium.Find(spec.Pieces[p.First].Block!)!, Stadium.Find(spec.Pieces[p.Second].Block!)!)) <= 1);
        });
    }
}
