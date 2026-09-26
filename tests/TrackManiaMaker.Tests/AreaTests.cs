using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Platform areas (task 8.5, decision 94): layout, spec format, validation, building.</summary>
public class AreaTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, int shift, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path, shift);
        Assert.True(layout is not null, error);
        return layout;
    }

    private static List<(int X, int Z)> Floor(AreaLayout layout) =>
        [.. layout.Shape.Cells.Where(c => c.Y == 0).Select(c => (c.X, c.Z)).Order()];

    [Fact]
    public void Catalog_HasThePlatformArea()
    {
        Assert.Equal("circuit-base", Platform.Floor.Id);
        Assert.Equal("platform-surface", Platform.ConnectorType);
        Assert.Equal(1, Platform.Clearance);
        Assert.Equal(3, Platform.WidthWeights.MaxBy(w => w.Value).Key);
    }

    [Fact]
    public void Straight_IsWidthCellsAcross_WithTheCellsAboveKeptFree()
    {
        var layout = Lay(3, 0, new AreaStep(AreaTurn.Straight, 4));

        Assert.Equal([.. from x in new[] { -1, 0, 1 } from z in Enumerable.Range(0, 4) select (x, z)], Floor(layout).Order());
        Assert.Equal(12, layout.Shape.Cells.Count(c => c.Y == 1));
        Assert.Equal(new CatalogConnector(new GridCell(0, 0, 0), Direction.South, "platform-surface", ConnectorFlow.In), layout.Shape.Connectors[0]);
        Assert.Equal(new CatalogConnector(new GridCell(0, 0, 3), Direction.North, "platform-surface", ConnectorFlow.Out), layout.Shape.Connectors[1]);
        Assert.Equal(12, layout.Variant.Blocks.Count);
        Assert.All(layout.Variant.Blocks, b => Assert.Equal("circuit-base", b.Block.Id));
    }

    [Theory]
    [InlineData(2, 0, -1, 0)] // even width: the extra cell on the right (−X) on a straight
    [InlineData(3, 1, 0, 2)] // shifted left: all extra cells on the left (+X)
    [InlineData(3, -1, -2, 0)]
    public void Width_AndShift_PlaceTheBand(int width, int shift, int minX, int maxX)
    {
        var floor = Floor(Lay(width, shift, new AreaStep(AreaTurn.Straight, 2)));
        Assert.Equal(minX, floor.Min(c => c.X));
        Assert.Equal(maxX, floor.Max(c => c.X));
    }

    [Fact]
    public void QuarterTurn_EndsInTheMiddleOfACellSide()
    {
        // Left turn of size 4 (radius 3.5 cells) after 1 straight cell: the line goes from
        // (0.5, 0) to (0.5 + 3.5, 1 + 3.5), then 1 cell West (+X).
        var layout = Lay(3, 0, new AreaStep(AreaTurn.Straight, 1), new AreaStep(AreaTurn.Left, 4), new AreaStep(AreaTurn.Straight, 1));

        Assert.Equal(new CatalogConnector(new GridCell(4, 0, 4), Direction.West, "platform-surface", ConnectorFlow.Out), layout.Shape.Connectors[1]);
        var line = layout.Variant.Line!;
        Assert.Equal((0.5, 0.0), line[0]);
        Assert.Equal(5.0, line[^1].X, 9);
        Assert.Equal(4.5, line[^1].Z, 9);
        Assert.True(layout.Turns);
        // Every point of the line lies on the floor.
        var floor = Floor(layout).ToHashSet();
        Assert.All(line.Skip(1).SkipLast(1), p => Assert.Contains(((int)Math.Floor(p.X), (int)Math.Floor(p.Z)), floor));
    }

    [Theory]
    [InlineData(0, 2, "An area is 1 to")]
    [InlineData(3, 2, "too tight")] // 1 extra cell inside a size-2 turn (radius 1.5)
    [InlineData(3, 3, null)]
    public void Turn_MustBeWiderThanTheBandInside(int width, int size, string? error)
    {
        var (layout, message) = AreaLayouts.Lay(Platform, width, [new AreaStep(AreaTurn.Left, size)]);
        if (error is null)
            Assert.NotNull(layout);
        else
            Assert.Contains(error, message);
    }

    [Fact]
    public void Shift_OffTheLine_IsRejected() =>
        Assert.Contains("A shift of 2", AreaLayouts.Lay(Platform, 3, [new AreaStep(AreaTurn.Straight, 2)], 2).Error);

    [Fact]
    public void Spec_RoundTripsAnAreaPiece()
    {
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces = [new SpecPiece { Area = "platform-area", X = 3, Y = 2, Z = 4, Direction = Direction.East, Width = 3, Shift = -1, Path = [new AreaStep(AreaTurn.Straight, 2), new AreaStep(AreaTurn.Right, 5)] }],
        };
        var json = SpecJson.WriteString(spec);
        Assert.Contains("\"right\": 5", json);
        var read = SpecJson.Read(json).Pieces[0];
        Assert.Equal(("platform-area", 3, -1), (read.Area, read.Width, read.Shift));
        Assert.Equal(spec.Pieces[0].Path, read.Path);
        Assert.Equal(json, SpecJson.WriteString(SpecJson.Read(json)));
    }

    [Theory]
    [InlineData("""{"block":"road-straight","x":0,"y":1,"z":0,"direction":"North","width":3}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","path":[{"straight":1}]}""", "spec.missing-field")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1,"left":2}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"up":1}]}""", "spec.unknown-field")]
    [InlineData("""{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"params":{},"path":[{"straight":1}]}""", "spec.invalid-value")]
    [InlineData("""{"area":"platform-area","block":"road-straight","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[{"straight":1}]}""", "spec.invalid-value")]
    public void Spec_RejectsBadAreaPieces(string piece, string checkId)
    {
        var json = """{"formatVersion":1,"environment":"Stadium","pieces":[""" + piece + "]}";
        Assert.Equal(checkId, Assert.Throws<SpecFormatException>(() => SpecJson.Read(json)).CheckId);
    }

    /// <summary>A generated fullspeed track (seed 7, 30 s): road onto the platform, three areas, off again.</summary>
    [Fact]
    public void AreaTrack_IsValid_AndDrivesAlongTheAreasLines()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        var result = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table);

        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
        var areas = spec.Pieces.Select((p, i) => (p, i)).Where(x => x.p.Area is not null).Select(x => x.i).ToList();
        Assert.Equal(3, areas.Count);
        // An area is driven along its own line: far longer than a cell, at full-speed.
        Assert.All(areas, i => Assert.True(result.Profile!.Pieces[i].Metres > 200, $"piece {i}: {result.Profile.Pieces[i].Metres} m"));
        Assert.All(areas, i => Assert.True(result.Profile!.Pieces[i].MinKmh > 250, $"piece {i}: {result.Profile.Pieces[i].MinKmh} km/h"));
    }

    [Fact]
    public void Builder_PutsTheFloorBlockOnEveryAreaCell()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, TrackTypeTestsData.Prefabs);

        var cells = spec.Pieces.Where(p => p.Area is not null)
            .Sum(p => AreaLayouts.Resolve(p, Stadium).Layout!.Variant.Blocks.Count);
        Assert.Equal(cells, blocks.Count(b => b.Name == "StadiumCircuitBase"));
        Assert.Equal(blocks.Count, blocks.Select(b => (b.X, b.Y, b.Z)).Distinct().Count());
    }

    [Theory]
    [InlineData("no-such-area", 3, "spec.unknown-area", "/pieces/4/area")]
    [InlineData("platform-area", 0, "spec.invalid-area", "/pieces/4/width")]
    public void Validator_ReportsBadAreas(string area, int width, string checkId, string path)
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        spec = spec.With(4, spec.Pieces[4] with { Area = area, Width = width });

        // The first error; the checkpoint after the broken piece is then unreachable too.
        var error = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs).Errors[0];
        Assert.Equal((checkId, path, 4), (error.CheckId, error.Path, error.PieceIndex));
    }

    [Fact]
    public void Validator_ReportsAnAreaOverlappingTheTrack()
    {
        var spec = ReadSpec("platform-area-test.spec.json");
        // Widen the first area so its band reaches over the road that leads onto the platform.
        spec = spec.With(4, spec.Pieces[4] with { Width = 12, Shift = 0 });

        Assert.Contains(TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs).Errors, e => e.PieceIndex == 4 || e.CheckId.StartsWith("track.", StringComparison.Ordinal));
    }
}

internal static class TrackTypeTestsData
{
    public static Core.Prefabs.PrefabLibrary Prefabs { get; } =
        Core.Prefabs.PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);
}
