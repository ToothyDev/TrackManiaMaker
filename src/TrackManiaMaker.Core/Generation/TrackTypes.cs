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
/// once it got there (<see cref="MinSpeedKmh"/>).
/// </summary>
public sealed record TrackType(string Id, string Description, IReadOnlyDictionary<string, int> Weights, double? MaxSpeedKmh, double? MinSpeedKmh)
{
    public int Weight(string partId) => Weights.TryGetValue(partId, out var w) ? w : 0;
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
    private static readonly string[] TypeFields = ["description", "minSpeed", "maxSpeed", "weights"];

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
            foreach (var id in type.Weights.Keys)
            {
                var usable = catalog.Find(id) is { } b
                    ? b.Role is BlockRole.Normal or BlockRole.Checkpoint && b.Connectors.Count >= 2
                    : prefabs.Prefabs.Any(p => p.Id == id);
                if (!usable)
                    throw new TrackTypeFormatException("track-type.unknown-part", $"/types/{type.Id}/weights/{id}",
                        $"'{id}' is not a {catalog.Environment} block with two road ends (other than start and finish) or prefab.");
            }
        return library;
    }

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
            types[id] = new TrackType(id, Text(Required(tf, "description", path), path + "/description"), weights, maxSpeed, minSpeed);
        }
        if (types.Count == 0)
            throw new TrackTypeFormatException("track-type.invalid-value", "/types", "There are no track types.");
        return new TrackTypeLibrary(environment, types);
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
