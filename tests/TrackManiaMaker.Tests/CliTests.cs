using System.CommandLine;
using TrackManiaMaker.Cli;

namespace TrackManiaMaker.Tests;

public class CliTests
{
    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var config = new InvocationConfiguration { Output = output, Error = error };
        var exitCode = CliApp.BuildRootCommand().Parse(args).Invoke(config);
        return (exitCode, output.ToString(), error.ToString());
    }

    [Fact]
    public void Help_ListsAllCommands()
    {
        var (exitCode, output, _) = Run("--help");

        Assert.Equal(0, exitCode);
        Assert.Contains("generate", output);
        Assert.Contains("validate", output);
        Assert.Contains("build", output);
    }

    [Theory]
    [InlineData("generate")]
    [InlineData("validate")]
    [InlineData("build")]
    [InlineData("simulate")]
    [InlineData("import")]
    [InlineData("analyze-replay")]
    [InlineData("survey")]
    public void CommandHelp_Works(string command)
    {
        var (exitCode, output, _) = Run(command, "--help");

        Assert.Equal(0, exitCode);
        Assert.Contains(command, output);
    }

    [Fact]
    public void Simulate_PrintsTheSpeedProfile()
    {
        var spec = Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "slopes-test.spec.json");

        var (exitCode, output, _) = Run("simulate", spec);

        Assert.Equal(0, exitCode);
        Assert.Contains("\"estimatedSeconds\"", output);
        Assert.Contains("\"flights\"", output);
    }

    [Fact]
    public void Validate_IncludesPhysics()
    {
        var spec = Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "real", "trackmaster-014.spec.json");

        var (exitCode, output, _) = Run("validate", spec);

        Assert.Equal(0, exitCode);
        Assert.Contains("\"estimatedSeconds\"", output);
    }

    [Fact]
    public void MissingRequiredOption_IsAParseError()
    {
        var parseResult = CliApp.BuildRootCommand().Parse(["generate", "--seed", "42"]);

        Assert.NotEmpty(parseResult.Errors);
    }

    [Fact]
    public void BuildDemo_WritesReadableMap()
    {
        var path = Path.Combine(Path.GetTempPath(), $"tmm-demo-{Guid.NewGuid():N}.Challenge.Gbx");
        try
        {
            var (exitCode, output, _) = Run("build", "--demo", "--output", path);

            Assert.Equal(0, exitCode);
            Assert.Contains(path, output);
            var map = TrackManiaMaker.Core.Maps.MapReader.Read(path);
            Assert.Equal(CliApp.DemoStraights + 2, map.Blocks.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Build_WithoutSpecOrDemo_IsAUsageError()
    {
        var (exitCode, _, error) = Run("build", "--output", "track.Gbx");

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains("--demo", error);
    }

    [Fact]
    public void Survey_MissingBlocksFile_IsAUsageError()
    {
        var output = Path.Combine(Path.GetTempPath(), $"tmm-survey-{Guid.NewGuid():N}.json");
        var missingBlocks = Path.Combine(Path.GetTempPath(), $"tmm-missing-{Guid.NewGuid():N}.json");

        var (exitCode, _, error) = Run("survey", "--output", output, "--blocks", missingBlocks);

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains(missingBlocks, error);
        Assert.False(File.Exists(output));
    }
}
