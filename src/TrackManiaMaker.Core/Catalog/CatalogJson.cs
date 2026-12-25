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
    : DataFormatException(checkId, path, blockId is null ? message : $"Block '{blockId}': {message}")
{
    public string? BlockId { get; } = blockId;
    public override string FileKind => "Catalog";
}

/// <summary>
/// Reads block catalogs (docs/catalog-format.md). Strict like the spec reader (decision 41):
/// unknown/duplicate fields, nulls, decimals and inconsistent data are errors. There is no
/// writer: catalogs are written by hand from the extracted game data.
/// </summary>
public static partial class CatalogJson
{
    private static readonly string[] TopLevelFields = ["formatVersion", "environment", "grid", "connectorTypes", "connectorPairs", "openEndClip", "terrain", "blocks", "areas"];
    private static readonly string[] BorderFields = ["straight", "innerCorner", "outerCorner", "diagIn", "diagOut", "curves"];
    private static readonly string[] BorderCurveFields = ["block", "floor", "open"];
    private static readonly string[] CurveCellFields = ["x", "z"];
    private static readonly string[] AreaFields = ["id", "floor", "connectorType", "clearance", "border", "strips", "checkpoints", "slope", "stunt", "widthWeights", "description", "sources"];
    private static readonly string[] StuntFields = ["pipe", "walls", "top", "corners", "signs", "gap", "hop"];
    private static readonly string[] StuntGapFields = ["pipe", "road", "ramp"];
    private static readonly string[] StuntHopFields = ["ramp", "ring", "ringRamp"];
    private static readonly string[] SlopeFields = ["start", "straight", "end", "border", "bank"];
    private static readonly string[] SlopeBankFields = ["straight", "turbos", "checkpoints"];
    private static readonly string[] SlopeBorderFields = ["startLeft", "startRight", "straightLeft", "straightRight", "endLeft", "endRight", "top", "topLeft", "topRight", "steps", "curves"];
    private static readonly bool[] Both = [true, false];
    private static readonly string[] SlopeStepFields = [.. new[] { "bottom" }.Concat(
        from kind in Enum.GetValues<SlopeStepKind>() from left in Both from top in Both select StepField(kind, left, top))];
    private static readonly string[] SlopeCurveFields = [.. from inner in Both from left in Both from top in Both select CurveField(inner, left, top)];
    private static readonly string[] OpenEndClipFields = ["block", "connectorTypes"];
    private static readonly string[] TerrainFields = ["flat", "border", "hill", "step", "clip", "clipConnectorTypes", "tiles"];
    private static readonly string[] TerrainTileFields = ["low", "variant", "borderLooks", "hillLooks"];
    private static readonly string[] BlockTerrainFields = ["bareGround", "cells"];
    private static readonly string[] TerrainNeedFields = ["x", "y", "z", "surface", "low"];
    private static readonly string[] GridFields = ["sizeX", "sizeY", "sizeZ", "groundY"];
    /// <summary>The skins layouts ask a block for (task 10.7f): a stunt sign's arrows (up: a gap loop's, task L2).</summary>
    public static readonly string[] SkinNames = ["left", "right", "up"];
    private static readonly string[] BlockFields =
        ["id", "gameName", "role", "variant", "groundLooks", "directions", "placement", "intendedEntry", "cells", "terrain", "connectors", "cost", "weight", "skins", "description", "sources", "unconfirmed"];
    private static readonly string[] CellFields = ["x", "y", "z"];
    private static readonly string[] ConnectorFields = ["x", "y", "z", "side", "type", "flow", "incline"];
    private static readonly string[] SourceFields = ["type", "ref", "note"];
    private static readonly string[] SourceTypes = ["blockinfo", "reference-map", "user", "pygbx", "survey"];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    /// <summary>
    /// An environment's file in a data folder: <c>&lt;directory&gt;/&lt;environment&gt;.json</c> (the catalog, prefabs,
    /// physics table and track types).
    /// </summary>
    public static string EnvironmentFile(string directory, string environment) => System.IO.Path.Combine(directory, environment + ".json");

    /// <summary>The catalog of an environment: <c>&lt;catalogDirectory&gt;/&lt;environment&gt;.json</c>.</summary>
    public static BlockCatalog LoadForEnvironment(string catalogDirectory, string environment) =>
        Load(EnvironmentFile(catalogDirectory, environment));

