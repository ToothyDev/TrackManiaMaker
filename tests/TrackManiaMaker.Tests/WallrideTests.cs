using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Walled turns (wallrides) in platform areas (task 10.5, decision 142).</summary>
public class WallrideTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<PrefabBlock> Blocks(AreaLayout layout, string id) => [.. layout.Variant.Blocks.Where(b => b.Block.Id == id)];

    private static readonly AreaStep[] LeftCorner =
    [
        new(AreaTurn.Straight, 4),
        new(AreaTurn.Left, 3, Wall: "platform-wall-h4", RunIn: 3, RunOut: 3),
        new(AreaTurn.Straight, 4),
    ];

    /// <summary>
    /// A left walled turn of size 3 on a 2-wide band (the extra cell on the left): the line turns at
    /// (3, 4); its outside (the right, East = −X, then North) is floor out to the square corner, the
    /// ring along it quarter pipes facing the floor with a 4-high wall on each, from 3 cells beside
    /// the straight before to 3 beside the one after; the radius-3 corner wall on the pipes' height
    /// (5) over the last two ring cells of each side and the diagonal one, as in the user's maps.
    /// </summary>
    [Fact]
    public void WalledTurn_LinesItsOutsideWithQuarterPipesAndACorner()
    {
        var layout = Lay(2, LeftCorner);

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        var sideA = pipes.Where(b => b.X == -1).OrderBy(b => b.Z).ToList();
        Assert.Equal([1, 2, 3, 4], sideA.Select(b => b.Z));
        Assert.All(sideA, b => Assert.Equal((0, Direction.West), (b.Y, b.Direction)));
        var sideB = pipes.Where(b => b.Z == 7).OrderBy(b => b.X).ToList();
        Assert.Equal([2, 3, 4, 5], sideB.Select(b => b.X));
        Assert.All(sideB, b => Assert.Equal((0, Direction.South), (b.Y, b.Direction)));
        Assert.Equal(8, pipes.Count);

        var walls = Blocks(layout, "platform-wall-h4");
        Assert.Equal(pipes.Select(p => (p.X, 5, p.Z, p.Direction)).Order(), walls.Select(w => (w.X, w.Y, w.Z, w.Direction)).Order());

        var corner = Assert.Single(Blocks(layout, "platform-wall-curve3-h4"));
        Assert.Equal(5, corner.Y);
        var cells = corner.Block.Cells.Select(Core.Geometry.Placement.Transform(corner.Block.Cells, corner.X, corner.Y, corner.Z, corner.Direction))
            .Select(c => (c.X, c.Z)).Distinct().Order();
        Assert.Equal([(-1, 5), (-1, 6), (-1, 7), (0, 7), (1, 7)], cells);

        // The square corner is floor (the band alone would leave its outer corner cell (0, 6) open).
        Assert.Contains(layout.Floor, c => (c.X, c.Z) == (0, 6));
        // Nothing is built under the corner or on the pipes: the shape holds their columns up to the wall's top.
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 0, 6));
        Assert.Contains(layout.Shape.Cells, c => (c.X, c.Y, c.Z) == (-1, 8, 2));
        Assert.Equal([(layout.Variant.Line!.Count > 0 ? layout.Variant.LineWalls![0].From : -1, "platform-wall-h4")],
            layout.Variant.LineWalls!.Select(w => (w.From, w.Wall)));
    }

    /// <summary>A right walled turn is the left one mirrored (its extra cell on the right): the pipes stand beside the band on its left (West, x = 1), then North.</summary>
    [Fact]
    public void WalledRightTurn_IsTheMirrorImage()
    {
        var layout = Lay(2, new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Right, 3, Wall: "platform-wall-h4", RunIn: 3, RunOut: 3), new AreaStep(AreaTurn.Straight, 4));

        var pipes = Blocks(layout, "circuit-quarter-pipe");
        Assert.All(pipes.Where(b => b.Z < 7), b => Assert.Equal((1, Direction.East), (b.X, b.Direction)));
        Assert.All(pipes.Where(b => b.Z == 7), b => Assert.Equal(Direction.South, b.Direction));
        Assert.Equal(8, pipes.Count);
        Assert.Single(Blocks(layout, "platform-wall-curve3-h4"));
    }

    /// <summary>What a walled turn needs: the area's stunt parts, a wall with a corner as high, a flat straight long enough for its run.</summary>
    [Theory]
    [InlineData("platform-wall-h1", 3, 0, null)]
    [InlineData("platform-loop-end", 3, 0, null)]
    [InlineData("no-such-wall", 0, 0, "is not a wall")]
    [InlineData("platform-wall-pub-h2", 0, 0, null)]
    [InlineData("platform-wall-h4", 5, 0, "runIn 5 needs a flat straight step of at least 5 cells")]
    [InlineData("platform-wall-h4", 0, 5, "runOut 5 needs a flat straight step of at least 5 cells")]
    [InlineData("platform-wall-h4", -1, 0, "runIn is 0 or more")]
    public void WalledTurn_IsChecked(string wall, int runIn, int runOut, string? error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, 2,
            [new AreaStep(AreaTurn.Straight, 4), new AreaStep(AreaTurn.Left, 3, Wall: wall, RunIn: runIn, RunOut: runOut), new AreaStep(AreaTurn.Straight, 4)]);
        if (error is null)
        {
            Assert.True(layout is not null, message);
            return;
        }
        Assert.Null(layout);
        Assert.Contains(error, message);
    }

    /// <summary>The spec reads and writes a walled turn; wall only on a turn, runIn/runOut only with a wall.</summary>
    [Theory]
    [InlineData("""{"left":3,"wall":"platform-wall-h4","runIn":6,"runOut":2}""", null)]
    [InlineData("""{"straight":3,"wall":"platform-wall-h4"}""", "/wall")]
    [InlineData("""{"left":9,"bank":3,"wall":"platform-wall-h4"}""", "/wall")]
    [InlineData("""{"left":3,"runIn":2}""", "/runIn")]
    [InlineData("""{"left":3,"wall":4}""", "/wall")]
    public void WalledTurn_InTheSpec(string step, string? errorPath)
    {
        var json = $$"""
            {"formatVersion":1,"environment":"Stadium","pieces":[
              {"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":2,"path":[{{step}}]}]}
            """;
        if (errorPath is null)
        {
            var spec = SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json));
            Assert.Equal(new AreaStep(AreaTurn.Left, 3, Wall: "platform-wall-h4", RunIn: 6, RunOut: 2), spec.Pieces[0].Path![0]);
            Assert.Contains("\"wall\": \"platform-wall-h4\"", System.Text.Encoding.UTF8.GetString(SpecJson.Write(spec)));
            return;
        }
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(System.Text.Encoding.UTF8.GetBytes(json)));
        Assert.Equal("/pieces/0/path/0" + errorPath, e.Path);
    }
}
