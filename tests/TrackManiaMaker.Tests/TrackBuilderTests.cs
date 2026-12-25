using TrackManiaMaker.Cli;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

public class TrackBuilderTests
{
    private static string DataPath(params string[] parts) => Path.Combine([AppContext.BaseDirectory, .. parts]);

    private static BlockCatalog Stadium => CatalogJson.LoadForEnvironment(DataPath("data", "catalog"), "Stadium");

    private static TrackSpec ReferenceSpec => SpecJson.Read(File.ReadAllBytes(DataPath("testdata", "specs", "reference-stadium.spec.json")));

    private static SpecPiece Piece(string block, int z) =>
        new() { Block = block, X = 16, Y = 1, Z = z, Direction = Direction.North };

    /// <summary>The demo track (start, 3 straights, finish) written as a spec.</summary>
    private static TrackSpec DemoSpec => new()
    {
        Environment = "Stadium",
        Pieces =
        [
            Piece("road-start", 13), Piece("road-straight", 14), Piece("road-straight", 15),
            Piece("road-straight", 16), Piece("road-finish", 17),
        ],
    };

    [Fact]
    public void DemoSpec_BuildsTheDemoTrack()
    {
        // DemoTrack equals the user's hand-built straight (MapIoTests), so this does too, but for the looks of the road.
        Assert.Equal(DemoTrack.Create(straights: 3).Select(WithoutLook), TrackBuilder.ToBlocks(DemoSpec, Stadium).Select(WithoutLook));
    }

    /// <summary>The editor picks a block's look (sub-variant) at random (decision 224), so maps are compared without it.</summary>
    private static MapBlock WithoutLook(MapBlock block) => block with { SubVariant = 0 };

    [Fact]
    public void StraightRoad_OnTheGround_VariesItsLook()
    {
        var spec = DemoSpec with { Pieces = [Piece("road-start", 10), .. Enumerable.Range(11, 8).Select(z => Piece("road-straight", z)), Piece("road-finish", 19)] };

        var blocks = TrackBuilder.ToBlocks(spec, Stadium);

        // Every look the editor uses, and the same ones each time.
        Assert.Equal([0, 1, 2, 3], blocks.Where(b => b.Name == "StadiumRoadMain").Select(b => (int)b.SubVariant).Distinct().Order());
        Assert.All(blocks.Where(b => b.Name != "StadiumRoadMain"), b => Assert.Equal(0, b.SubVariant));
        Assert.Equal(blocks, TrackBuilder.ToBlocks(spec, Stadium));
    }

