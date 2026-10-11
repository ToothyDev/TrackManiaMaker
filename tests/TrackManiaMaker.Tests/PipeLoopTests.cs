using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Lane-swap pipe loops on an area's straight (task 10.7a, decision 156).</summary>
public class PipeLoopTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<(int X, int Y, int Z, Direction Direction)> Blocks(AreaLayout layout, string id) =>
        [.. layout.Variant.Blocks.Where(b => b.Block.Id == id).Select(b => (b.X, b.Y, b.Z, b.Direction)).Order()];

    private static AreaStep Loop(AreaLoop side, int? climb = null) => new(AreaTurn.Straight, AreaLayouts.LoopCells, Loop: side, Climb: climb);

    /// <summary>
    /// The user's maps' template (255 of 256): driving North (+Z) in lane x = 0, a loop to the right (−X) in rows 2–3. The entry
    /// pipe stands in the lane's second row facing back (South) at the floor, the exit pipe one cell back in the next lane facing
    /// on (North); each carries a loop end on top (5 levels up), and a lone loop end over each lane's floor beside the other
    /// lane's pipe, facing as that pipe: a 2 × 2 roof at one height. The car comes out in the next lane.
    /// </summary>
    [Fact]
    public void Loop_LaysTheUsersTemplate()
    {
        var layout = Lay(1, new(AreaTurn.Straight, 2), Loop(AreaLoop.Right), new(AreaTurn.Straight, 2));

        Assert.Equal([(-1, 0, 2, Direction.North), (0, 0, 3, Direction.South)], Blocks(layout, "circuit-quarter-pipe"));
        Assert.Equal([(-1, 5, 2, Direction.North), (-1, 5, 3, Direction.South), (0, 5, 2, Direction.North), (0, 5, 3, Direction.South)],
            Blocks(layout, "platform-loop-end"));
        Assert.DoesNotContain(layout.Variant.Blocks, b => b.Block.Id.StartsWith("platform-wall", StringComparison.Ordinal));
        // The lanes: x = 0 up to the entry pipe, x = −1 from the exit pipe on, both at level 0.
        var floor = layout.Floor.Select(c => (c.X, c.Y, c.Z)).ToHashSet();
        Assert.Contains((0, 0, 2), floor);
        Assert.Contains((-1, 0, 3), floor);
        Assert.Contains((-1, 0, 5), floor);
        Assert.DoesNotContain(floor, c => (c.X, c.Z) is (0, 3) or (-1, 2) or (0, 4) or (-1, 1));
        // No border in the pipes' cells; a border before the exit pipe and after the entry pipe.
        Assert.DoesNotContain(layout.Ring, c => (c.X, c.Z) is (0, 3) or (-1, 2));
        Assert.Contains(layout.Ring, c => (c.X, c.Z) == (-1, 1));
        Assert.Contains(layout.Ring, c => (c.X, c.Z) == (0, 4));
        // The shape holds the loop's air over the lanes up to the roof's top, and the pipes' columns.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 3, 2));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (0, 8, 2));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 8, 2));
        Assert.Equal(layout.Shape.Cells.Count, layout.Shape.Cells.Distinct().Count());
        // The exit is in the next lane.
        Assert.Contains(layout.Shape.Connectors, c => c.Flow == ConnectorFlow.Out && (c.Cell.X, c.Cell.Y, c.Cell.Z) == (-1, 0, 5));
    }

    /// <summary>
    /// A climb is a wall under one loop end, the roof level (the user's maps): up 2 = a 2-high wall under the entry pipe's loop
    /// end, the exit pipe and lane 2 levels up; down 2 = the wall under the exit pipe's loop end, the exit pipe 2 levels down.
    /// A loop to the left swaps to +X. The entry pipe's wall is the area's sign, its arrow pointing left (task 10.7f, decision 164);
    /// the exit pipe's (dropping) stays a plain wall.
    /// </summary>
    [Fact]
    public void Loop_ClimbsWithAWallUnderOneLoopEnd()
    {
        var up = Lay(1, new(AreaTurn.Straight, 1), Loop(AreaLoop.Left, 2), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 0, 2, Direction.South), (1, 2, 1, Direction.North)], Blocks(up, "circuit-quarter-pipe"));
        Assert.Equal([(0, 5, 2, Direction.South)], Blocks(up, "platform-wall-pub-h2"));
        Assert.Empty(Blocks(up, "platform-wall-h2"));
        Assert.Equal(@"Skins\Any\Advertisement\SignLeft.bik", Assert.Single(up.Variant.Blocks, b => b.Skin is not null).Skin);
        Assert.All(Blocks(up, "platform-loop-end"), b => Assert.Equal(7, b.Y));
        Assert.Contains(up.Floor, c => (c.X, c.Y, c.Z) == (1, 2, 4));
        Assert.Contains(up.Floor, c => (c.X, c.Y, c.Z) == (0, 0, 1));

        var down = Lay(1, new(AreaTurn.Straight, 1), Loop(AreaLoop.Left, -2), new(AreaTurn.Straight, 2));
        Assert.Equal([(0, 0, 2, Direction.South), (1, -2, 1, Direction.North)], Blocks(down, "circuit-quarter-pipe"));
        Assert.Equal([(1, 3, 1, Direction.North)], Blocks(down, "platform-wall-h2"));
        Assert.DoesNotContain(down.Variant.Blocks, b => b.Skin is not null);
        Assert.All(Blocks(down, "platform-loop-end"), b => Assert.Equal(5, b.Y));
        Assert.Contains(down.Floor, c => (c.X, c.Y, c.Z) == (1, -2, 4));
    }

    /// <summary>The line moves over to the next lane across the loop's two cells, which the car rides as the loop end's stunt.</summary>
    [Fact]
    public void Loop_LineSwapsLanesOnTheLoop()
    {
        var layout = Lay(1, new(AreaTurn.Straight, 2), Loop(AreaLoop.Right), new(AreaTurn.Straight, 2));

        var line = layout.Variant.Line!;
        Assert.Equal((-0.5, 6.0), line[^1]);
        var (from, to, block) = Assert.Single(layout.Variant.LineWalls!);
        Assert.Equal("platform-loop-end", block);
        Assert.Equal((0.5, 2.0), line[from]);
        Assert.Equal((-0.5, 4.0), line[to]);
    }

    /// <summary>
    /// A lane-swap loop climbing 5 levels or more rides the loop end's <c>climb</c> physics (task 10.7e, decision 160: 422 km/h,
    /// 0.79 kept; its path the loop end's, 256 m growing 1.02 m per metre climbed, task 10.7j, decision 163), stacking walls to
    /// any height (9 = 4 + 4 + 1); climbing less, or dropping, the loop end's own.
    /// </summary>
    [Theory]
    [InlineData(4, "platform-loop-end")]
    [InlineData(5, "platform-loop-end/climb")]
    [InlineData(9, "platform-loop-end/climb")]
    [InlineData(-9, "platform-loop-end")]
    public void Loop_HighClimbsRideTheClimbPhysics(int climb, string physics)
    {
        var layout = Lay(1, new(AreaTurn.Straight, 2), Loop(AreaLoop.Left, climb), new(AreaTurn.Straight, 2));

        Assert.Equal(physics, Assert.Single(layout.Variant.LineWalls!).Block);
        var high = PhysicsTestData.Table.Blocks["platform-loop-end" + BlockPhysics.ClimbSuffix];
        Assert.Equal((422, 0.79, 256, 1.02), (high.MinEntrySpeed!.Value, high.WallExit!.Value, high.WallPath!.Value, high.WallClimb!.Value));
    }

    /// <summary>A loop is a plain straight step of 2 cells on a 1-wide band; climb goes with it.</summary>
    [Fact]
    public void Loop_IsChecked()
    {
        string? Error(int width, params AreaStep[] path) => AreaLayouts.Lay(Platform, width, path).Error;

        Assert.Contains("lanes are 1 cell wide", Error(2, new AreaStep(AreaTurn.Straight, 2), Loop(AreaLoop.Left)));
        Assert.Contains("is 2 cells long", Error(1, new AreaStep(AreaTurn.Straight, 3, Loop: AreaLoop.Left)));
        Assert.Contains("plain straight step", Error(1, new AreaStep(AreaTurn.Left, 2, Loop: AreaLoop.Left)));
        Assert.Contains("plain straight step", Error(1, new AreaStep(AreaTurn.Straight, 2, Floor: "circuit-turbo", Loop: AreaLoop.Left)));
        Assert.Contains("climb goes with a pipe loop", Error(1, new AreaStep(AreaTurn.Straight, 2, Climb: 2)));
        // Two loops one after the other, each one lane over.
        Assert.Null(Error(1, Loop(AreaLoop.Left), new AreaStep(AreaTurn.Straight, 1), Loop(AreaLoop.Left), new AreaStep(AreaTurn.Straight, 1)));
    }

    /// <summary>The spec reads and writes a loop and its climb; loop only on a plain straight step, climb only with a loop.</summary>
    [Theory]
    [InlineData("""{"straight":2,"loop":"right","climb":-2}""", null)]
    [InlineData("""{"left":2,"loop":"right"}""", "/loop")]
    [InlineData("""{"straight":2,"loop":"up"}""", "/loop")]
    [InlineData("""{"straight":2,"pipe":"left","loop":"left"}""", "/loop")]
    [InlineData("""{"straight":2,"climb":2}""", "/climb")]
    public void Loop_InTheSpec(string step, string? errorPath)
    {
        var json = $$"""
            {"formatVersion":1,"environment":"Stadium","pieces":[
              {"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":1,"path":[{{step}}]}]}
            """;
        if (errorPath is null)
        {
            var spec = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.Equal(new AreaStep(AreaTurn.Straight, 2, Loop: AreaLoop.Right, Climb: -2), spec.Pieces[0].Path![0]);
            var written = System.Text.Encoding.UTF8.GetString(SpecJson.Write(spec));
            Assert.Contains("\"loop\": \"right\"", written);
            Assert.Equal(spec.Pieces[0].Path, SpecJson.Read(SpecJson.Write(spec)).Pieces[0].Path);
            return;
        }
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Equal("/pieces/0/path/0" + errorPath, e.Path);
    }

    private static TrackSpec Demo => SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "pipe-loop-demo.spec.json")));

    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    /// <summary>
    /// The demo (task 10.7a): three turbos, a loop to the right at the same level, five straights, a loop to the left climbing 2;
    /// valid, and built so: 4 pipes, 8 loop ends, one 2-high wall, the sign with a left arrow (task 10.7f).
    /// </summary>
    [Fact]
    public void PipeLoopDemo_IsValid_AndBuildsItsLoops()
    {
        var result = TrackValidator.Validate(Demo, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(Demo, Stadium, Prefabs);
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
        Assert.Equal(8, blocks.Count(b => b.Name == "StadiumPlatformLoopEnd"));
        Assert.Equal(@"Skins\Any\Advertisement\SignLeft.bik", Assert.Single(blocks, b => b.Name == "StadiumPlatformWallPub2").Skin);
        Assert.Equal(0, blocks.Count(b => b.Name == "StadiumPlatformWall2"));
    }

    /// <summary>
    /// The loop's physics are its loop end's (decision 156): entered at least at 304 km/h (+10 %), else the validator says so
    /// (here without the turbos); and the car's real path over it (272 m, not the line's ~66 m) counts for the time.
    /// </summary>
    [Fact]
    public void Loop_PhysicsAreTheLoopEnds()
    {
        var slow = Demo with
        {
            Pieces = [.. Demo.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s with { Floor = null })] })],
        };
        var result = TrackValidator.Validate(slow, Stadium, Prefabs, PhysicsTestData.Table);
        var errors = result.Errors.Where(e => e.CheckId == "physics.min-speed").ToList();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, e => Assert.Equal(2, e.PieceIndex));
        Assert.Contains("334.4", errors[0].Message);

        var table = PhysicsTestData.Table;
        var shortPath = table with
        {
            Blocks = table.Blocks.ToDictionary(b => b.Key, b => b.Key == "platform-loop-end" ? b.Value with { WallPath = null } : b.Value),
        };
        double Seconds(PhysicsTable t) => TrackValidator.Validate(Demo, Stadium, Prefabs, t).Profile!.Seconds;
        Assert.InRange(Seconds(table) - Seconds(shortPath), 2.5, 5);
    }

    /// <summary>
    /// A lane-swap loop climbing high is entered fast enough for the loop end's <c>climb</c> physics (task 10.7e, decision 160:
    /// 422 km/h, +10 %), else the validator says so: the demo's loop climbing 9 instead of 2 is too slow for it
    /// (423 km/h). With <see cref="Loop_HighClimbsRideTheClimbPhysics"/> this tests high climbs without a generated track.
    /// </summary>
    [Fact]
    public void Loop_ClimbingHigh_NeedsTheClimbSpeed()
    {
        var high = Demo with
        {
            Pieces = [.. Demo.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s.Climb == 2 ? s with { Climb = 9 } : s)] })],
        };
        var result = TrackValidator.Validate(high, Stadium, Prefabs, PhysicsTestData.Table);
        Assert.Contains(result.Errors, e => e.CheckId == "physics.min-speed" && e.PieceIndex == 2 && e.Message.Contains("464.2", StringComparison.Ordinal));
    }
}
