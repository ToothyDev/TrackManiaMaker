using System.Text;
using System.Text.Json;
using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Physics;

/// <summary>A physics table that can't be used; <see cref="Path"/> is a JSON Pointer to the offending field.</summary>
public sealed class PhysicsFormatException(string checkId, string path, string message) : DataFormatException(checkId, path, message)
{
    public override string FileKind => "Physics table";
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
        "acceleration", "braking", "cornerGrip", "lineOffset", "lineSmoothing", "startRun", "finishRun", "bumpHeight", "gateHeight", "margins", "blocks", "surfaces", "materials", "turbo", "landing",
    ];
    private static readonly string[] ValueFields = ["value", "source", "ref", "note"];
    private static readonly string[] CurveFields = ["points"];
    private static readonly string[] PointFields = ["speed", "value", "source", "ref", "note"];
    private static readonly string[] SharePointFields = ["share", "value", "source", "ref", "note"];
    private static readonly string[] MarginFields = ["curveSpeed", "minSpeed", "landingClearance", "landingAngle", "jumpSpeed", "headroom", "flightLandingAngle", "uphillLandingSpeed"];
    private static readonly string[] BlockFields = ["minEntrySpeed", "maxSpeed", "turbo", "freeWheel", "launch", "ringBelow", "ringAbove", "dip", "hump", "humps", "wallExit", "wallPath", "wallClimb", "wallTime", "takeoffSpin", "exitSlip", "exitImpact", "turboWeakest", "turboStrongest", "down", "climb", "turnaround", "turnaroundRing", "pipe", "ontoPipe", "pipeRow"];
    private static readonly string[] VariantFields = ["minEntrySpeed", "wallExit", "wallPath", "wallTime"];
    private static readonly string[] TurboFields = ["acceleration", "seconds"];
    private static readonly string[] LandingFields = ["roadSpin", "curveSpin", "diagonalSpin", "settlePerDegree", "maxSlip", "settlePerImpact", "hitShare"];
    private static readonly string[] MaterialFields = ["blocks", "acceleration", "cornerGrip", "corneringLoss"];
    private static readonly string[] SurfaceFields = ["height", "slopeGrade"];

    /// <summary>What a number must be to be valid, and how the error says so.</summary>
    private readonly record struct Rule(Func<double, bool> Valid, string Text);

    private static readonly Rule Positive = new(v => v > 0, "positive");
    private static readonly Rule NonNegative = new(v => v >= 0, "0 or more");
    private static readonly Rule Share = new(v => v is > 0 and <= 1, "between 0 (exclusive) and 1");
    private static readonly Rule WallShare = new(v => v > 0 && v <= 1, "above 0 and at most 1");

    /// <summary>The table of an environment: <c>&lt;directory&gt;/&lt;environment&gt;.json</c>; its block ids must be in the catalog.</summary>
    public static PhysicsTable LoadForEnvironment(string directory, BlockCatalog catalog) =>
        ReadForEnvironment(File.ReadAllBytes(CatalogJson.EnvironmentFile(directory, catalog.Environment)), catalog);

    /// <summary>JSON bytes of the catalog's environment file → physics table, checked against the catalog.</summary>
    public static PhysicsTable ReadForEnvironment(ReadOnlyMemory<byte> utf8Json, BlockCatalog catalog)
    {
        var table = Read(utf8Json);
        if (table.Environment != catalog.Environment)
            throw new PhysicsFormatException("physics.invalid-value", "/environment",
                $"environment '{table.Environment}' doesn't match the file name '{catalog.Environment}'.");
        foreach (var id in table.Blocks.Keys)
            if (catalog.Find(BlockPhysics.BlockOf(id)) is null)
                throw new PhysicsFormatException("physics.unknown-block", "/blocks/" + id,
                    $"Block '{id}' is not in the {catalog.Environment} catalog.");
        foreach (var (id, material) in table.Materials)
            if (catalog.Find(id) is null)
                throw new PhysicsFormatException("physics.unknown-block", $"/materials/{material.Name}/blocks",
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
        using var doc = JsonFormat.Parse(utf8Json, message => new PhysicsFormatException("physics.invalid-json", "", message));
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
            Value(marginFields, "curveSpeed", "/margins", Share),
            Value(marginFields, "minSpeed", "/margins", new(v => v >= 1, "1 or more")),
            Value(marginFields, "landingClearance", "/margins", NonNegative),
            Value(marginFields, "landingAngle", "/margins", new(v => v is > 0 and < 90, "between 0 and 90 (degrees, exclusive)")),
            Value(marginFields, "jumpSpeed", "/margins", Share),
            OptionalValue(marginFields, "headroom", "/margins", NonNegative),
            OptionalValue(marginFields, "flightLandingAngle", "/margins", new(v => v is > 0 and < 90, "between 0 and 90 (degrees, exclusive)")),
            OptionalValue(marginFields, "uphillLandingSpeed", "/margins", new(v => v > 0, "more than 0 (m/s)")));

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
                    OptionalValue(bf, "minEntrySpeed", path, Positive),
                    OptionalValue(bf, "maxSpeed", path, Positive),
                    OptionalValue(bf, "turbo", path, Positive),
                    OptionalValue(bf, "freeWheel", path, NonNegative),
                    OptionalValue(bf, "launch", path, Positive),
                    OptionalValue(bf, "ringBelow", path, Positive),
                    OptionalValue(bf, "ringAbove", path, Positive),
                    OptionalValue(bf, "dip", path, Positive),
                    OptionalValue(bf, "hump", path, Positive),
                    OptionalValue(bf, "humps", path, new(v => v is >= 1 and <= 10 && v == Math.Floor(v), "a whole number from 1 to 10")),
                    OptionalValue(bf, "wallExit", path, WallShare),
                    OptionalValue(bf, "wallPath", path, Positive),
                    OptionalValue(bf, "wallClimb", path, NonNegative),
                    OptionalValue(bf, "wallTime", path, Positive),
                    OptionalValue(bf, "takeoffSpin", path, NonNegative),
                    OptionalValue(bf, "exitSlip", path, new(v => v is >= 0 and < 90, "0 or more, below 90 (degrees)")),
                    OptionalValue(bf, "exitImpact", path, NonNegative),
                    OptionalValue(bf, "turboWeakest", path, Positive),
                    OptionalValue(bf, "turboStrongest", path, Positive));
                if ((block.TurboWeakest is null) != (block.TurboStrongest is null) || (block.TurboWeakest is not null && block.Turbo is null))
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' needs 'turbo', 'turboWeakest' and 'turboStrongest' (a turbo that varies), or only 'turbo'.");
                if (block.TurboWeakest is { } weakest && !(weakest.Value <= block.Turbo!.Value && block.Turbo.Value <= block.TurboStrongest!.Value))
                    throw new PhysicsFormatException("physics.invalid-value", path, $"Block '{id}': 'turbo' must lie between 'turboWeakest' and 'turboStrongest'.");
                if ((block.ExitSlip is null) != (block.ExitImpact is null))
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' needs both 'exitSlip' and 'exitImpact' (how its ride lands), or neither.");
                if (block.WallClimb is not null && block.WallPath is null)
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' has 'wallClimb', which grows its 'wallPath': it needs one.");
                if (block.Hump is not null && block.Dip is not null || block.Humps is not null && block.Hump is null)
                    throw new PhysicsFormatException("physics.invalid-value", path, $"Block '{id}' has a 'dip' or a 'hump', and 'humps' only with a 'hump'.");
                if ((block.RingBelow is null) != (block.RingAbove is null))
                    throw new PhysicsFormatException("physics.missing-field", path, $"Block '{id}' needs both 'ringBelow' and 'ringAbove' (a ring's opening), or neither.");
                if (block.Turbo is not null && !f.ContainsKey("turbo"))
                    throw new PhysicsFormatException("physics.missing-field", "/turbo", $"Block '{id}' has a turbo, so the table needs 'turbo'.");
                blocks[id] = block;
                // A gap loop driven down (task 10.7c, decision 158), a lane-swap loop climbing high (task 10.7e, decision 160) and a
                // turnaround (task 10.10, keyed by the area's quarter pipe; its ring values, decision 208) and a pipe into a road loop, a road loop onto a pipe or a pipe row into a road loop (decisions 207, 210, 227, keyed by the loop half):
                // the same wall values for that ride, kept under the block's id + DownSuffix or ClimbSuffix. A ride without its own
                // path takes the block's (and its growth with the climb, task 10.7j).
                foreach (var (field, suffix) in BlockPhysics.Variants)
                {
                    if (!bf.TryGetValue(field, out var variantElement))
                        continue;
                    var variantPath = path + "/" + field;
                    var vf = Fields(variantElement, variantPath, VariantFields);
                    var variantWallPath = OptionalValue(vf, "wallPath", variantPath, Positive);
                    blocks[id + suffix] = new BlockPhysics(
                        MinEntrySpeed: OptionalValue(vf, "minEntrySpeed", variantPath, Positive),
                        WallExit: OptionalValue(vf, "wallExit", variantPath, WallShare),
                        WallPath: variantWallPath ?? block.WallPath,
                        WallClimb: variantWallPath is null ? block.WallClimb : null,
                        WallTime: OptionalValue(vf, "wallTime", variantPath, Positive));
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
                    Value(sf, "height", path, new(v => Math.Abs(v) < 1000, "a height in metres")),
                    OptionalValue(sf, "slopeGrade", path, Positive));
            }
        }

        return new PhysicsTable
        {
            FormatVersion = version,
            Environment = environmentElement.GetString()!,
            CellWidth = Value(f, "cellWidth", "", Positive),
            CellHeight = Value(f, "cellHeight", "", Positive),
            Gravity = Value(f, "gravity", "", Positive),
            AirDrag = OptionalValue(f, "airDrag", "", NonNegative),
            SlopeGravity = OptionalValue(f, "slopeGravity", "", Positive),
            SlopeGrade = Value(f, "slopeGrade", "", Positive),
            MaxSpeed = Value(f, "maxSpeed", "", Positive),
            Acceleration = Curve(Required(f, "acceleration", ""), "/acceleration"),
            Braking = Curve(Required(f, "braking", ""), "/braking", positive: true),
            CornerGrip = Curve(Required(f, "cornerGrip", ""), "/cornerGrip", positive: true),
            LineOffset = Value(f, "lineOffset", "", NonNegative),
            LineSmoothing = Value(f, "lineSmoothing", "", NonNegative),
            StartRun = Value(f, "startRun", "", NonNegative),
            FinishRun = Value(f, "finishRun", "", NonNegative),
            BumpHeight = Value(f, "bumpHeight", "", NonNegative),
            GateHeight = Value(f, "gateHeight", "", Positive),
            Margins = margins,
            Blocks = blocks,
            Surfaces = surfaces,
            Materials = f.TryGetValue("materials", out var materialsElement) ? ReadMaterials(materialsElement) : new Dictionary<string, MaterialPhysics>(),
            Turbo = f.TryGetValue("turbo", out var turboElement) ? ReadTurbo(turboElement) : null,
            Landing = f.TryGetValue("landing", out var landingElement) ? ReadLanding(landingElement) : null,
        };
    }

    /// <summary>The materials (decision 223), by the blocks made of them.</summary>
    private static SortedDictionary<string, MaterialPhysics> ReadMaterials(JsonElement element)
    {
        var byBlock = new SortedDictionary<string, MaterialPhysics>(StringComparer.Ordinal);
        foreach (var (name, materialElement) in Fields(element, "/materials", null))
        {
            var path = "/materials/" + name;
            var mf = Fields(materialElement, path, MaterialFields);
            var material = new MaterialPhysics(name,
                mf.TryGetValue("acceleration", out var acceleration) ? Curve(acceleration, path + "/acceleration") : null,
                mf.TryGetValue("cornerGrip", out var grip) ? Curve(grip, path + "/cornerGrip", positive: true) : null,
                mf.TryGetValue("corneringLoss", out var loss) ? Curve(loss, path + "/corneringLoss", by: "share") : null);
            if (material.Acceleration is null && material.CornerGrip is null && material.CorneringLoss is null)
                throw new PhysicsFormatException("physics.missing-field", path, $"Material '{name}' needs 'acceleration', 'cornerGrip' or 'corneringLoss'.");
            var blocks = Required(mf, "blocks", path);
            if (blocks.ValueKind != JsonValueKind.Array || blocks.GetArrayLength() == 0)
                throw new PhysicsFormatException("physics.invalid-value", path + "/blocks", "blocks must be a non-empty array of block ids.");
            var i = 0;
            foreach (var block in blocks.EnumerateArray())
            {
                var blockPath = $"{path}/blocks/{i++}";
                if (block.ValueKind != JsonValueKind.String)
                    throw new PhysicsFormatException("physics.invalid-value", blockPath, "A block must be a block id (a string).");
                if (!byBlock.TryAdd(block.GetString()!, material))
                    throw new PhysicsFormatException("physics.invalid-value", blockPath, $"Block '{block.GetString()}' is listed twice; it can have one material.");
            }
        }
        return byBlock;
    }

    private static LandingPhysics ReadLanding(JsonElement element)
    {
        var lf = Fields(element, "/landing", LandingFields);
        return new LandingPhysics(
            Value(lf, "roadSpin", "/landing", NonNegative),
            Value(lf, "curveSpin", "/landing", NonNegative),
            Value(lf, "diagonalSpin", "/landing", NonNegative),
            Value(lf, "settlePerDegree", "/landing", NonNegative),
            Value(lf, "maxSlip", "/landing", new(v => v is >= 0 and <= 90, "0 to 90 (degrees)")),
            Value(lf, "settlePerImpact", "/landing", NonNegative),
            Value(lf, "hitShare", "/landing", new(v => v is >= 0 and <= 1, "0 to 1")));
    }

    private static TurboPhysics ReadTurbo(JsonElement element)
    {
        var tf = Fields(element, "/turbo", TurboFields);
        return new TurboPhysics(
            Curve(Required(tf, "acceleration", "/turbo"), "/turbo/acceleration", positive: true),
            Curve(Required(tf, "seconds", "/turbo"), "/turbo/seconds", positive: true));
    }

    /// <param name="by">What the values depend on: <c>speed</c> (km/h) or <c>share</c> (of the grip used).</param>
    private static PhysicsCurve Curve(JsonElement element, string path, bool positive = false, string by = "speed")
    {
        var points = Required(Fields(element, path, CurveFields), "points", path);
        if (points.ValueKind != JsonValueKind.Array || points.GetArrayLength() == 0)
            throw new PhysicsFormatException("physics.invalid-value", path + "/points", "points must be a non-empty array.");
        var list = new List<CurvePoint>();
        var i = 0;
        foreach (var p in points.EnumerateArray())
        {
            var pPath = $"{path}/points/{i++}";
            var pf = Fields(p, pPath, by == "share" ? SharePointFields : PointFields);
            var speed = Number(Required(pf, by, pPath), pPath + "/" + by);
            if (list.Count == 0 ? speed != 0 : speed <= list[^1].SpeedKmh)
                throw new PhysicsFormatException("physics.invalid-value", pPath + "/" + by,
                    list.Count == 0 ? $"The first point must be at {by} 0." : $"The points must go up in {by}.");
            var (source, reference, note) = Provenance(pf, pPath);
            var value = Number(Required(pf, "value", pPath), pPath + "/value");
            if (positive && value <= 0)
                throw new PhysicsFormatException("physics.invalid-value", pPath + "/value", $"Values must be positive, not {value}.");
            list.Add(new CurvePoint(speed, value, source, reference, note));
        }
        return new PhysicsCurve(list);
    }

    private static PhysicsValue Value(Dictionary<string, JsonElement> f, string name, string path, Rule rule) =>
        OptionalValue(f, name, path, rule) ?? throw Missing(path, name);

    private static PhysicsValue? OptionalValue(Dictionary<string, JsonElement> f, string name, string path, Rule rule)
    {
        if (!f.TryGetValue(name, out var element))
            return null;
        var vPath = path + "/" + name;
        var vf = Fields(element, vPath, ValueFields);
        var value = Number(Required(vf, "value", vPath), vPath + "/value");
        if (!rule.Valid(value))
            throw new PhysicsFormatException("physics.invalid-value", vPath + "/value", $"{name} must be {rule.Text}, not {value}.");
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
    private static Exception Fail(string check, string path, string message) => new PhysicsFormatException("physics." + check, path, message);

    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[]? allowed) => JsonFormat.PlainFields(element, path, allowed, Fail);

    private static JsonElement Required(Dictionary<string, JsonElement> f, string name, string path) => JsonFormat.Required(f, name, path, Fail);

    private static PhysicsFormatException Missing(string path, string name) =>
        new("physics.missing-field", path + "/" + name, $"Field '{name}' is missing.");

    private static double Number(JsonElement element, string path) => JsonFormat.Number(element, path, Fail);

    private static int Integer(JsonElement element, string path) => JsonFormat.Integer(element, path, Fail);

    private static string Text(JsonElement element, string path) => JsonFormat.Text(element, path, Fail);
}
