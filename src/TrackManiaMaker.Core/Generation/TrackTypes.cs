using System.Text;
using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;

namespace TrackManiaMaker.Core.Generation;

/// <summary>A track type file that can't be used; <see cref="Path"/> is a JSON Pointer to the offending field.</summary>
public sealed class TrackTypeFormatException(string checkId, string path, string message) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;
}

/// <summary>
/// A driving style (docs/track-types.md): how often the generator picks each block or prefab
/// (<see cref="Weights"/>; missing or 0 = never) and, optionally, the highest speed the
/// simulated run may reach (<see cref="MaxSpeedKmh"/>) and the speed it may not drop below
/// once it got there (<see cref="MinSpeedKmh"/>), and the share of the track that must be on
/// a surface (<see cref="MinShare"/>), and how often the track may go onto or off a surface
/// (<see cref="MaxTransitions"/>).
/// </summary>
/// <see cref="StartHeight"/>: levels above the ground the start is placed at (e.g. fullspeed
/// starts high and drops onto the platform, decision 94).
/// <see cref="Gaps"/>: how many jumps over a gap off a plain road end (not a ramp) real maps of the
/// type have per 1000 cells driven (task 9.5, decision 124); 0 = the generator lays none.
/// <see cref="Rings"/>: the percentage of jumps that fly through a ring checkpoint (task 9.17, decision 132); 0 = none.
public sealed record TrackType(string Id, string Description, IReadOnlyDictionary<string, int> Weights, double? MaxSpeedKmh, double? MinSpeedKmh,
    SurfaceShare? MinShare = null, SurfaceTransitions? MaxTransitions = null, int StartHeight = 0, double Gaps = 0, double Rings = 0)
{
    public int Weight(string partId) => Weights.TryGetValue(partId, out var w) ? w : 0;
}

/// <summary>
/// At least <see cref="Percent"/> % of the driven distance must be on pieces with a road end of
/// one of <see cref="ConnectorTypes"/> (e.g. the dirt types: a dirt track, decision 93), or on
/// one of <see cref="Parts"/> (blocks or prefabs by id, e.g. the wallride for fullspeed, decision 94).
/// </summary>
public sealed record SurfaceShare(IReadOnlyList<string> ConnectorTypes, double Percent, IReadOnlyList<string>? Parts = null)
{
    /// <summary>Whether a piece counts; <paramref name="block"/> is its catalog block or its prefab's or area's shape (whose id is the prefab's or area's).</summary>
    public bool Counts(CatalogBlock block) =>
        block.Connectors.Any(c => ConnectorTypes.Contains(c.Type)) || (Parts?.Contains(block.Id) ?? false);
}

/// <summary>
/// At most <see cref="Count"/> pieces may join one of <see cref="ConnectorTypes"/> to another
/// type (e.g. road onto the platform and back: a fullspeed track stays on it, decision 93).
/// <see cref="LastIntoFinish"/>: the last of them is followed by the finish (task 8.14:
/// full-speed maps leave the platform by launching into the finish).
/// </summary>
public sealed record SurfaceTransitions(IReadOnlyList<string> ConnectorTypes, int Count, bool LastIntoFinish = false)
{
    public bool IsTransition(CatalogBlock block) =>
        block.Connectors.Any(c => ConnectorTypes.Contains(c.Type)) && block.Connectors.Any(c => !ConnectorTypes.Contains(c.Type));
}

/// <summary>An environment's track types, by id.</summary>
public sealed record TrackTypeLibrary(string Environment, IReadOnlyDictionary<string, TrackType> Types)
{
    public TrackType? Find(string id) => Types.TryGetValue(id, out var t) ? t : null;
}

/// <summary>
/// Reads track type files (docs/track-types.md). Strict like the other readers: unknown or
/// duplicate fields, nulls, unknown block/prefab ids and bad numbers are errors.
/// </summary>
public static class TrackTypeJson
{
    public const int CurrentFormatVersion = 1;

    /// <summary>The highest weight allowed; keeps the weighted picks far from integer overflow.</summary>
    public const int MaxWeight = 1000;

