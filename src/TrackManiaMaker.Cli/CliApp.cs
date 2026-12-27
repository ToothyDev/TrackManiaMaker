using System.CommandLine;
using System.CommandLine.Invocation;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Cli;

/// <summary>
/// Defines the command-line interface: <c>generate</c>, <c>validate</c>, <c>build</c>, <c>simulate</c>, and the
/// data tools <c>extract-blocks</c>, <c>import</c>, <c>analyze-replay</c> and <c>survey</c>.
/// </summary>
public static class CliApp
{
    public const int UsageErrorExitCode = 2;
    public const int ErrorExitCode = 3;
    public const int InvalidTrackExitCode = 4;

    /// <summary>The demo track is data-free by design (task 1.3); the catalog replaces it in Phase 3.</summary>
    private const string DemoEnvironment = "Stadium";
    public const int DemoStraights = 3;

    private static readonly DataFolder Data = DataFolder.Shipped;

    /// <summary>Runs a command line. What can't be understood (a missing or unknown option, no command) is a usage error.</summary>
    /// <param name="configuration">Where to write to; null = the console.</param>
    public static int Run(string[] args, InvocationConfiguration? configuration = null)
    {
        var parsed = BuildRootCommand().Parse(args);
        var exitCode = parsed.Invoke(configuration);
        // The library's own code for these is 1. --help and --version run despite such errors, with 0.
        return parsed.Action is ParseErrorAction ? UsageErrorExitCode : exitCode;
    }

    public static RootCommand BuildRootCommand()
    {
        var root = new RootCommand($"{AppInfo.Name}: procedural track generator for TrackMania Nations Forever.");
        var version = root.Options.OfType<VersionOption>().Single();
        version.Description = "Show the program's and the generator's version.";
        version.Action = new ShowVersions();
        root.Subcommands.Add(BuildGenerateCommand());
        root.Subcommands.Add(BuildValidateCommand());
        root.Subcommands.Add(BuildBuildCommand());
        root.Subcommands.Add(BuildSimulateCommand());
        root.Subcommands.Add(BuildExtractBlocksCommand());
        root.Subcommands.Add(BuildImportCommand());
        root.Subcommands.Add(BuildAnalyzeReplayCommand());
        root.Subcommands.Add(BuildSurveyCommand());
        return root;
    }

