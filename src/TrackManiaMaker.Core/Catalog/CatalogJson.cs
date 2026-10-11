using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Catalog;

/// <summary>
/// A catalog file that can't be used. <see cref="Path"/> is a JSON Pointer to the offending
/// field, <see cref="CheckId"/> a stable id such as <c>catalog.unknown-field</c>,
/// <see cref="BlockId"/> the id of the block the error is in (when known).
/// </summary>
public sealed class CatalogFormatException(string checkId, string path, string message, string? blockId = null)
    : Exception(blockId is null ? message : $"Block '{blockId}': {message}")
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;
    public string? BlockId { get; } = blockId;
}

/// <summary>
/// Reads block catalogs (docs/catalog-format.md). Strict like the spec reader (decision 41):
/// unknown/duplicate fields, nulls, decimals and inconsistent data are errors. There is no
/// writer: catalogs are written by hand from the extracted game data.
/// </summary>
public static partial class CatalogJson
{
    private static readonly string[] TopLevelFields = ["formatVersion", "environment", "grid", "connectorTypes", "connectorPairs", "openEndClip", "blocks", "areas"];
    private static readonly string[] BorderFields = ["straight", "innerCorner", "outerCorner", "diagIn", "diagOut", "curves"];
    private static readonly string[] BorderCurveFields = ["block", "floor", "open"];
    private static readonly string[] CurveCellFields = ["x", "z"];
    private static readonly string[] AreaFields = ["id", "floor", "connectorType", "clearance", "border", "strips", "checkpoints", "slope", "stunt", "widthWeights", "description", "sources"];
    private static readonly string[] StuntFields = ["pipe", "walls", "top", "corners", "signs", "gap"];
    private static readonly string[] StuntGapFields = ["pipe", "road", "ramp"];
    private static readonly string[] SlopeFields = ["start", "straight", "end", "border", "bank"];
    private static readonly string[] SlopeBankFields = ["straight", "turbos", "checkpoints"];
    private static readonly string[] SlopeBorderFields = ["startLeft", "startRight", "straightLeft", "straightRight", "endLeft", "endRight", "top", "topLeft", "topRight", "steps", "curves"];
    private static readonly string[] SlopeStepFields = [.. new[] { "bottom" }.Concat(
        from kind in Enum.GetNames<SlopeStepKind>() from side in new[] { "Left", "Right" } from end in new[] { "Top", "Bottom" }
        select char.ToLowerInvariant(kind[0]) + kind[1..] + side + end)];
    private static readonly string[] SlopeCurveFields = [.. from kind in new[] { "in", "out" } from side in new[] { "Left", "Right" } from end in new[] { "Top", "Bottom" } select kind + side + end];
    private static readonly string[] OpenEndClipFields = ["block", "connectorTypes"];
    private static readonly string[] GridFields = ["sizeX", "sizeY", "sizeZ", "groundY"];
    /// <summary>The skins layouts ask a block for (task 10.7f): a stunt sign's arrows (up: a gap loop's, task L2).</summary>
    public static readonly string[] SkinNames = ["left", "right", "up"];
    private static readonly string[] BlockFields =
        ["id", "gameName", "role", "variant", "directions", "placement", "intendedEntry", "cells", "connectors", "cost", "weight", "skins", "description", "sources", "unconfirmed"];
    private static readonly string[] CellFields = ["x", "y", "z"];
    private static readonly string[] ConnectorFields = ["x", "y", "z", "side", "type", "flow", "incline"];
    private static readonly string[] SourceFields = ["type", "ref", "note"];
    private static readonly string[] SourceTypes = ["blockinfo", "reference-map", "user", "pygbx", "survey"];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    /// <summary>The catalog of an environment: <c>&lt;catalogDirectory&gt;/&lt;environment&gt;.json</c>.</summary>
    public static BlockCatalog LoadForEnvironment(string catalogDirectory, string environment) =>
        Load(System.IO.Path.Combine(catalogDirectory, environment + ".json"));

    /// <summary>Reads a catalog file; its <c>environment</c> must match the file name.</summary>
    public static BlockCatalog Load(string path)
    {
        var catalog = Read(File.ReadAllBytes(path));
        var fileEnvironment = System.IO.Path.GetFileNameWithoutExtension(path);
        if (catalog.Environment != fileEnvironment)
            throw new CatalogFormatException("catalog.invalid-value", "/environment",
                $"environment '{catalog.Environment}' doesn't match the file name '{fileEnvironment}'.");
        return catalog;
    }

    /// <summary>JSON bytes → catalog. Throws <see cref="CatalogFormatException"/> on any error.</summary>
    public static BlockCatalog Read(ReadOnlyMemory<byte> utf8Json)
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
            throw new CatalogFormatException("catalog.invalid-json", "",
                $"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
        using (doc)
            return ReadCatalog(doc.RootElement);
    }

    public static BlockCatalog Read(string json) => Read(Encoding.UTF8.GetBytes(json));

