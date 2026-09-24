using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class RandomGeneratorTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(60)]
    public void ManySeeds_GiveValidTracksOfTheRightLength(int length)
    {
        for (var seed = 0; seed < 25; seed++)
        {
            var spec = RandomGenerator.Generate(Stadium, seed, length);

            Assert.Equal(length, spec.Pieces.Count);
            var result = TrackValidator.Validate(spec, Stadium);
            Assert.True(result.Valid && result.Warnings.Count == 0, $"seed {seed}: {ValidationJson.WriteString(result)}");
        }
    }

    [Fact]
    public void SameSeed_SameSpec_ByteForByte()
    {
        var a = SpecJson.Write(RandomGenerator.Generate(Stadium, 12345, 25));
        var b = SpecJson.Write(RandomGenerator.Generate(Stadium, 12345, 25));

        Assert.Equal(a, b);
    }

    [Fact]
    public void DifferentSeeds_DifferentTracks() =>
        Assert.NotEqual(SpecJson.WriteString(RandomGenerator.Generate(Stadium, 1, 20)), SpecJson.WriteString(RandomGenerator.Generate(Stadium, 2, 20)));

    [Fact]
    public void Spec_RecordsHowToMakeItAgain()
    {
        var spec = RandomGenerator.Generate(Stadium, 7, 12);

        Assert.Equal(RandomGenerator.Name, spec.Generator!.Name);
        Assert.Equal(RandomGenerator.Version, spec.Generator.Version);
        Assert.Equal(7, spec.Generator.Seed);
        Assert.Equal(12, spec.Generator.Options!["length"].Number);
        Assert.Equal("Stadium", spec.Environment);
    }

    [Fact]
    public void UsesDifferentKindsOfBlocks()
    {
        var used = Enumerable.Range(0, 10).SelectMany(seed => RandomGenerator.Generate(Stadium, seed, 30).Pieces).Select(p => p.Block).ToHashSet();

        Assert.Contains("road-curve-gt2", used);
        Assert.Contains("road-curve-gt5", used);
        Assert.Contains("road-checkpoint", used);
        Assert.Contains("road-slope-straight", used);
    }

    [Fact]
    public void TooShort_IsAnError() =>
        Assert.Throws<GenerationException>(() => RandomGenerator.Generate(Stadium, 1, 1));

    [Fact]
    public void Impossible_FailsWithAClearError()
    {
        // a catalog with only start and finish can't make a 3-piece track
        var catalog = Stadium with { Blocks = [.. Stadium.Blocks.Where(b => b.Role is BlockRole.Start or BlockRole.Finish)] };

        var e = Assert.Throws<GenerationException>(() => RandomGenerator.Generate(catalog, 1, 3));

        Assert.Contains("seed 1", e.Message);
    }
}

public class GenerateCommandTests
{
    private static (int ExitCode, string Error) Run(params string[] args)
    {
        var error = new StringWriter();
        var exitCode = TrackManiaMaker.Cli.CliApp.BuildRootCommand().Parse(args)
            .Invoke(new System.CommandLine.InvocationConfiguration { Output = new StringWriter(), Error = error });
        return (exitCode, error.ToString());
    }

    [Fact]
    public void Generate_ThenBuild_SameSeedSameMapBytes()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"tmm-gen-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string[] maps = [Path.Combine(dir, "a.Challenge.Gbx"), Path.Combine(dir, "b.Challenge.Gbx")];
            foreach (var (map, i) in maps.Select((m, i) => (m, i)))
            {
                var spec = Path.Combine(dir, $"{i}.spec.json");
                Assert.Equal(0, Run("generate", "--environment", "Stadium", "--seed", "42", "--length", "15", "--output", spec).ExitCode);
                Assert.Equal(0, Run("build", spec, "--output", map).ExitCode);
            }

            Assert.Equal(File.ReadAllBytes(maps[0]), File.ReadAllBytes(maps[1]));
            // 15 pieces; a prefab piece (e.g. a loop) is several blocks
            Assert.InRange(TrackManiaMaker.Core.Maps.MapReader.Read(maps[0]).Blocks.Count, 15, 30);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData("Desert", "0")]
    [InlineData("Stadium", "-1")]
    public void BadInput_IsAUsageError(string environment, string seed) =>
        Assert.Equal(TrackManiaMaker.Cli.CliApp.UsageErrorExitCode,
            Run("generate", "--environment", environment, "--seed", seed, "--output", Path.Combine(Path.GetTempPath(), "unused.json")).ExitCode);
}
