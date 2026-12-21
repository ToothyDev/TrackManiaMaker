using System.Reflection;
using SkiaSharp;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;

namespace TrackManiaMaker.Core.Building;

/// <summary>What the <c>data/</c> folder holds for one environment. No physics table: only geometry is checked. No track types: none to choose.</summary>
public sealed record EnvironmentData(BlockCatalog Catalog, PrefabLibrary Prefabs, PhysicsTable? Physics, TrackTypeLibrary? TrackTypes);

/// <summary>
/// The files of the <c>data/</c> folder and loading them: from the folder next to the program (the command line) or packed
/// into the program itself (the app, decision 202). Names are relative with forward slashes: <c>catalog/Stadium.json</c>.
/// </summary>
public sealed class DataFolder
{
    /// <summary>Packed files are resources named with this in front.</summary>
    private const string ResourcePrefix = "data/";

    private readonly IReadOnlyDictionary<string, Func<byte[]>> files;

    /// <summary>The folder next to the running program.</summary>
    public static DataFolder Shipped { get; } = FromFolder(Path.Combine(AppContext.BaseDirectory, "data"));

    private DataFolder(IEnumerable<(string Name, Func<byte[]> Read)> files) =>
        this.files = files.ToDictionary(f => f.Name.Replace('\\', '/'), f => f.Read, StringComparer.Ordinal);

    public static DataFolder FromFolder(string path) => new(Directory.GetFiles(path, "*", SearchOption.AllDirectories)
        .Select(f => (Path.GetRelativePath(path, f), (Func<byte[]>)(() => File.ReadAllBytes(f)))));

    /// <summary>The files packed into a program as resources named <c>data/…</c>.</summary>
    public static DataFolder FromResources(Assembly program) => new(program.GetManifestResourceNames()
        .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal))
        .Select(n => (n[ResourcePrefix.Length..], (Func<byte[]>)(() =>
        {
            using var stream = program.GetManifestResourceStream(n)!;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }))));

    /// <summary>The environments there is a catalog for, in name order.</summary>
    public IReadOnlyList<string> Environments =>
        [.. files.Keys.Where(f => f.StartsWith("catalog/", StringComparison.Ordinal)).Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => !n.Contains('.')).Order(StringComparer.Ordinal)];

    /// <summary>The template map of an environment.</summary>
    public byte[] Template(string environment) => Find($"templates/{environment}.Challenge.Gbx") ?? throw new FileNotFoundException($"There is no template map for environment '{environment}'.");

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
        Find($"catalog/{environment}.json") is { } json ? CatalogJson.ReadForEnvironment(json, environment) : null;

    /// <summary>The environment's prefabs; none if it has no prefab file.</summary>
    public PrefabLibrary LoadPrefabs(BlockCatalog catalog) =>
        Find($"prefabs/{catalog.Environment}.json") is { } json ? PrefabJson.ReadForEnvironment(json, catalog.Environment, catalog) : PrefabLibrary.Empty(catalog.Environment);

    /// <summary>The environment's physics table, or null when there is none (then only geometry is checked).</summary>
    public PhysicsTable? LoadPhysics(BlockCatalog catalog) =>
        Find($"physics/{catalog.Environment}.json") is { } json ? PhysicsJson.ReadForEnvironment(json, catalog) : null;

    /// <summary>The environment's track types; null if it has none.</summary>
    public TrackTypeLibrary? LoadTrackTypes(BlockCatalog catalog, PrefabLibrary prefabs) =>
        Find($"track-types/{catalog.Environment}.json") is { } json ? TrackTypeJson.ReadForEnvironment(json, catalog, prefabs) : null;

    /// <summary>The game's block shapes (cells, clips): the thumbnail draws every block.</summary>
    public BlockShapes LoadBlockShapes() => BlockShapes.Read(Find("raw/tmnf-blocks.json") ?? throw new FileNotFoundException("The game's block shapes are missing."));

    /// <summary>The thumbnail label's font.</summary>
    public SKTypeface LoadFont() => TrackThumbnail.ReadFont(Find("fonts/" + TrackThumbnail.FontFile) ?? throw new FileNotFoundException("The thumbnail's font is missing."));

    /// <summary>The environment's copper price estimates (decision 199); null (the template's price stays) if there is no table for it.</summary>
    public CopperPriceEstimate? LoadCoppers(string environment) =>
        Find($"coppers/{environment}.json") is { } json ? CopperPriceEstimate.Read(json) : null;

    private byte[]? Find(string name) => files.GetValueOrDefault(name)?.Invoke();
}