    private static BlockCatalog ReadCatalog(JsonElement root)
    {
        var f = new Reader(Fields(root, "", TopLevelFields, null), "", null);
        var version = f.RequiredInt("formatVersion");
        if (version != BlockCatalog.CurrentFormatVersion)
            throw new CatalogFormatException("catalog.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {BlockCatalog.CurrentFormatVersion}.");

        var environment = f.RequiredText("environment");
        var grid = ReadGrid(f.Required("grid"), "/grid");

        var connectorTypes = new List<string>();
        foreach (var (element, path) in Array(f.Required("connectorTypes"), "/connectorTypes", null, allowEmpty: false))
        {
            var type = NonEmpty(Text(element, path, null), path, null);
            if (connectorTypes.Contains(type))
                throw new CatalogFormatException("catalog.duplicate-value", path, $"Connector type '{type}' is listed twice.");
            connectorTypes.Add(type);
        }

        var connectorPairs = new List<(string, string)>();
        if (f.Optional("connectorPairs") is { } pairsElement)
        {
            foreach (var (pair, path) in Array(pairsElement, "/connectorPairs", null, allowEmpty: true))
            {
                var ends = Array(pair, path, null, allowEmpty: false).Select(e => NonEmpty(Text(e.Element, e.Path, null), e.Path, null)).ToList();
                if (ends.Count != 2 || ends[0] == ends[1])
                    throw new CatalogFormatException("catalog.invalid-value", path, "A connector pair names two different connector types.");
                foreach (var type in ends)
                {
                    if (!connectorTypes.Contains(type))
                        throw new CatalogFormatException("catalog.invalid-value", path,
                            $"Unknown connector type '{type}'. Listed in connectorTypes: {string.Join(", ", connectorTypes)}.");
                    if (connectorPairs.Any(p => p.Item1 == type || p.Item2 == type))
                        throw new CatalogFormatException("catalog.duplicate-value", path, $"Connector type '{type}' is in more than one pair.");
                }
                connectorPairs.Add((ends[0], ends[1]));
            }
        }

        OpenEndClip? openEndClip = null;
        if (f.Optional("openEndClip") is { } clipElement)
        {
            var c = new Reader(Fields(clipElement, "/openEndClip", OpenEndClipFields, null), "/openEndClip", null);
            var types = new List<string>();
            foreach (var (e, path) in Array(c.Required("connectorTypes"), "/openEndClip/connectorTypes", null, allowEmpty: false))
            {
                var type = NonEmpty(Text(e, path, null), path, null);
                if (!connectorTypes.Contains(type))
                    throw new CatalogFormatException("catalog.invalid-value", path,
                        $"Unknown connector type '{type}'. Listed in connectorTypes: {string.Join(", ", connectorTypes)}.");
                if (types.Contains(type))
                    throw new CatalogFormatException("catalog.duplicate-value", path, $"Connector type '{type}' is listed twice.");
                types.Add(type);
            }
            openEndClip = new OpenEndClip(c.RequiredText("block"), types);
        }

        var blocks = new List<CatalogBlock>();
        foreach (var (element, path) in Array(f.Required("blocks"), "/blocks", null, allowEmpty: false))
        {
            var block = ReadBlock(element, path, connectorTypes);
            if (blocks.Any(b => b.Id == block.Id))
                throw new CatalogFormatException("catalog.duplicate-value", path + "/id", $"Block id '{block.Id}' is used twice.", block.Id);
            blocks.Add(block);
        }

        var areas = new List<CatalogArea>();
        if (f.Optional("areas") is { } areasElement)
        {
            foreach (var (element, path) in Array(areasElement, "/areas", null, allowEmpty: true))
            {
                var area = ReadArea(element, path, connectorTypes, blocks);
                if (areas.Any(a => a.Id == area.Id) || blocks.Any(b => b.Id == area.Id))
                    throw new CatalogFormatException("catalog.duplicate-value", path + "/id", $"Id '{area.Id}' is used twice.");
                areas.Add(area);
            }
        }

        return new BlockCatalog
        {
            FormatVersion = version,
            Environment = environment,
            Grid = grid,
            ConnectorTypes = connectorTypes,
            ConnectorPairs = connectorPairs,
            OpenEndClip = openEndClip,
            Blocks = blocks,
            Areas = areas,
        };
    }

