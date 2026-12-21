using System.Collections.Concurrent;
using System.Security.Cryptography;
using SkiaSharp;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Gui.Services;

/// <summary>What to make a random track from. <see cref="Style"/>: a track type's id, null = any blocks; <see cref="Seed"/>: null = pick one.</summary>
public sealed record TrackRequest(string Environment, string? Style, int Seconds, Seed? Seed);

/// <summary>A track that was checked: <see cref="Map"/> is null if it has errors, <see cref="Picture"/> (PNG) if none can be drawn.</summary>
public sealed record CheckedTrack(TrackSpec Spec, ValidationResult Result, TrackMap? Map, byte[]? Picture);

/// <summary>Something went wrong that the user should read about, in plain words.</summary>
public sealed class WorkshopException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Makes and checks tracks for the app. Slow: call it off the UI thread.</summary>
public sealed class TrackWorkshop(DataFolder data)
{
    /// <summary>The picked seeds go up to here: short enough to read out and type in.</summary>
    private const int LargestPickedSeed = 1_000_000;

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
        var seed = request.Seed ?? new Seed(RandomNumberGenerator.GetInt32(1, LargestPickedSeed));
        try
        {
            var spec = RandomGenerator.Generate(environment.Catalog, physics, seed.Number, request.Seconds, environment.Prefabs, type, cancel);
            // Typed words name the track; the description itself records only their number.
            return Check(seed.Words is null ? spec : spec with { Name = type is null ? $"Random {seed.Words}" : $"Random {type.Id} {seed.Words}" });
        }
        catch (GenerationException e)
        {
            // Another seed is not tried: one gives up only after a long search, on lengths where the others do too (decision 204).
            throw new WorkshopException(request.Seed is null
                ? "No track of this length turned up. Make it shorter."
                : $"The seed {seed} has no track of this length. Make it shorter, or try another seed.", e);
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
}
