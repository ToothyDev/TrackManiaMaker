using System.CommandLine;
using TrackManiaMaker.Core;

namespace TrackManiaMaker.Cli;

/// <summary>Defines the command-line interface: <c>generate</c>, <c>validate</c>, <c>build</c>.</summary>
public static class CliApp
{
    public const int NotImplementedExitCode = 1;

    public static RootCommand BuildRootCommand()
    {
        var root = new RootCommand($"{AppInfo.Name}: procedural track generator for TrackMania Nations Forever.");
        root.Subcommands.Add(BuildGenerateCommand());
        root.Subcommands.Add(BuildValidateCommand());
        root.Subcommands.Add(BuildBuildCommand());
        return root;
    }

    private static Command BuildGenerateCommand()
    {
        var environment = new Option<string>("--environment") { Description = "Game environment (from the catalog).", Required = true };
        var seed = new Option<int>("--seed") { Description = "Random seed; same seed + inputs = same track.", Required = true };
        var length = new Option<int>("--length") { Description = "Target track length (piece count for now)." };
        var output = new Option<FileInfo>("--output", "-o") { Description = "Where to write the track spec (JSON).", Required = true };

        var command = new Command("generate", "Generate a random track spec.") { environment, seed, length, output };
        command.SetAction(NotImplemented);
        return command;
    }

    private static Command BuildValidateCommand()
    {
        var spec = new Argument<FileInfo>("spec") { Description = "Track spec (JSON) to validate." };

        var command = new Command("validate", "Validate a track spec and print the result as JSON.") { spec };
        command.SetAction(NotImplemented);
        return command;
    }

    private static Command BuildBuildCommand()
    {
        var spec = new Argument<FileInfo>("spec") { Description = "Track spec (JSON) to build." };
        var output = new Option<FileInfo>("--output", "-o") { Description = "Where to write the map (.Gbx).", Required = true };

        var command = new Command("build", "Build a .Gbx map from a track spec.") { spec, output };
        command.SetAction(NotImplemented);
        return command;
    }

    private static int NotImplemented(ParseResult parseResult)
    {
        parseResult.InvocationConfiguration.Error.WriteLine($"'{parseResult.CommandResult.Command.Name}' is not implemented yet.");
        return NotImplementedExitCode;
    }
}