    /// <summary>An area kind (decision 94): its floor must be a one-cell block of the catalog with road ends of the area's type.</summary>
    private static CatalogArea ReadArea(JsonElement element, string path, List<string> connectorTypes, List<CatalogBlock> blocks)
    {
        var f = new Reader(Fields(element, path, AreaFields, null), path, null);
        var id = f.RequiredText("id");
        if (!IdPattern().IsMatch(id))
            throw new CatalogFormatException("catalog.invalid-value", path + "/id", "Area ids use lowercase letters, digits and single '-' between them.");
        var type = f.RequiredText("connectorType");
        if (!connectorTypes.Contains(type))
            throw new CatalogFormatException("catalog.invalid-value", path + "/connectorType",
                $"Unknown connector type '{type}'. Listed in connectorTypes: {string.Join(", ", connectorTypes)}.");
        var floorId = f.RequiredText("floor");
        var floor = blocks.FirstOrDefault(b => b.Id == floorId)
            ?? throw new CatalogFormatException("catalog.invalid-value", path + "/floor", $"Unknown block '{floorId}'.");
        if (floor.Cells.Count != 1 || floor.Connectors.Count == 0 || floor.Connectors.Any(c => c.Type != type || c.Incline != Incline.Flat))
            throw new CatalogFormatException("catalog.invalid-value", path + "/floor",
                $"The floor '{floorId}' must be one cell with flat road ends of type '{type}' only.");
        var clearance = f.OptionalInt("clearance") ?? 0;
        if (clearance < 0)
            throw new CatalogFormatException("catalog.invalid-value", path + "/clearance", "clearance must not be negative.");
        AreaBorder? border = null;
        if (f.Optional("border") is { } borderElement)
        {
            var bPath = path + "/border";
            var bf = new Reader(Fields(borderElement, bPath, BorderFields, null), bPath, null);
            CatalogBlock Piece(string field)
            {
                var pieceId = bf.RequiredText(field);
                var piece = blocks.FirstOrDefault(b => b.Id == pieceId)
                    ?? throw new CatalogFormatException("catalog.invalid-value", bPath + "/" + field, $"Unknown block '{pieceId}'.");
                if (piece.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0 || c.Y > clearance))
                    throw new CatalogFormatException("catalog.invalid-value", bPath + "/" + field,
                        $"A border piece is one cell across and at most the floor plus its clearance ({clearance}) high; '{pieceId}' is not.");
                return piece;
            }
            if ((bf.OptionalText("diagIn") is null) != (bf.OptionalText("diagOut") is null))
                throw new CatalogFormatException("catalog.invalid-value", bPath, "The diagonal border pieces come as a pair: 'diagIn' and 'diagOut'.");
            var curves = new List<BorderCurve>();
            if (bf.Optional("curves") is { } curvesElement)
                foreach (var (c, cPath) in Array(curvesElement, bPath + "/curves", null, allowEmpty: false))
                {
                    var cf = new Reader(Fields(c, cPath, BorderCurveFields, null), cPath, null);
                    var blockId = cf.RequiredText("block");
                    var block = blocks.FirstOrDefault(b => b.Id == blockId)
                        ?? throw new CatalogFormatException("catalog.invalid-value", cPath + "/block", $"Unknown block '{blockId}'.");
                    if (block.Cells.Any(u => u.Y < 0 || u.Y > clearance) || block.Cells.All(u => u.Y != 0))
                        throw new CatalogFormatException("catalog.invalid-value", cPath + "/block",
                            $"A curved border piece stands on the floor's level and is at most the floor plus its clearance ({clearance}) high; '{blockId}' is not.");
                    var own = block.Cells.Select(u => (u.X, u.Z)).ToHashSet();
                    List<(int X, int Z)> Cells(string field)
                    {
                        var list = new List<(int X, int Z)>();
                        foreach (var (e, ePath) in Array(cf.Required(field), cPath + "/" + field, null, allowEmpty: field == "open"))
                        {
                            var r = new Reader(Fields(e, ePath, CurveCellFields, null), ePath, null);
                            var cell = (r.RequiredInt("x"), r.RequiredInt("z"));
                            if (own.Contains(cell))
                                throw new CatalogFormatException("catalog.invalid-value", ePath, $"({cell.Item1}, {cell.Item2}) is a cell of '{blockId}' itself.");
                            if (list.Contains(cell))
                                throw new CatalogFormatException("catalog.duplicate-value", ePath, $"({cell.Item1}, {cell.Item2}) is listed twice.");
                            list.Add(cell);
                        }
                        return list;
                    }
                    var floorCells = Cells("floor");
                    var open = Cells("open");
                    foreach (var both in open.Where(floorCells.Contains))
                        throw new CatalogFormatException("catalog.invalid-value", cPath + "/open", $"({both.X}, {both.Z}) is listed as floor and as open.");
                    curves.Add(new BorderCurve(block, floorCells, open));
                }
            border = new AreaBorder(Piece("straight"), Piece("innerCorner"), Piece("outerCorner"),
                bf.OptionalText("diagIn") is null ? null : Piece("diagIn"), bf.OptionalText("diagOut") is null ? null : Piece("diagOut"),
                curves.Count == 0 ? null : curves);
        }

        var strips = new List<CatalogBlock>();
        if (f.Optional("strips") is { } stripsElement)
            foreach (var (s, sPath) in Array(stripsElement, path + "/strips", null, allowEmpty: true))
            {
                var stripId = Text(s, sPath, null);
                var strip = blocks.FirstOrDefault(b => b.Id == stripId)
                    ?? throw new CatalogFormatException("catalog.invalid-value", sPath, $"Unknown block '{stripId}'.");
                bool End(Direction side) => strip.Connectors.Any(c => c.Side == side && c.Type == type && c.Incline == Incline.Flat && c.Cell == new GridCell(0, 0, 0));
                if (strip.Cells.Count != 1 || strip.Role != BlockRole.Normal || !End(Direction.South) || !End(Direction.North))
                    throw new CatalogFormatException("catalog.invalid-value", sPath,
                        $"A strip block is one cell, a normal block, with flat road ends of type '{type}' on its South and North sides; '{stripId}' is not.");
                if (strips.Contains(strip))
                    throw new CatalogFormatException("catalog.duplicate-value", sPath, $"'{stripId}' is listed twice.");
                strips.Add(strip);
            }