    [Fact]
    public void StraightRoad_OffTheGround_HasOneLook()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(DataPath("testdata", "specs", "slopes-test.spec.json")));

        var raised = TrackBuilder.ToBlocks(spec, Stadium).Where(b => b.Name == "StadiumRoadMain" && !b.IsGround).ToList();

        Assert.NotEmpty(raised);
        Assert.All(raised, b => Assert.Equal(0, b.SubVariant));
    }

    [Fact]
    public void ReferenceSpec_BuildsTheReferenceMap()
    {
        var expected = MapReader.Read(DataPath("testdata", "reference-stadium.Challenge.Gbx")).Blocks;

        var built = TrackBuilder.ToBlocks(ReferenceSpec, Stadium);

        // The map file stores blocks in its own order, so match them by position.
        Assert.Equal(expected.Count, built.Count);
        foreach (var block in built)
        {
            var want = expected.Single(b => (b.X, b.Y, b.Z) == (block.X, block.Y, block.Z));
            Assert.Equal(WithoutLook(want), WithoutLook(block));
        }
    }

    [Fact]
    public void CurvesTestSpec_Builds()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(DataPath("testdata", "specs", "curves-test.spec.json")));

        var blocks = TrackBuilder.ToBlocks(spec, Stadium);

        Assert.Equal(18, blocks.Count);
        Assert.Equal(4, blocks.Count(b => b.Name == "StadiumRoadMainGTCurve2"));
    }

    [Fact]
    public void SlopesTestSpec_Builds()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(DataPath("testdata", "specs", "slopes-test.spec.json")));

        var blocks = TrackBuilder.ToBlocks(spec, Stadium);

        Assert.Equal(19, blocks.Count);
        Assert.Equal(5, blocks.Max(b => b.Y));
        Assert.Equal(blocks.Count(b => b.Y == 1), blocks.Count(b => b.IsGround));
    }

    [Fact]
    public void BlocksAboveGround_HaveNoGroundFlag()
    {
        var spec = DemoSpec with { Pieces = [.. DemoSpec.Pieces.Select(p => p with { Y = 5 })] };

        Assert.All(TrackBuilder.ToBlocks(spec, Stadium), b => Assert.False(b.IsGround));
    }

    /// <summary>The user's editor map (task L3): start + free wheel at x 16, and their own lone free wheel at x 17, all 8 levels up.</summary>
    private static IReadOnlyList<MapBlock> OpenEndMap =>
        MapReader.Read(DataPath("testdata", "reference-stadium-open-end.Challenge.Gbx")).Blocks;

    private static SpecPiece AirPiece(string block, int x, int z) =>
        new() { Block = block, X = x, Y = 9, Z = z, Direction = Direction.North };

    [Fact]
    public void OpenRoadEnd_GetsTheEditorsClip()
    {
        var spec = DemoSpec with { Pieces = [AirPiece("road-start", 16, 16), AirPiece("road-free-wheel", 16, 17)] };

        var built = TrackBuilder.ToBlocks(spec, Stadium);

        // The map's x 16 is ours, written before L3 without a clip; the editor's clip beyond the user's piece shows the one it needs.
        var expected = OpenEndMap.Where(b => b.X == 16).Append(OpenEndMap.Single(b => b is { IsClip: true, Z: 18 }) with { X = 16 });
        Assert.Equal(expected.OrderBy(b => b.Z), built.OrderBy(b => b.Z));
    }

    [Fact]
    public void LoneRoadPiece_GetsAClipOnBothEnds_AsTheEditor()
    {
        var spec = DemoSpec with { Pieces = [AirPiece("road-free-wheel", 17, 17)] };

        var built = TrackBuilder.ToBlocks(spec, Stadium);

        Assert.Equal(OpenEndMap.Where(b => b.X == 17).OrderBy(b => b.Z), built.OrderBy(b => b.Z));
    }

    [Fact]
    public void JoinedRoadEnds_GetNoClip()
    {
        Assert.DoesNotContain(TrackBuilder.ToBlocks(DemoSpec, Stadium), b => b.IsClip);
        Assert.DoesNotContain(TrackBuilder.ToBlocks(ReferenceSpec, Stadium), b => b.IsClip);
    }

    [Fact]
    public void CatalogWithoutOpenEndClip_AddsNone()
    {
        var spec = DemoSpec with { Pieces = [AirPiece("road-free-wheel", 17, 17)] };

        Assert.DoesNotContain(TrackBuilder.ToBlocks(spec, Stadium with { OpenEndClip = null }), b => b.IsClip);
    }

    [Fact]
    public void UnknownBlock_IsAnError()
    {
        var spec = DemoSpec with { Pieces = [Piece("road-start", 1), Piece("road-loop", 2)] };

        var e = Assert.Throws<BuildException>(() => TrackBuilder.ToBlocks(spec, Stadium));

        Assert.Equal("build.unknown-block", e.CheckId);
        Assert.Equal(1, e.PieceIndex);
    }

    [Fact]
    public void UnknownPrefab_IsAnError()
    {
        var spec = DemoSpec with { Pieces = [new SpecPiece { Prefab = "curve", X = 1, Y = 1, Z = 1, Direction = Direction.North }] };

        Assert.Equal("build.unknown-prefab", Assert.Throws<BuildException>(() => TrackBuilder.ToBlocks(spec, Stadium)).CheckId);
    }

    [Fact]
    public void WrongEnvironment_IsAnError()
    {
        var spec = DemoSpec with { Environment = "Desert" };

        Assert.Equal("build.environment", Assert.Throws<BuildException>(() => TrackBuilder.ToBlocks(spec, Stadium)).CheckId);
    }

    [Fact]
    public void UidSeed_DependsOnlyOnTheSpec()
    {
        Assert.Equal(TrackBuilder.UidSeed(ReferenceSpec), TrackBuilder.UidSeed(ReferenceSpec));
        Assert.NotEqual(TrackBuilder.UidSeed(ReferenceSpec), TrackBuilder.UidSeed(DemoSpec));
    }

    [Fact]
    public void BuildCommand_WritesTheSameMapTwice()
    {
        using var dir = new TempDir();
        var specPath = DataPath("testdata", "specs", "reference-stadium.spec.json");
        var first = dir.File("a.Challenge.Gbx");
        var second = dir.File("b.Challenge.Gbx");

        Assert.Equal(0, TestData.RunCli("build", specPath, "--output", first).ExitCode);
        Assert.Equal(0, TestData.RunCli("build", specPath, "--output", second).ExitCode);

        Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        var map = MapReader.Read(first);
        Assert.Equal("TMMakerTest", map.Name);
        Assert.Equal(6, map.Blocks.Count);
    }

    [Fact]
    public void BuildCommand_ReportsSpecErrors()
    {
        using var dir = new TempDir();
        var specPath = dir.File("bad.spec.json");
        File.WriteAllText(specPath, """{ "formatVersion": 1, "environment": "Stadium", "pieces": [], "colour": 1 }""");

        var (exitCode, output, error) = TestData.RunCli("build", specPath, "--output", dir.File("x.Gbx"));

        Assert.Equal(CliApp.InvalidTrackExitCode, exitCode);
        Assert.Contains("spec.unknown-field", output);
        Assert.Contains("Not built", error);
    }

    [Theory]
    [InlineData("my-track.spec.json", "my-track")]
    [InlineData("my-track.json", "my-track")]
    [InlineData("v1.2 test.json", "v1.2 test")]
    public void MapName_FromFileName(string file, string name) => Assert.Equal(name, CliApp.MapNameFromFile(file));
}