    private static readonly string[] TopLevelFields = ["formatVersion", "environment", "types"];
    private static readonly string[] TypeFields = ["description", "minSpeed", "maxSpeed", "minShare", "maxTransitions", "startHeight", "gaps", "rings", "weights"];
    private static readonly string[] ShareFields = ["connectorTypes", "percent", "parts"];
    private static readonly string[] TransitionFields = ["connectorTypes", "count", "lastIntoFinish"];

    /// <summary>
    /// The types of an environment: <c>&lt;directory&gt;/&lt;environment&gt;.json</c>. Every weighted
    /// id must be a block the generator can use as a middle piece, or a prefab.
    /// </summary>
    public static TrackTypeLibrary LoadForEnvironment(string directory, BlockCatalog catalog, PrefabLibrary prefabs)
    {
        var path = System.IO.Path.Combine(directory, catalog.Environment + ".json");
        var library = Read(File.ReadAllBytes(path));
        if (library.Environment != catalog.Environment)
            throw new TrackTypeFormatException("track-type.invalid-value", "/environment",
                $"environment '{library.Environment}' doesn't match the file name '{catalog.Environment}'.");
        foreach (var type in library.Types.Values)
        {
            foreach (var id in type.Weights.Keys)
            {
                if (!Usable(id, catalog, prefabs))
                    throw new TrackTypeFormatException("track-type.unknown-part", $"/types/{type.Id}/weights/{id}",
                        $"'{id}' is not a {catalog.Environment} block with two road ends (other than start and finish), an area's bank top wall, quarter pipe or loop end, prefab or area.");
            }
            foreach (var (id, i) in (type.MinShare?.Parts ?? []).Select((id, i) => (id, i)))
                if (!Usable(id, catalog, prefabs))
                    throw new TrackTypeFormatException("track-type.unknown-part", $"/types/{type.Id}/minShare/parts/{i}",
                        $"'{id}' is not a {catalog.Environment} block with two road ends (other than start and finish), prefab or area.");
            foreach (var (field, connectorType) in (type.MinShare?.ConnectorTypes ?? []).Select(t => ("minShare", t))
                         .Concat((type.MaxTransitions?.ConnectorTypes ?? []).Select(t => ("maxTransitions", t))))
                if (!catalog.ConnectorTypes.Contains(connectorType))
                    throw new TrackTypeFormatException("track-type.unknown-connector-type", $"/types/{type.Id}/{field}/connectorTypes",
                        $"Connector type '{connectorType}' is not in the {catalog.Environment} catalog.");
        }
        return library;
    }

    /// <summary>A part the generator can place in the middle of a track: such a block, a prefab or an area.</summary>
    private static bool Usable(string id, BlockCatalog catalog, PrefabLibrary prefabs) =>
        catalog.Find(id) is { } b
            ? b.Role is BlockRole.Normal or BlockRole.Checkpoint && b.Connectors.Count >= 2
                // An area's bank top wall: its weight says how often the area gets a bank (decision 110).
                || catalog.Areas.Any(a => a.Slope?.Border.Top?.Id == id)
                // An area's quarter pipe: its weight says how often the area's turns are walled (task 10.5).
                || catalog.Areas.Any(a => a.Stunt?.Pipe.Id == id)
                // An area's loop end: its weight says how often the area's straights get a pipe loop (task 10.7a).
                || catalog.Areas.Any(a => a.Stunt?.Top?.Id == id)
                // An area's gap loop exit pipe: its weight says how often the area's straights get a gap loop (task 10.7b).
                || catalog.Areas.Any(a => a.Stunt?.Gap?.Pipe.Id == id)
            : prefabs.Prefabs.Any(p => p.Id == id) || catalog.FindArea(id) is not null;

    public static TrackTypeLibrary Read(string json) => Read(Encoding.UTF8.GetBytes(json));

