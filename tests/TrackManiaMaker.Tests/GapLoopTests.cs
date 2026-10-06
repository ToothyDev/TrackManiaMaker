using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Gap loops up on an area's straight (task 10.7b, decision 157).</summary>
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

    /// <summary>A gap loop is a plain straight step of 2 cells on a 1-wide band, climbs (up only: 10.7c drives it down), and has floor after it.</summary>
    [Fact]
    public void Gap_IsChecked()
    {
        string? Error(int width, params AreaStep[] path) => AreaLayouts.Lay(Platform, width, path).Error;

        Assert.Contains("lane is 1 cell wide", Error(2, new AreaStep(AreaTurn.Straight, 2), Gap(6), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("is 2 cells long", Error(1, new AreaStep(AreaTurn.Straight, 3, Loop: AreaLoop.Gap, Climb: 6)));
        Assert.Contains("plain straight step", Error(1, new AreaStep(AreaTurn.Left, 2, Loop: AreaLoop.Gap, Climb: 6)));
        Assert.Contains("10.7c", Error(1, Gap(null), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("10.7c", Error(1, Gap(-5), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("can't stack a wall 0 high", Error(1, Gap(4), new AreaStep(AreaTurn.Straight, 2)));
        Assert.Contains("needs the floor right past", Error(1, new AreaStep(AreaTurn.Straight, 1), Gap(6)));
        // Two gap loops one after the other.
        Assert.Null(Error(1, Gap(6), new AreaStep(AreaTurn.Straight, 1), Gap(5), new AreaStep(AreaTurn.Straight, 1)));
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
        Assert.Equal(spec.Pieces[0].Path, SpecJson.Read(SpecJson.Write(spec)).Pieces[0].Path);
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
        Assert.InRange(Seconds(table) - Seconds(shortPath), 3, 6);
    }
}
