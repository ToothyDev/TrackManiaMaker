using TrackManiaMaker.Cli;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Generation;
using static TrackManiaMaker.Tests.TestData;

namespace TrackManiaMaker.Tests;

public class CliTests
{
    [Fact]
    public void Help_ListsAllCommands()
    {
        var (exitCode, output, _) = RunCli("--help");

        Assert.Equal(0, exitCode);
        Assert.Contains("generate", output);
        Assert.Contains("validate", output);
        Assert.Contains("build", output);
    }

    [Fact]
    public void Version_ShowsTheProgramsAndTheGenerators()
    {
        var (exitCode, output, _) = RunCli("--version");

        Assert.Equal(0, exitCode);
        Assert.Equal([$"TrackManiaMaker {AppInfo.Version}", $"Generator {RandomGenerator.Version}"],
            output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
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
        var (exitCode, output, _) = RunCli(command, "--help");

        Assert.Equal(0, exitCode);
        Assert.Contains(command, output);
    }

    [Fact]
    public void Simulate_PrintsTheSpeedProfile()
    {
        var spec = PathTo("testdata", "specs", "slopes-test.spec.json");

        var (exitCode, output, _) = RunCli("simulate", spec);

        Assert.Equal(0, exitCode);
        Assert.Contains("\"estimatedSeconds\"", output);
        Assert.Contains("\"flights\"", output);
    }

    [Fact]
    public void Validate_IncludesPhysics()
    {
        var spec = PathTo("testdata", "specs", "real", "trackmaster-014.spec.json");

        var (exitCode, output, _) = RunCli("validate", spec);

        Assert.Equal(0, exitCode);
        Assert.Contains("\"estimatedSeconds\"", output);
    }

    [Theory]
    [InlineData("generate", "--seed", "42")]
    [InlineData("generate", "--no-such-option")]
    [InlineData("no-such-command")]
    [InlineData]
    public void WhatCantBeUnderstood_IsAUsageError(params string[] args)
    {
        var (exitCode, _, error) = RunCli(args);

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("generate", "--help")]
    [InlineData("--version")]
    public void HelpAndVersion_Succeed(params string[] args) => Assert.Equal(0, RunCli(args).ExitCode);

    [Fact]
    public void BuildDemo_WritesReadableMap()
    {
        using var dir = new TempDir();
        var path = dir.File("demo.Challenge.Gbx");

        var (exitCode, output, _) = RunCli("build", "--demo", "--output", path);

        Assert.Equal(0, exitCode);
        Assert.Contains(path, output);
        var map = TrackManiaMaker.Core.Maps.MapReader.Read(path);
        Assert.Equal(CliApp.DemoStraights + 2, map.Blocks.Count);
    }

    [Fact]
    public void Build_WithoutSpecOrDemo_IsAUsageError()
    {
        var (exitCode, _, error) = RunCli("build", "--output", "track.Gbx");

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains("--demo", error);
    }

    [Fact]
    public void Survey_MissingBlocksFile_IsAUsageError()
    {
        using var dir = new TempDir();
        var (output, missingBlocks) = (dir.File("survey.json"), dir.File("missing.json"));

        var (exitCode, _, error) = RunCli("survey", "--output", output, "--blocks", missingBlocks);

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains(missingBlocks, error);
        Assert.False(File.Exists(output));
    }
}
