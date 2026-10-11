using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Gap loops on an area's straight: up (task 10.7b, decision 157) and driven down (task 10.7c, decision 158).</summary>
public class GapLoopTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, 1, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<(int X, int Y, int Z, Direction Direction)> Blocks(AreaLayout layout, string id) =>
        [.. layout.Variant.Blocks.Where(b => b.Block.Id == id).Select(b => (b.X, b.Y, b.Z, b.Direction)).Order()];

    private static AreaStep Gap(int? climb) => new(AreaTurn.Straight, AreaLayouts.LoopCells, Loop: AreaLoop.Gap, Climb: climb);

    /// <summary>
    /// The user's maps' build (decision 157), driving North (+Z) in lane x = 0, a gap loop climbing 6 in rows 2–3: the front
    /// pipe in row 3 facing back (South) at the entry floor, a 2-high wall on it, the gap road (a dead end facing back) at
    /// level 7, a level of air, a 2-high wall and the loop end at 11. Over the entry floor in row 2 the exit pipe (road-level)
    /// on its own dead-end road at 7, both facing on (North), its loop end at 11 too. The floor goes on at level 6 from row 4.
    /// </summary>
    [Fact]
    public void Gap_LaysTheUsersBuild()
    {
        var layout = Lay(new(AreaTurn.Straight, 2), Gap(6), new(AreaTurn.Straight, 3));

        Assert.Equal([(0, 0, 3, Direction.South)], Blocks(layout, "circuit-quarter-pipe"));
        Assert.Equal([(0, 5, 3, Direction.South), (0, 9, 3, Direction.South)], Blocks(layout, "platform-wall-h2"));
        Assert.Equal([(0, 7, 2, Direction.North), (0, 7, 3, Direction.South)], Blocks(layout, "road-dead-end"));
        Assert.Equal([(0, 7, 2, Direction.North)], Blocks(layout, "platform-quarter-pipe"));
        Assert.Equal([(0, 11, 2, Direction.North), (0, 11, 3, Direction.South)], Blocks(layout, "platform-loop-end"));
        Assert.Equal(8, layout.Variant.Blocks.Count(b => b.Block != Platform.Floor));
        // The floor: the entry lane at level 0 up to row 2, nothing in the front column, level 6 from row 4.
        var floor = layout.Floor.Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        Assert.Contains((0, 0, 2), floor);
        Assert.Contains((0, 6, 4), floor);
        Assert.DoesNotContain(floor, c => (c.X, c.Z) == (0, 3));
        // The border beside the front pipe stays at the entry level; none in the pipe's cell.
        Assert.Contains(layout.Ring, c => (c.X, c.Y, c.Z) == (-1, 0, 3));
        Assert.Contains(layout.Ring, c => (c.X, c.Y, c.Z) == (1, 0, 3));
        Assert.DoesNotContain(layout.Ring, c => (c.X, c.Z) == (0, 3));
        // The shape holds the front column to the loop end's top and the exit pipe's column over the entry floor.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 14, 3));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 7, 2));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 14, 2));
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        Assert.Contains(layout.Shape.Connectors, c => c.Flow == ConnectorFlow.Out && (c.Cell.X, c.Cell.Y, c.Cell.Z) == (0, 6, 6));
    }

    /// <summary>The wall under the gap road makes the climb (the area's walls, highest first): 5 = 1 high, 8 = 4 high.</summary>
    [Fact]
    public void Gap_ClimbsByTheWallUnderTheGap()
    {
        var five = Lay(new(AreaTurn.Straight, 1), Gap(5), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 5, 2, Direction.South)], Blocks(five, "platform-wall-h1"));
        Assert.Equal([(0, 6, 1, Direction.North), (0, 6, 2, Direction.South)], Blocks(five, "road-dead-end"));
        Assert.Equal([(0, 8, 2, Direction.South)], Blocks(five, "platform-wall-h2"));
        Assert.All(Blocks(five, "platform-loop-end"), b => Assert.Equal(10, b.Y));
        Assert.Contains(five.Floor, c => (c.X, c.Y, c.Z) == (0, 5, 3));

        var eight = Lay(new(AreaTurn.Straight, 1), Gap(8), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 5, 2, Direction.South)], Blocks(eight, "platform-wall-h4"));
        Assert.Equal([(0, 9, 1, Direction.North)], Blocks(eight, "platform-quarter-pipe"));
        Assert.Contains(eight.Floor, c => (c.X, c.Y, c.Z) == (0, 8, 3));
    }

    /// <summary>
    /// With an arrow (task L2, decision 189) the wall on the front pipe has the area's sign at its foot, the game's up arrow,
    /// the rest of the wall stacked above it up to the gap road, as the user's maps build it; the wall over the gap stays plain.
    /// </summary>
    [Fact]
    public void Gap_Arrow_StandsAtTheWallsFoot()
    {
        AreaStep Arrowed(int climb) => Gap(climb) with { Arrow = true };
        const string up = @"Skins\Any\Advertisement\SignUp.bik";

        var six = Lay(new(AreaTurn.Straight, 2), Arrowed(6), new(AreaTurn.Straight, 3));
        var sign = Assert.Single(six.Variant.Blocks, b => b.Skin is not null);
        Assert.Equal(("platform-wall-pub-h2", 0, 5, 3, Direction.South, up), (sign.Block.Id, sign.X, sign.Y, sign.Z, sign.Direction, sign.Skin));
        Assert.Equal([(0, 9, 3, Direction.South)], Blocks(six, "platform-wall-h2"));
        Assert.Equal(Lay(new(AreaTurn.Straight, 2), Gap(6), new(AreaTurn.Straight, 3)).Variant.Blocks.Count, six.Variant.Blocks.Count);

        var seven = Lay(new(AreaTurn.Straight, 1), Arrowed(7), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 5, 2, Direction.South)], Blocks(seven, "platform-wall-pub-h2"));
        Assert.Equal([(0, 7, 2, Direction.South)], Blocks(seven, "platform-wall-h1"));

        var eight = Lay(new(AreaTurn.Straight, 1), Arrowed(8), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 5, 2, Direction.South)], Blocks(eight, "platform-wall-pub-h2"));
        Assert.Equal([(0, 7, 2, Direction.South), (0, 11, 2, Direction.South)], Blocks(eight, "platform-wall-h2"));
        Assert.Empty(Blocks(eight, "platform-wall-h4"));

        // Without one, no sign.
        Assert.DoesNotContain(Lay(new(AreaTurn.Straight, 2), Gap(6) with { Arrow = false }, new(AreaTurn.Straight, 3)).Variant.Blocks, b => b.Skin is not null);
    }

    /// <summary>An arrow needs a gap loop driven up whose wall under the gap is tall enough for the sign (2 high: climbing 6 or more).</summary>
    [Fact]
    public void Gap_Arrow_IsChecked()
    {
        string? Error(params AreaStep[] path) => AreaLayouts.Lay(Platform, 1, path).Error;

        Assert.Contains("gap loop's arrow needs", Error(new AreaStep(AreaTurn.Straight, 1), Gap(5) with { Arrow = true }, new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("gap loop's arrow needs", Error(new AreaStep(AreaTurn.Straight, 1), Gap(-6) with { Arrow = true }, new AreaStep(AreaTurn.Straight, 2)));
        Assert.True(AreaLayouts.GapArrowFits(Platform.Stunt!, 6));
        Assert.False(AreaLayouts.GapArrowFits(Platform.Stunt!, 5));
        Assert.False(AreaLayouts.GapArrowFits(Platform.Stunt!, -6));
    }

    /// <summary>The line runs straight on across the loop's two cells, which the car rides as the exit pipe's stunt.</summary>
    [Fact]
    public void Gap_LineRunsOnInItsLane()
    {
        var layout = Lay(new(AreaTurn.Straight, 2), Gap(6), new(AreaTurn.Straight, 2));

        var line = layout.Variant.Line!;
        Assert.Equal((0.5, 6.0), line[^1]);
        var (from, to, block) = Assert.Single(layout.Variant.LineWalls!);
        Assert.Equal("platform-quarter-pipe", block);
        Assert.Equal((0.5, 2.0), line[from]);
        Assert.Equal((0.5, 4.0), line[to]);
    }

    /// <summary>A gap loop is a plain straight step of 2 cells on a 1-wide band, climbs or drops, and has floor after it (and, driven down, before it).</summary>
    [Fact]
    public void Gap_IsChecked()
    {
        string? Error(int width, params AreaStep[] path) => AreaLayouts.Lay(Platform, width, path).Error;

        Assert.Contains("lane is 1 cell wide", Error(2, new AreaStep(AreaTurn.Straight, 2), Gap(6), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("is 2 cells long", Error(1, new AreaStep(AreaTurn.Straight, 3, Loop: AreaLoop.Gap, Climb: 6)));
        Assert.Contains("plain straight step", Error(1, new AreaStep(AreaTurn.Left, 2, Loop: AreaLoop.Gap, Climb: 6)));
        Assert.Contains("climbs or drops", Error(1, Gap(null), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("climbs or drops", Error(1, Gap(0), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("can't stack a wall 0 high", Error(1, Gap(4), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("can't stack a wall -1 high", Error(1, new AreaStep(AreaTurn.Straight, 1), Gap(-3), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("plain floor right before", Error(1, Gap(-5), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("plain floor right before", Error(1, new AreaStep(AreaTurn.Straight, 1, "circuit-turbo"), Gap(-5), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("needs the floor right past", Error(1, new AreaStep(AreaTurn.Straight, 1), Gap(-5)));
        // Down, then up again.
        Assert.Null(Error(1, new AreaStep(AreaTurn.Straight, 1), Gap(-6), new AreaStep(AreaTurn.Straight, 1), Gap(5), new AreaStep(AreaTurn.Straight, 1)));
        Assert.Contains("needs the floor right past", Error(1, new AreaStep(AreaTurn.Straight, 1), Gap(6)));
        // Two gap loops one after the other.
        Assert.Null(Error(1, Gap(6), new AreaStep(AreaTurn.Straight, 1), Gap(5), new AreaStep(AreaTurn.Straight, 1)));
    }

    /// <summary>
    /// Driven down (task 10.7c, decision 158) as the user's maps build it from a platform floor (FunSpeed, Wilde, ShOCK), no
    /// roads: driving North (+Z) in lane x = 0, a gap loop dropping 6 in rows 2–3: the small ramp on the upper floor (level 0)
    /// in row 1, entered from the South; the front column in row 2: its pipe at −6 facing on (North) at the lower floor, a
    /// 2-high wall up to level 0 (its top flush with the upper floor), two levels of air, a 2-high wall and the loop end at 5.
    /// In row 3 the area's pipe standing at level 0, facing back (South) at the front column, its loop end at 5 too; under it
    /// the lower floor at −6, on from there.
    /// </summary>
    [Fact]
    public void GapDown_LaysTheUsersBuild()
    {
        var layout = Lay(new(AreaTurn.Straight, 2), Gap(-6), new(AreaTurn.Straight, 3));

        Assert.Equal([(0, 0, 1, Direction.South)], Blocks(layout, "circuit-ramp-small-1x1"));
        Assert.Equal([(0, -6, 2, Direction.North), (0, 0, 3, Direction.South)], Blocks(layout, "circuit-quarter-pipe"));
        Assert.Equal([(0, -1, 2, Direction.North), (0, 3, 2, Direction.North)], Blocks(layout, "platform-wall-h2"));
        Assert.Equal([(0, 5, 2, Direction.North), (0, 5, 3, Direction.South)], Blocks(layout, "platform-loop-end"));
        Assert.Empty(Blocks(layout, "road-dead-end"));
        Assert.Empty(Blocks(layout, "platform-quarter-pipe"));
        Assert.Equal(7, layout.Variant.Blocks.Count(b => b.Block != Platform.Floor));
        // The floor: level 0 up to row 1 (the ramp there), nothing in the front column, level −6 from row 3 (under the pipe).
        var floor = layout.Floor.Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        Assert.Contains((0, 0, 0), floor);
        Assert.Contains((0, -6, 3), floor);
        Assert.Contains((0, -6, 4), floor);
        Assert.DoesNotContain(floor, c => (c.X, c.Z) == (0, 2));
        // The border beside the front pipe lies at the lower floor's level; none in the pipe's cell.
        Assert.Contains(layout.Ring, c => (c.X, c.Y, c.Z) == (-1, -6, 2));
        Assert.Contains(layout.Ring, c => (c.X, c.Y, c.Z) == (1, -6, 2));
        Assert.DoesNotContain(layout.Ring, c => (c.X, c.Z) == (0, 2));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 1, 1));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 8, 2));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 8, 3));
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        Assert.Contains(layout.Shape.Connectors, c => c.Flow == ConnectorFlow.Out && (c.Cell.X, c.Cell.Y, c.Cell.Z) == (0, -6, 6));
        // The line runs on in its lane, the loop ridden with the exit pipe's down physics.
        var line = layout.Variant.Line!;
        var (from, to, block) = Assert.Single(layout.Variant.LineWalls!);
        Assert.Equal("platform-quarter-pipe/down", block);
        Assert.Equal((0.5, 2.0), line[from]);
        Assert.Equal((0.5, 4.0), line[to]);
    }

    /// <summary>The wall under the gap makes the drop: 5 = 1 high, 4 = none (the front pipe's top flush with the upper floor, ShOCK).</summary>
    [Fact]
    public void GapDown_DropsByTheWallUnderTheGap()
    {
        var five = Lay(new(AreaTurn.Straight, 1), Gap(-5), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, -5, 1, Direction.North), (0, 0, 2, Direction.South)], Blocks(five, "circuit-quarter-pipe"));
        Assert.Equal([(0, 0, 1, Direction.North)], Blocks(five, "platform-wall-h1"));
        Assert.Equal([(0, 3, 1, Direction.North)], Blocks(five, "platform-wall-h2"));
        Assert.All(Blocks(five, "platform-loop-end"), b => Assert.Equal(5, b.Y));
        Assert.Contains(five.Floor, c => (c.X, c.Y, c.Z) == (0, -5, 2));

        var four = Lay(new(AreaTurn.Straight, 1), Gap(-4), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, -4, 1, Direction.North), (0, 0, 2, Direction.South)], Blocks(four, "circuit-quarter-pipe"));
        Assert.Empty(Blocks(four, "platform-wall-h1"));
        Assert.Equal([(0, 3, 1, Direction.North)], Blocks(four, "platform-wall-h2"));
    }

    /// <summary>The spec reads and writes a gap loop.</summary>
    [Fact]
    public void Gap_InTheSpec()
    {
        var json = """
            {"formatVersion":1,"environment":"Stadium","pieces":[
              {"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":1,"path":[{"straight":2,"loop":"gap","climb":6}]}]}
            """;
        var spec = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json));
        Assert.Equal(Gap(6), spec.Pieces[0].Path![0]);
        Assert.Contains("\"loop\": \"gap\"", System.Text.Encoding.UTF8.GetString(SpecJson.Write(spec)));
        var down = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json.Replace("\"climb\":6", "\"climb\":-5")));
        Assert.Equal(Gap(-5), down.Pieces[0].Path![0]);
        Assert.Equal(spec.Pieces[0].Path, SpecJson.Read(SpecJson.Write(spec)).Pieces[0].Path);

        // An arrow (task L2) goes with a gap loop only.
        var arrow = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json.Replace("\"climb\":6", "\"climb\":6,\"arrow\":true")));
        Assert.Equal(Gap(6) with { Arrow = true }, arrow.Pieces[0].Path![0]);
        Assert.Contains("\"arrow\": true", System.Text.Encoding.UTF8.GetString(SpecJson.Write(arrow)));
        Assert.Equal(arrow.Pieces[0].Path, SpecJson.Read(SpecJson.Write(arrow)).Pieces[0].Path);
        var lane = json.Replace("\"loop\":\"gap\",\"climb\":6", "\"loop\":\"left\",\"arrow\":true");
        Assert.Equal("spec.invalid-value", Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(lane))).CheckId);
    }

    private static TrackSpec Demo => SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "gap-loop-demo.spec.json")));

    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    /// <summary>
    /// The demo (task 10.7b): three turbos, a gap loop climbing 6, a turbo, a gap loop climbing 5; valid, and built so: each loop
    /// two pipes (a circuit and a road-level one), two dead-end roads and two loop ends.
    /// </summary>
    [Fact]
    public void GapLoopDemo_IsValid_AndBuildsItsLoops()
    {
        var result = TrackValidator.Validate(Demo, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(Demo, Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumPlatformLoopStart"));
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumPlatformLoopEnd"));
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumRoadMain" && b.Variant == 1));
    }

    /// <summary>
    /// The loop's physics are its exit pipe's (decision 157): entered at least at 352 km/h (+10 %), else the validator says so
    /// (here without the turbos); and the car's real path over it (302 m, not the line's 64 m) counts for the time.
    /// </summary>
    [Fact]
    public void Gap_PhysicsAreTheExitPipes()
    {
        var slow = Demo with
        {
            Pieces = [.. Demo.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s with { Floor = null })] })],
        };
        var result = TrackValidator.Validate(slow, Stadium, Prefabs, PhysicsTestData.Table);
        var errors = result.Errors.Where(e => e.CheckId == "physics.min-speed").ToList();
        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.Equal(2, e.PieceIndex));
        Assert.Contains("387.2", errors[0].Message);

        var table = PhysicsTestData.Table;
        var shortPath = table with
        {
            Blocks = table.Blocks.ToDictionary(b => b.Key, b => b.Key == "platform-quarter-pipe" ? b.Value with { WallPath = null } : b.Value),
        };
        double Seconds(PhysicsTable t) => TrackValidator.Validate(Demo, Stadium, Prefabs, t).Profile!.Seconds;
        Assert.InRange(Seconds(table) - Seconds(shortPath), 2, 4);
    }
}

