using System.CommandLine;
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
    public void DemoSpec_BuildsExactlyTheDemoTrack()
    {
        // DemoTrack equals the user's hand-built straight (MapIoTests), so this does too.
        Assert.Equal(DemoTrack.Create(straights: 3), TrackBuilder.ToBlocks(DemoSpec, Stadium));
    }

    [Fact]
    public void ReferenceSpec_BuildsTheReferenceMap_ExceptOneSubVariant()
    {
        var expected = MapReader.Read(DataPath("testdata", "reference-stadium.Challenge.Gbx")).Blocks;

        var built = TrackBuilder.ToBlocks(ReferenceSpec, Stadium);

        // The map file stores blocks in its own order, so match them by position.
        Assert.Equal(expected.Count, built.Count);
        foreach (var block in built)
        {
            var want = expected.Single(b => (b.X, b.Y, b.Z) == (block.X, block.Y, block.Z));
            // Known difference (open question 2): the editor stored sub-variant 3 on the
            // straight right after the start; the builder's rule gives 2.
            if ((block.X, block.Z) == (19, 17))
                want = want with { SubVariant = TrackBuilder.SubVariantRunEnd };
            Assert.Equal(want, block);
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
        var dir = Path.Combine(Path.GetTempPath(), $"tmm-build-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var specPath = DataPath("testdata", "specs", "reference-stadium.spec.json");
            var first = Path.Combine(dir, "a.Challenge.Gbx");
            var second = Path.Combine(dir, "b.Challenge.Gbx");

            Assert.Equal(0, Run("build", specPath, "--output", first));
            Assert.Equal(0, Run("build", specPath, "--output", second));

            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
            var map = MapReader.Read(first);
            Assert.Equal("TMMakerTest", map.Name);
            Assert.Equal(6, map.Blocks.Count);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BuildCommand_ReportsSpecErrors()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"tmm-build-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var specPath = Path.Combine(dir, "bad.spec.json");
            File.WriteAllText(specPath, """{ "formatVersion": 1, "environment": "Stadium", "pieces": [], "colour": 1 }""");
            var output = new StringWriter();
            var error = new StringWriter();

            var exitCode = CliApp.BuildRootCommand().Parse(["build", specPath, "--output", Path.Combine(dir, "x.Gbx")])
                .Invoke(new InvocationConfiguration { Output = output, Error = error });

            Assert.Equal(CliApp.InvalidTrackExitCode, exitCode);
            Assert.Contains("spec.unknown-field", output.ToString());
            Assert.Contains("Not built", error.ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("my-track.spec.json", "my-track")]
    [InlineData("my-track.json", "my-track")]
    [InlineData("v1.2 test.json", "v1.2 test")]
    public void MapName_FromFileName(string file, string name) => Assert.Equal(name, CliApp.MapNameFromFile(file));

    private static int Run(params string[] args) =>
        CliApp.BuildRootCommand().Parse(args).Invoke(new InvocationConfiguration { Output = new StringWriter(), Error = new StringWriter() });
}