    /// <summary>Reads a catalog file; its <c>environment</c> must match the file name.</summary>
    public static BlockCatalog Load(string path) =>
        ReadForEnvironment(File.ReadAllBytes(path), System.IO.Path.GetFileNameWithoutExtension(path));

    /// <summary>JSON bytes of the file named after <paramref name="fileEnvironment"/> → catalog.</summary>
    public static BlockCatalog ReadForEnvironment(ReadOnlyMemory<byte> utf8Json, string fileEnvironment)
    {
        var catalog = Read(utf8Json);
        if (catalog.Environment != fileEnvironment)
            throw new CatalogFormatException("catalog.invalid-value", "/environment",
                $"environment '{catalog.Environment}' doesn't match the file name '{fileEnvironment}'.");
        return catalog;
    }

    /// <summary>JSON bytes → catalog. Throws <see cref="CatalogFormatException"/> on any error.</summary>
    public static BlockCatalog Read(ReadOnlyMemory<byte> utf8Json)
    {
        using var doc = JsonFormat.Parse(utf8Json, message => new CatalogFormatException("catalog.invalid-json", "", message));
        return ReadCatalog(doc.RootElement);
    }

    public static BlockCatalog Read(string json) => Read(Encoding.UTF8.GetBytes(json));

    private static BlockCatalog ReadCatalog(JsonElement root)
    {
        var f = Open(root, "", TopLevelFields);
        var version = f.RequiredInt("formatVersion");
        if (version != BlockCatalog.CurrentFormatVersion)
            throw new CatalogFormatException("catalog.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {BlockCatalog.CurrentFormatVersion}.");

        var environment = f.RequiredText("environment");
        var grid = ReadGrid(f.Required("grid"), "/grid");

        var connectorTypes = ConnectorTypeList(f.Required("connectorTypes"), "/connectorTypes", null);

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
                    CheckConnectorType(type, connectorTypes, path, null);
                    if (connectorPairs.Any(p => p.Item1 == type || p.Item2 == type))
                        throw new CatalogFormatException("catalog.duplicate-value", path, $"Connector type '{type}' is in more than one pair.");
                }
                connectorPairs.Add((ends[0], ends[1]));
            }
        }

        OpenEndClip? openEndClip = null;
        if (f.Optional("openEndClip") is { } clipElement)
        {
            var c = Open(clipElement, "/openEndClip", OpenEndClipFields);
            var types = ConnectorTypeList(c.Required("connectorTypes"), "/openEndClip/connectorTypes", connectorTypes);
            openEndClip = new OpenEndClip(c.RequiredText("block"), types);
        }

        var terrain = f.Optional("terrain") is { } terrainElement ? ReadTerrain(terrainElement, "/terrain", connectorTypes) : null;

        var blocks = new List<CatalogBlock>();
        foreach (var (element, path) in Array(f.Required("blocks"), "/blocks", null, allowEmpty: false))
        {
            var block = ReadBlock(element, path, connectorTypes);
            if (block.Terrain is not null && terrain is null)
                throw new CatalogFormatException("catalog.missing-field", "/terrain", $"Block '{block.Id}' stands on terrain, so the catalog needs its 'terrain' blocks.", block.Id);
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
            Terrain = terrain,
            Blocks = blocks,
            Areas = areas,
        };
    }

    /// <summary>An area kind (decision 94): its floor must be a one-cell block of the catalog with road ends of the area's type.</summary>
    private static CatalogArea ReadArea(JsonElement element, string path, List<string> connectorTypes, List<CatalogBlock> blocks)
    {
        var f = Open(element, path, AreaFields);
        var id = f.RequiredText("id");
        if (!IdPattern().IsMatch(id))
            throw new CatalogFormatException("catalog.invalid-value", path + "/id", "Area ids use lowercase letters, digits and single '-' between them.");
        var type = f.RequiredText("connectorType");
        CheckConnectorType(type, connectorTypes, path + "/connectorType", null);
        var floor = f.Block("floor", blocks);
        if (floor.Cells.Count != 1 || floor.Connectors.Count == 0 || floor.Connectors.Any(c => c.Type != type || c.Incline != Incline.Flat))
            throw new CatalogFormatException("catalog.invalid-value", path + "/floor",
                $"The floor '{floor.Id}' must be one cell with flat road ends of type '{type}' only.");
        var clearance = f.OptionalNonNegativeInt("clearance") ?? 0;
        AreaBorder? border = null;
        if (f.Optional("border") is { } borderElement)
        {
            var bPath = path + "/border";
            var bf = Open(borderElement, bPath, BorderFields);
            CatalogBlock Piece(string field)
            {
                var piece = bf.Block(field, blocks);
                if (piece.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0 || c.Y > clearance))
                    throw new CatalogFormatException("catalog.invalid-value", bf.At(field),
                        $"A border piece is one cell across and at most the floor plus its clearance ({clearance}) high; '{piece.Id}' is not.");
                return piece;
            }
            if ((bf.OptionalText("diagIn") is null) != (bf.OptionalText("diagOut") is null))
                throw new CatalogFormatException("catalog.invalid-value", bPath, "The diagonal border pieces come as a pair: 'diagIn' and 'diagOut'.");
            var curves = new List<BorderCurve>();
            if (bf.Optional("curves") is { } curvesElement)
                foreach (var (c, cPath) in Array(curvesElement, bPath + "/curves", null, allowEmpty: false))
                {
                    var cf = Open(c, cPath, BorderCurveFields);
                    var block = cf.Block("block", blocks);
                    if (block.Cells.Any(u => u.Y < 0 || u.Y > clearance) || block.Cells.All(u => u.Y != 0))
                        throw new CatalogFormatException("catalog.invalid-value", cPath + "/block",
                            $"A curved border piece stands on the floor's level and is at most the floor plus its clearance ({clearance}) high; '{block.Id}' is not.");
                    var own = block.Cells.Select(u => (u.X, u.Z)).ToHashSet();
                    List<(int X, int Z)> Cells(string field)
                    {
                        var list = new List<(int X, int Z)>();
                        foreach (var (e, ePath) in Array(cf.Required(field), cPath + "/" + field, null, allowEmpty: field == "open"))
                        {
                            var r = Open(e, ePath, CurveCellFields);
                            var cell = (r.RequiredInt("x"), r.RequiredInt("z"));
                            if (own.Contains(cell))
                                throw new CatalogFormatException("catalog.invalid-value", ePath, $"({cell.Item1}, {cell.Item2}) is a cell of '{block.Id}' itself.");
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

        bool End(CatalogBlock b, Direction side) => b.Connectors.Any(c => c.Side == side && c.Type == type && c.Incline == Incline.Flat && c.Cell == new GridCell(0, 0, 0));
        bool Ends(CatalogBlock b) => End(b, Direction.South) && End(b, Direction.North);
        var strips = BlockList(f.Optional("strips"), path + "/strips", blocks,
            b => b.Cells.Count == 1 && b.Role == BlockRole.Normal && Ends(b),
            $"A strip block is one cell, a normal block, with flat road ends of type '{type}' on its South and North sides");
        var checkpoints = BlockList(f.Optional("checkpoints"), path + "/checkpoints", blocks,
            b => b.Cells.All(c => c.X == 0 && c.Z == 0 && c.Y >= 0) && b.Role == BlockRole.Checkpoint && Ends(b),
            $"An area's checkpoint block is one cell across, a checkpoint, with flat road ends of type '{type}' on its South and North sides");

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
            weights[width] = NonNegative(Int(property.Value, wPath, null), "weight", wPath, null);
        }
        if (weights.Values.All(w => w == 0))
            throw new CatalogFormatException("catalog.invalid-value", path + "/widthWeights", "At least one width needs a weight above 0.");

        var sources = ReadSources(f.Required("sources"), path + "/sources", null);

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
        var f = Open(element, path, StuntFields);
        var seen = new HashSet<CatalogBlock>();
        CatalogBlock Part(string id, string partPath, bool column)
        {
            var block = FindBlock(blocks, id, partPath);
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
            var gf = Open(gapElement, gapPath, StuntGapFields);
            var gapPipe = Part(gf.RequiredText("pipe"), gapPath + "/pipe", column: true);
            var road = gf.Block("road", blocks);
            if (road.Cells.Count != 1 || road.Connectors is not [{ Side: Direction.North } roadEnd] || roadEnd.Cell != new GridCell(0, 0, 0))
                throw new CatalogFormatException("catalog.invalid-value", gapPath + "/road",
                    $"A gap loop's road is one cell with one road end, on its North side; '{road.Id}' is not.");
            // Driven down (task 10.7c, decision 158): the ramp the car takes off from before the front column, a floor block.
            var ramp = gf.OptionalBlock("ramp", blocks);
            if (ramp is not null && !ramp.Connectors.Any(c => c.Side == Direction.North && c.Cell == new GridCell(0, 0, 0)))
                throw new CatalogFormatException("catalog.invalid-value", gapPath + "/ramp",
                    $"A gap loop's ramp is entered on its North side at its first cell; '{ramp.Id}' is not.");
            gap = new StuntGap(gapPipe, road, ramp);
        }
        StuntHop? hop = null;
        if (f.Optional("hop") is { } hopElement)
        {
            // A turnaround's ramps and ring (issue #25, decision 208): blocks of the lane, one cell across.
            var hopPath = path + "/hop";
            if (top is null)
                throw new CatalogFormatException("catalog.invalid-value", hopPath, "A turnaround needs the loop end (top) on its pipes.");
            var hf = Open(hopElement, hopPath, StuntHopFields);
            CatalogBlock Ramp(string field)
            {
                var block = hf.Block(field, blocks);
                if (block.Role != BlockRole.Normal || block.Cells.Any(c => (c.X, c.Z) != (0, 0)) || !block.Connectors.Any(c => c.Side == Direction.North && c.Cell == new GridCell(0, 0, 0)))
                    throw new CatalogFormatException("catalog.invalid-value", hopPath + "/" + field,
                        $"A turnaround's ramp is one cell across, entered on its North side at its first cell; '{block.Id}' is not.");
                return block;
            }
            var ring = hf.Block("ring", blocks);
            if (ring.Role != BlockRole.Checkpoint || ring.Cells.Any(c => (c.X, c.Z) != (0, 0)) || ring.Connectors.Count == 0
                || ring.Connectors.Any(c => c.Cell.Y != ring.Connectors[0].Cell.Y || c.Cell.Y < 1))
                throw new CatalogFormatException("catalog.invalid-value", hopPath + "/ring",
                    $"A turnaround's ring is a checkpoint one cell across with its opening above its first cell; '{ring.Id}' is not.");
            hop = new StuntHop(Ramp("ramp"), ring, Ramp("ringRamp"));
        }
        return new AreaStunt(pipe, walls, top, corners, signs, gap, hop);
    }

    /// <summary>
    /// An area's slope pieces (task 8.8, decision 101): each one cell across with a South and a
    /// North road end of the area's type, the start flat → up, the straight down → up, the end
    /// down → flat (seen from the South end, driving uphill); the border pieces one cell across.
    /// </summary>
    private static AreaSlope ReadSlope(JsonElement element, string path, string type, List<CatalogBlock> blocks)
    {
        var f = Open(element, path, SlopeFields);
        CatalogBlock Piece(string field, Incline south, Incline north)
        {
            var block = f.Block(field, blocks);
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
        var bf = Open(f.Required("border"), bPath, SlopeBorderFields);
        CatalogBlock Border(Reader reader, string field)
        {
            var block = reader.Block(field, blocks);
            if (block.Cells.Any(c => c.X != 0 || c.Z != 0 || c.Y < 0))
                throw new CatalogFormatException("catalog.invalid-value", reader.At(field), $"A border piece is one cell across; '{block.Id}' is not.");
            return block;
        }
        CatalogBlock? OptionalBorder(string field) => bf.Optional(field) is null ? null : Border(bf, field);
        var border = new SlopeBorder(Border(bf, "startLeft"), Border(bf, "startRight"), Border(bf, "straightLeft"), Border(bf, "straightRight"), Border(bf, "endLeft"), Border(bf, "endRight"),
            OptionalBorder("top"), OptionalBorder("topLeft"), OptionalBorder("topRight"),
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
            var sf = Open(element, sPath, SlopeStepFields);
            var pieces = new Dictionary<(SlopeStepKind, bool, bool), CatalogBlock>();
            foreach (var kind in Enum.GetValues<SlopeStepKind>())
                foreach (var left in Both)
                    foreach (var top in Both)
                        pieces[(kind, left, top)] = Border(sf, StepField(kind, left, top));
            return new SlopeSteps(Border(sf, "bottom"), pieces);
        }

        // The curved step pieces (task 8.20, decision 117): all of them, each within 2 × 2 cells.
        SlopeCurves ReadCurves(JsonElement element)
        {
            var cPath = bPath + "/curves";
            var cf = Open(element, cPath, SlopeCurveFields);
            var pieces = new Dictionary<(bool, bool, bool), CatalogBlock>();
            foreach (var inner in Both)
                foreach (var left in Both)
                    foreach (var top in Both)
                    {
                        var field = CurveField(inner, left, top);
                        var block = cf.Block(field, blocks);
                        if (block.Cells.Any(c => c.X is < 0 or > 1 || c.Z is < 0 or > 1 || c.Y < 0))
                            throw new CatalogFormatException("catalog.invalid-value", cf.At(field), $"A curved step piece is at most 2 × 2 cells across; '{block.Id}' is not.");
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
        var f = Open(element, path, SlopeBankFields);
        static bool TwoEnds(CatalogBlock b) => b.Cells.All(c => c.X == 0 && c.Z == 0 && c.Y >= 0) && b.Connectors.Count == 2
            && b.Connectors[0].Side == Geometry.Placement.Opposite(b.Connectors[1].Side);
        var straight = f.Block("straight", blocks);
        if (straight.GameName != slopeStraight.GameName || !TwoEnds(straight))
            throw new CatalogFormatException("catalog.invalid-value", path + "/straight",
                $"The bank straight is the slope straight's game block ('{slopeStraight.GameName}') with two ends on opposite sides; '{straight.Id}' is not.");
        static List<string> Types(CatalogBlock b) => [.. b.Connectors.Select(c => c.Type).Order(StringComparer.Ordinal)];
        var types = Types(straight);
        List<CatalogBlock> List(string field, BlockRole role, string what) => BlockList(f.Optional(field), f.At(field), blocks,
            b => b.Role == role && TwoEnds(b) && Types(b).SequenceEqual(types),
            $"A bank's {what} is one cell across with two ends on opposite sides of the bank straight's types ({string.Join(", ", types)})");
        return new SlopeBank(straight, List("turbos", BlockRole.Normal, "turbo"), List("checkpoints", BlockRole.Checkpoint, "checkpoint"));
    }

    /// <summary>The widest area (cells across) a catalog may list.</summary>
    public const int MaxAreaWidth = 12;

    private static CatalogGrid ReadGrid(JsonElement element, string path)
    {
        var f = Open(element, path, GridFields);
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

        var f = Open(element, path, BlockFields, id);
        id = f.RequiredText("id");
        if (!IdPattern().IsMatch(id))
            throw new CatalogFormatException("catalog.invalid-value", path + "/id",
                "Block ids use lowercase letters, digits and single '-' between them.", id);

        var cells = new List<GridCell>();
        foreach (var (cellElement, cellPath) in Array(f.Required("cells"), path + "/cells", id, allowEmpty: false))
        {
            var cell = Open(cellElement, cellPath, CellFields, id).Cell();
            if (cells.Contains(cell))
                throw new CatalogFormatException("catalog.duplicate-value", cellPath, $"Cell ({cell.X}, {cell.Y}, {cell.Z}) is listed twice.", id);
            cells.Add(cell);
        }

        var terrain = f.Optional("terrain") is { } terrainElement ? ReadBlockTerrain(terrainElement, path + "/terrain", id, cells) : null;

        var connectors = new List<CatalogConnector>();
        foreach (var (connectorElement, connectorPath) in Array(f.Required("connectors"), path + "/connectors", id, allowEmpty: true))
        {
            var c = Open(connectorElement, connectorPath, ConnectorFields, id);
            var cell = c.Cell();
            // Or the cell right beneath one: a surface starting in the top of the cell below the block (decision 129).
            if (!cells.Contains(cell) && !cells.Contains(cell with { Y = cell.Y + 1 }))
                throw new CatalogFormatException("catalog.invalid-value", connectorPath,
                    $"Connector is on cell ({cell.X}, {cell.Y}, {cell.Z}), which the block doesn't cover (nor the cell above it).", id);
            var type = c.RequiredText("type");
            CheckConnectorType(type, connectorTypes, connectorPath + "/type", id);
            var incline = c.OptionalEnum("incline", Incline.Flat);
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

        var sources = ReadSources(f.Required("sources"), path + "/sources", id);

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

        var cost = f.OptionalNonNegativeInt("cost");
        var weight = f.OptionalNonNegativeInt("weight") ?? 1;

        return new CatalogBlock
        {
            Id = id,
            GameName = f.RequiredText("gameName"),
            Role = f.Enum<BlockRole>("role"),
            Variant = f.OptionalInt("variant") ?? 0,
            GroundLooks = Looks(f, "groundLooks"),
            Directions = directions,
            Placement = f.OptionalEnum("placement", BlockPlacement.Any),
            IntendedEntry = intendedEntry,
            Cells = cells,
            Terrain = terrain,
            Connectors = connectors,
            Cost = cost,
            Weight = weight,
            Skins = skins,
            Description = f.OptionalText("description"),
            Sources = sources,
            Unconfirmed = unconfirmed,
        };
    }

    /// <summary>The ground blocks (decision 221): the tiles, turned all four ways, must cover every shape but flat, each once.</summary>
    private static CatalogTerrain ReadTerrain(JsonElement element, string path, List<string> connectorTypes)
    {
        var f = Open(element, path, TerrainFields);
        var step = f.RequiredInt("step");
        if (step <= 0)
            throw new CatalogFormatException("catalog.invalid-value", f.At("step"), "step must be positive.");
        var tiles = new Dictionary<int, TerrainTile>();
        foreach (var (e, ePath) in Array(f.Required("tiles"), f.At("tiles"), null, allowEmpty: false))
        {
            var t = Open(e, ePath, TerrainTileFields);
            var low = ReadLow(t.Required("low"), t.At("low"), null);
            var tile = new TerrainTile(NonNegative(t.RequiredInt("variant"), "variant", t.At("variant"), null), Direction.North, Looks(t, "borderLooks"), Looks(t, "hillLooks"));
            if (low == 0 || tiles.ContainsKey(low))
                throw new CatalogFormatException("catalog.duplicate-value", t.At("low"), low == 0 ? "The flat block already is this shape." : "Another tile has this shape.");
            // (a shape that looks the same turned round keeps its first direction)
            foreach (var turns in System.Enum.GetValues<Direction>())
                tiles.TryAdd(TerrainShape.Turn(low, (int)turns), tile with { Direction = turns });
        }
        for (var shape = 1; shape < 256; shape++)
            if (!tiles.ContainsKey(TerrainShape.Reduce(shape)))
                throw new CatalogFormatException("catalog.invalid-value", f.At("tiles"),
                    $"No tile for ground with these neighbours lower: {string.Join(", ", TerrainShape.Names.Where((_, i) => (TerrainShape.Reduce(shape) & 1 << i) != 0))}.");
        return new CatalogTerrain(f.RequiredText("flat"), f.RequiredText("border"), f.RequiredText("hill"), step, f.RequiredText("clip"),
            ConnectorTypeList(f.Required("clipConnectorTypes"), f.At("clipConnectorTypes"), connectorTypes), tiles);
    }

    /// <summary>How many looks (sub-variants) there are of something: 1 unless the field says more.</summary>
    private static int Looks(Reader f, string name) => f.OptionalInt(name) is not { } n ? 1
        : n > 0 ? n : throw new CatalogFormatException("catalog.invalid-value", f.At(name), $"{name} must be positive.");

    private static BlockTerrain ReadBlockTerrain(JsonElement element, string path, string id, List<GridCell> cells)
    {
        var f = Open(element, path, BlockTerrainFields, id);
        var bareGround = f.Optional("bareGround") is { } bare
            && (bare.ValueKind is JsonValueKind.True or JsonValueKind.False ? bare.GetBoolean() : throw WrongType(f.At("bareGround"), "true or false", bare, id));
        var needs = new List<TerrainNeed>();
        foreach (var (e, ePath) in Array(f.Required("cells"), f.At("cells"), id, allowEmpty: false))
        {
            var n = Open(e, ePath, TerrainNeedFields, id);
            var need = new TerrainNeed(n.Cell(), n.Enum<TerrainSurface>("surface"), n.Optional("low") is { } low ? ReadLow(low, n.At("low"), id) : 0);
            if (!cells.Any(c => c.X == need.Cell.X && c.Z == need.Cell.Z) || needs.Any(o => o.Cell.X == need.Cell.X && o.Cell.Z == need.Cell.Z))
                throw new CatalogFormatException("catalog.invalid-value", ePath, "Each column the block covers has at most one ground, and other columns none.", id);
            if (need.Surface == TerrainSurface.Flat != (need.Low == 0))
                throw new CatalogFormatException("catalog.invalid-value", ePath, "Flat ground has no lower neighbours ('low'); a border or hill has some.", id);
            needs.Add(need);
        }
        if (bareGround && needs.Any(n => n.Surface != TerrainSurface.Flat))
            throw new CatalogFormatException("catalog.invalid-value", f.At("bareGround"), "Only a block on flat ground can stand on bare ground instead.", id);
        return new BlockTerrain(needs, bareGround);
    }

    /// <summary>The names of the neighbours that lie lower, as a <see cref="TerrainShape"/>.</summary>
    private static int ReadLow(JsonElement element, string path, string? blockId)
    {
        var low = 0;
        foreach (var (e, ePath) in Array(element, path, blockId, allowEmpty: false))
        {
            var bit = System.Array.IndexOf(TerrainShape.Names, Text(e, ePath, blockId));
            if (bit < 0 || (low & 1 << bit) != 0)
                throw new CatalogFormatException("catalog.invalid-value", ePath, $"Each of {string.Join(", ", TerrainShape.Names)} at most once.", blockId);
            low |= 1 << bit;
        }
        if (TerrainShape.Reduce(low) != low)
            throw new CatalogFormatException("catalog.invalid-value", path, "A diagonal next to a lower side doesn't count: leave it out.", blockId);
        return low;
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Typed access to one object's fields, with error paths and the block id for messages.</summary>
    private readonly record struct Reader(Dictionary<string, JsonElement> Fields, string Path, string? BlockId)
    {
        /// <summary>The JSON Pointer of one of the object's fields.</summary>
        public string At(string name) => Path + "/" + name;

        public JsonElement? Optional(string name) => Fields.TryGetValue(name, out var value) ? value : null;

        public JsonElement Required(string name) =>
            Fields.TryGetValue(name, out var value)
                ? value
                : throw new CatalogFormatException("catalog.missing-field", At(name), $"Missing required field '{name}'.", BlockId);

        public int RequiredInt(string name) => Int(Required(name), At(name), BlockId);

        public int? OptionalInt(string name) => Optional(name) is { } value ? Int(value, At(name), BlockId) : null;

        public int? OptionalNonNegativeInt(string name) => OptionalInt(name) is { } value ? NonNegative(value, name, At(name), BlockId) : null;

        public string RequiredText(string name) => NonEmpty(Text(Required(name), At(name), BlockId), At(name), BlockId);

        public string? OptionalText(string name) => Fields.ContainsKey(name) ? RequiredText(name) : null;

        public Direction Direction(string name) => ParseDirection(RequiredText(name), At(name), BlockId);

        public GridCell Cell() => new(RequiredInt("x"), RequiredInt("y"), RequiredInt("z"));

        /// <summary>The catalog block this field names.</summary>
        public CatalogBlock Block(string name, List<CatalogBlock> blocks) => FindBlock(blocks, RequiredText(name), At(name));

        public CatalogBlock? OptionalBlock(string name, List<CatalogBlock> blocks) =>
            OptionalText(name) is { } id ? FindBlock(blocks, id, At(name)) : null;

        /// <summary>An enum written in lowercase in the file, e.g. "start" for <see cref="BlockRole.Start"/>.</summary>
        public T Enum<T>(string name) where T : struct, System.Enum
        {
            var text = RequiredText(name);
            foreach (var value in System.Enum.GetValues<T>())
                if (value.ToString().ToLowerInvariant() == text)
                    return value;
            var allowed = System.Enum.GetNames<T>().Select(n => n.ToLowerInvariant());
            throw new CatalogFormatException("catalog.invalid-value", At(name),
                $"Unknown value '{text}'. Allowed: {string.Join(", ", allowed)}.", BlockId);
        }

        public T OptionalEnum<T>(string name, T fallback) where T : struct, System.Enum => Optional(name) is null ? fallback : Enum<T>(name);
    }

    private static Reader Open(JsonElement element, string path, string[] allowed, string? blockId = null) =>
        new(Fields(element, path, allowed, blockId), path, blockId);

    private static CatalogBlock FindBlock(List<CatalogBlock> blocks, string id, string path) =>
        blocks.FirstOrDefault(b => b.Id == id) ?? throw new CatalogFormatException("catalog.invalid-value", path, $"Unknown block '{id}'.");

    private static void CheckConnectorType(string type, List<string> connectorTypes, string path, string? blockId)
    {
        if (!connectorTypes.Contains(type))
            throw new CatalogFormatException("catalog.invalid-value", path,
                $"Unknown connector type '{type}'. Listed in connectorTypes: {string.Join(", ", connectorTypes)}.", blockId);
    }

    /// <summary>A non-empty array of connector types, each once; with <paramref name="known"/>, each one of those.</summary>
    private static List<string> ConnectorTypeList(JsonElement element, string path, List<string>? known)
    {
        var types = new List<string>();
        foreach (var (e, ePath) in Array(element, path, null, allowEmpty: false))
        {
            var type = NonEmpty(Text(e, ePath, null), ePath, null);
            if (known is not null)
                CheckConnectorType(type, known, ePath, null);
            if (types.Contains(type))
                throw new CatalogFormatException("catalog.duplicate-value", ePath, $"Connector type '{type}' is listed twice.");
            types.Add(type);
        }
        return types;
    }

    /// <summary>
    /// An optional array of block ids, each a block that is <paramref name="valid"/> (else the error "<paramref name="rule"/>;
    /// 'id' is not.") and listed once.
    /// </summary>
    private static List<CatalogBlock> BlockList(JsonElement? array, string path, List<CatalogBlock> blocks, Func<CatalogBlock, bool> valid, string rule)
    {
        var list = new List<CatalogBlock>();
        if (array is null)
            return list;
        foreach (var (e, ePath) in Array(array.Value, path, null, allowEmpty: true))
        {
            var block = FindBlock(blocks, Text(e, ePath, null), ePath);
            if (!valid(block))
                throw new CatalogFormatException("catalog.invalid-value", ePath, $"{rule}; '{block.Id}' is not.");
            if (list.Contains(block))
                throw new CatalogFormatException("catalog.duplicate-value", ePath, $"'{block.Id}' is listed twice.");
            list.Add(block);
        }
        return list;
    }

    private static List<CatalogSource> ReadSources(JsonElement element, string path, string? blockId)
    {
        var sources = new List<CatalogSource>();
        foreach (var (s, sPath) in Array(element, path, blockId, allowEmpty: false))
        {
            var sf = Open(s, sPath, SourceFields, blockId);
            var type = sf.RequiredText("type");
            if (!SourceTypes.Contains(type, StringComparer.Ordinal))
                throw new CatalogFormatException("catalog.invalid-value", sPath + "/type",
                    $"Unknown source type '{type}'. Allowed: {string.Join(", ", SourceTypes)}.", blockId);
            sources.Add(new CatalogSource(type, sf.RequiredText("ref"), sf.OptionalText("note")));
        }
        return sources;
    }

    private static int NonNegative(int value, string name, string path, string? blockId) =>
        value >= 0 ? value : throw new CatalogFormatException("catalog.invalid-value", path, $"{name} must not be negative.", blockId);

    /// <summary>The field of a slope step piece in the file, e.g. <c>diagInLeftTop</c>.</summary>
    private static string StepField(SlopeStepKind kind, bool left, bool top)
    {
        var name = kind.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..] + (left ? "Left" : "Right") + (top ? "Top" : "Bottom");
    }

    /// <summary>The field of a curved step piece in the file, e.g. <c>inLeftTop</c>.</summary>
    private static string CurveField(bool inner, bool left, bool top) => (inner ? "in" : "out") + (left ? "Left" : "Right") + (top ? "Top" : "Bottom");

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
        return JsonFormat.Fields(element, path, allowed, (kind, fieldPath, message) => new CatalogFormatException("catalog." + kind, fieldPath, message, blockId));
    }

    private static string NonEmpty(string text, string path, string? blockId) =>
        text.Length > 0 ? text : throw new CatalogFormatException("catalog.invalid-value", path, "Must not be empty.", blockId);

    private static string Text(JsonElement value, string path, string? blockId) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw WrongType(path, "a string", value, blockId);

    private static int Int(JsonElement value, string path, string? blockId)
    {
        if (value.ValueKind != JsonValueKind.Number)
            throw WrongType(path, "an integer", value, blockId);
        return JsonFormat.TryGetInt(value, out var number)
            ? number
            : throw new CatalogFormatException("catalog.wrong-type", path, $"Expected an integer, got {value.GetRawText()}.", blockId);
    }

    private static CatalogFormatException WrongType(string path, string expected, JsonElement actual, string? blockId) =>
        new("catalog.wrong-type", path, $"Expected {expected}, got {actual.ValueKind.ToString().ToLowerInvariant()}.", blockId);
}
