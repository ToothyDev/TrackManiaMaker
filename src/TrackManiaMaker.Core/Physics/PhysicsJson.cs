using System.Text;
using System.Text.Json;
using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Physics;

/// <summary>A physics table that can't be used; <see cref="Path"/> is a JSON Pointer to the offending field.</summary>
public sealed class PhysicsFormatException(string checkId, string path, string message) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;
}

/// <summary>
/// Reads physics tables (docs/physics-format.md). Strict like the catalog reader: unknown or
/// duplicate fields, nulls, missing values and impossible numbers are errors, so a typo in
/// hand-entered measurements can't silently change results.
/// </summary>
public static class PhysicsJson
{
    public static readonly string[] Sources = ["measured", "derived", "published", "user", "estimate"];

    private static readonly string[] TopLevelFields =
    [
        "formatVersion", "environment", "cellWidth", "cellHeight", "gravity", "airDrag", "slopeGravity", "slopeGrade", "maxSpeed",
        "acceleration", "braking", "cornerGrip", "lineOffset", "lineSmoothing", "startRun", "finishRun", "bumpHeight", "gateHeight", "margins", "blocks", "surfaces", "turbo", "landing",
    ];
    private static readonly string[] ValueFields = ["value", "source", "ref", "note"];
    private static readonly string[] CurveFields = ["points"];
    private static readonly string[] PointFields = ["speed", "value", "source", "ref", "note"];
    private static readonly string[] MarginFields = ["curveSpeed", "minSpeed", "landingClearance", "landingAngle", "jumpSpeed"];
    private static readonly string[] BlockFields = ["minEntrySpeed", "maxSpeed", "turbo", "freeWheel", "launch", "ringBelow", "ringAbove", "dip", "wallExit", "wallPath", "wallClimb", "wallTime", "takeoffSpin", "exitSlip", "exitImpact", "down", "climb", "turnaround"];
    private static readonly string[] VariantFields = ["minEntrySpeed", "wallExit", "wallPath"];
    private static readonly string[] TurboFields = ["acceleration", "seconds"];
    private static readonly string[] LandingFields = ["roadSpin", "curveSpin", "diagonalSpin", "settlePerDegree", "maxSlip", "settlePerImpact", "hitShare"];
    private static readonly string[] SurfaceFields = ["height", "slopeGrade"];

    /// <summary>The table of an environment: <c>&lt;directory&gt;/&lt;environment&gt;.json</c>; its block ids must be in the catalog.</summary>
    public static PhysicsTable LoadForEnvironment(string directory, BlockCatalog catalog)
    {
        var path = System.IO.Path.Combine(directory, catalog.Environment + ".json");
        var table = Read(File.ReadAllBytes(path));
        if (table.Environment != catalog.Environment)
            throw new PhysicsFormatException("physics.invalid-value", "/environment",
                $"environment '{table.Environment}' doesn't match the file name '{catalog.Environment}'.");
        foreach (var id in table.Blocks.Keys)
            if (catalog.Find(BlockPhysics.BlockOf(id)) is null)
                throw new PhysicsFormatException("physics.unknown-block", "/blocks/" + id,
                    $"Block '{id}' is not in the {catalog.Environment} catalog.");
        foreach (var type in table.Surfaces.Keys)
            if (!catalog.ConnectorTypes.Contains(type))
                throw new PhysicsFormatException("physics.unknown-connector-type", "/surfaces/" + type,
                    $"Connector type '{type}' is not in the {catalog.Environment} catalog.");
        return table;
    }

    public static PhysicsTable Read(string json) => Read(Encoding.UTF8.GetBytes(json));

    public static PhysicsTable Read(ReadOnlyMemory<byte> utf8Json)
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
            throw new PhysicsFormatException("physics.invalid-json", "",
                $"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
        using (doc)
            return ReadTable(doc.RootElement);
    }

