using System.Collections.Concurrent;
using System.Security.Cryptography;
using SkiaSharp;
using TrackManiaMaker.Core;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Gui.Services;

/// <summary>What to make a random track from. <see cref="Style"/>: a track type's id, null = any blocks; <see cref="Seed"/>: null = pick one.</summary>
public sealed record TrackRequest(string Environment, string? Style, int Seconds, int? Seed);

/// <summary>A track that was checked: <see cref="Map"/> is null if it has errors, <see cref="Picture"/> (PNG) if none can be drawn.</summary>
public sealed record CheckedTrack(TrackSpec Spec, ValidationResult Result, TrackMap? Map, byte[]? Picture);

/// <summary>Something went wrong that the user should read about, in plain words.</summary>
public sealed class WorkshopException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Makes, opens and checks tracks for the app. Slow: call it off the UI thread.</summary>
public sealed class TrackWorkshop(DataFolder data)
{
    public const int MinSeconds = 10, MaxSeconds = 90, SecondsStep = 5;

    /// <summary>The picked seeds go up to here (short enough to read out and type in); any number from 0 up can be typed.</summary>
    private const int LargestPickedSeed = 1_000_000;

    /// <summary>How many picked seeds are tried before giving up: a few seeds have no track of the wanted length.</summary>
    private const int SeedAttempts = 5;

    /// <summary>The preview is this many times larger than the map's own thumbnail.</summary>
    private const int PictureScale = 3;

    private readonly ConcurrentDictionary<string, Lazy<EnvironmentData?>> environments = new();

    public IReadOnlyList<string> Environments => data.Environments;

    public EnvironmentData Environment(string name) =>
        environments.GetOrAdd(name, n => new(() => data.Load(n))).Value ?? throw new WorkshopException($"This version can't handle {name} tracks.");

    /// <summary>Makes a random track. The seed used is in the track's description.</summary>
    public CheckedTrack Create(TrackRequest request, CancellationToken cancel)
    {
        var environment = Environment(request.Environment);
        var physics = environment.Physics ?? throw new WorkshopException($"This version can't make random {request.Environment} tracks.");
        var type = request.Style is null ? null : environment.TrackTypes?.Find(request.Style)
            ?? throw new WorkshopException($"There is no track style '{request.Style}'.");
        for (var attempt = 1; ; attempt++)
        {
            var seed = request.Seed ?? RandomNumberGenerator.GetInt32(1, LargestPickedSeed);
            try
            {
                return Check(RandomGenerator.Generate(environment.Catalog, physics, seed, request.Seconds, environment.Prefabs, type, cancel));
            }
            catch (GenerationException e) when (request.Seed is not null || attempt == SeedAttempts)
            {
                throw new WorkshopException(request.Seed is null
                    ? "No track of this length turned up. Try again, or make it shorter."
                    : $"Seed {seed} has no track of this length. Try another seed, or make it shorter.", e);
            }
            catch (GenerationException)
            {
                // This seed has none; the next one may.
            }
        }
    }

    /// <summary>Checks a track and, if it is fine, makes it ready to be saved as a map.</summary>
    public CheckedTrack Check(TrackSpec spec)
    {
        var environment = Environment(spec.Environment);
        var result = TrackValidator.Validate(spec, environment.Catalog, environment.Prefabs, environment.Physics);
        if (!result.Valid)
            return new CheckedTrack(spec, result, null, null);
        try
        {
            var map = new TrackMap(spec, environment.Catalog, environment.Prefabs, environment.Physics, result, data);
            using var picture = map.Picture(PictureScale);
            using var png = picture?.Encode(SKEncodedImageFormat.Png, 100);
            return new CheckedTrack(spec, result, map, png?.ToArray());
        }
        catch (BuildException e)
        {
            throw new WorkshopException($"This track can't be built: {e.Message}", e);
        }
    }

    /// <summary>Opens a track description (.json), a map (.Challenge.Gbx) or a replay (.Replay.Gbx: the route the car drove).</summary>
    public CheckedTrack Open(string file)
    {
        var name = Path.GetFileName(file);
        try
        {
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                var spec = SpecJson.Read(File.ReadAllBytes(file));
                return Check(spec.Name is null ? spec with { Name = WithoutEnding(name, TrackLibrary.Ending, ".json") } : spec);
            }
            MapInfo map;
            IReadOnlyList<GridCell>? route = null;
            if (name.EndsWith(".Replay.Gbx", StringComparison.OrdinalIgnoreCase))
            {
                var run = ReplayReader.Read(file);
                map = run.Map ?? throw new WorkshopException($"{name} has no map in it.");
                route = ReplayRoute.Cells(run, data.LoadBlockShapes());
            }
            else
                map = MapReader.Read(file);
            var imported = MapImporter.Import(map, Environment(map.Environment).Catalog, route);
            return Check(imported.Name is null ? imported with { Name = WithoutEnding(name, GameFolder.MapEnding, ".Replay.Gbx") } : imported);
        }
        catch (ImportException e)
        {
            throw new WorkshopException($"{name} uses something this version can't rebuild yet:\n{e.Message}", e);
        }
        catch (DataFormatException e)
        {
            throw new WorkshopException($"{name} isn't a track description this version can read:\n{e.Message}", e);
        }
        catch (Exception e) when (e is not WorkshopException)
        {
            // The map reader throws all kinds of things on files that aren't maps.
            throw new WorkshopException($"{name} can't be read:\n{e.Message}", e);
        }
    }

    private static string WithoutEnding(string name, params string[] endings) =>
        endings.FirstOrDefault(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) is { } ending ? name[..^ending.Length] : name;
}