        var checkpoints = new List<CatalogBlock>();
        if (f.Optional("checkpoints") is { } checkpointsElement)
            foreach (var (s, sPath) in Array(checkpointsElement, path + "/checkpoints", null, allowEmpty: true))
            {
                var checkpointId = Text(s, sPath, null);
                var checkpoint = blocks.FirstOrDefault(b => b.Id == checkpointId)
                    ?? throw new CatalogFormatException("catalog.invalid-value", sPath, $"Unknown block '{checkpointId}'.");
                bool End(Direction side) => checkpoint.Connectors.Any(c => c.Side == side && c.Type == type && c.Incline == Incline.Flat && c.Cell == new GridCell(0, 0, 0));
                if (checkpoint.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0) || checkpoint.Role != BlockRole.Checkpoint || !End(Direction.South) || !End(Direction.North))
                    throw new CatalogFormatException("catalog.invalid-value", sPath,
                        $"An area's checkpoint block is one cell across, a checkpoint, with flat road ends of type '{type}' on its South and North sides; '{checkpointId}' is not.");
                if (checkpoints.Contains(checkpoint))
                    throw new CatalogFormatException("catalog.duplicate-value", sPath, $"'{checkpointId}' is listed twice.");
                checkpoints.Add(checkpoint);
            }

        var slope = f.Optional("slope") is { } slopeElement ? ReadSlope(slopeElement, path + "/slope", type, blocks) : null;
        var stunt = f.Optional("stunt") is { } stuntElement ? ReadStunt(stuntElement, path + "/stunt", blocks) : null;

        var weightsElement = f.Required("widthWeights");
        var weights = new SortedDictionary<int, int>();
        if (weightsElement.ValueKind != JsonValueKind.Object)
            throw WrongType(path + "/widthWeights", "an object", weightsElement, null);
        var widthNames = weightsElement.EnumerateObject().Select(p => p.Name).ToArray();
        foreach (var property in Fields(weightsElement, path + "/widthWeights", widthNames, null))
        {
            var wPath = path + "/widthWeights/" + property.Key;
            if (!int.TryParse(property.Key, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var width) || width < 1 || width > MaxAreaWidth)
                throw new CatalogFormatException("catalog.invalid-value", wPath, $"A width is a whole number of cells from 1 to {MaxAreaWidth}.");
            var weight = Int(property.Value, wPath, null);
            if (weight < 0)
                throw new CatalogFormatException("catalog.invalid-value", wPath, "weight must not be negative.");
            weights[width] = weight;
        }
        if (weights.Values.All(w => w == 0))
            throw new CatalogFormatException("catalog.invalid-value", path + "/widthWeights", "At least one width needs a weight above 0.");

        var sources = new List<CatalogSource>();
        foreach (var (s, sPath) in Array(f.Required("sources"), path + "/sources", null, allowEmpty: false))
        {
            var sf = new Reader(Fields(s, sPath, SourceFields, null), sPath, null);
            var sourceType = sf.RequiredText("type");
            if (!SourceTypes.Contains(sourceType, StringComparer.Ordinal))
                throw new CatalogFormatException("catalog.invalid-value", sPath + "/type",
                    $"Unknown source type '{sourceType}'. Allowed: {string.Join(", ", SourceTypes)}.");
            sources.Add(new CatalogSource(sourceType, sf.RequiredText("ref"), sf.OptionalText("note")));
        }

        return new CatalogArea
        {
            Id = id,
            Floor = floor,
            ConnectorType = type,
            Clearance = clearance,
            Border = border,
            Strips = strips,
            Checkpoints = checkpoints,
            Slope = slope,
            Stunt = stunt,
            WidthWeights = weights,
            Description = f.OptionalText("description"),
            Sources = sources,
        };
    }

    /// <summary>
    /// An area's stunt parts (task 10.2, decision 141): the quarter pipe, walls and the top piece
    /// are one column each (one cell across, standing on level 0), the corners the same height in
    /// every column they cover; none has road ends; walls are listed at least once, no part twice,
    /// and no two walls, nor two corners of one radius (task 10.5f), are the same height; signs (task 10.5b) are one column each.
    /// </summary>
    private static AreaStunt ReadStunt(JsonElement element, string path, List<CatalogBlock> blocks)
    {
        var f = new Reader(Fields(element, path, StuntFields, null), path, null);
        var seen = new HashSet<CatalogBlock>();
        CatalogBlock Part(string id, string partPath, bool column)
        {
            var block = blocks.FirstOrDefault(b => b.Id == id)
                ?? throw new CatalogFormatException("catalog.invalid-value", partPath, $"Unknown block '{id}'.");
            if (block.Connectors.Count > 0)
                throw new CatalogFormatException("catalog.invalid-value", partPath, $"A stunt part has no road ends; '{id}' has.");
            var columns = block.Cells.GroupBy(c => (c.X, c.Z)).ToList();
            var height = AreaStunt.Height(block);
            if (column && columns.Count != 1)
                throw new CatalogFormatException("catalog.invalid-value", partPath, $"A quarter pipe, wall or top piece is one cell across; '{id}' is not.");
            if (columns.Any(g => g.Count() != height || g.Min(c => c.Y) != 0))
                throw new CatalogFormatException("catalog.invalid-value", partPath,
                    $"A stunt part fills every column it covers from level 0 to its top; '{id}' does not.");
            if (!seen.Add(block))
                throw new CatalogFormatException("catalog.duplicate-value", partPath, $"'{id}' is listed twice.");
            return block;
        }
        List<CatalogBlock> List(string field, bool column, bool allowEmpty)
        {
            var list = new List<CatalogBlock>();
            if (f.Optional(field) is { } listElement)
                foreach (var (e, ePath) in Array(listElement, path + "/" + field, null, allowEmpty))
                    list.Add(Part(Text(e, ePath, null), ePath, column));
            return list;
        }
        var pipe = Part(f.RequiredText("pipe"), path + "/pipe", column: true);
        f.Required("walls");
        var walls = List("walls", column: true, allowEmpty: false);
        var top = f.OptionalText("top") is { } topId ? Part(topId, path + "/top", column: true) : null;
        var corners = List("corners", column: false, allowEmpty: true);
        var signs = List("signs", column: true, allowEmpty: true);
        foreach (var (name, list, radius) in new[] { ("walls", walls, (Func<CatalogBlock, int>)(_ => 0)), ("corners", corners, AreaStunt.Radius) })
            foreach (var same in list.GroupBy(b => (radius(b), AreaStunt.Height(b))).Where(g => g.Count() > 1))
                throw new CatalogFormatException("catalog.duplicate-value", path + "/" + name,
                    $"Two {name} are {same.Key.Item2} high ({string.Join(", ", same.Select(b => b.Id))}); each height once{(name == "corners" ? " per radius" : "")}.");
        StuntGap? gap = null;
        if (f.Optional("gap") is { } gapElement)
        {
            // A gap loop's parts (task 10.7b, decision 157): it needs the loop end (top) on both its columns.
            var gapPath = path + "/gap";
            if (top is null)
                throw new CatalogFormatException("catalog.invalid-value", gapPath, "A gap loop needs the loop end (top) on its pipes.");
            var gf = new Reader(Fields(gapElement, gapPath, StuntGapFields, null), gapPath, null);
            var gapPipe = Part(gf.RequiredText("pipe"), gapPath + "/pipe", column: true);
            var roadId = gf.RequiredText("road");
            var road = blocks.FirstOrDefault(b => b.Id == roadId)
                ?? throw new CatalogFormatException("catalog.invalid-value", gapPath + "/road", $"Unknown block '{roadId}'.");
            if (road.Cells.Count != 1 || road.Connectors is not [{ Side: Direction.North } roadEnd] || roadEnd.Cell != new GridCell(0, 0, 0))
                throw new CatalogFormatException("catalog.invalid-value", gapPath + "/road",
                    $"A gap loop's road is one cell with one road end, on its North side; '{roadId}' is not.");
            // Driven down (task 10.7c, decision 158): the ramp the car takes off from before the front column, a floor block.
            CatalogBlock? ramp = null;
            if (gf.OptionalText("ramp") is { } rampId)
            {
                ramp = blocks.FirstOrDefault(b => b.Id == rampId)
                    ?? throw new CatalogFormatException("catalog.invalid-value", gapPath + "/ramp", $"Unknown block '{rampId}'.");
                if (ramp.Connectors.FirstOrDefault(c => c.Side == Direction.North && c.Cell == new GridCell(0, 0, 0)) is null)
                    throw new CatalogFormatException("catalog.invalid-value", gapPath + "/ramp",
                        $"A gap loop's ramp is entered on its North side at its first cell; '{rampId}' is not.");
            }
            gap = new StuntGap(gapPipe, road, ramp);
        }
        return new AreaStunt(pipe, walls, top, corners, signs, gap);
    }

    /// <summary>
    /// An area's slope pieces (task 8.8, decision 101): each one cell across with a South and a
    /// North road end of the area's type, the start flat → up, the straight down → up, the end
    /// down → flat (seen from the South end, driving uphill); the border pieces one cell across.
    /// </summary>
    private static AreaSlope ReadSlope(JsonElement element, string path, string type, List<CatalogBlock> blocks)
    {
        var f = new Reader(Fields(element, path, SlopeFields, null), path, null);
        CatalogBlock Find(Reader reader, string readerPath, string field)
        {
            var id = reader.RequiredText(field);
            return blocks.FirstOrDefault(b => b.Id == id)
                ?? throw new CatalogFormatException("catalog.invalid-value", readerPath + "/" + field, $"Unknown block '{id}'.");
        }
        CatalogBlock Piece(string field, Incline south, Incline north)
        {
            var block = Find(f, path, field);
            CatalogConnector? End(Direction side) => block.Connectors.SingleOrDefault(c => c.Side == side && c.Type == type);
            if (block.Cells.Any(c => c.X != 0 || c.Z != 0) || block.Connectors.Count != 2 || End(Direction.South) is not { } s || End(Direction.North) is not { } n
                || s.Incline != south || n.Incline != north || n.Cell.Y <= s.Cell.Y)
                throw new CatalogFormatException("catalog.invalid-value", path + "/" + field,
                    $"The slope {field} must be one cell across with a South road end ({south.ToString().ToLowerInvariant()}) and a higher North one " +
                    $"({north.ToString().ToLowerInvariant()}), both of type '{type}'; '{block.Id}' is not.");
            return block;
        }
        var start = Piece("start", Incline.Flat, Incline.Up);
        var straight = Piece("straight", Incline.Down, Incline.Up);
        var end = Piece("end", Incline.Down, Incline.Flat);
        var bPath = path + "/border";
        var bf = new Reader(Fields(f.Required("border"), bPath, SlopeBorderFields, null), bPath, null);
        CatalogBlock Border(string field)
        {
            var block = Find(bf, bPath, field);
            if (block.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0))
                throw new CatalogFormatException("catalog.invalid-value", bPath + "/" + field, $"A border piece is one cell across; '{block.Id}' is not.");
            return block;
        }
        var border = new SlopeBorder(Border("startLeft"), Border("startRight"), Border("straightLeft"), Border("straightRight"), Border("endLeft"), Border("endRight"),
            bf.OptionalText("top") is null ? null : Border("top"),
            bf.OptionalText("topLeft") is null ? null : Border("topLeft"), bf.OptionalText("topRight") is null ? null : Border("topRight"),
            bf.Optional("steps") is { } stepsElement ? ReadSteps(stepsElement) : null,
            bf.Optional("curves") is { } curvesElement ? ReadCurves(curvesElement) : null);
        if ((border.TopLeft ?? border.TopRight) is not null && border.Top is null)
            throw new CatalogFormatException("catalog.invalid-value", bPath, "The top wall's corner pieces need the top wall ('top').");
        if (border.Steps is not null && border.Top is null)
            throw new CatalogFormatException("catalog.invalid-value", bPath, "The step pieces need the top wall ('top').");
        if (border.Curves is not null && border.Steps is null)
            throw new CatalogFormatException("catalog.invalid-value", bPath, "The curved step pieces need the step pieces ('steps').");

        // The step pieces (task 8.19, decision 115): all of them, each one cell across.
        SlopeSteps ReadSteps(JsonElement element)
        {
            var sPath = bPath + "/steps";
            var sf = new Reader(Fields(element, sPath, SlopeStepFields, null), sPath, null);
            CatalogBlock Step(string field)
            {
                var block = Find(sf, sPath, field);
                if (block.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0))
                    throw new CatalogFormatException("catalog.invalid-value", sPath + "/" + field, $"A border piece is one cell across; '{block.Id}' is not.");
                return block;
            }
            var pieces = new Dictionary<(SlopeStepKind, bool, bool), CatalogBlock>();
            foreach (var kind in Enum.GetValues<SlopeStepKind>())
                foreach (var left in new[] { true, false })
                    foreach (var top in new[] { true, false })
                    {
                        var name = kind.ToString();
                        pieces[(kind, left, top)] = Step(char.ToLowerInvariant(name[0]) + name[1..] + (left ? "Left" : "Right") + (top ? "Top" : "Bottom"));
                    }
            return new SlopeSteps(Step("bottom"), pieces);
        }

        // The curved step pieces (task 8.20, decision 117): all of them, each within 2 × 2 cells.
        SlopeCurves ReadCurves(JsonElement element)
        {
            var cPath = bPath + "/curves";
            var cf = new Reader(Fields(element, cPath, SlopeCurveFields, null), cPath, null);
            var pieces = new Dictionary<(bool, bool, bool), CatalogBlock>();
            foreach (var inner in new[] { true, false })
                foreach (var left in new[] { true, false })
                    foreach (var top in new[] { true, false })
                    {
                        var field = (inner ? "in" : "out") + (left ? "Left" : "Right") + (top ? "Top" : "Bottom");
                        var block = Find(cf, cPath, field);
                        if (block.Cells.Any(c => c.X is < 0 or > 1 || c.Z is < 0 or > 1 || c.Y < 0))
                            throw new CatalogFormatException("catalog.invalid-value", cPath + "/" + field, $"A curved step piece is at most 2 × 2 cells across; '{block.Id}' is not.");
                        pieces[(inner, left, top)] = block;
                    }
            return new SlopeCurves(pieces);
        }
        return new AreaSlope(start, straight, end, border, f.Optional("bank") is { } bankElement ? ReadSlopeBank(bankElement, path + "/bank", straight, blocks) : null);
    }

    /// <summary>
    /// A slope's bank blocks (task 8.15): the straight driven across (the slope straight's game
    /// block, two ends on opposite sides), and banked turbos (normal blocks) and checkpoints, each
    /// one cell across with two ends on opposite sides of the same types as the straight's.
    /// </summary>
    private static SlopeBank ReadSlopeBank(JsonElement element, string path, CatalogBlock slopeStraight, List<CatalogBlock> blocks)
    {
        var f = new Reader(Fields(element, path, SlopeBankFields, null), path, null);
        CatalogBlock Find(string id, string idPath) => blocks.FirstOrDefault(b => b.Id == id)
            ?? throw new CatalogFormatException("catalog.invalid-value", idPath, $"Unknown block '{id}'.");
        static bool TwoEnds(CatalogBlock b) => b.Cells.All(c => c.X == 0 && c.Z == 0 && c.Y >= 0) && b.Connectors.Count == 2
            && b.Connectors[0].Side == Geometry.Placement.Opposite(b.Connectors[1].Side);
        var straight = Find(f.RequiredText("straight"), path + "/straight");
        if (straight.GameName != slopeStraight.GameName || !TwoEnds(straight))
            throw new CatalogFormatException("catalog.invalid-value", path + "/straight",
                $"The bank straight is the slope straight's game block ('{slopeStraight.GameName}') with two ends on opposite sides; '{straight.Id}' is not.");
        var types = straight.Connectors.Select(c => c.Type).Order(StringComparer.Ordinal).ToList();
        List<CatalogBlock> List(string field, BlockRole role, string what)
        {
            var list = new List<CatalogBlock>();
            if (f.Optional(field) is not { } listElement)
                return list;
            foreach (var (s, sPath) in Array(listElement, path + "/" + field, null, allowEmpty: true))
            {
                var block = Find(Text(s, sPath, null), sPath);
                if (block.Role != role || !TwoEnds(block) || !block.Connectors.Select(c => c.Type).Order(StringComparer.Ordinal).SequenceEqual(types))
                    throw new CatalogFormatException("catalog.invalid-value", sPath,
                        $"A bank's {what} is one cell across with two ends on opposite sides of the bank straight's types ({string.Join(", ", types)}); '{block.Id}' is not.");
                if (list.Contains(block))
                    throw new CatalogFormatException("catalog.duplicate-value", sPath, $"'{block.Id}' is listed twice.");
                list.Add(block);
            }
            return list;
        }
        return new SlopeBank(straight, List("turbos", BlockRole.Normal, "turbo"), List("checkpoints", BlockRole.Checkpoint, "checkpoint"));
    }

    /// <summary>The widest area (cells across) a catalog may list.</summary>
    public const int MaxAreaWidth = 12;

    private static CatalogGrid ReadGrid(JsonElement element, string path)
    {
        var f = new Reader(Fields(element, path, GridFields, null), path, null);
        var grid = new CatalogGrid(f.RequiredInt("sizeX"), f.RequiredInt("sizeY"), f.RequiredInt("sizeZ"), f.RequiredInt("groundY"));
        if (grid.SizeX <= 0 || grid.SizeY <= 0 || grid.SizeZ <= 0)
            throw new CatalogFormatException("catalog.invalid-value", path, "Grid sizes must be positive.");
        if (grid.GroundY < 0 || grid.GroundY >= grid.SizeY)
            throw new CatalogFormatException("catalog.invalid-value", path + "/groundY", $"groundY must be 0 to {grid.SizeY - 1}.");
        return grid;
    }

    private static CatalogBlock ReadBlock(JsonElement element, string path, List<string> connectorTypes)
    {
        // Read the id first so every later error can name the block.
        string? id = null;
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String)
            id = idElement.GetString();

        var f = new Reader(Fields(element, path, BlockFields, id), path, id);
        id = f.RequiredText("id");
        if (!IdPattern().IsMatch(id))
            throw new CatalogFormatException("catalog.invalid-value", path + "/id",
                "Block ids use lowercase letters, digits and single '-' between them.", id);

        var cells = new List<GridCell>();
        foreach (var (cellElement, cellPath) in Array(f.Required("cells"), path + "/cells", id, allowEmpty: false))
        {
            var c = new Reader(Fields(cellElement, cellPath, CellFields, id), cellPath, id);
            var cell = new GridCell(c.RequiredInt("x"), c.RequiredInt("y"), c.RequiredInt("z"));
            if (cells.Contains(cell))
                throw new CatalogFormatException("catalog.duplicate-value", cellPath, $"Cell ({cell.X}, {cell.Y}, {cell.Z}) is listed twice.", id);
            cells.Add(cell);
        }

        var connectors = new List<CatalogConnector>();
        foreach (var (connectorElement, connectorPath) in Array(f.Required("connectors"), path + "/connectors", id, allowEmpty: true))
        {
            var c = new Reader(Fields(connectorElement, connectorPath, ConnectorFields, id), connectorPath, id);
            var cell = new GridCell(c.RequiredInt("x"), c.RequiredInt("y"), c.RequiredInt("z"));
            // Or the cell right beneath one: a surface starting in the top of the cell below the block (decision 129).
            if (!cells.Contains(cell) && !cells.Contains(cell with { Y = cell.Y + 1 }))
                throw new CatalogFormatException("catalog.invalid-value", connectorPath,
                    $"Connector is on cell ({cell.X}, {cell.Y}, {cell.Z}), which the block doesn't cover (nor the cell above it).", id);
            var type = c.RequiredText("type");
            if (!connectorTypes.Contains(type))
                throw new CatalogFormatException("catalog.invalid-value", connectorPath + "/type",
                    $"Unknown connector type '{type}'. Listed in connectorTypes: {string.Join(", ", connectorTypes)}.", id);
            var incline = c.Optional("incline") is null ? Incline.Flat : c.Enum<Incline>("incline");
            connectors.Add(new CatalogConnector(cell, c.Direction("side"), type, c.Enum<ConnectorFlow>("flow"), incline));
        }

        var directions = new List<Direction>();
        if (f.Optional("directions") is { } directionsElement)
        {
            foreach (var (d, dPath) in Array(directionsElement, path + "/directions", id, allowEmpty: false))
            {
                var direction = ParseDirection(Text(d, dPath, id), dPath, id);
                if (directions.Contains(direction))
                    throw new CatalogFormatException("catalog.duplicate-value", dPath, $"Direction {direction} is listed twice.", id);
                directions.Add(direction);
            }
        }
        else
        {
            directions.AddRange(System.Enum.GetValues<Direction>());
        }

        var intendedEntry = f.OptionalInt("intendedEntry");
        if (intendedEntry is { } entry && (entry < 0 || entry >= connectors.Count))
            throw new CatalogFormatException("catalog.invalid-value", path + "/intendedEntry",
                $"intendedEntry must be a connector index from 0 to {connectors.Count - 1}.", id);

        var sources = new List<CatalogSource>();
        foreach (var (s, sPath) in Array(f.Required("sources"), path + "/sources", id, allowEmpty: false))
        {
            var sf = new Reader(Fields(s, sPath, SourceFields, id), sPath, id);
            var type = sf.RequiredText("type");
            if (!SourceTypes.Contains(type, StringComparer.Ordinal))
                throw new CatalogFormatException("catalog.invalid-value", sPath + "/type",
                    $"Unknown source type '{type}'. Allowed: {string.Join(", ", SourceTypes)}.", id);
            sources.Add(new CatalogSource(type, sf.RequiredText("ref"), sf.OptionalText("note")));
        }

        var unconfirmed = new List<string>();
        if (f.Optional("unconfirmed") is { } unconfirmedElement)
        {
            foreach (var (u, uPath) in Array(unconfirmedElement, path + "/unconfirmed", id, allowEmpty: true))
            {
                var name = Text(u, uPath, id);
                if (!BlockFields.Contains(name, StringComparer.Ordinal) || name is "id" or "sources" or "unconfirmed")
                    throw new CatalogFormatException("catalog.invalid-value", uPath, $"'{name}' is not a block field that can be unconfirmed.", id);
                unconfirmed.Add(name);
            }
        }

        var skins = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (f.Optional("skins") is { } skinsElement)
        {
            foreach (var (name, skinElement) in Fields(skinsElement, path + "/skins", SkinNames, id))
            {
                var skin = Text(skinElement, path + "/skins/" + name, id);
                if (skin.Length == 0)
                    throw new CatalogFormatException("catalog.invalid-value", path + "/skins/" + name, "A skin is the game file the block shows, not empty.", id);
                skins[name] = skin;
            }
        }

        var cost = f.OptionalInt("cost");
        if (cost < 0)
            throw new CatalogFormatException("catalog.invalid-value", path + "/cost", "cost must not be negative.", id);
        var weight = f.OptionalInt("weight") ?? 1;
        if (weight < 0)
            throw new CatalogFormatException("catalog.invalid-value", path + "/weight", "weight must not be negative.", id);

        return new CatalogBlock
        {
            Id = id,
            GameName = f.RequiredText("gameName"),
            Role = f.Enum<BlockRole>("role"),
            Variant = f.OptionalInt("variant") ?? 0,
            Directions = directions,
            Placement = f.Optional("placement") is null ? BlockPlacement.Any : f.Enum<BlockPlacement>("placement"),
            IntendedEntry = intendedEntry,
            Cells = cells,
            Connectors = connectors,
            Cost = cost,
            Weight = weight,
            Skins = skins,
            Description = f.OptionalText("description"),
            Sources = sources,
            Unconfirmed = unconfirmed,
        };
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Typed access to one object's fields, with error paths and the block id for messages.</summary>
    private readonly record struct Reader(Dictionary<string, JsonElement> Fields, string Path, string? BlockId)
    {
        public JsonElement? Optional(string name) => Fields.TryGetValue(name, out var value) ? value : null;

        public JsonElement Required(string name) =>
            Fields.TryGetValue(name, out var value)
                ? value
                : throw new CatalogFormatException("catalog.missing-field", Path + "/" + name, $"Missing required field '{name}'.", BlockId);

        public int RequiredInt(string name) => Int(Required(name), Path + "/" + name, BlockId);

        public int? OptionalInt(string name) => Optional(name) is { } value ? Int(value, Path + "/" + name, BlockId) : null;

        public string RequiredText(string name) => NonEmpty(Text(Required(name), Path + "/" + name, BlockId), Path + "/" + name, BlockId);

        public string? OptionalText(string name) =>
            Optional(name) is { } value ? NonEmpty(Text(value, Path + "/" + name, BlockId), Path + "/" + name, BlockId) : null;

        public Direction Direction(string name) => ParseDirection(RequiredText(name), Path + "/" + name, BlockId);

        /// <summary>An enum written in lowercase in the file, e.g. "start" for <see cref="BlockRole.Start"/>.</summary>
        public T Enum<T>(string name) where T : struct, System.Enum
        {
            var text = RequiredText(name);
            foreach (var value in System.Enum.GetValues<T>())
                if (value.ToString().ToLowerInvariant() == text)
                    return value;
            var allowed = System.Enum.GetNames<T>().Select(n => n.ToLowerInvariant());
            throw new CatalogFormatException("catalog.invalid-value", Path + "/" + name,
                $"Unknown value '{text}'. Allowed: {string.Join(", ", allowed)}.", BlockId);
        }
    }

    private static Direction ParseDirection(string text, string path, string? blockId) =>
        System.Enum.GetNames<Direction>().Contains(text, StringComparer.Ordinal)
            ? System.Enum.Parse<Direction>(text)
            : throw new CatalogFormatException("catalog.invalid-value", path,
                $"Unknown direction '{text}'. Allowed: {string.Join(", ", System.Enum.GetNames<Direction>())}.", blockId);

    private static IEnumerable<(JsonElement Element, string Path)> Array(JsonElement element, string path, string? blockId, bool allowEmpty)
    {
        if (element.ValueKind != JsonValueKind.Array)
            throw WrongType(path, "an array", element, blockId);
        if (!allowEmpty && element.GetArrayLength() == 0)
            throw new CatalogFormatException("catalog.invalid-value", path, "Must not be empty.", blockId);
        return element.EnumerateArray().Select((e, i) => (e, $"{path}/{i}")).ToList();
    }

    /// <summary>The object's fields by name; unknown and duplicate fields are errors.</summary>
    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[] allowed, string? blockId)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw WrongType(path, "an object", element, blockId);
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + property.Name.Replace("~", "~0").Replace("/", "~1");
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new CatalogFormatException("catalog.unknown-field", fieldPath,
                    $"Unknown field '{property.Name}'. Allowed: {string.Join(", ", allowed)}.", blockId);
            if (!fields.TryAdd(property.Name, property.Value))
                throw new CatalogFormatException("catalog.duplicate-field", fieldPath, $"Field '{property.Name}' appears more than once.", blockId);
        }
        return fields;
    }

    private static string NonEmpty(string text, string path, string? blockId) =>
        text.Length > 0 ? text : throw new CatalogFormatException("catalog.invalid-value", path, "Must not be empty.", blockId);

    private static string Text(JsonElement value, string path, string? blockId) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw WrongType(path, "a string", value, blockId);

    private static int Int(JsonElement value, string path, string? blockId)
    {
        if (value.ValueKind != JsonValueKind.Number)
            throw WrongType(path, "an integer", value, blockId);
        var raw = value.GetRawText();
        if (raw.Contains('.') || raw.Contains('e') || raw.Contains('E') || !value.TryGetInt32(out var number))
            throw new CatalogFormatException("catalog.wrong-type", path, $"Expected an integer, got {raw}.", blockId);
        return number;
    }

    private static CatalogFormatException WrongType(string path, string expected, JsonElement actual, string? blockId) =>
        new("catalog.wrong-type", path, $"Expected {expected}, got {actual.ValueKind.ToString().ToLowerInvariant()}.", blockId);
}
