using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrackManiaMaker.Core.Specs;

/// <summary>
/// A spec file that can't be read. <see cref="Path"/> is a JSON Pointer to the offending
/// field ("" = the whole document), <see cref="CheckId"/> a stable id such as
/// <c>spec.unknown-field</c> (docs/spec-format.md, "How errors point at pieces").
/// </summary>
public sealed class SpecFormatException(string checkId, string path, string message) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;

    /// <summary>0-based index into <c>pieces</c> when the error is inside a piece, else null.</summary>
    public int? PieceIndex { get; } = ParsePieceIndex(path);

    private static int? ParsePieceIndex(string path)
    {
        const string prefix = "/pieces/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        var rest = path[prefix.Length..];
        var end = rest.IndexOf('/');
        return int.TryParse(end < 0 ? rest : rest[..end], out var index) ? index : null;
    }
}

/// <summary>
/// Reads and writes track specs as JSON. Reading is strict (unknown/duplicate fields,
/// wrong types and nulls are errors); writing is stable (same spec = same bytes).
/// Hand-written instead of System.Text.Json serialization so both rules are explicit.
/// </summary>
public static class SpecJson
{
    private static readonly string[] TopLevelFields = ["formatVersion", "name", "environment", "trackType", "generator", "pieces"];
    private static readonly string[] GeneratorFields = ["name", "version", "seed", "options"];
    private static readonly string[] PieceFields = ["block", "prefab", "area", "x", "y", "z", "direction", "params", "width", "shift", "path"];

    // ---------------------------------------------------------------- writing

