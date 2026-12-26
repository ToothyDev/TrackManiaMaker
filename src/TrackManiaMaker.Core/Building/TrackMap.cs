using SkiaSharp;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Building;

/// <summary>
/// A valid track made ready to be written as a map: its blocks, medal times, picture and camera clips (shared by the
/// command line and the app, so both write the same file for a track).
/// </summary>
public sealed class TrackMap
{
    private readonly TrackSpec spec;
    private readonly BlockCatalog catalog;
    private readonly PrefabLibrary? prefabs;
    private readonly PhysicsTable? physics;
    private readonly SpeedProfile? profile;
    private readonly DataFolder data;

    public IReadOnlyList<MapBlock> Blocks { get; }

    /// <summary>The simulated driving time is the author time (decision 193); no physics table, no medals.</summary>
    public MedalTimes? Medals { get; }

    /// <summary>The price written into the map (decision 199); null without a price table.</summary>
    public int? Coppers => data.LoadCoppers(spec.Environment)?.Estimate(Blocks);

    /// <summary>How many checkpoints the car drives through; null without a physics table.</summary>
    public int? Checkpoints => physics is null ? null : TrackThumbnail.Checkpoints(TrackBuilder.Line(spec, catalog, prefabs, physics)).Count();

    /// <param name="result">The track's validation: only a valid track becomes a map (decisions 5, 51).</param>
    public TrackMap(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs, PhysicsTable? physics, ValidationResult result, DataFolder data)
    {
        if (!result.Valid)
            throw new ArgumentException("The track has errors.", nameof(result));
        (this.spec, this.catalog, this.prefabs, this.physics, this.data) = (spec, catalog, prefabs, physics, data);
        profile = result.Profile;
        Blocks = TrackBuilder.ToBlocks(spec, catalog, prefabs);
        Medals = profile?.Seconds is { } seconds && double.IsFinite(seconds) && seconds > 0 ? MedalTimes.FromAuthorTime(seconds) : null;
    }

    /// <summary>
    /// The track from above with all layers (decisions 194, 195), <paramref name="scale"/> times the map's thumbnail
    /// size; null without a physics table (there is no driving line then).
    /// </summary>
    public SKBitmap? Picture(int scale = 1)
    {
        if (physics is null)
            return null;
        // Every block from above (decision 195); a block the game data doesn't know is left out.
        var shapes = data.LoadBlockShapes();
        var blocks = Blocks.Select(b => shapes.Place(b) is { } units ? new ThumbnailBlock(b.Name, units) : null).OfType<ThumbnailBlock>().ToList();
        var line = TrackBuilder.Line(spec, catalog, prefabs, physics);
        var text = new ThumbnailText(Medals?.Author, spec.FullStyleId, spec.Generator?.Seed);
        return TrackThumbnail.Draw(line, profile, catalog.Grid.SizeX, ThumbnailLayers.All, text, data.LoadFont(),
            blocks, physics.CellHeight, catalog.Environment, scale);
    }

    /// <summary>Writes the map file.</summary>
    public void Write(string outputPath, string name)
    {
        // First person through the stunts (task 10.11); without a physics table there is no driving line to place them by.
        var clips = physics is not null ? TrackBuilder.CameraClips(spec, catalog, prefabs, physics) : null;
        // Without a physics table the template's thumbnail stays.
        using var picture = Picture();
        var thumbnail = picture is null ? null : TrackThumbnail.Encode(picture);
        using var file = File.Create(outputPath);
        MapWriter.Write(data.Template(spec.Environment), file, name, Blocks, TrackBuilder.UidSeed(spec), clips, Medals, thumbnail,
            data.LoadCoppers(spec.Environment));
    }
}
