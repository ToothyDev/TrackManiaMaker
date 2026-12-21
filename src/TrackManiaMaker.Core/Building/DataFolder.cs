using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;

namespace TrackManiaMaker.Core.Building;

/// <summary>What the <c>data/</c> folder holds for one environment. No physics table: only geometry is checked. No track types: none to choose.</summary>
public sealed record EnvironmentData(BlockCatalog Catalog, PrefabLibrary Prefabs, PhysicsTable? Physics, TrackTypeLibrary? TrackTypes);

/// <summary>The <c>data/</c> folder shipped next to the executable: where each file is, and loading them (shared by the command line and the app).</summary>
public sealed class DataFolder(string path)
{
    /// <summary>The folder next to the running program.</summary>
    public static readonly DataFolder Shipped = new(System.IO.Path.Combine(AppContext.BaseDirectory, "data"));

    /// <summary>The game's block shapes (cells, clips): the thumbnail draws every block.</summary>
    public string RawBlocksPath => In("raw", "tmnf-blocks.json");

    /// <summary>The thumbnail label's font.</summary>
    public string FontPath => In("fonts", TrackThumbnail.FontFile);

    /// <summary>The template map of an environment.</summary>
    public string TemplatePath(string environment) => In("templates", $"{environment}.Challenge.Gbx");

    /// <summary>The environments there is a catalog for, in name order.</summary>
    public IReadOnlyList<string> Environments =>
        [.. Directory.GetFiles(In("catalog"), "*.json").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)).Where(n => !n.Contains('.')).Order(StringComparer.Ordinal)];

    /// <summary>Everything about an environment; null if there is no catalog for it.</summary>
    public EnvironmentData? Load(string environment)
    {
        if (LoadCatalog(environment) is not { } catalog)
            return null;
        var prefabs = LoadPrefabs(catalog);
        return new EnvironmentData(catalog, prefabs, LoadPhysics(catalog), LoadTrackTypes(catalog, prefabs));
    }

    /// <summary>The environment's catalog; null if there is none.</summary>
    public BlockCatalog? LoadCatalog(string environment) =>
        Has("catalog", environment) ? CatalogJson.LoadForEnvironment(In("catalog"), environment) : null;

    /// <summary>The environment's prefabs; none if it has no prefab file.</summary>
    public PrefabLibrary LoadPrefabs(BlockCatalog catalog) =>
        Has("prefabs", catalog.Environment) ? PrefabJson.LoadForEnvironment(In("prefabs"), catalog) : PrefabLibrary.Empty(catalog.Environment);

    /// <summary>The environment's physics table, or null when there is none (then only geometry is checked).</summary>
    public PhysicsTable? LoadPhysics(BlockCatalog catalog) =>
        Has("physics", catalog.Environment) ? PhysicsJson.LoadForEnvironment(In("physics"), catalog) : null;

    /// <summary>The environment's track types; null if it has none.</summary>
    public TrackTypeLibrary? LoadTrackTypes(BlockCatalog catalog, PrefabLibrary prefabs) =>
        Has("track-types", catalog.Environment) ? TrackTypeJson.LoadForEnvironment(In("track-types"), catalog, prefabs) : null;

    public BlockShapes LoadBlockShapes() => BlockShapes.Load(RawBlocksPath);

    /// <summary>The environment's copper price estimates (decision 199); null (the template's price stays) if there is no table for it.</summary>
    public CopperPriceEstimate? LoadCoppers(string environment) =>
        Has("coppers", environment) ? CopperPriceEstimate.Load(In("coppers", $"{environment}.json")) : null;

    private bool Has(string folder, string environment) => File.Exists(CatalogJson.EnvironmentFile(In(folder), environment));

    private string In(params string[] parts) => System.IO.Path.Combine([path, .. parts]);
}
