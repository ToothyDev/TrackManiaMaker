using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Rows of quarter pipes beside an area's straight steps (task 10.6, decision 155).</summary>
public class PipeRowTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<PrefabBlock> Blocks(AreaLayout layout, string id) => [.. layout.Variant.Blocks.Where(b => b.Block.Id == id)];

    /// <summary>
    /// A left row on a 3-wide band: one circuit quarter pipe beside each cell of the step, in the column past the band's
    /// left edge (West = +X), at the floor's level and facing it (East); no border there, the border on either side of the row.
    /// </summary>
    [Fact]
    public void PipeRow_StandsBesideTheStepInTheBordersPlace()
    {
        var layout = Lay(3, new(AreaTurn.Straight, 2), new(AreaTurn.Straight, 4, Pipe: AreaSide.Left), new(AreaTurn.Straight, 2));

        var pipes = Blocks(layout, "circuit-quarter-pipe").OrderBy(b => b.Z).ToList();
        Assert.Equal([2, 3, 4, 5], pipes.Select(b => b.Z));
        Assert.All(pipes, b => Assert.Equal((2, 0, Direction.East), (b.X, b.Y, b.Direction)));
        Assert.DoesNotContain(layout.Variant.Blocks, b => b.Block.Id.StartsWith("platform-wall", StringComparison.Ordinal));
        Assert.DoesNotContain(layout.Ring, c => c.X == 2 && c.Z >= 2 && c.Z <= 5);
        Assert.Contains(layout.Ring, c => (c.X, c.Z) == (2, 1));
        Assert.Contains(layout.Ring, c => (c.X, c.Z) == (2, 6));
        Assert.Contains(layout.Ring, c => c.X == -2 && c.Z >= 2 && c.Z <= 5);
        // The shape holds the pipe's column, 5 levels high.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (2, 4, 3));
    }

    /// <summary>A right row with a 4-high wall: the pipes face West on the band's right (−X), each with a Wall4 on top (+5 levels).</summary>
    [Fact]
    public void PipeRow_OnTheRight_CarriesItsWall()
    {
        var layout = Lay(3, new(AreaTurn.Straight, 3, Pipe: AreaSide.Right, Wall: 4), new(AreaTurn.Straight, 2));

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        Assert.Equal(3, pipes.Count);
        Assert.All(pipes, b => Assert.Equal((-2, 0, Direction.West), (b.X, b.Y, b.Direction)));
        var walls = Blocks(layout, "platform-wall-h4");
        Assert.Equal(pipes.Select(p => (p.X, 5, p.Z, p.Direction)).Order(), walls.Select(w => (w.X, w.Y, w.Z, w.Direction)).Order());
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-2, 8, 1));
    }

    /// <summary>The line stays on the band: the car may brush the pipes but keeps its speed (the user's maps), so the line is the plain area's.</summary>
    [Fact]
    public void PipeRow_LeavesTheLineAlone()
    {
        var plain = Lay(2, new(AreaTurn.Straight, 4), new(AreaTurn.Right, 4), new(AreaTurn.Straight, 3));
        var piped = Lay(2, new(AreaTurn.Straight, 4, Pipe: AreaSide.Left), new(AreaTurn.Right, 4), new(AreaTurn.Straight, 3, Pipe: AreaSide.Left));

        Assert.Equal(plain.Variant.Line, piped.Variant.Line);
        Assert.Equal(7, Blocks(piped, "circuit-quarter-pipe").Count);
        Assert.Null(piped.Variant.LineWalls);
    }

    /// <summary>Only a flat straight step has a row; its wall must stack; its cells must be free.</summary>
    [Fact]
    public void PipeRow_IsChecked()
    {
        string? Error(int width, params AreaStep[] path) => AreaLayouts.Lay(Platform, width, path).Error;

        Assert.Contains("only a flat straight step has a row of quarter pipes", Error(2, new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Left, 4, Pipe: AreaSide.Right)));
        Assert.Contains("only a flat straight step has a row of quarter pipes", Error(2, new AreaStep(AreaTurn.Straight, 3, Slope: AreaSlopeWay.Up, Pipe: AreaSide.Left)));
        Assert.Contains("can't stack a wall 0 high", Error(2, new AreaStep(AreaTurn.Straight, 3, Pipe: AreaSide.Left, Wall: 0)));
        Assert.Contains("go with a walled turn, not a row of quarter pipes", Error(2, new AreaStep(AreaTurn.Straight, 3, Pipe: AreaSide.Left, RunIn: 2)));
        // A walled left turn's pipes line the straight's right already.
        Assert.Contains("A straight's quarter pipes or wall run into the area",
            Error(2, new AreaStep(AreaTurn.Straight, 4, Pipe: AreaSide.Right), new AreaStep(AreaTurn.Left, 3, Wall: 4, RunIn: 4, RunOut: 4), new AreaStep(AreaTurn.Straight, 8)));
    }

    /// <summary>The spec reads and writes a row (pipe and its wall); pipe only on a flat straight step, left or right.</summary>
    [Theory]
    [InlineData("""{"straight":6,"pipe":"left","wall":4}""", null)]
    [InlineData("""{"left":3,"pipe":"left"}""", "/pipe")]
    [InlineData("""{"straight":3,"slope":"up","pipe":"left"}""", "/pipe")]
    [InlineData("""{"straight":3,"pipe":"up"}""", "/pipe")]
    [InlineData("""{"straight":3,"wall":4}""", "/wall")]
    public void PipeRow_InTheSpec(string step, string? errorPath)
    {
        var json = $$"""
            {"formatVersion":1,"environment":"Stadium","pieces":[
              {"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":2,"path":[{{step}}]}]}
            """;
        if (errorPath is null)
        {
            var spec = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.Equal(new AreaStep(AreaTurn.Straight, 6, Wall: 4, Pipe: AreaSide.Left), spec.Pieces[0].Path![0]);
            var written = System.Text.Encoding.UTF8.GetString(SpecJson.Write(spec));
            Assert.Contains("\"pipe\": \"left\"", written);
            Assert.Equal(spec.Pieces[0].Path, SpecJson.Read(SpecJson.Write(spec)).Pieces[0].Path);
            return;
        }
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Equal("/pieces/0/path/0" + errorPath, e.Path);
    }

    /// <summary>
    /// The demo (task 10.6): three turbos, a row of 8 bare pipes on the outside (left) of the straight before a right turn
    /// of size 7, and a row of 6 with a 4-high wall on the outside of the straight after it; valid at ~570 km/h, and built so.
    /// </summary>
    [Fact]
    public void PipeRowDemo_IsValid_AndBuildsItsPipes()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "pipe-row-demo.spec.json")));
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

        var result = TrackValidator.Validate(spec, Stadium, prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, prefabs);
        Assert.Equal(14, blocks.Count(b => b.Name == "StadiumCircuitLoopStart"));
        Assert.Equal(6, blocks.Count(b => b.Name == "StadiumPlatformWall4"));
    }
}
