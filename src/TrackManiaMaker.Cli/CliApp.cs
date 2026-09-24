using System.CommandLine;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Cli;

/// <summary>Defines the command-line interface: <c>generate</c>, <c>validate</c>, <c>build</c>.</summary>
public static class CliApp
{
    public const int NotImplementedExitCode = 1;
    public const int UsageErrorExitCode = 2;

    /// <summary>The demo track is data-free by design (task 1.3); the catalog replaces it in Phase 3.</summary>
    private const string DemoEnvironment = "Stadium";
    public const int DemoStraights = 3;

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
        var spec = new Argument<FileInfo?>("spec") { Description = "Track spec (JSON) to build.", Arity = ArgumentArity.ZeroOrOne };
        var output = new Option<FileInfo>("--output", "-o") { Description = "Where to write the map (.Gbx).", Required = true };
        var demo = new Option<bool>("--demo") { Description = $"Ignore the spec and build a fixed demo track (start, {DemoStraights} straights, finish)." };

        var command = new Command("build", "Build a .Gbx map from a track spec.") { spec, output, demo };
        command.SetAction(parseResult =>
        {
            if (!parseResult.GetValue(demo))
            {
                if (parseResult.GetValue(spec) is null)
                {
                    parseResult.InvocationConfiguration.Error.WriteLine("Give a spec file to build, or use --demo.");
                    return UsageErrorExitCode;
                }
                return NotImplemented(parseResult);
            }

            var outputFile = parseResult.GetRequiredValue(output);
            MapWriter.Write(TemplatePath(DemoEnvironment), outputFile.FullName, "TrackManiaMaker demo",
                DemoTrack.Create(DemoStraights), uidSeed: 0);
            parseResult.InvocationConfiguration.Output.WriteLine($"Wrote demo map to {outputFile.FullName}");
            return 0;
        });
        return command;
    }

    /// <summary>Template map for an environment, shipped in <c>data/templates/</c> next to the executable.</summary>
    public static string TemplatePath(string environment) =>
        Path.Combine(AppContext.BaseDirectory, "data", "templates", $"{environment}.Challenge.Gbx");

    private static int NotImplemented(ParseResult parseResult)
    {
        parseResult.InvocationConfiguration.Error.WriteLine($"'{parseResult.CommandResult.Command.Name}' is not implemented yet.");
        return NotImplementedExitCode;
    }
}
