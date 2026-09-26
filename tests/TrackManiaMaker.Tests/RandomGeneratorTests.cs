using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class RandomGeneratorTests
{
    private static PhysicsTable Physics => PhysicsTestData.Table;

    private static TrackSpec Generate(int seed, int seconds) => RandomGenerator.Generate(Stadium, Physics, seed, seconds);

    /// <summary>
    /// Every track passes all checks, physics included, and its simulated run takes at least
    /// the wanted time and not much more (the last piece and the finish add a little).
    /// </summary>
    [Theory]
    [InlineData(1, 25)]
    [InlineData(10, 25)]
    [InlineData(30, 10)]
    [InlineData(60, 2)] // each step simulates the whole track so far, so long tracks take longer
    public void ManySeeds_GiveValidTracksOfTheRightTime(int seconds, int seeds)
    {
        for (var seed = 0; seed < seeds; seed++)
        {
            var spec = Generate(seed, seconds);

            var result = TrackValidator.Validate(spec, Stadium, physics: Physics);
            Assert.True(result.Valid && result.Warnings.Count == 0, $"seed {seed}: {ValidationJson.WriteString(result)}");
            Assert.InRange(result.Profile!.Seconds, seconds, seconds + 8); // the last piece can be a long GT curve
        }
    }

    [Fact]
    public void SameSeed_SameSpec_ByteForByte()
    {
        var a = SpecJson.Write(Generate(12345, 25));
        var b = SpecJson.Write(Generate(12345, 25));

        Assert.Equal(a, b);
    }

    [Fact]
    public void DifferentSeeds_DifferentTracks() =>
        Assert.NotEqual(SpecJson.WriteString(Generate(1, 20)), SpecJson.WriteString(Generate(2, 20)));

    [Fact]
    public void Spec_RecordsHowToMakeItAgain()
    {
        var spec = Generate(7, 12);

        Assert.Equal(RandomGenerator.Name, spec.Generator!.Name);
        Assert.Equal(RandomGenerator.Version, spec.Generator.Version);
        Assert.Equal(7, spec.Generator.Seed);
        Assert.Equal(12, spec.Generator.Options!["time"].Number);
        Assert.Equal("Stadium", spec.Environment);
    }

    [Fact]
    public void UsesDifferentKindsOfBlocks()
    {
        var used = Enumerable.Range(0, 10).SelectMany(seed => Generate(seed, 30).Pieces).Select(p => p.Block).ToHashSet();

        Assert.Contains("road-curve-gt2", used);
        Assert.Contains("road-corner", used);
        Assert.Contains("road-slope-crest", used);
        Assert.Contains("road-curve-gt5", used);
        Assert.Contains("road-checkpoint", used);
        Assert.Contains("road-slope-straight", used);
    }

    [Fact]
    public void NoTime_IsAnError() =>
        Assert.Throws<GenerationException>(() => Generate(1, 0));

    [Fact]
    public void Impossible_FailsWithAClearError()
    {
        // a catalog with only start and finish can't make a track that takes 10 s
        var catalog = Stadium with { Blocks = [.. Stadium.Blocks.Where(b => b.Role is BlockRole.Start or BlockRole.Finish)] };

        var e = Assert.Throws<GenerationException>(() => RandomGenerator.Generate(catalog, Physics, 1, 10));

        Assert.Contains("seed 1", e.Message);
    }

    /// <summary>
    /// Without the physics rules the random walk would put curves right behind crests;
    /// with them, no generated track does (task 7.6).
    /// </summary>
    [Fact]
    public void GeneratedTracks_NeverFlyIntoCurves()
    {
        var flights = 0;
        for (var seed = 0; seed < 10; seed++)
        {
            var profile = TrackPhysics.Simulate(Generate(seed, 30), Stadium, Physics)!;
            Assert.Empty(profile.Problems);
            Assert.All(profile.Flights, f => Assert.Null(f.CurveHit));
            flights += profile.Flights.Count;
        }
        Assert.True(flights > 0); // crests still launch the car, just not into curves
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
                Assert.Equal(0, Run("generate", "--environment", "Stadium", "--seed", "42", "--time", "15", "--output", spec).ExitCode);
                Assert.Equal(0, Run("build", spec, "--output", map).ExitCode);
            }

            Assert.Equal(File.ReadAllBytes(maps[0]), File.ReadAllBytes(maps[1]));
            Assert.True(TrackManiaMaker.Core.Maps.MapReader.Read(maps[0]).Blocks.Count > 5); // a prefab piece (e.g. a loop) is several blocks
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void UnknownTrackType_IsAUsageError()
    {
        var (exitCode, error) = Run("generate", "--environment", "Stadium", "--seed", "1", "--type", "dirt", "--output", Path.Combine(Path.GetTempPath(), "unused.json"));

        Assert.Equal(TrackManiaMaker.Cli.CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains("fullspeed, tech", error);
    }

    [Theory]
    [InlineData("Desert", "0")]
    [InlineData("Stadium", "-1")]
    public void BadInput_IsAUsageError(string environment, string seed) =>
        Assert.Equal(TrackManiaMaker.Cli.CliApp.UsageErrorExitCode,
            Run("generate", "--environment", environment, "--seed", seed, "--output", Path.Combine(Path.GetTempPath(), "unused.json")).ExitCode);
}
