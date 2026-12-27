using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.AreaTestData;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Turnarounds on an area (task 10.10, decisions 169–172).</summary>
public class TurnaroundTests
{
    /// <summary>The layout of <paramref name="path"/> on a 1-wide band.</summary>
    private static AreaLayout Lay(params AreaStep[] path) => AreaTestData.Lay(1, path);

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
            Placed(layout, "circuit-quarter-pipe"));
        Assert.Equal([.. Enumerable.Range(3, 7).Select(z => (-1, 5, z, Direction.West)), (-1, 5, 10, Direction.South), (0, 5, 10, Direction.South), (1, 5, 10, Direction.South)],
            Placed(layout, "platform-loop-end"));
        Assert.Equal([(1, 0, 7, Direction.South)], Placed(layout, "platform-checkpoint"));
        Assert.Equal([(0, 1, 7, Direction.South), (0, 1, 8, Direction.North)], Placed(layout, "platform-wall-pub-h2"));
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

        Assert.Equal([.. Enumerable.Range(6, 7).Select(z => (-2, 0, z, Direction.West)), (-1, 0, 13, Direction.South)], Placed(layout, "circuit-quarter-pipe"));
        Assert.Contains((-2, 5, 13, Direction.South), Placed(layout, "platform-loop-end"));
        Assert.Equal([(-1, 0, 12, Direction.South)], Placed(layout, "platform-checkpoint"));
        Assert.Empty(Placed(layout, "platform-wall-pub-h2"));
        Assert.DoesNotContain(layout.Floor, c => (c.X, c.Z) == (0, 13));
    }

    /// <summary>Left-sided 2-wide turnarounds (the row on the car's left) carry the left arrow (decision 171).</summary>
    [Fact]
    public void Signs_PointToTheRowsSide()
    {
        var layout = Lay(new(AreaTurn.Straight, 10), Around(AreaTurn.Right, 8), new(AreaTurn.Straight, 5));
        Assert.Equal([(-1, 0, 10, Direction.South), (0, 0, 10, Direction.South), .. Enumerable.Range(2, 8).Select(z => (1, 0, z, Direction.East))],
            Placed(layout, "circuit-quarter-pipe"));
        Assert.All(layout.Variant.Blocks.Where(b => b.Skin is not null), b => Assert.Equal(@"Skins\Any\Advertisement\SignLeft.bik", b.Skin));
    }

    [Fact]
    public void BadTurnarounds_AreRefused()
    {
        Assert.Contains("1 or 2 lanes", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8, 3), new(AreaTurn.Straight, 5)));
        Assert.Contains("at least 5", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 4), new(AreaTurn.Straight, 5)));
        Assert.Contains("before it", Error(1, new(AreaTurn.Straight, 7), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 5)));
        Assert.Contains("after it", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 2)));
        Assert.Contains("after it", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8, 1), new(AreaTurn.Straight, 7)));
        Assert.Contains("size", Error(1, new(AreaTurn.Straight, 10), new(AreaTurn.Left, 2, Turnaround: 8), new(AreaTurn.Straight, 5)));
        Assert.Contains("1 cell wide", Error(2, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8), new(AreaTurn.Straight, 5)));
    }

    /// <summary>
    /// A ramp with an ordinary checkpoint (issue #25, decision 208): the small ramp in the checkpoint's own cell, facing the catch (its
    /// lip away from it), the rest of the turnaround as without it, at either catch width.
    /// </summary>
    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 10)]
    public void Ramp_StandsInTheCheckpointsCell(int catchWidth, int z)
    {
        AreaStep[] Path(bool? ramp) => [new(AreaTurn.Straight, 13), Around(AreaTurn.Right, 7, catchWidth) with { Ramp = ramp }, new(AreaTurn.Straight, 8)];
        var layout = Lay(Path(true));

        Assert.Equal([(-1, 0, z, Direction.South)], Placed(layout, "platform-checkpoint"));
        Assert.Equal([(-1, 0, z, Direction.North)], Placed(layout, "circuit-ramp-small-1x1"));
        var plain = Lay(Path(null));
        Assert.Equal(plain.Shape.Cells, layout.Shape.Cells);
        Assert.Equal(plain.Variant.Blocks.Count + 1, layout.Variant.Blocks.Count);
        Assert.Equal(plain.Variant.LineWalls, layout.Variant.LineWalls);
    }

    /// <summary>
    /// A ring checkpoint (issue #25, decision 208): the ring in the lane back in place of the floor, a level below it, the higher
    /// small ramp one cell nearer the catch (at a 1-wide catch's foot); no floor at either; its own physics, the ring the gate.
    /// </summary>
    [Theory]
    [InlineData(1, 11)]
    [InlineData(2, 10)]
    public void Ring_StandsInAHoleAfterTheRamp(int catchWidth, int z)
    {
        var layout = Lay(new(AreaTurn.Straight, 13), Around(AreaTurn.Right, 7, catchWidth, "checkpoint-ring") with { Ramp = true }, new(AreaTurn.Straight, 8));

        Assert.Equal([(-1, -1, z, Direction.South)], Placed(layout, "checkpoint-ring"));
        Assert.Equal([(-1, 0, z + 1, Direction.North)], Placed(layout, "circuit-ramp-small-1x05"));
        Assert.DoesNotContain(layout.Variant.Blocks, b => b.Block.Id == "circuit-base" && b.X == -1 && (b.Z == z || b.Z == z + 1));
        Assert.All(Enumerable.Range(-1, 4), y => Assert.Contains(new GridCell(-1, y, z), layout.Shape.Cells));
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        Assert.Contains(layout.Variant.LineWalls!, w => w.Block == "circuit-quarter-pipe" + BlockPhysics.TurnaroundRingSuffix);
        Assert.Equal("checkpoint-ring", Assert.Single(layout.Variant.LineGates!).Block);
    }

    [Fact]
    public void BadRamps_AreRefused()
    {
        Assert.Contains("ramp", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8) with { Ramp = true }, new(AreaTurn.Straight, 4)));
        Assert.Contains("not a checkpoint", Error(1, new(AreaTurn.Straight, 10), Around(AreaTurn.Left, 8, gate: "checkpoint-ring"), new(AreaTurn.Straight, 5)));
    }

    /// <summary>
    /// The ramp demo (issue #25): a ring turnaround and one with the ramp in the checkpoint, valid; on the ground the ring has no room
    /// below the floor; without its turbos the car is too slow for the ring's turnaround (500 km/h × 1.1).
    /// </summary>
    [Fact]
    public void RampDemo_IsValid()
    {
        var spec = ReadSpec("turnaround-ramp-demo.spec.json");
        Assert.Equal(SpecJson.WriteString(spec), SpecJson.WriteString(SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(SpecJson.WriteString(spec)))));
        AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        var ring = Assert.Single(blocks, b => b.Name == "StadiumCheckpointRingV");
        Assert.DoesNotContain(blocks, b => b.Name == "StadiumCircuitBase" && (b.X, b.Z) == (ring.X, ring.Z));
        var ramp = Assert.Single(blocks, b => b.Name == "StadiumCircuitRampSmall1x1");
        Assert.Contains(blocks, b => b.Name == "StadiumPlatformCheckpoint" && (b.X, b.Y, b.Z) == (ramp.X, ramp.Y, ramp.Z));

        Assert.Contains(ValidateWithPhysics(spec.WithoutTurbos(), prefabs: Prefabs).Errors, e => e.CheckId == "physics.min-speed" && e.Message.Contains("550"));
        var low = spec with { Pieces = [.. spec.Pieces.Select(p => p with { Y = p.Y - 1 })] };
        Assert.False(ValidateWithPhysics(low, prefabs: Prefabs).Valid);
    }

    /// <summary>Fullspeed drops some turnarounds onto a ramp (issue #25), its lane back long enough to land on. Rare, so the pipe is weighed up and other stunts left out (4 of seeds 0–29).</summary>
    [Fact]
    public void Fullspeed_LaysRamps()
    {
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(p => p.Path?.Any(s => s.Ramp == true) == true), GeneratedTracks.Fullspeed.With(("circuit-quarter-pipe", 10000),
            ("circuit-border-slope-straight-top", 0), ("platform-loop-end", 0), ("platform-quarter-pipe", 0)), budget: 80);
        AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));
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
        Assert.Contains("ramp goes with a turnaround", Bad("""{"straight": 1, "ramp": true}"""));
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
        var result = ValidateWithPhysics(spec, prefabs: Prefabs);
        AssertValid(result);
        Assert.Equal(turnarounds, spec.Pieces.SelectMany(p => p.Path ?? []).Count(s => s.Turnaround is not null));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        Assert.True(blocks.Count(b => b.Name == "StadiumPlatformCheckpoint") >= turnarounds);
        Assert.Contains(blocks, b => b.Name == "StadiumPlatformLoopEnd");
    }

    [Fact]
    public void TooSlow_IsRefused()
    {
        var spec = ReadSpec("turnaround-demo.spec.json");
        var slow = spec.WithoutTurbos();
        var result = ValidateWithPhysics(slow, prefabs: Prefabs);
        Assert.Contains(result.Errors, e => e.CheckId == "physics.min-speed" && e.Message.Contains("440"));
    }
}
