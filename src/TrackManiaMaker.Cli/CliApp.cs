using System.CommandLine;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Cli;

/// <summary>
/// Defines the command-line interface: <c>generate</c>, <c>validate</c>, <c>build</c>, and the
/// data tool <c>extract-blocks</c>.
/// </summary>
public static class CliApp
{
    public const int NotImplementedExitCode = 1;
    public const int UsageErrorExitCode = 2;
    public const int ErrorExitCode = 3;

    /// <summary>The demo track is data-free by design (task 1.3); the catalog replaces it in Phase 3.</summary>
    private const string DemoEnvironment = "Stadium";
    public const int DemoStraights = 3;

    public static RootCommand BuildRootCommand()
    {
        var root = new RootCommand($"{AppInfo.Name}: procedural track generator for TrackMania Nations Forever.");
        root.Subcommands.Add(BuildGenerateCommand());
        root.Subcommands.Add(BuildValidateCommand());
        root.Subcommands.Add(BuildBuildCommand());
        root.Subcommands.Add(BuildExtractBlocksCommand());
        return root;
    }

    private static Command BuildExtractBlocksCommand()
    {
        var packs = new Option<DirectoryInfo>("--packs") { Description = "The game's Packs folder (holds packlist.dat and the .pak files).", Required = true };
        var output = new Option<FileInfo>("--output", "-o") { Description = "Where to write the block data (JSON).", Required = true };

        var command = new Command("extract-blocks", "Read block data (cells, clips, prices) from the game's .pak files into JSON.") { packs, output };
        command.SetAction(parseResult =>
        {
            var packsDir = parseResult.GetRequiredValue(packs);
            var outputFile = parseResult.GetRequiredValue(output);
            var log = parseResult.InvocationConfiguration.Output;
            BlockInfoDump dump;
            try
            {
                dump = BlockInfoExtractor.Extract(packsDir.FullName, log);
            }
            catch (FileNotFoundException e)
            {
                parseResult.InvocationConfiguration.Error.WriteLine(e.Message);
                return UsageErrorExitCode;
            }
            catch (Exception e)
            {
                parseResult.InvocationConfiguration.Error.WriteLine($"Could not read the packs: {e.GetType().Name}: {e.Message}");
                return ErrorExitCode;
            }

            File.WriteAllBytes(outputFile.FullName, BlockInfoDumpJson.Write(dump));
            var failed = dump.Blocks.Count(b => b.Error is not null) + dump.Paks.Count(p => p.Error is not null);
            log.WriteLine($"Wrote {dump.Blocks.Count} blocks from {dump.Paks.Count} paks to {outputFile.FullName}" +
                (failed > 0 ? $" ({failed} errors, see \"error\" fields)" : ""));
            return 0;
        });
        return command;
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
                if (parseResult.GetValue(spec) is not { } specFile)
                {
                    parseResult.InvocationConfiguration.Error.WriteLine("Give a spec file to build, or use --demo.");
                    return UsageErrorExitCode;
                }
                return BuildSpec(parseResult, specFile, parseResult.GetRequiredValue(output));
            }

            var outputFile = parseResult.GetRequiredValue(output);
            MapWriter.Write(TemplatePath(DemoEnvironment), outputFile.FullName, "TrackManiaMaker demo",
                DemoTrack.Create(DemoStraights), uidSeed: 0);
            parseResult.InvocationConfiguration.Output.WriteLine($"Wrote demo map to {outputFile.FullName}");
            return 0;
        });
        return command;
    }

    /// <summary>
    /// Builds a spec into a map. Not validated yet: the validator (Phase 4) will be run here
    /// first, and invalid specs refused (decision 51).
    /// </summary>
    private static int BuildSpec(ParseResult parseResult, FileInfo specFile, FileInfo outputFile)
    {
        var error = parseResult.InvocationConfiguration.Error;
        try
        {
            var trackSpec = SpecJson.Read(File.ReadAllBytes(specFile.FullName));
            var catalog = CatalogJson.LoadForEnvironment(CatalogDirectory, trackSpec.Environment);
            var blocks = TrackBuilder.ToBlocks(trackSpec, catalog);
            var name = trackSpec.Name ?? MapNameFromFile(specFile.Name);
            MapWriter.Write(TemplatePath(trackSpec.Environment), outputFile.FullName, name, blocks, TrackBuilder.UidSeed(trackSpec));
            parseResult.InvocationConfiguration.Output.WriteLine($"Wrote map '{name}' ({blocks.Count} blocks) to {outputFile.FullName}");
            return 0;
        }
        catch (SpecFormatException e)
        {
            error.WriteLine($"Spec error {e.CheckId} at '{e.Path}': {e.Message}");
        }
        catch (CatalogFormatException e)
        {
            error.WriteLine($"Catalog error {e.CheckId} at '{e.Path}': {e.Message}");
        }
        catch (BuildException e)
        {
            error.WriteLine($"Build error {e.CheckId}: {e.Message}");
        }
        catch (IOException e)
        {
            error.WriteLine(e.Message);
        }
        return ErrorExitCode;
    }

    /// <summary>"my-track.spec.json" or "my-track.json" → "my-track".</summary>
    public static string MapNameFromFile(string fileName)
    {
        var name = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? fileName[..^5] : fileName;
        return name.EndsWith(".spec", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name;
    }

    /// <summary>Block catalogs, shipped in <c>data/catalog/</c> next to the executable.</summary>
    public static string CatalogDirectory => Path.Combine(AppContext.BaseDirectory, "data", "catalog");

    /// <summary>Template map for an environment, shipped in <c>data/templates/</c> next to the executable.</summary>
    public static string TemplatePath(string environment) =>
        Path.Combine(AppContext.BaseDirectory, "data", "templates", $"{environment}.Challenge.Gbx");

    private static int NotImplemented(ParseResult parseResult)
    {
        parseResult.InvocationConfiguration.Error.WriteLine($"'{parseResult.CommandResult.Command.Name}' is not implemented yet.");
        return NotImplementedExitCode;
    }
}