    private static PhysicsTable ReadTable(JsonElement root)
    {
        var f = Fields(root, "", TopLevelFields);
        var version = Integer(Required(f, "formatVersion", ""), "/formatVersion");
        if (version != PhysicsTable.CurrentFormatVersion)
            throw new PhysicsFormatException("physics.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {PhysicsTable.CurrentFormatVersion}.");

        var environmentElement = Required(f, "environment", "");
        if (environmentElement.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(environmentElement.GetString()))
            throw new PhysicsFormatException("physics.invalid-value", "/environment", "environment must be a non-empty string.");

        var marginFields = Fields(Required(f, "margins", ""), "/margins", MarginFields);
        var margins = new PhysicsMargins(
            Value(marginFields, "curveSpeed", "/margins", v => v is > 0 and <= 1, "between 0 (exclusive) and 1"),
            Value(marginFields, "minSpeed", "/margins", v => v >= 1, "1 or more"),
            Value(marginFields, "landingClearance", "/margins", v => v >= 0, "0 or more"),
            Value(marginFields, "landingAngle", "/margins", v => v is > 0 and < 90, "between 0 and 90 (degrees, exclusive)"),
            Value(marginFields, "jumpSpeed", "/margins", v => v is > 0 and <= 1, "between 0 (exclusive) and 1"));

        var blocks = new SortedDictionary<string, BlockPhysics>(StringComparer.Ordinal);
        if (f.TryGetValue("blocks", out var blocksElement))
        {
            foreach (var (id, element) in Fields(blocksElement, "/blocks", null))
            {
                var path = "/blocks/" + id;
                var bf = Fields(element, path, BlockFields);
                if (bf.Count == 0)
                    throw new PhysicsFormatException("physics.invalid-value", path, $"Block '{id}' has no values.");
                var block = new BlockPhysics(
                    OptionalValue(bf, "minEntrySpeed", path, v => v > 0, "positive"),
                    OptionalValue(bf, "maxSpeed", path, v => v > 0, "positive"),
                    OptionalValue(bf, "turbo", path, v => v > 0, "positive"),
                    OptionalValue(bf, "freeWheel", path, v => v >= 0, "0 or more"),
                    OptionalValue(bf, "launch", path, v => v > 0, "positive"),
                    OptionalValue(bf, "ringBelow", path, v => v > 0, "positive"),
                    OptionalValue(bf, "ringAbove", path, v => v > 0, "positive"),
                    OptionalValue(bf, "dip", path, v => v > 0, "positive"),
                    OptionalValue(bf, "wallExit", path, v => v > 0 && v <= 1, "above 0 and at most 1"),
                    OptionalValue(bf, "wallPath", path, v => v > 0, "positive"),
                    OptionalValue(bf, "wallClimb", path, v => v >= 0, "0 or more"),
                    OptionalValue(bf, "wallTime", path, v => v > 0, "positive"),
                    OptionalValue(bf, "takeoffSpin", path, v => v >= 0, "0 or more"),
                    OptionalValue(bf, "exitSlip", path, v => v is >= 0 and < 90, "0 or more, below 90 (degrees)"),
                    OptionalValue(bf, "exitImpact", path, v => v >= 0, "0 or more"));
                if ((block.ExitSlip is null) != (block.ExitImpact is null))
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' needs both 'exitSlip' and 'exitImpact' (how its ride lands), or neither.");
                if (block.WallClimb is not null && block.WallPath is null)
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' has 'wallClimb', which grows its 'wallPath': it needs one.");
                if ((block.RingBelow is null) != (block.RingAbove is null))
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' needs both 'ringBelow' and 'ringAbove' (a ring's opening), or neither.");
                if (block.Turbo is not null && !f.ContainsKey("turbo"))
                    throw new PhysicsFormatException("physics.missing-field", "/turbo", $"Block '{id}' has a turbo, so the table needs 'turbo'.");
                blocks[id] = block;
                // A gap loop driven down (task 10.7c, decision 158), a lane-swap loop climbing high (task 10.7e, decision 160) and a
                // turnaround (task 10.10, keyed by the area's quarter pipe):
                // the same wall values for that ride, kept under the block's id + DownSuffix or ClimbSuffix. A ride without its own
                // path takes the block's (and its growth with the climb, task 10.7j).
                foreach (var (field, suffix) in new[] { ("down", BlockPhysics.DownSuffix), ("climb", BlockPhysics.ClimbSuffix), ("turnaround", BlockPhysics.TurnaroundSuffix) })
                {
                    if (!bf.TryGetValue(field, out var variantElement))
                        continue;
                    var variantPath = path + "/" + field;
                    var vf = Fields(variantElement, variantPath, VariantFields);
                    var variantWallPath = OptionalValue(vf, "wallPath", variantPath, v => v > 0, "positive");
                    blocks[id + suffix] = new BlockPhysics(
                        MinEntrySpeed: OptionalValue(vf, "minEntrySpeed", variantPath, v => v > 0, "positive"),
                        WallExit: OptionalValue(vf, "wallExit", variantPath, v => v > 0 && v <= 1, "above 0 and at most 1"),
                        WallPath: variantWallPath ?? block.WallPath,
                        WallClimb: variantWallPath is null ? block.WallClimb : null);
                }
            }
        }