    /// <summary>Spec → UTF-8 JSON bytes (no BOM, "\n", 2-space indent, final newline).</summary>
    public static byte[] Write(TrackSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", spec.FormatVersion);
            WriteOptional(w, "name", spec.Name);
            w.WriteString("environment", spec.Environment);
            WriteOptional(w, "trackType", spec.TrackType);
            if (spec.Generator is { } g)
            {
                w.WriteStartObject("generator");
                w.WriteString("name", g.Name);
                w.WriteString("version", g.Version);
                w.WriteNumber("seed", g.Seed);
                WriteValues(w, "options", g.Options);
                w.WriteEndObject();
            }
            w.WriteStartArray("pieces");
            foreach (var p in spec.Pieces)
            {
                w.WriteStartObject();
                WriteOptional(w, "block", p.Block);
                WriteOptional(w, "prefab", p.Prefab);
                WriteOptional(w, "area", p.Area);
                w.WriteNumber("x", p.X);
                w.WriteNumber("y", p.Y);
                w.WriteNumber("z", p.Z);
                w.WriteString("direction", p.Direction.ToString());
                WriteValues(w, "params", p.Params);
                if (p.Width is { } width)
                    w.WriteNumber("width", width);
                if (p.Shift is { } shift)
                    w.WriteNumber("shift", shift);
                if (p.Path is { } steps)
                {
                    w.WriteStartArray("path");
                    foreach (var step in steps)
                    {
                        w.WriteStartObject();
                        w.WriteNumber(step.Turn.ToString().ToLowerInvariant(), step.Cells);
                        if (step.Floor is { } floor)
                            w.WriteString("floor", floor);
                        if (step.Across is { } across)
                            w.WriteNumber("across", across);
                        if (step.Along is { } along)
                            w.WriteNumber("along", along);
                        if (step.Slope is { } slope)
                            w.WriteString("slope", slope.ToString().ToLowerInvariant());
                        if (step.Checkpoint is { } checkpoint)
                            w.WriteString("checkpoint", checkpoint);
                        if (step.Bank is { } bank)
                            w.WriteNumber("bank", bank);
                        if (step.Side is { } side)
                            w.WriteString("side", side.ToString().ToLowerInvariant());
                        if (step.Rows is { } rows)
                            w.WriteNumber("rows", rows);
                        if (step.Wall is { } wall)
                            w.WriteNumber("wall", wall);
                        if (step.RunIn is { } runIn)
                            w.WriteNumber("runIn", runIn);
                        if (step.RunOut is { } runOut)
                            w.WriteNumber("runOut", runOut);
                        if (step.UTurn is { } uturn)
                            w.WriteBoolean("uturn", uturn);
                        if (step.Radius is { } radius)
                            w.WriteNumber("radius", radius);
                        if (step.Pipe is { } pipe)
                            w.WriteString("pipe", pipe.ToString().ToLowerInvariant());
                        if (step.Loop is { } loop)
                            w.WriteString("loop", loop.ToString().ToLowerInvariant());
                        if (step.Climb is { } climb)
                            w.WriteNumber("climb", climb);
                        if (step.Turnaround is { } turnaround)
                            w.WriteNumber("turnaround", turnaround);
                        if (step.Catch is { } catchWidth)
                            w.WriteNumber("catch", catchWidth);
                        if (step.Arrow is { } arrow)
                            w.WriteBoolean("arrow", arrow);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    /// <summary>Spec → JSON text (same content as <see cref="Write(TrackSpec)"/>).</summary>
    public static string WriteString(TrackSpec spec) => Encoding.UTF8.GetString(Write(spec));

    private static void WriteOptional(Utf8JsonWriter w, string name, string? value)
    {
        if (value is not null)
            w.WriteString(name, value);
    }

    private static void WriteValues(Utf8JsonWriter w, string name, IReadOnlyDictionary<string, ParamValue>? values)
    {
        if (values is null)
            return;
        w.WriteStartObject(name);
        foreach (var key in values.Keys.Order(StringComparer.Ordinal))
        {
            var value = values[key];
            if (value.Text is { } text)
                w.WriteString(key, text);
            else if (value.Number is { } number)
                w.WriteNumber(key, number);
            else
                throw new ArgumentException($"Value '{key}' in '{name}' is empty.", nameof(values));
        }
        w.WriteEndObject();
    }

    // ---------------------------------------------------------------- reading

    /// <summary>JSON bytes → spec. Throws <see cref="SpecFormatException"/> on any format error.</summary>
    public static TrackSpec Read(ReadOnlyMemory<byte> utf8Json)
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
            throw new SpecFormatException("spec.invalid-json", "",
                $"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
        using (doc)
            return ReadSpec(doc.RootElement);
    }

    /// <summary>JSON text → spec. Throws <see cref="SpecFormatException"/> on any format error.</summary>
    public static TrackSpec Read(string json) => Read(Encoding.UTF8.GetBytes(json));

    private static TrackSpec ReadSpec(JsonElement root)
    {
        var f = Fields(root, "", TopLevelFields);
        var version = RequiredInt(f, "", "formatVersion");
        if (version != TrackSpec.CurrentFormatVersion)
            throw new SpecFormatException("spec.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {TrackSpec.CurrentFormatVersion}.");

        var piecesElement = Required(f, "", "pieces");
        if (piecesElement.ValueKind != JsonValueKind.Array)
            throw WrongType("/pieces", "an array", piecesElement);
        var pieces = new List<SpecPiece>();
        var i = 0;
        foreach (var piece in piecesElement.EnumerateArray())
            pieces.Add(ReadPiece(piece, $"/pieces/{i++}"));

        return new TrackSpec
        {
            FormatVersion = version,
            Name = OptionalString(f, "", "name"),
            Environment = RequiredId(f, "", "environment"),
            TrackType = OptionalId(f, "", "trackType"),
            Generator = f.TryGetValue("generator", out var g) ? ReadGenerator(g, "/generator") : null,
            Pieces = pieces,
        };
    }

    private static SpecGenerator ReadGenerator(JsonElement element, string path)
    {
        var f = Fields(element, path, GeneratorFields);
        var seed = RequiredInt(f, path, "seed");
        if (seed < 0)
            throw new SpecFormatException("spec.invalid-value", path + "/seed", $"seed must be 0 to {int.MaxValue}, got {seed}.");
        return new SpecGenerator
        {
            Name = RequiredId(f, path, "name"),
            Version = RequiredId(f, path, "version"),
            Seed = seed,
            Options = f.TryGetValue("options", out var o) ? ReadValues(o, path + "/options") : null,
        };
    }

    private static SpecPiece ReadPiece(JsonElement element, string path)
    {
        var f = Fields(element, path, PieceFields);
        var block = OptionalId(f, path, "block");
        var prefab = OptionalId(f, path, "prefab");
        var area = OptionalId(f, path, "area");
        var kinds = new[] { block, prefab, area }.Count(k => k is not null);
        if (kinds != 1)
            throw new SpecFormatException(kinds == 0 ? "spec.missing-field" : "spec.invalid-value", path,
                "A piece needs exactly one of 'block', 'prefab' or 'area'.");
        if (area is null)
        {
            foreach (var name in (string[])["width", "shift", "path"])
                if (f.ContainsKey(name))
                    throw new SpecFormatException("spec.invalid-value", path + "/" + name, $"Only an area piece has '{name}'.");
        }
        else if (f.ContainsKey("params"))
            throw new SpecFormatException("spec.invalid-value", path + "/params", "An area piece has no 'params'; it has 'width' and 'path'.");

        var directionPath = path + "/direction";
        var directionText = RequiredString(f, path, "direction");
        if (!Enum.GetNames<Direction>().Contains(directionText, StringComparer.Ordinal))
            throw new SpecFormatException("spec.invalid-value", directionPath,
                $"Unknown direction '{directionText}'. Allowed: {string.Join(", ", Enum.GetNames<Direction>())}.");

        return new SpecPiece
        {
            Block = block,
            Prefab = prefab,
            Area = area,
            Width = area is null ? null : RequiredInt(f, path, "width"),
            Shift = f.ContainsKey("shift") ? RequiredInt(f, path, "shift") : null,
            Path = area is null ? null : ReadAreaPath(Required(f, path, "path"), path + "/path"),
            X = RequiredInt(f, path, "x"),
            Y = RequiredInt(f, path, "y"),
            Z = RequiredInt(f, path, "z"),
            Direction = Enum.Parse<Direction>(directionText),
            Params = f.TryGetValue("params", out var p) ? ReadValues(p, path + "/params") : null,
        };
    }

    /// <summary>
    /// An area's path: a non-empty array of steps, each one of <c>straight</c>/<c>left</c>/<c>right</c>
    /// with its size, e.g. <c>{"straight": 2}</c>, <c>{"left": 6}</c>; a straight step may add a
    /// <c>floor</c> block, e.g. <c>{"straight": 1, "floor": "circuit-turbo"}</c>, only so many cells
    /// <c>across</c>, e.g. <c>{"straight": 2, "floor": "circuit-turbo", "across": 1}</c> (task 8.18), or a <c>slope</c>,
    /// e.g. <c>{"straight": 3, "slope": "up"}</c>, or a <c>checkpoint</c> block, e.g.
    /// <c>{"straight": 1, "checkpoint": "platform-checkpoint"}</c>, or a slope laid sideways, e.g.
    /// <c>{"straight": 14, "slope": "down", "side": "right", "rows": 2}</c>; a turn may add a
    /// <c>bank</c> of so many rows, e.g. <c>{"left": 9, "bank": 3}</c>, and a banked turn a
    /// banked turbo (<c>floor</c>) or <c>checkpoint</c> on the bank, e.g.
    /// <c>{"left": 9, "bank": 3, "checkpoint": "platform-checkpoint-left"}</c> (task 8.15), a banked
    /// turbo so many cells <c>along</c> its row and rows <c>across</c> the bank, e.g.
    /// <c>{"left": 9, "bank": 4, "floor": "circuit-turbo-right", "along": 3, "across": 2}</c> (task 8.24), or a turn
    /// sloped over so many rows, e.g. <c>{"right": 30, "slope": "down", "rows": 2}</c> (task 8.16), or a
    /// walled turn (a wallride, task 10.5) with its quarter pipes running on beside the straights
    /// before and after it, e.g. <c>{"left": 3, "wall": 4, "runIn": 6, "runOut": 6}</c>: a wall so many levels high (task 10.5b,
    /// decision 144), stacked from the area's walls; a flat straight step may have a row of the area's quarter
    /// pipes beside it on one side (task 10.6), with a wall on them, e.g. <c>{"straight": 6, "pipe": "left", "wall": 2}</c>;
    /// a straight step of 2 may be a lane-swap pipe loop (task 10.7a) to one side, climbing or dropping so many levels,
    /// e.g. <c>{"straight": 2, "loop": "right", "climb": 2}</c>, or a gap loop (task 10.7b), e.g. <c>{"straight": 2, "loop": "gap", "climb": 6}</c>,
    /// driven up with the up arrow on its front column (task L2), e.g. <c>{"straight": 2, "loop": "gap", "climb": 6, "arrow": true}</c>.
    /// </summary>
    private static List<AreaStep> ReadAreaPath(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Array)
            throw WrongType(path, "an array", element);
        if (element.GetArrayLength() == 0)
            throw new SpecFormatException("spec.invalid-value", path, "An area's path needs at least one step.");
        var names = Enum.GetNames<AreaTurn>().Select(n => n.ToLowerInvariant()).ToArray();
        var steps = new List<AreaStep>();
        var i = 0;
        foreach (var item in element.EnumerateArray())
        {
            var stepPath = $"{path}/{i++}";
            string[] extras = ["floor", "across", "along", "slope", "checkpoint", "bank", "side", "rows", "wall", "runIn", "runOut", "uturn", "radius", "pipe", "loop", "climb", "turnaround", "catch", "arrow"];
            var f = Fields(item, stepPath, [.. names, .. extras]);
            var turns = f.Where(p => !extras.Contains(p.Key)).ToList();
            if (turns.Count != 1)
                throw new SpecFormatException("spec.invalid-value", stepPath, $"A path step has exactly one of: {string.Join(", ", names)}.");
            var (name, value) = turns[0];
            var turn = Enum.Parse<AreaTurn>(name, ignoreCase: true);
            int? bank = f.TryGetValue("bank", out var bankElement) ? Int(bankElement, stepPath + "/bank") : null;
            string? floor = null;
            if (f.TryGetValue("floor", out var floorElement))
            {
                if (turn != AreaTurn.Straight && bank is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/floor", "Only a straight step or a banked turn can have its own floor.");
                floor = floorElement.ValueKind == JsonValueKind.String && floorElement.GetString() is { Length: > 0 } text
                    ? text
                    : throw WrongType(stepPath + "/floor", "a block id (text)", floorElement);
            }
            int? across = null;
            if (f.TryGetValue("across", out var acrossElement))
            {
                if (floor is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/across", "across goes with a straight step's floor or a banked turbo: how many cells (rows on a bank) across it is.");
                across = Int(acrossElement, stepPath + "/across");
            }
            int? along = null;
            if (f.TryGetValue("along", out var alongElement))
            {
                if (floor is null || bank is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/along", "along goes with a banked turbo (a banked turn's floor): how many cells along its row it is.");
                along = Int(alongElement, stepPath + "/along");
            }
            AreaSlopeWay? slope = null;
            if (f.TryGetValue("slope", out var slopeElement))
            {
                if (turn != AreaTurn.Straight && !f.ContainsKey("rows"))
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/slope", "A turn slopes with rows (a sloped turn); otherwise only a straight step can slope.");
                if (floor is not null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/slope", "A step has its own floor or a slope, not both.");
                slope = slopeElement.ValueKind == JsonValueKind.String && slopeElement.GetString() is "up" or "down"
                    ? Enum.Parse<AreaSlopeWay>(slopeElement.GetString()!, ignoreCase: true)
                    : throw new SpecFormatException("spec.invalid-value", stepPath + "/slope", "slope is \"up\" or \"down\".");
            }
            string? checkpoint = null;
            if (f.TryGetValue("checkpoint", out var checkpointElement))
            {
                if (turn != AreaTurn.Straight && bank is null && !f.ContainsKey("turnaround"))
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/checkpoint", "Only a straight step, a banked turn or a turnaround can have a checkpoint.");
                if (floor is not null || slope is not null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/checkpoint", "A step has its own floor, a slope or a checkpoint, only one of them.");
                checkpoint = checkpointElement.ValueKind == JsonValueKind.String && checkpointElement.GetString() is { Length: > 0 } text
                    ? text
                    : throw WrongType(stepPath + "/checkpoint", "a block id (text)", checkpointElement);
            }
            AreaSide? side = f.TryGetValue("side", out var sideElement)
                ? sideElement.ValueKind == JsonValueKind.String && sideElement.GetString() is "left" or "right"
                    ? Enum.Parse<AreaSide>(sideElement.GetString()!, ignoreCase: true)
                    : throw new SpecFormatException("spec.invalid-value", stepPath + "/side", "side is \"left\" or \"right\".")
                : null;
            int? rows = f.TryGetValue("rows", out var rowsElement) ? Int(rowsElement, stepPath + "/rows") : null;
            if (bank is not null && turn == AreaTurn.Straight)
                throw new SpecFormatException("spec.invalid-value", stepPath + "/bank", "Only a turn can be banked.");
            if (side is not null && slope is null)
                throw new SpecFormatException("spec.invalid-value", stepPath + "/side", "side goes with a slope (\"up\" or \"down\"): the slope laid sideways.");
            if ((side is not null || (turn != AreaTurn.Straight && slope is not null)) != rows.HasValue)
                throw new SpecFormatException("spec.invalid-value", stepPath + "/rows", "rows goes with a slope laid sideways (side) or a sloped turn, and they need them.");
            AreaSide? pipe = null;
            if (f.TryGetValue("pipe", out var pipeElement))
            {
                if (turn != AreaTurn.Straight || slope is not null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/pipe", "Only a flat straight step has a row of quarter pipes beside it (pipe).");
                pipe = pipeElement.ValueKind == JsonValueKind.String && pipeElement.GetString() is "left" or "right"
                    ? Enum.Parse<AreaSide>(pipeElement.GetString()!, ignoreCase: true)
                    : throw new SpecFormatException("spec.invalid-value", stepPath + "/pipe", "pipe is \"left\" or \"right\".");
            }
            int? wall = null;
            if (f.TryGetValue("wall", out var wallElement))
            {
                if (turn == AreaTurn.Straight && pipe is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/wall", "Only a turn can be walled (a wallride), or the quarter pipes beside a straight step (pipe).");
                if (turn != AreaTurn.Straight && (floor is not null || slope is not null || checkpoint is not null || bank is not null))
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/wall", "A walled turn has no floor, slope, checkpoint or bank of its own.");
                wall = Int(wallElement, stepPath + "/wall");
            }
            int? Run(string field)
            {
                if (!f.TryGetValue(field, out var runElement))
                    return null;
                if (wall is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/" + field, $"{field} goes with a walled turn (wall): how many cells its quarter pipes run on beside the straight.");
                return Int(runElement, stepPath + "/" + field);
            }
            var (runIn, runOut) = (Run("runIn"), Run("runOut"));
            bool? uturn = null;
            if (f.TryGetValue("uturn", out var uturnElement))
            {
                if (wall is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/uturn", "uturn goes with a walled turn (wall): a smooth 180° wallride.");
                uturn = uturnElement.ValueKind is JsonValueKind.True ? true : uturnElement.ValueKind is JsonValueKind.False ? false : throw WrongType(stepPath + "/uturn", "true or false", uturnElement);
            }
            int? radius = null;
            if (f.TryGetValue("radius", out var radiusElement))
            {
                if (wall is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/radius", "radius goes with a walled turn (wall): the radius of its curved corner wall.");
                radius = Int(radiusElement, stepPath + "/radius");
            }
            AreaLoop? loop = null;
            if (f.TryGetValue("loop", out var loopElement))
            {
                if (turn != AreaTurn.Straight || floor is not null || slope is not null || checkpoint is not null || pipe is not null || wall is not null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/loop", "A pipe loop (loop) is a plain straight step: no floor, slope, checkpoint, pipe or wall of its own.");
                loop = loopElement.ValueKind == JsonValueKind.String && loopElement.GetString() is "left" or "right" or "gap"
                    ? Enum.Parse<AreaLoop>(loopElement.GetString()!, ignoreCase: true)
                    : throw new SpecFormatException("spec.invalid-value", stepPath + "/loop",
                        "loop is \"left\" or \"right\" (a lane-swap loop: the lane the car comes out on) or \"gap\" (a gap loop, the same lane).");
            }
            int? climb = null;
            if (f.TryGetValue("climb", out var climbElement))
            {
                if (loop is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/climb", "climb goes with a pipe loop (loop): how many levels higher (or lower, negative) the car comes out.");
                climb = Int(climbElement, stepPath + "/climb");
            }
            int? turnaround = null;
            if (f.TryGetValue("turnaround", out var turnaroundElement))
            {
                if (turn == AreaTurn.Straight || f.Keys.Any(k => extras.Contains(k) && k is not ("turnaround" or "catch" or "checkpoint")))
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/turnaround", "A turnaround is a plain turn (the side the car comes back on): no floor, slope, bank, wall or loop of its own (a catch width and a checkpoint at most).");
                turnaround = Int(turnaroundElement, stepPath + "/turnaround");
            }
            int? catchWidth = null;
            if (f.TryGetValue("catch", out var catchElement))
            {
                if (turnaround is null)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/catch", "catch goes with a turnaround: how many lanes wide its catch is.");
                catchWidth = Int(catchElement, stepPath + "/catch");
            }
            bool? arrow = null;
            if (f.TryGetValue("arrow", out var arrowElement))
            {
                if (loop != AreaLoop.Gap)
                    throw new SpecFormatException("spec.invalid-value", stepPath + "/arrow", "arrow goes with a gap loop (loop \"gap\"): the up arrow on its front column.");
                arrow = arrowElement.ValueKind is JsonValueKind.True ? true : arrowElement.ValueKind is JsonValueKind.False ? false : throw WrongType(stepPath + "/arrow", "true or false", arrowElement);
            }
            steps.Add(new AreaStep(turn, Int(value, stepPath + "/" + name), floor, slope, checkpoint, bank, side, rows, across, along, wall, runIn, runOut, uturn, radius, pipe, loop, climb, turnaround, catchWidth, arrow));
        }
        return steps;
    }

    private static SortedDictionary<string, ParamValue> ReadValues(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw WrongType(path, "an object", element);
        var values = new SortedDictionary<string, ParamValue>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var valuePath = path + "/" + Escape(property.Name);
            if (values.ContainsKey(property.Name))
                throw Duplicate(valuePath, property.Name);
            var value = property.Value;
            values[property.Name] = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString()!,
                JsonValueKind.Number => Int(value, valuePath),
                _ => throw WrongType(valuePath, "a string or an integer", value),
            };
        }
        return values;
    }

    /// <summary>The object's fields by name; unknown and duplicate fields are errors.</summary>
    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw WrongType(path, "an object", element);
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + Escape(property.Name);
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new SpecFormatException("spec.unknown-field", fieldPath,
                    $"Unknown field '{property.Name}'. Allowed: {string.Join(", ", allowed)}.");
            if (!fields.TryAdd(property.Name, property.Value))
                throw Duplicate(fieldPath, property.Name);
        }
        return fields;
    }

    private static JsonElement Required(Dictionary<string, JsonElement> f, string path, string name) =>
        f.TryGetValue(name, out var value)
            ? value
            : throw new SpecFormatException("spec.missing-field", path + "/" + name, $"Missing required field '{name}'.");

    private static int RequiredInt(Dictionary<string, JsonElement> f, string path, string name) =>
        Int(Required(f, path, name), path + "/" + name);

    private static string RequiredString(Dictionary<string, JsonElement> f, string path, string name) =>
        String(Required(f, path, name), path + "/" + name);

    private static string RequiredId(Dictionary<string, JsonElement> f, string path, string name) =>
        NonEmpty(RequiredString(f, path, name), path + "/" + name);

    private static string? OptionalString(Dictionary<string, JsonElement> f, string path, string name) =>
        f.TryGetValue(name, out var value) ? String(value, path + "/" + name) : null;

    private static string? OptionalId(Dictionary<string, JsonElement> f, string path, string name) =>
        OptionalString(f, path, name) is { } text ? NonEmpty(text, path + "/" + name) : null;

    private static string NonEmpty(string text, string path) =>
        text.Length > 0 ? text : throw new SpecFormatException("spec.invalid-value", path, "Must not be empty.");

    private static string String(JsonElement value, string path) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw WrongType(path, "a string", value);

    private static int Int(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Number)
            throw WrongType(path, "an integer", value);
        // Only plain integers: "1.0" and "1e2" are rejected even though they are whole numbers.
        var raw = value.GetRawText();
        if (raw.Contains('.') || raw.Contains('e') || raw.Contains('E') || !value.TryGetInt32(out var number))
            throw new SpecFormatException("spec.wrong-type", path,
                $"Expected an integer from {int.MinValue} to {int.MaxValue}, got {raw}.");
        return number;
    }

    private static SpecFormatException WrongType(string path, string expected, JsonElement actual) =>
        new("spec.wrong-type", path, $"Expected {expected}, got {Describe(actual)}.");

    private static SpecFormatException Duplicate(string path, string name) =>
        new("spec.duplicate-field", path, $"Field '{name}' appears more than once.");

    private static string Describe(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => "null",
        JsonValueKind.Object => "an object",
        JsonValueKind.Array => "an array",
        JsonValueKind.String => "a string",
        JsonValueKind.Number => "a number",
        _ => "a boolean",
    };

    /// <summary>Escapes a field name for a JSON Pointer (RFC 6901).</summary>
    private static string Escape(string name) => name.Replace("~", "~0").Replace("/", "~1");
}