/// <summary>Gap loops driven down (task 10.7c, decision 158): the demo and the physics.</summary>
public class GapLoopDownTests
{
    private static TrackSpec Demo => SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "gap-loop-down-demo.spec.json")));

    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    /// <summary>The demo: turbos, a gap loop dropping 6, two turbos, one dropping 5; valid, each loop two circuit pipes, two loop ends and a ramp.</summary>
    [Fact]
    public void GapLoopDownDemo_IsValid_AndBuildsItsLoops()
    {
        var result = TrackValidator.Validate(Demo, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(Demo, Stadium, Prefabs);
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
        Assert.Equal(0, blocks.Count(b => b.Name == "StadiumPlatformLoopStart"));
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumPlatformLoopEnd"));
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumCircuitRampSmall1x1"));
        Assert.Equal(0, blocks.Count(b => b.Name == "StadiumRoadMain"));
    }

    /// <summary>
    /// Driven down the loop has its own physics, the exit pipe's down values (decision 158): entered at least at 434 km/h (+10 %), else the
    /// validator says so (here without the turbos); and the car's real path over it (289 m) counts for the time.
    /// </summary>
    [Fact]
    public void GapDown_PhysicsAreTheirOwn()
    {
        var slow = Demo with
        {
            Pieces = [.. Demo.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s with { Floor = null })] })],
        };
        var result = TrackValidator.Validate(slow, Stadium, Prefabs, PhysicsTestData.Table);
        var errors = result.Errors.Where(e => e.CheckId == "physics.min-speed").ToList();
        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.Equal(2, e.PieceIndex));
        Assert.Contains("477.4", errors[0].Message);

        var table = PhysicsTestData.Table;
        var shortPath = table with
        {
            Blocks = table.Blocks.ToDictionary(b => b.Key, b => b.Key == "platform-quarter-pipe/down" ? b.Value with { WallPath = null } : b.Value),
        };
        double Seconds(PhysicsTable t) => TrackValidator.Validate(Demo, Stadium, Prefabs, t).Profile!.Seconds;
        Assert.InRange(Seconds(table) - Seconds(shortPath), 2, 4);
    }
}