    public static TrackTypeLibrary Read(ReadOnlyMemory<byte> utf8Json)
    {
        if (utf8Json.Span.StartsWith(Encoding.UTF8.Preamble))
            utf8Json = utf8Json[Encoding.UTF8.Preamble.Length..];
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(utf8Json);
        }
        catch (JsonException e)
        {
            throw new TrackTypeFormatException("track-type.invalid-json", "",
                $"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
        using (doc)
            return ReadLibrary(doc.RootElement);
    }

    private static TrackTypeLibrary ReadLibrary(JsonElement root)
    {
        var f = Fields(root, "", TopLevelFields);
        var version = Integer(Required(f, "formatVersion", ""), "/formatVersion");
        if (version != CurrentFormatVersion)
            throw new TrackTypeFormatException("track-type.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {CurrentFormatVersion}.");
        var environment = Text(Required(f, "environment", ""), "/environment");

        var types = new SortedDictionary<string, TrackType>(StringComparer.Ordinal);
        foreach (var (id, element) in Fields(Required(f, "types", ""), "/types", null))
        {
            var path = "/types/" + id;
            var tf = Fields(element, path, TypeFields);
            var minSpeed = Speed(tf, "minSpeed", path);
            var maxSpeed = Speed(tf, "maxSpeed", path);
            if (minSpeed >= maxSpeed)
                throw new TrackTypeFormatException("track-type.invalid-value", path + "/minSpeed", $"minSpeed ({minSpeed}) must be below maxSpeed ({maxSpeed}).");
            var weights = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var (part, w) in Fields(Required(tf, "weights", path), path + "/weights", null))
            {
                var weight = Integer(w, $"{path}/weights/{part}");
                if (weight is < 0 or > MaxWeight)
                    throw new TrackTypeFormatException("track-type.invalid-value", $"{path}/weights/{part}",
                        $"A weight must be between 0 and {MaxWeight}, not {weight}.");
                weights[part] = weight;
            }
            if (weights.Values.All(w => w == 0))
                throw new TrackTypeFormatException("track-type.invalid-value", path + "/weights", $"Track type '{id}' uses no block (all weights are 0).");
            types[id] = new TrackType(id, Text(Required(tf, "description", path), path + "/description"), weights, maxSpeed, minSpeed,
                tf.TryGetValue("minShare", out var share) ? Share(share, path + "/minShare") : null,
                tf.TryGetValue("maxTransitions", out var transitions) ? Transitions(transitions, path + "/maxTransitions") : null,
                StartHeight(tf, path), Gaps(tf, path), Rings(tf, path));
        }
        if (types.Count == 0)
            throw new TrackTypeFormatException("track-type.invalid-value", "/types", "There are no track types.");
        return new TrackTypeLibrary(environment, types);
    }

    private static SurfaceShare Share(JsonElement element, string path)
    {
        var f = Fields(element, path, ShareFields);
        var types = ConnectorTypes(f, path);
        var percent = Number(Required(f, "percent", path), path + "/percent");
        if (percent is <= 0 or > 100)
            throw new TrackTypeFormatException("track-type.invalid-value", path + "/percent", $"percent must be above 0 and at most 100, not {percent}.");
        List<string>? parts = null;
        if (f.TryGetValue("parts", out var partsElement))
        {
            if (partsElement.ValueKind != JsonValueKind.Array || partsElement.GetArrayLength() == 0)
                throw new TrackTypeFormatException("track-type.invalid-value", path + "/parts", "Expected a non-empty array of block, prefab or area ids.");
            parts = [.. partsElement.EnumerateArray().Select((p, i) => Text(p, $"{path}/parts/{i}"))];
        }
        return new SurfaceShare(types, percent, parts);
    }

    private static int StartHeight(Dictionary<string, JsonElement> f, string path)
    {
        if (!f.TryGetValue("startHeight", out var element))
            return 0;
        var height = Integer(element, path + "/startHeight");
        return height >= 0 ? height : throw new TrackTypeFormatException("track-type.invalid-value", path + "/startHeight", $"startHeight must not be negative, not {height}.");
    }