        var surfaces = new SortedDictionary<string, SurfacePhysics>(StringComparer.Ordinal);
        if (f.TryGetValue("surfaces", out var surfacesElement))
        {
            foreach (var (type, element) in Fields(surfacesElement, "/surfaces", null))
            {
                var path = "/surfaces/" + type;
                var sf = Fields(element, path, SurfaceFields);
                surfaces[type] = new SurfacePhysics(
                    Value(sf, "height", path, v => Math.Abs(v) < 1000, "a height in metres"),
                    OptionalValue(sf, "slopeGrade", path, v => v > 0, "positive"));
            }
        }

        return new PhysicsTable
        {
            FormatVersion = version,
            Environment = environmentElement.GetString()!,
            CellWidth = Value(f, "cellWidth", "", v => v > 0, "positive"),
            CellHeight = Value(f, "cellHeight", "", v => v > 0, "positive"),
            Gravity = Value(f, "gravity", "", v => v > 0, "positive"),
            AirDrag = OptionalValue(f, "airDrag", "", v => v >= 0, "0 or more"),
            SlopeGravity = OptionalValue(f, "slopeGravity", "", v => v > 0, "positive"),
            SlopeGrade = Value(f, "slopeGrade", "", v => v > 0, "positive"),
            MaxSpeed = Value(f, "maxSpeed", "", v => v > 0, "positive"),
            Acceleration = Curve(Required(f, "acceleration", ""), "/acceleration"),
            Braking = Curve(Required(f, "braking", ""), "/braking", positive: true),
            CornerGrip = Curve(Required(f, "cornerGrip", ""), "/cornerGrip", positive: true),
            LineOffset = Value(f, "lineOffset", "", v => v >= 0, "0 or more"),
            LineSmoothing = Value(f, "lineSmoothing", "", v => v >= 0, "0 or more"),
            StartRun = Value(f, "startRun", "", v => v >= 0, "0 or more"),
            FinishRun = Value(f, "finishRun", "", v => v >= 0, "0 or more"),
            BumpHeight = Value(f, "bumpHeight", "", v => v >= 0, "0 or more"),
            GateHeight = Value(f, "gateHeight", "", v => v > 0, "positive"),
            Margins = margins,
            Blocks = blocks,
            Surfaces = surfaces,
            Turbo = f.TryGetValue("turbo", out var turboElement) ? ReadTurbo(turboElement) : null,
            Landing = f.TryGetValue("landing", out var landingElement) ? ReadLanding(landingElement) : null,
        };
    }

    private static LandingPhysics ReadLanding(JsonElement element)
    {
        var lf = Fields(element, "/landing", LandingFields);
        return new LandingPhysics(
            Value(lf, "roadSpin", "/landing", v => v >= 0, "0 or more"),
            Value(lf, "curveSpin", "/landing", v => v >= 0, "0 or more"),
            Value(lf, "diagonalSpin", "/landing", v => v >= 0, "0 or more"),
            Value(lf, "settlePerDegree", "/landing", v => v >= 0, "0 or more"),
            Value(lf, "maxSlip", "/landing", v => v is >= 0 and <= 90, "0 to 90 (degrees)"),
            Value(lf, "settlePerImpact", "/landing", v => v >= 0, "0 or more"),
            Value(lf, "hitShare", "/landing", v => v is >= 0 and <= 1, "0 to 1"));
    }

    private static TurboPhysics ReadTurbo(JsonElement element)
    {
        var tf = Fields(element, "/turbo", TurboFields);
        return new TurboPhysics(
            Curve(Required(tf, "acceleration", "/turbo"), "/turbo/acceleration", positive: true),
            Curve(Required(tf, "seconds", "/turbo"), "/turbo/seconds", positive: true));
    }

    private static PhysicsCurve Curve(JsonElement element, string path, bool positive = false)
    {
        var points = Required(Fields(element, path, CurveFields), "points", path);
        if (points.ValueKind != JsonValueKind.Array || points.GetArrayLength() == 0)
            throw new PhysicsFormatException("physics.invalid-value", path + "/points", "points must be a non-empty array.");
        var list = new List<CurvePoint>();
        var i = 0;
        foreach (var p in points.EnumerateArray())
        {
            var pPath = $"{path}/points/{i++}";
            var pf = Fields(p, pPath, PointFields);
            var speed = Number(Required(pf, "speed", pPath), pPath + "/speed");
            if (list.Count == 0 ? speed != 0 : speed <= list[^1].SpeedKmh)
                throw new PhysicsFormatException("physics.invalid-value", pPath + "/speed",
                    list.Count == 0 ? "The first point must be at speed 0." : "Speeds must go up from point to point.");
            var (source, reference, note) = Provenance(pf, pPath);
            var value = Number(Required(pf, "value", pPath), pPath + "/value");
            if (positive && value <= 0)
                throw new PhysicsFormatException("physics.invalid-value", pPath + "/value", $"Values must be positive, not {value}.");
            list.Add(new CurvePoint(speed, value, source, reference, note));
        }
        return new PhysicsCurve(list);
    }

    private static PhysicsValue Value(Dictionary<string, JsonElement> f, string name, string path, Func<double, bool> valid, string rule) =>
        OptionalValue(f, name, path, valid, rule) ?? throw Missing(path, name);

    private static PhysicsValue? OptionalValue(Dictionary<string, JsonElement> f, string name, string path, Func<double, bool> valid, string rule)
    {
        if (!f.TryGetValue(name, out var element))
            return null;
        var vPath = path + "/" + name;
        var vf = Fields(element, vPath, ValueFields);
        var value = Number(Required(vf, "value", vPath), vPath + "/value");
        if (!valid(value))
            throw new PhysicsFormatException("physics.invalid-value", vPath + "/value", $"{name} must be {rule}, not {value}.");
        var (source, reference, note) = Provenance(vf, vPath);
        return new PhysicsValue(value, source, reference, note);
    }

    private static (string Source, string? Ref, string? Note) Provenance(Dictionary<string, JsonElement> f, string path)
    {
        var source = Text(Required(f, "source", path), path + "/source");
        if (!Sources.Contains(source))
            throw new PhysicsFormatException("physics.invalid-value", path + "/source",
                $"source must be one of {string.Join(", ", Sources)}, not '{source}'.");
        return (source,
            f.TryGetValue("ref", out var r) ? Text(r, path + "/ref") : null,
            f.TryGetValue("note", out var n) ? Text(n, path + "/note") : null);
    }

    /// <summary>The object's fields by name; unknown (when <paramref name="allowed"/> is given), duplicate and null fields are errors.</summary>
    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[]? allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw new PhysicsFormatException("physics.invalid-value", path, "Expected an object.");
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + property.Name;
            if (allowed is not null && !allowed.Contains(property.Name))
                throw new PhysicsFormatException("physics.unknown-field", fieldPath, $"Unknown field '{property.Name}'.");
            if (property.Value.ValueKind == JsonValueKind.Null)
                throw new PhysicsFormatException("physics.invalid-value", fieldPath, $"Field '{property.Name}' is null.");
            if (!fields.TryAdd(property.Name, property.Value))
                throw new PhysicsFormatException("physics.duplicate-field", fieldPath, $"Field '{property.Name}' appears more than once.");
        }
        return fields;
    }

    private static JsonElement Required(Dictionary<string, JsonElement> f, string name, string path) =>
        f.TryGetValue(name, out var element) ? element : throw Missing(path, name);

    private static PhysicsFormatException Missing(string path, string name) =>
        new("physics.missing-field", path + "/" + name, $"Field '{name}' is missing.");

    private static double Number(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var v) && double.IsFinite(v)
            ? v
            : throw new PhysicsFormatException("physics.invalid-value", path, "Expected a number.");

    private static int Integer(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var v)
            ? v
            : throw new PhysicsFormatException("physics.invalid-value", path, "Expected an integer.");

    private static string Text(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(element.GetString())
            ? element.GetString()!
            : throw new PhysicsFormatException("physics.invalid-value", path, "Expected a non-empty string.");
}
