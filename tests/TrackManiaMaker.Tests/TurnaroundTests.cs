using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Turnarounds on an area (task 10.10, decisions 169–172).</summary>
public class TurnaroundTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    private static AreaLayout Lay(params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, 1, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static string? Error(params AreaStep[] path) => AreaLayouts.Lay(Platform, 1, path).Error;

    private static List<(int X, int Y, int Z, Direction Direction)> Blocks(AreaLayout layout, string id) =>
        [.. layout.Variant.Blocks.Where(b => b.Block.Id == id).Select(b => (b.X, b.Y, b.Z, b.Direction)).Order()];

    private static AreaStep Around(AreaTurn turn, int row, int? catchWidth = null, string? gate = "platform-checkpoint") =>
        new(turn, AreaLayouts.TurnaroundSize, Checkpoint: gate, Turnaround: row, Catch: catchWidth);

    /// <summary>
    /// A 2-wide catch, coming back on the left: driving North (+Z) in lane x = 0 for 10 cells, the row of 8 pipes beside it on the
    /// right (x = −1, z = 2–9, facing the lane, the far one bare, the others with a loop end on top), the catch across both lanes
    /// in row z = 10 facing back, a lone loop end in the corner (x = −1) facing as the catch. The checkpoint in the lane back
    /// (x = 1) 3 cells back from the catch, the signs (arrows right: the row's side) back to back on the lane in beside it and
    /// one cell nearer the catch (decisions 170–172). The strip beside the lane in past the lane back's end stays open.
    /// </summary>
    [Fact]
    public void TwoWideCatch_LaysTheUsersBuild()
    {
        var layout = Lay(new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 5));

        Assert.Equal([.. Enumerable.Range(2, 8).Select(z => (-1, 0, z, Direction.West)), (0, 0, 10, Direction.South), (1, 0, 10, Direction.South)],
            Blocks(layout, "circuit-quarter-pipe"));
        Assert.Equal([.. Enumerable.Range(3, 7).Select(z => (-1, 5, z, Direction.West)), (-1, 5, 10, Direction.South), (0, 5, 10, Direction.South), (1, 5, 10, Direction.South)],
            Blocks(layout, "platform-loop-end"));
        Assert.Equal([(1, 0, 7, Direction.South)], Blocks(layout, "platform-checkpoint"));
        Assert.Equal([(0, 1, 7, Direction.South), (0, 1, 8, Direction.North)], Blocks(layout, "platform-wall-pub-h2"));
        Assert.All(layout.Variant.Blocks.Where(b => b.Skin is not null), b => Assert.Equal(@"Skins\Any\Advertisement\SignRight.bik", b.Skin));
        Assert.Equal(2, layout.Variant.Blocks.Count(b => b.Skin is not null));
        // The lanes touch (no border between); past the lane back's end the cells beside the lane in stay open.
        var floor = layout.Floor.Select(c => (c.X, c.Z)).ToHashSet();
        Assert.Contains((0, 9), floor);
        Assert.Contains((1, 9), floor);
        Assert.Contains((1, 5), floor);
        Assert.DoesNotContain(layout.Ring, c => c.X == 1 && c.Z < 5);
        Assert.Contains(layout.Ring, c => (c.X, c.Z) == (2, 7));
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        // The exit: the lane back, heading South.
        Assert.Contains(layout.Shape.Connectors, c => c.Flow == ConnectorFlow.Out && (c.Cell.X, c.Cell.Z, c.Side) == (1, 5, Direction.South));
        // The car rides it with the quarter pipe's turnaround physics, then passes the checkpoint.
        Assert.Contains(layout.Variant.LineWalls!, w => w.Block == "circuit-quarter-pipe" + BlockPhysics.TurnaroundSuffix);
        Assert.Single(layout.Variant.LineGates!);
    }

    /// <summary>
    /// A 1-wide catch, coming back on the right (decision 170): the car comes in on the outer lane (x = 0) and back on the lane
    /// beside the row (x = −1); the row (x = −2) stands beside the lane back, the catch across it only, the checkpoint at its
    /// foot; no signs. The mirror image of a 2-wide one to the left (the row on the car's right going in either way).
    /// </summary>
    [Fact]
    public void OneWideCatch_RowBesideTheLaneBack()
    {
        var layout = Lay(new(AreaTurn.Straight, 13), Around(AreaTurn.Right, 7, 1), new(AreaTurn.Straight, 8));

        Assert.Equal([.. Enumerable.Range(6, 7).Select(z => (-2, 0, z, Direction.West)), (-1, 0, 13, Direction.South)], Blocks(layout, "circuit-quarter-pipe"));
        Assert.Contains((-2, 5, 13, Direction.South), Blocks(layout, "platform-loop-end"));
        Assert.Equal([(-1, 0, 12, Direction.South)], Blocks(layout, "platform-checkpoint"));
        Assert.Empty(Blocks(layout, "platform-wall-pub-h2"));
        Assert.DoesNotContain(layout.Floor, c => (c.X, c.Z) == (0, 13));
    }

    /// <summary>Left-sided 2-wide turnarounds (the row on the car's left) carry the left arrow (decision 171).</summary>
    [Fact]
    public void Signs_PointToTheRowsSide()
    {
        var layout = Lay(new(AreaTurn.Straight, 10), Around(AreaTurn.Right, 8), new(AreaTurn.Straight, 5));
        Assert.Equal([(-1, 0, 10, Direction.South), (0, 0, 10, Direction.South), .. Enumerable.Range(2, 8).Select(z => (1, 0, z, Direction.East))],
            Blocks(layout, "circuit-quarter-pipe"));
        Assert.All(layout.Variant.Blocks.Where(b => b.Skin is not null), b => Assert.Equal(@"Skins\Any\Advertisement\SignLeft.bik", b.Skin));
    }

    [Fact]
    public void BadTurnarounds_AreRefused()
    {
        Assert.Contains("1 or 2 lanes", Error(new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8, 3), new(AreaTurn.Straight, 5)));
        Assert.Contains("at least 5", Error(new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 4), new(AreaTurn.Straight, 5)));
        Assert.Contains("before it", Error(new(AreaTurn.Straight, 7), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 5)));
        Assert.Contains("after it", Error(new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 2)));
        Assert.Contains("after it", Error(new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8, 1), new(AreaTurn.Straight, 7)));
        Assert.Contains("size", Error(new(AreaTurn.Straight, 10), new(AreaTurn.Left, 2, Turnaround: 8), new(AreaTurn.Straight, 5)));
        Assert.Contains("1 cell wide", AreaLayouts.Lay(Platform, 2, [new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 5)]).Error);
    }

    /// <summary>The spec fields: read and written, refused where they don't belong.</summary>
    [Fact]
    public void Spec_ReadsAndWritesTurnarounds()
    {
        var spec = ReadSpec("turnaround-demo.spec.json");
        Assert.Equal(SpecJson.WriteString(spec), SpecJson.WriteString(SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(SpecJson.WriteString(spec)))));
        var steps = spec.Pieces.SelectMany(p => p.Path ?? []).Where(s => s.Turnaround is not null).ToList();
        Assert.Equal([(8, null, "platform-checkpoint"), (8, 1, "platform-checkpoint")], steps.Select(s => (s.Turnaround!.Value, s.Catch, s.Checkpoint)));

        string Bad(string step) => Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(
            $$"""{"formatVersion": 1, "name": "x", "environment": "Stadium", "pieces": [{"area": "platform-area", "x": 0, "y": 1, "z": 0, "direction": "North", "width": 1, "path": [{{step}}]}]}"""))).Message;
        Assert.Contains("catch goes with a turnaround", Bad("""{"left": 1, "catch": 1}"""));
        Assert.Contains("plain turn", Bad("""{"straight": 1, "turnaround": 8}"""));
        Assert.Contains("plain turn", Bad("""{"left": 1, "turnaround": 8, "wall": 4}"""));
    }

    [Fact]
    public void Physics_AreTheMeasuredOnes()
    {
        var turnaround = PhysicsTestData.Table.Blocks["circuit-quarter-pipe" + BlockPhysics.TurnaroundSuffix];
        Assert.Equal(400, turnaround.MinEntrySpeed!.Value);
        Assert.Equal(0.94, turnaround.WallExit!.Value);
        Assert.Equal(606, turnaround.WallPath!.Value);
        Assert.Equal("circuit-quarter-pipe", BlockPhysics.BlockOf("circuit-quarter-pipe" + BlockPhysics.TurnaroundSuffix));
    }

    /// <summary>
    /// The demos (the row on the car's right, and mirrored on its left; each a 2-wide and a 1-wide catch) are valid and build their
    /// turnarounds; without the turbos the car is too slow for the first one. (The generated demo is refused since decision 183: its
    /// jump lands right before a road loop.)
    /// </summary>
    [Theory]
    [InlineData("turnaround-demo.spec.json", 2)]
    [InlineData("turnaround-left-demo.spec.json", 2)]
    public void Demos_AreValid(string name, int turnarounds)
    {
        var spec = ReadSpec(name);
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Equal(turnarounds, spec.Pieces.SelectMany(p => p.Path ?? []).Count(s => s.Turnaround is not null));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.True(blocks.Count(b => b.Name == "StadiumPlatformCheckpoint") >= turnarounds);
        Assert.Contains(blocks, b => b.Name == "StadiumPlatformLoopEnd");
    }

    [Fact]
    public void TooSlow_IsRefused()
    {
        var spec = ReadSpec("turnaround-demo.spec.json");
        var slow = spec with { Pieces = [.. spec.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s with { Floor = null })] })] };
        var result = TrackValidator.Validate(slow, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.Contains(result.Errors, e => e.CheckId == "physics.min-speed" && e.Message.Contains("440"));
    }
}
