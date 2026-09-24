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
    public void CommandHelp_Works(string command)
    {
        var (exitCode, output, _) = Run(command, "--help");

        Assert.Equal(0, exitCode);
        Assert.Contains(command, output);
    }

    [Theory]
    [InlineData("generate", "--environment", "Stadium", "--seed", "42", "--output", "track.json")]
    [InlineData("validate", "track.json")]
    [InlineData("build", "track.json", "--output", "track.Gbx")]
    public void Commands_ParseArgs_AndReportNotImplemented(params string[] args)
    {
        var (exitCode, _, error) = Run(args);

        Assert.Equal(CliApp.NotImplementedExitCode, exitCode);
        Assert.Contains("not implemented", error);
    }

    [Fact]
    public void MissingRequiredOption_IsAParseError()
    {
        var parseResult = CliApp.BuildRootCommand().Parse(["generate", "--seed", "42"]);

        Assert.NotEmpty(parseResult.Errors);
    }
}