    private sealed class ShowVersions : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            var output = parseResult.InvocationConfiguration.Output;
            output.WriteLine($"{AppInfo.Name} {AppInfo.Version}");
            output.WriteLine($"Generator {RandomGenerator.Version}");
            return 0;
        }
    }

    private static Command BuildExtractBlocksCommand()
    {
        var packs = new Option<DirectoryInfo>("--packs") { Description = "The game's Packs folder (holds packlist.dat and the .pak files).", Required = true };
        var output = OutputOption("Where to write the block data (JSON).");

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
                parseResult.InvocationConfiguration.Error.WriteLine($"Could not read the packs: {TypeAndMessage(e)}");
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

    private static Command BuildImportCommand()
    {
        var map = new Argument<FileInfo?>("map") { Description = "Map file (.Challenge.Gbx) to import (not needed with --replay).", Arity = ArgumentArity.ZeroOrOne };
        var replay = new Option<FileInfo?>("--replay") { Description = "A replay of the map: the import follows the car's route (the replay brings its map)." };
        var output = OutputOption("Where to write the track spec (JSON).");

        var command = new Command("import", "Turn a map's road (start to finish, catalog blocks only) into a track spec.") { map, replay, output };
        command.SetAction(parseResult =>
        {
            var error = parseResult.InvocationConfiguration.Error;
            try
            {
                MapInfo info;
                IReadOnlyList<GridCell>? route = null;
                if (parseResult.GetValue(replay) is { } replayFile)
                {
                    var run = ReplayReader.Read(replayFile.FullName);
                    info = run.Map ?? throw new ImportException("The replay has no map.");
                    route = ReplayRoute.Cells(run, Data.LoadBlockShapes());
                }
                else if (parseResult.GetValue(map) is { } mapFile)
                    info = MapReader.Read(mapFile.FullName);
                else
                {
                    error.WriteLine("Give a map file to import, or --replay.");
                    return UsageErrorExitCode;
                }
                if (Data.LoadCatalog(info.Environment) is not { } catalog)
                {
                    error.WriteLine($"There is no catalog for environment '{info.Environment}'.");
                    return ErrorExitCode;
                }
                var trackSpec = MapImporter.Import(info, catalog, route);
                var outputFile = parseResult.GetRequiredValue(output);
                File.WriteAllBytes(outputFile.FullName, SpecJson.Write(trackSpec));
                var authorTime = info.AuthorTime is { } at ? $", author time {at.TotalSeconds:0.00} s" : "";
                parseResult.InvocationConfiguration.Output.WriteLine(
                    $"Wrote track spec '{trackSpec.Name}' ({trackSpec.Pieces.Count} pieces{authorTime}) to {outputFile.FullName}");
                return 0;
            }
            catch (ImportException e)
            {
                error.WriteLine($"Can't import: {e.Message}");
                return InvalidTrackExitCode;
            }
            catch (Exception e) when (e is CatalogFormatException or IOException or InvalidDataException)
            {
                error.WriteLine(Describe(e));
                return ErrorExitCode;
            }
        });
        return command;
    }

    private static Command BuildAnalyzeReplayCommand()
    {
        var replay = new Argument<string>("replay") { Description = "Replay file (.Replay.Gbx), or a folder: then all Stadium replays in it are measured together." };
        var output = OutputOption("Where to write the measured numbers (JSON; for one replay also all its samples).");

        var command = new Command("analyze-replay", "Measure physics numbers (gravity, acceleration, braking, cornering grip) from replays.") { replay, output };
        command.SetAction(parseResult =>
        {
            var path = parseResult.GetRequiredValue(replay);
            var outputFile = parseResult.GetRequiredValue(output);
            var log = parseResult.InvocationConfiguration.Output;
            ReplaySummary summary;
            if (Directory.Exists(path))
            {
                var runs = new List<(string, ReplayInfo)>();
                var measured = new List<RunMeasurements>();
                var skipped = new List<(string, string)>();
                foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".Replay.Gbx", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.Ordinal))
                {
                    var name = Path.GetRelativePath(path, file);
                    try
                    {
                        var info = ReplayReader.Read(file);
                        if (info.Map?.Environment != "Stadium")
                        {
                            skipped.Add((name, $"environment {info.Map?.Environment ?? "unknown"}"));
                            continue;
                        }
                        runs.Add((name, info));
                        measured.Add(ReplayAnalysis.Measure(info.Samples, info.RaceTime?.TotalSeconds));
                    }
                    catch (Exception e)
                    {
                        skipped.Add((name, TypeAndMessage(e)));
                    }
                }
                summary = ReplayAnalysis.Summarize(measured);
                File.WriteAllBytes(outputFile.FullName, ReplayJson.WritePooled(runs, skipped, summary));
                log.WriteLine($"{runs.Count} Stadium replays measured, {skipped.Count} skipped (other environments or unreadable).");
            }
            else
            {
                ReplayInfo info;
                try
                {
                    info = ReplayReader.Read(path);
                }
                catch (Exception e)
                {
                    parseResult.InvocationConfiguration.Error.WriteLine($"Could not read the replay: {TypeAndMessage(e)}");
                    return ErrorExitCode;
                }
                summary = ReplayAnalysis.Summarize(info.Samples, info.RaceTime?.TotalSeconds);
                File.WriteAllBytes(outputFile.FullName, ReplayJson.Write(info, summary));
                log.WriteLine($"Map '{info.Map?.Name}', {info.Samples.Count} samples, race time {info.RaceTime?.TotalSeconds:0.000} s.");
            }

            log.WriteLine($"Top speed {summary.TopSpeedKmh:0} km/h.");
            log.WriteLine(summary.Gravity is { } g ? $"Gravity in the air: {g:0.0} m/s² ({summary.GravitySamples} samples)." : "Gravity: no free fall found.");
            foreach (var (name, bands) in new[] { ("Acceleration", summary.Acceleration), ("Braking", summary.Braking), ("Cornering grip", summary.Cornering) })
                log.WriteLine($"{name} on flat road: " + (bands.Count == 0 ? "none found."
                    : string.Join(", ", bands.Select(b => $"{b.FromKmh:0}-{b.ToKmh:0} km/h: {b.Value:0.0} m/s² ({b.Count})"))));
            log.WriteLine($"Wrote {outputFile.FullName}");
            return 0;
        });
        return command;
    }

    private static Command BuildSurveyCommand()
    {
        var maps = new Option<DirectoryInfo[]>("--maps") { Description = "Folder(s) with maps (.Challenge.Gbx), searched with subfolders.", AllowMultipleArgumentsPerToken = true };
        var replays = new Option<DirectoryInfo[]>("--replays") { Description = "Folder(s) with replays (.Replay.Gbx); each replay also brings its map.", AllowMultipleArgumentsPerToken = true };
        var environment = new Option<string>("--environment") { Description = "Environment to survey (default Stadium).", DefaultValueFactory = _ => "Stadium" };
        var blocks = new Option<FileInfo>("--blocks") { Description = "Block data from extract-blocks (default data/raw/tmnf-blocks.json)." };
        var output = OutputOption("Where to write the survey (JSON).");

        var command = new Command("survey", "Measure how blocks are used in real maps and driven in replays (block usage, road ends, heights, slopes).")
            { maps, replays, environment, blocks, output };
        command.SetAction(parseResult =>
        {
            var log = parseResult.InvocationConfiguration.Output;
            var error = parseResult.InvocationConfiguration.Error;
            var blocksFile = parseResult.GetValue(blocks)?.FullName ?? Path.Combine(AppContext.BaseDirectory, "data", "raw", "tmnf-blocks.json");
            if (!File.Exists(blocksFile))
            {
                error.WriteLine($"Block data not found: {blocksFile}");
                return UsageErrorExitCode;
            }
            var shapes = BlockShapes.Load(blocksFile);
            var env = parseResult.GetValue(environment)!;

            var mapInfos = new List<MapInfo>();
            var replayInfos = new List<ReplayInfo>();
            var skipped = 0;
            foreach (var file in Files(parseResult.GetValue(maps), ".Challenge.Gbx"))
            {
                try { mapInfos.Add(MapReader.Read(file)); }
                catch (Exception) { skipped++; }
            }
            foreach (var file in Files(parseResult.GetValue(replays), ".Replay.Gbx"))
            {
                try { replayInfos.Add(ReplayReader.Read(file)); }
                catch (Exception) { skipped++; }
            }

            var survey = BlockSurvey.Run(shapes, env, mapInfos, replayInfos);
            var outputFile = parseResult.GetRequiredValue(output);
            File.WriteAllBytes(outputFile.FullName, BlockSurveyJson.Write(survey));
            log.WriteLine($"{survey.Maps} distinct {env} maps and {survey.Replays} replays surveyed ({skipped} files unreadable); " +
                $"{survey.Blocks.Count} blocks. Wrote {outputFile.FullName}");
            return 0;
        });
        return command;
    }

    /// <summary>All files with this ending in the folders and their subfolders, in a stable order.</summary>
    private static IEnumerable<string> Files(DirectoryInfo[]? folders, string ending) =>
        (folders ?? []).SelectMany(d => Directory.GetFiles(d.FullName, "*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal);

    public const int DefaultSeconds = 30;

    private static Command BuildGenerateCommand()
    {
        var environment = new Option<string>("--environment") { Description = "Game environment (from the catalog).", Required = true };
        var seed = new Option<int>("--seed") { Description = "Random seed (0 or more); same seed + inputs = same track.", Required = true };
        var time = new Option<int>("--time") { Description = $"Wanted driving time in seconds (default {DefaultSeconds}).", DefaultValueFactory = _ => DefaultSeconds };
        var trackType = new Option<string>("--type") { Description = "Track type (from data/track-types/, e.g. tech, fullspeed, race), or one of its subtypes (e.g. race/banked; without one the seed picks); default: blocks and prefabs weighted by how often real maps use them." };
        var output = OutputOption("Where to write the track spec (JSON).");

        var command = new Command("generate", "Generate a random track spec.") { environment, seed, time, trackType, output };
        command.SetAction(parseResult =>
        {
            var error = parseResult.InvocationConfiguration.Error;
            var env = parseResult.GetRequiredValue(environment);
            var seedValue = parseResult.GetValue(seed);
            if (seedValue < 0)
            {
                error.WriteLine("--seed must be 0 or more.");
                return UsageErrorExitCode;
            }

            try
            {
                if (Data.LoadCatalog(env) is not { } catalog)
                {
                    error.WriteLine($"There is no catalog for environment '{env}'.");
                    return UsageErrorExitCode;
                }
                if (Data.LoadPhysics(catalog) is not { } physics)
                {
                    error.WriteLine($"There is no physics table for environment '{env}'.");
                    return UsageErrorExitCode;
                }
                var prefabs = Data.LoadPrefabs(catalog);
                TrackType? type = null;
                if (parseResult.GetValue(trackType) is { } typeId)
                {
                    var types = Data.LoadTrackTypes(catalog, prefabs);
                    type = types?.Find(typeId);
                    if (type is null)
                    {
                        error.WriteLine(types is null
                            ? $"There are no track types for environment '{env}'."
                            : $"Unknown track type '{typeId}'; {env} has: {string.Join(", ", types.Types.Keys)}; subtypes: {string.Join(", ", types.Types.Values.SelectMany(t => t.Subtypes).Select(s => s.Type.FullId))}.");
                        return UsageErrorExitCode;
                    }
                }
                var trackSpec = RandomGenerator.Generate(catalog, physics, seedValue, parseResult.GetValue(time), prefabs, type);
                var outputFile = parseResult.GetRequiredValue(output);
                File.WriteAllBytes(outputFile.FullName, SpecJson.Write(trackSpec));
                var seconds = TrackValidator.Validate(trackSpec, catalog, prefabs, physics).Profile?.Seconds ?? 0;
                parseResult.InvocationConfiguration.Output.WriteLine(
                    $"Wrote track spec '{trackSpec.Name}' ({(trackSpec.FullStyleId is { } style ? style + ", " : "")}{trackSpec.Pieces.Count} pieces, about {seconds:0.0} s) to {outputFile.FullName}");
                return 0;
            }
            catch (Exception e) when (IsDataError(e) || e is GenerationException or TrackTypeFormatException)
            {
                error.WriteLine(Describe(e));
                return ErrorExitCode;
            }
        });
        return command;
    }

    private static Command BuildValidateCommand()
    {
        var spec = new Argument<FileInfo>("spec") { Description = "Track spec (JSON) to validate." };

        var command = new Command("validate", "Validate a track spec and print the result as JSON.") { spec };
        command.SetAction(parseResult =>
        {
            try
            {
                var result = LoadAndValidate(parseResult.GetRequiredValue(spec)).Result;
                parseResult.InvocationConfiguration.Output.Write(ValidationJson.WriteString(result));
                return result.Valid ? 0 : InvalidTrackExitCode;
            }
            catch (Exception e) when (IsDataError(e))
            {
                parseResult.InvocationConfiguration.Error.WriteLine(Describe(e));
                return ErrorExitCode;
            }
        });
        return command;
    }

    private static Command BuildSimulateCommand()
    {
        var spec = new Argument<FileInfo>("spec") { Description = "Track spec (JSON) to simulate." };

        var command = new Command("simulate", "Simulate a run on a track: speed per piece, flights, estimated driving time (JSON).") { spec };
        command.SetAction(parseResult =>
        {
            var output = parseResult.InvocationConfiguration.Output;
            try
            {
                var (trackSpec, _, _, _, result) = LoadAndValidate(parseResult.GetRequiredValue(spec));
                if (result.Profile is not { } profile)
                {
                    output.Write(ValidationJson.WriteString(result));
                    parseResult.InvocationConfiguration.Error.WriteLine(result.Valid
                        ? "No physics table for this environment."
                        : "The track's geometry has errors (see above); fix them first.");
                    return result.Valid ? ErrorExitCode : InvalidTrackExitCode;
                }
                output.Write(System.Text.Encoding.UTF8.GetString(
                    SpeedProfileJson.Write(profile, [.. trackSpec!.Pieces.Select(p => p.Block ?? p.Prefab ?? p.Area ?? "")])));
                return result.Valid ? 0 : InvalidTrackExitCode;
            }
            catch (Exception e) when (IsDataError(e))
            {
                parseResult.InvocationConfiguration.Error.WriteLine(Describe(e));
                return ErrorExitCode;
            }
        });
        return command;
    }

    private static Command BuildBuildCommand()
    {
        var spec = new Argument<FileInfo?>("spec") { Description = "Track spec (JSON) to build.", Arity = ArgumentArity.ZeroOrOne };
        var output = OutputOption("Where to write the map (.Gbx).");
        var demo = new Option<bool>("--demo") { Description = $"Ignore the spec and build a fixed demo track (start, {DemoStraights} straights, finish)." };

        var command = new Command("build", "Build a .Gbx map from a track spec.") { spec, output, demo };
        command.SetAction(parseResult =>
        {
            var outputFile = parseResult.GetRequiredValue(output);
            if (parseResult.GetValue(demo))
            {
                using var file = File.Create(outputFile.FullName);
                MapWriter.Write(Data.Template(DemoEnvironment), file, "TrackManiaMaker demo",
                    DemoTrack.Create(DemoStraights), uidSeed: 0, coppers: Data.LoadCoppers(DemoEnvironment));
                parseResult.InvocationConfiguration.Output.WriteLine($"Wrote demo map to {outputFile.FullName}");
                return 0;
            }
            if (parseResult.GetValue(spec) is not { } specFile)
            {
                parseResult.InvocationConfiguration.Error.WriteLine("Give a spec file to build, or use --demo.");
                return UsageErrorExitCode;
            }
            return BuildSpec(parseResult, specFile, outputFile);
        });
        return command;
    }

    /// <summary>
    /// Reads a spec and validates it against its environment's catalog and prefabs. A spec that
    /// can't be read, or has no catalog, is reported as a validation error, so an agent always
    /// gets JSON back. A broken catalog or prefab file or an unreadable file throws (it's not
    /// the spec's fault).
    /// </summary>
    private static (TrackSpec? Spec, BlockCatalog? Catalog, PrefabLibrary? Prefabs, PhysicsTable? Physics, ValidationResult Result) LoadAndValidate(FileInfo specFile)
    {
        TrackSpec trackSpec;
        try
        {
            trackSpec = SpecJson.Read(File.ReadAllBytes(specFile.FullName));
        }
        catch (SpecFormatException e)
        {
            return (null, null, null, null, ValidationResult.FromError(new ValidationIssue(e.CheckId, e.Message, e.PieceIndex, e.Path)));
        }

        if (Data.LoadCatalog(trackSpec.Environment) is not { } catalog)
            return (trackSpec, null, null, null, ValidationResult.FromError(new ValidationIssue("spec.unknown-environment",
                $"There is no catalog for environment '{trackSpec.Environment}'.", Path: "/environment")));

        var prefabs = Data.LoadPrefabs(catalog);
        var physics = Data.LoadPhysics(catalog);
        return (trackSpec, catalog, prefabs, physics, TrackValidator.Validate(trackSpec, catalog, prefabs, physics));
    }

    /// <summary>Validates a spec and, only if it is valid, builds it into a map (decisions 5, 51).</summary>
    private static int BuildSpec(ParseResult parseResult, FileInfo specFile, FileInfo outputFile)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;
        try
        {
            var (trackSpec, catalog, prefabs, physics, result) = LoadAndValidate(specFile);
            if (!result.Valid)
            {
                output.Write(ValidationJson.WriteString(result));
                error.WriteLine($"Not built: the track has {result.Errors.Count} error(s), see above.");
                return InvalidTrackExitCode;
            }

            var map = new TrackMap(trackSpec!, catalog!, prefabs, physics, result, Data);
            var name = trackSpec!.Name ?? MapNameFromFile(specFile.Name);
            map.Write(outputFile.FullName, name);
            if (result.Warnings.Count > 0)
                output.Write(ValidationJson.WriteString(result));
            var times = map.Medals is not { } medals ? "" : $", author {Format(medals.Author)}, gold {Format(medals.Gold)}, silver {Format(medals.Silver)}, bronze {Format(medals.Bronze)}";
            output.WriteLine($"Wrote map '{name}' ({map.Blocks.Count} blocks{times}) to {outputFile.FullName}");
            return 0;
        }
        catch (Exception e) when (IsDataError(e) || e is BuildException)
        {
            error.WriteLine(Describe(e));
            return ErrorExitCode;
        }
    }

    private static string Format(int ms) => TimeSpan.FromMilliseconds(ms).ToString(ms >= 60_000 ? @"m\:ss\.ff" : @"s\.ff") + (ms >= 60_000 ? "" : " s");

    /// <summary>A broken or unreadable data file: the catalog, the prefabs, the physics table, or the file itself.</summary>
    private static bool IsDataError(Exception e) => e is CatalogFormatException or PrefabFormatException or PhysicsFormatException or IOException;

    private static string TypeAndMessage(Exception e) => $"{e.GetType().Name}: {e.Message}";

    private static Option<FileInfo> OutputOption(string description) => new("--output", "-o") { Description = description, Required = true };

    private static string Describe(Exception e) => e switch
    {
        DataFormatException d => $"{d.FileKind} error {d.CheckId} at '{d.Path}': {d.Message}",
        BuildException b => $"Build error {b.CheckId}: {b.Message}",
        _ => e.Message,
    };

    /// <summary>"my-track.spec.json" or "my-track.json" → "my-track".</summary>
    public static string MapNameFromFile(string fileName)
    {
        var name = fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? fileName[..^5] : fileName;
        return name.EndsWith(".spec", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name;
    }
}