    private static SurfaceTransitions Transitions(JsonElement element, string path)
    {
        var f = Fields(element, path, TransitionFields);
        var types = ConnectorTypes(f, path);
        var count = Integer(Required(f, "count", path), path + "/count");
        if (count < 0)
            throw new TrackTypeFormatException("track-type.invalid-value", path + "/count", $"count must not be negative, not {count}.");
        var intoFinish = false;
        if (f.TryGetValue("lastIntoFinish", out var element2))
            intoFinish = element2.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => throw new TrackTypeFormatException("track-type.invalid-value", path + "/lastIntoFinish", "Expected true or false."),
            };
        return new SurfaceTransitions(types, count, intoFinish);
    }

    private static List<string> ConnectorTypes(Dictionary<string, JsonElement> f, string path)
    {
        var typesElement = Required(f, "connectorTypes", path);
        if (typesElement.ValueKind != JsonValueKind.Array || typesElement.GetArrayLength() == 0)
            throw new TrackTypeFormatException("track-type.invalid-value", path + "/connectorTypes", "Expected a non-empty array of connector types.");
        var types = typesElement.EnumerateArray().Select((t, i) => Text(t, $"{path}/connectorTypes/{i}")).ToList();
        if (types.Distinct(StringComparer.Ordinal).Count() != types.Count)
            throw new TrackTypeFormatException("track-type.invalid-value", path + "/connectorTypes", "A connector type is listed twice.");
        return types;
    }

    private static double Gaps(Dictionary<string, JsonElement> f, string path)
    {
        if (!f.TryGetValue("gaps", out var element))
            return 0;
        var gaps = Number(element, path + "/gaps");
        return gaps is >= 0 and <= 1000 ? gaps : throw new TrackTypeFormatException("track-type.invalid-value", path + "/gaps", $"gaps must be between 0 and 1000 (per 1000 cells), not {gaps}.");
    }

    private static double Rings(Dictionary<string, JsonElement> f, string path)
    {
        if (!f.TryGetValue("rings", out var element))
            return 0;
        var rings = Number(element, path + "/rings");
        return rings is >= 0 and <= 100 ? rings : throw new TrackTypeFormatException("track-type.invalid-value", path + "/rings", $"rings must be between 0 and 100 (percent of jumps), not {rings}.");
    }

    private static double? Speed(Dictionary<string, JsonElement> f, string name, string path)
    {
        if (!f.TryGetValue(name, out var element))
            return null;
        var speed = Number(element, path + "/" + name);
        return speed > 0 ? speed : throw new TrackTypeFormatException("track-type.invalid-value", path + "/" + name, $"{name} must be positive, not {speed}.");
    }

    /// <summary>The object's fields by name; unknown (when <paramref name="allowed"/> is given), duplicate and null fields are errors.</summary>
    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[]? allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new TrackTypeFormatException("track-type.invalid-value", path, "Expected an object.");
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + property.Name;
            if (allowed is not null && !allowed.Contains(property.Name))
                throw new TrackTypeFormatException("track-type.unknown-field", fieldPath, $"Unknown field '{property.Name}'.");
            if (property.Value.ValueKind == JsonValueKind.Null)
                throw new TrackTypeFormatException("track-type.invalid-value", fieldPath, $"Field '{property.Name}' is null.");
            if (!fields.TryAdd(property.Name, property.Value))
                throw new TrackTypeFormatException("track-type.duplicate-field", fieldPath, $"Field '{property.Name}' appears more than once.");
        }
        return fields;
    }

    private static JsonElement Required(Dictionary<string, JsonElement> f, string name, string path) =>
        f.TryGetValue(name, out var element)
            ? element
            : throw new TrackTypeFormatException("track-type.missing-field", path + "/" + name, $"Field '{name}' is missing.");

    private static double Number(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var v) && double.IsFinite(v)
            ? v
            : throw new TrackTypeFormatException("track-type.invalid-value", path, "Expected a number.");

    private static int Integer(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var v)
            ? v
            : throw new TrackTypeFormatException("track-type.invalid-value", path, "Expected an integer.");

    private static string Text(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(element.GetString())
            ? element.GetString()!
            : throw new TrackTypeFormatException("track-type.invalid-value", path, "Expected a non-empty string.");
}
