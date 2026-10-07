using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// A prefab file that can't be used. <see cref="Path"/> is a JSON Pointer to the offending
/// field, <see cref="CheckId"/> a stable id such as <c>prefab.unknown-field</c>,
/// <see cref="PrefabId"/> the prefab the error is in (when known).
/// </summary>
public sealed class PrefabFormatException(string checkId, string path, string message, string? prefabId = null)
    : Exception(prefabId is null ? message : $"Prefab '{prefabId}': {message}")
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;
    public string? PrefabId { get; } = prefabId;
}

/// <summary>
/// Reads prefab files (docs/prefab-format.md) against the catalog of the same environment.
/// Strict like the catalog reader (decision 41), and checks each arrangement: no overlapping
/// blocks, a normalised grid, exactly one variant per combination of options, 2 road ends
/// that agree with the blocks they are on. There is no writer: prefabs are written by hand.
/// </summary>
public static partial class PrefabJson
{
    private static readonly string[] TopLevelFields = ["formatVersion", "environment", "prefabs"];
    private static readonly string[] ApproachFields = ["straightCells", "curveParam"];
    private static readonly string[] PrefabFields = ["id", "description", "weight", "approach", "departure", "params", "variants", "layout", "sources", "unconfirmed"];
    private static readonly string[] LayoutFields = ["kind", "pipe", "walls", "corners", "toRoad", "toRoadMirror", "uturn", "top", "road", "landing", "platformPipe", "platform", "ramp", "signs", "left", "right"];
    private static readonly string[] ParamFields = ["name", "options", "weights", "default"];
    private static readonly string[] VariantFields = ["when", "blocks", "connectors"];
    private static readonly string[] BlockFields = ["block", "x", "y", "z", "direction"];
    private static readonly string[] ConnectorFields = ["block", "x", "y", "z", "side", "type", "flow", "incline"];
    private static readonly string[] SourceFields = ["type", "ref", "note"];
    private static readonly string[] SourceTypes = ["blockinfo", "reference-map", "user", "pygbx"];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    /// <summary>The prefabs of an environment: <c>&lt;prefabDirectory&gt;/&lt;environment&gt;.json</c>.</summary>
    public static PrefabLibrary LoadForEnvironment(string prefabDirectory, BlockCatalog catalog) =>
        Load(System.IO.Path.Combine(prefabDirectory, catalog.Environment + ".json"), catalog);

    /// <summary>Reads a prefab file; its <c>environment</c> must match the file name and the catalog.</summary>
    public static PrefabLibrary Load(string path, BlockCatalog catalog)
    {
        var library = Read(File.ReadAllBytes(path), catalog);
        var fileEnvironment = System.IO.Path.GetFileNameWithoutExtension(path);
        if (library.Environment != fileEnvironment)
            throw new PrefabFormatException("prefab.invalid-value", "/environment",
                $"environment '{library.Environment}' doesn't match the file name '{fileEnvironment}'.");
        return library;
    }

    /// <summary>JSON bytes → prefabs. Throws <see cref="PrefabFormatException"/> on any error.</summary>
    public static PrefabLibrary Read(ReadOnlyMemory<byte> utf8Json, BlockCatalog catalog)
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
            throw new PrefabFormatException("prefab.invalid-json", "",
                $"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
        using (doc)
            return ReadLibrary(doc.RootElement, catalog);
    }

    public static PrefabLibrary Read(string json, BlockCatalog catalog) => Read(Encoding.UTF8.GetBytes(json), catalog);

    private static PrefabLibrary ReadLibrary(JsonElement root, BlockCatalog catalog)
    {
        var f = new Reader(Fields(root, "", TopLevelFields, null), "", null);
        var version = f.RequiredInt("formatVersion");
        if (version != PrefabLibrary.CurrentFormatVersion)
            throw new PrefabFormatException("prefab.unsupported-version", "/formatVersion",
                $"formatVersion {version} is not supported; this tool reads version {PrefabLibrary.CurrentFormatVersion}.");

        var environment = f.RequiredText("environment");
        if (environment != catalog.Environment)
            throw new PrefabFormatException("prefab.invalid-value", "/environment",
                $"environment '{environment}' doesn't match the catalog's '{catalog.Environment}'.");

        var prefabs = new List<Prefab>();
        foreach (var (element, path) in Array(f.Required("prefabs"), "/prefabs", null, allowEmpty: true))
        {
            var prefab = ReadPrefab(element, path, catalog);
            if (prefabs.Any(p => p.Id == prefab.Id))
                throw new PrefabFormatException("prefab.duplicate-value", path + "/id", $"Prefab id '{prefab.Id}' is used twice.", prefab.Id);
            prefabs.Add(prefab);
        }

        return new PrefabLibrary { FormatVersion = version, Environment = environment, Prefabs = prefabs };
    }

    private static Prefab ReadPrefab(JsonElement element, string path, BlockCatalog catalog)
    {
        // Read the id first so every later error can name the prefab.
        string? id = null;
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String)
            id = idElement.GetString();

        var f = new Reader(Fields(element, path, PrefabFields, id), path, id);
        id = f.RequiredText("id");
        if (!IdPattern().IsMatch(id))
            throw new PrefabFormatException("prefab.invalid-value", path + "/id",
                "Prefab ids use lowercase letters, digits and single '-' between them.", id);
        if (catalog.Find(id) is not null)
            throw new PrefabFormatException("prefab.duplicate-value", path + "/id",
                $"'{id}' is already a block id in the {catalog.Environment} catalog; a prefab needs its own id.", id);

        var parameters = new List<PrefabParam>();
        if (f.Optional("params") is { } paramsElement)
            foreach (var (p, pPath) in Array(paramsElement, path + "/params", id, allowEmpty: false))
            {
                var param = ReadParam(p, pPath, id);
                if (parameters.Any(q => q.Name == param.Name))
                    throw new PrefabFormatException("prefab.duplicate-value", pPath + "/name", $"Parameter '{param.Name}' is listed twice.", id);
                parameters.Add(param);
            }

        var variants = new List<PrefabVariant>();
        var layout = f.Optional("layout");
        if (layout is not null && f.Optional("variants") is not null)
            throw new PrefabFormatException("prefab.invalid-value", path + "/variants", "A prefab with a layout has no variants: the layout builds them.", id);
        if (layout is { } layoutElement)
            variants.AddRange(LayoutVariants(layoutElement, path + "/layout", id, parameters, catalog));
        else
        foreach (var (v, vPath) in Array(f.Required("variants"), path + "/variants", id, allowEmpty: false))
        {
            var variant = ReadVariant(v, vPath, id, parameters, catalog);
            if (variants.Any(w => w.Matches(variant.When)))
                throw new PrefabFormatException("prefab.duplicate-value", vPath + "/when",
                    $"Two variants are for the same choice ({Describe(variant.When)}).", id);
            variants.Add(variant);
        }

        var combinations = parameters.Aggregate(1L, (n, p) => n * p.Options.Count);
        if (variants.Count != combinations)
            throw new PrefabFormatException("prefab.missing-variant", path + "/variants",
                $"Every combination of options needs exactly one variant: {combinations} combinations, {variants.Count} variants.", id);

        var sources = new List<CatalogSource>();
        foreach (var (s, sPath) in Array(f.Required("sources"), path + "/sources", id, allowEmpty: false))
        {
            var sf = new Reader(Fields(s, sPath, SourceFields, id), sPath, id);
            var type = sf.RequiredText("type");
            if (!SourceTypes.Contains(type, StringComparer.Ordinal))
                throw new PrefabFormatException("prefab.invalid-value", sPath + "/type",
                    $"Unknown source type '{type}'. Allowed: {string.Join(", ", SourceTypes)}.", id);
            sources.Add(new CatalogSource(type, sf.RequiredText("ref"), sf.OptionalText("note")));
        }

        var unconfirmed = new List<string>();
        if (f.Optional("unconfirmed") is { } unconfirmedElement)
            foreach (var (u, uPath) in Array(unconfirmedElement, path + "/unconfirmed", id, allowEmpty: true))
            {
                var name = Text(u, uPath, id);
                if (name is not ("params" or "variants"))
                    throw new PrefabFormatException("prefab.invalid-value", uPath, $"'{name}' is not a prefab field that can be unconfirmed (params, variants).", id);
                unconfirmed.Add(name);
            }

        var weight = f.OptionalInt("weight") ?? 1;
        if (weight < 0)
            throw new PrefabFormatException("prefab.invalid-value", path + "/weight", "weight must not be negative.", id);
        var approach = ReadApproach(f.Optional("approach"), path + "/approach", id, parameters);
        var departure = ReadApproach(f.Optional("departure"), path + "/departure", id, parameters);

        // The shape of each variant carries the prefab's sources; a layout's own rules (a road wallride's room after it) hold where the prefab names none.
        variants = [.. variants.Select(v => v with
        {
            Shape = v.Shape with { Sources = sources },
            Approach = approach is null ? v.Approach : (approach.StraightCells, approach.CurveParam is { } cp ? v.When[cp].Text : null),
            Departure = departure is null ? v.Departure : (departure.StraightCells, departure.CurveParam is { } dp ? v.When[dp].Text : null),
        })];

        return new Prefab
        {
            Id = id,
            Description = f.OptionalText("description"),
            Weight = weight,
            Params = parameters,
            Variants = variants,
            Sources = sources,
            Unconfirmed = unconfirmed,
            Approach = approach,
            Departure = departure,
        };
    }

    /// <summary>
    /// The variants a <c>layout</c> builds (task 10.5c, decision 151): one for every combination of the
    /// parameters' options, by the layout kind's rule in code from the parts it names.
    /// </summary>
    private static IEnumerable<PrefabVariant> LayoutVariants(JsonElement element, string path, string id, List<PrefabParam> parameters, BlockCatalog catalog)
    {
        var f = new Reader(Fields(element, path, LayoutFields, id), path, id);
        var kind = f.RequiredText("kind");
        string[] kinds = [RoadWallrides.Kind, RoadPipeLoops.SwapKind, RoadPipeLoops.GapKind, RoadLoops.Kind];
        if (!kinds.Contains(kind))
            throw new PrefabFormatException("prefab.invalid-value", path + "/kind", $"Unknown layout kind '{kind}'. Known: {string.Join(", ", kinds)}.", id);
        CatalogBlock Part(JsonElement value, string partPath)
        {
            var name = Text(value, partPath, id);
            var block = catalog.Find(name)
                ?? throw new PrefabFormatException("prefab.unknown-block", partPath, $"Block '{name}' is not in the {catalog.Environment} catalog.", id);
            if (block.Role != BlockRole.Normal)
                throw new PrefabFormatException("prefab.invalid-value", partPath, $"'{name}' is a {block.Role.ToString().ToLowerInvariant()} block, not a stunt part.", id);
            return block;
        }
        List<CatalogBlock> Parts(string field) => [.. Array(f.Required(field), path + "/" + field, id, allowEmpty: false).Select(p => Part(p.Element, p.Path))];
        IEnumerable<SortedDictionary<string, ParamValue>> combinations = [new(StringComparer.Ordinal)];
        foreach (var p in parameters)
            combinations = combinations.SelectMany(c => p.Options.Select(o => new SortedDictionary<string, ParamValue>(c, StringComparer.Ordinal) { [p.Name] = o }));
        void Takes(string[] names)
        {
            if (parameters.Select(p => p.Name).Order(StringComparer.Ordinal).SequenceEqual(names.Order(StringComparer.Ordinal)) is false)
                throw new PrefabFormatException("prefab.invalid-value", path.Replace("/layout", "/params"),
                    $"A {kind} layout takes the parameters {string.Join(", ", names)}.", id);
        }
        if (kind == RoadLoops.Kind)
        {
            // A classic road loop (task 10.3, decision 165).
            var (left, right) = (Part(f.Required("left"), path + "/left"), Part(f.Required("right"), path + "/right"));
            Takes(RoadLoops.Params);
            foreach (var when in combinations)
            {
                var (variant, error) = RoadLoops.Build(id, left, right, when);
                if (variant is null)
                    throw new PrefabFormatException("prefab.invalid-value", path, $"No variant for {Describe(when)}: {error}", id);
                yield return variant;
            }
            yield break;
        }
        if (kind != RoadWallrides.Kind)
        {
            // A road pipe loop (task 10.7d, decision 159).
            var toRoadPiece = Part(f.Required("toRoad"), path + "/toRoad");
            if (toRoadPiece.Connectors.Count != 1)
                throw new PrefabFormatException("prefab.invalid-value", path + "/toRoad", $"A road-to-platform piece has one road end; '{toRoadPiece.Id}' has {toRoadPiece.Connectors.Count}.", id);
            var loopParts = new RoadPipeLoopParts(Part(f.Required("pipe"), path + "/pipe"), Parts("walls"), Part(f.Required("top"), path + "/top"), toRoadPiece,
                f.Optional("road") is { } road ? Part(road, path + "/road") : null,
                f.Optional("landing") is { } landing ? Part(landing, path + "/landing") : null,
                f.Optional("platformPipe") is { } platformPipe ? Part(platformPipe, path + "/platformPipe") : null,
                f.OptionalText("platform"),
                f.Optional("ramp") is { } ramp ? Part(ramp, path + "/ramp") : null,
                f.Optional("signs") is not null ? Parts("signs") : []);
            Takes(kind == RoadPipeLoops.SwapKind ? RoadPipeLoops.SwapParams : RoadPipeLoops.GapParams);
            foreach (var when in combinations)
            {
                var (variant, error) = RoadPipeLoops.Build(id, kind, loopParts, when);
                if (variant is null)
                    throw new PrefabFormatException("prefab.invalid-value", path, $"No variant for {Describe(when)}: {error}", id);
                yield return variant;
            }
            yield break;
        }
        var toRoad = Part(f.Required("toRoad"), path + "/toRoad");
        var toRoadMirror = Part(f.Required("toRoadMirror"), path + "/toRoadMirror");
        foreach (var (r, rPath) in new[] { (toRoad, path + "/toRoad"), (toRoadMirror, path + "/toRoadMirror") })
            if (r.Connectors.Count != 1)
                throw new PrefabFormatException("prefab.invalid-value", rPath, $"A road-to-platform piece has one road end; '{r.Id}' has {r.Connectors.Count}.", id);
        var uturn = f.Optional("uturn") is { } u
            ? u.ValueKind is JsonValueKind.True or JsonValueKind.False ? u.GetBoolean() : throw WrongType(path + "/uturn", "true or false", u, id)
            : false;
        var parts = new RoadWallrideParts(Part(f.Required("pipe"), path + "/pipe"), Parts("walls"), Parts("corners"), toRoad, toRoadMirror, uturn);
        Takes(RoadWallrides.Params);
        foreach (var when in combinations)
        {
            var (variant, error) = RoadWallrides.Build(id, parts, when);
            if (variant is null)
                throw new PrefabFormatException("prefab.invalid-value", path, $"No variant for {Describe(when)}: {error}", id);
            yield return variant;
        }
    }

    /// <summary>An <c>approach</c> or <c>departure</c> rule (decisions 81, 82), or null when absent.</summary>
    private static PrefabApproach? ReadApproach(JsonElement? element, string aPath, string id, List<PrefabParam> parameters)
    {
        if (element is not { } approachElement)
            return null;
        {
            var af = new Reader(Fields(approachElement, aPath, ApproachFields, id), aPath, id);
            var cells = Int(af.Required("straightCells"), aPath + "/straightCells", id);
            if (cells < 1)
                throw new PrefabFormatException("prefab.invalid-value", aPath + "/straightCells", $"straightCells must be 1 or more, not {cells}.", id);
            var curveParam = af.OptionalText("curveParam");
            if (curveParam is not null
                && parameters.FirstOrDefault(p => p.Name == curveParam)?.Options.All(o => o.Text is "left" or "right") != true)
                throw new PrefabFormatException("prefab.invalid-value", aPath + "/curveParam",
                    $"curveParam must name a parameter whose options are \"left\" and/or \"right\".", id);
            return new PrefabApproach(cells, curveParam);
        }
    }

    private static PrefabParam ReadParam(JsonElement element, string path, string id)
    {
        var f = new Reader(Fields(element, path, ParamFields, id), path, id);
        var name = f.RequiredText("name");
        if (!IdPattern().IsMatch(name))
            throw new PrefabFormatException("prefab.invalid-value", path + "/name",
                "Parameter names use lowercase letters, digits and single '-' between them.", id);

        var options = new List<ParamValue>();
        foreach (var (o, oPath) in Array(f.Required("options"), path + "/options", id, allowEmpty: false))
        {
            var option = Value(o, oPath, id);
            if (options.Count > 0 && (option.Number is null) != (options[0].Number is null))
                throw new PrefabFormatException("prefab.invalid-value", oPath, "Options must be all integers or all strings.", id);
            if (options.Contains(option))
                throw new PrefabFormatException("prefab.duplicate-value", oPath, $"Option '{option}' is listed twice.", id);
            options.Add(option);
        }

        // How often the generator tries each option (task 10.7h, decision 161): one positive integer per option, default all 1.
        List<int>? weights = null;
        if (f.Optional("weights") is { } weightsElement)
        {
            weights = [];
            foreach (var (w, wPath) in Array(weightsElement, path + "/weights", id, allowEmpty: false))
            {
                var weight = Int(w, wPath, id);
                if (weight < 1)
                    throw new PrefabFormatException("prefab.invalid-value", wPath, "Option weights are positive integers.", id);
                weights.Add(weight);
            }
            if (weights.Count != options.Count)
                throw new PrefabFormatException("prefab.invalid-value", path + "/weights",
                    $"One weight per option: {options.Count} options, {weights.Count} weights.", id);
        }

        var @default = Value(f.Required("default"), path + "/default", id);
        if (!options.Contains(@default))
            throw new PrefabFormatException("prefab.invalid-value", path + "/default", $"The default '{@default}' is not one of the options.", id);
        return new PrefabParam(name, options, @default, weights);
    }

    private static PrefabVariant ReadVariant(JsonElement element, string path, string id, List<PrefabParam> parameters, BlockCatalog catalog)
    {
        var f = new Reader(Fields(element, path, VariantFields, id), path, id);

        var when = new SortedDictionary<string, ParamValue>(StringComparer.Ordinal);
        if (f.Optional("when") is { } whenElement)
        {
            if (parameters.Count == 0)
                throw new PrefabFormatException("prefab.unknown-field", path + "/when", "The prefab has no parameters, so its variant has no 'when'.", id);
            foreach (var (name, value) in Fields(whenElement, path + "/when", [.. parameters.Select(p => p.Name)], id))
            {
                var valuePath = path + "/when/" + name;
                var v = Value(value, valuePath, id);
                if (!parameters.Single(p => p.Name == name).Options.Contains(v))
                    throw new PrefabFormatException("prefab.invalid-value", valuePath, $"'{v}' is not an option of '{name}'.", id);
                when[name] = v;
            }
        }
        if (parameters.FirstOrDefault(p => !when.ContainsKey(p.Name)) is { } missing)
            throw new PrefabFormatException("prefab.missing-field", path + "/when/" + missing.Name, $"The variant doesn't say which '{missing.Name}' it is for.", id);

        var blocks = new List<PrefabBlock>();
        var cells = new List<GridCell>();
        foreach (var (b, bPath) in Array(f.Required("blocks"), path + "/blocks", id, allowEmpty: false))
        {
            var bf = new Reader(Fields(b, bPath, BlockFields, id), bPath, id);
            var blockId = bf.RequiredText("block");
            var block = catalog.Find(blockId)
                ?? throw new PrefabFormatException("prefab.unknown-block", bPath + "/block", $"Block '{blockId}' is not in the {catalog.Environment} catalog.", id);
            if (block.Role != BlockRole.Normal)
                throw new PrefabFormatException("prefab.invalid-value", bPath + "/block",
                    $"'{blockId}' is a {block.Role.ToString().ToLowerInvariant()} block; start, finish and checkpoints stay single pieces.", id);
            var placed = new PrefabBlock(block, bf.RequiredInt("x"), bf.RequiredInt("y"), bf.RequiredInt("z"), bf.Direction("direction"));
            foreach (var cell in placed.Cells)
            {
                var other = cells.IndexOf(cell);
                if (other >= 0)
                    throw new PrefabFormatException("prefab.overlap", bPath,
                        $"Block {blocks.Count} covers cell ({cell.X}, {cell.Y}, {cell.Z}), which another block of the variant already covers.", id);
                cells.Add(cell);
            }
            blocks.Add(placed);
        }
        if (blocks.Count < 2)
            throw new PrefabFormatException("prefab.invalid-value", path + "/blocks", "A prefab has at least 2 blocks; a single block is used as a block (decision 61).", id);
        if (cells.Min(c => c.X) != 0 || cells.Min(c => c.Z) != 0 || cells.Min(c => c.Y) < 0)
            throw new PrefabFormatException("prefab.not-normalised", path + "/blocks",
                $"The smallest x and z of all cells must be 0 and no cell below y = 0; they are x {cells.Min(c => c.X)}, y {cells.Min(c => c.Y)}, z {cells.Min(c => c.Z)}.", id);

        // The prefab can face a direction only if every block inside then faces one it allows.
        var directions = System.Enum.GetValues<Direction>()
            .Where(d => blocks.All(b => b.Block.Directions.Contains(Placement.Turn(b.Direction, (int)d))))
            .ToList();
        if (directions.Count == 0)
            throw new PrefabFormatException("prefab.invalid-value", path + "/blocks", "The blocks' allowed directions leave no way to place the prefab.", id);

        var connectors = new List<CatalogConnector>();
        var connectorBlocks = new List<int>();
        var connectorsElement = f.Required("connectors");
        foreach (var (c, cPath) in Array(connectorsElement, path + "/connectors", id, allowEmpty: false))
        {
            var cf = new Reader(Fields(c, cPath, ConnectorFields, id), cPath, id);
            var index = cf.RequiredInt("block");
            var expected = connectors.Count == 0 ? 0 : blocks.Count - 1;
            if (index != expected)
                throw new PrefabFormatException("prefab.invalid-value", cPath + "/block",
                    connectors.Count == 0 ? "The entry (first road end) must be on the first block (0)." : $"The exit (second road end) must be on the last block ({blocks.Count - 1}).", id);
            var cell = new GridCell(cf.RequiredInt("x"), cf.RequiredInt("y"), cf.RequiredInt("z"));
            if (!blocks[index].Cells.Contains(cell))
                throw new PrefabFormatException("prefab.invalid-value", cPath,
                    $"The road end is on cell ({cell.X}, {cell.Y}, {cell.Z}), which block {index} doesn't cover.", id);
            var type = cf.RequiredText("type");
            if (!catalog.ConnectorTypes.Contains(type))
                throw new PrefabFormatException("prefab.invalid-value", cPath + "/type",
                    $"Unknown connector type '{type}'. Listed in the catalog: {string.Join(", ", catalog.ConnectorTypes)}.", id);
            var connector = new CatalogConnector(cell, cf.Direction("side"), type, cf.Enum<ConnectorFlow>("flow"),
                cf.Optional("incline") is null ? Incline.Flat : cf.Enum<Incline>("incline"));
            CheckAgainstBlock(connector, blocks[index], cPath, id);
            connectors.Add(connector);
            connectorBlocks.Add(index);
        }
        if (connectors.Count != 2)
            throw new PrefabFormatException("prefab.invalid-value", path + "/connectors", $"A prefab has exactly 2 road ends (entry, exit), not {connectors.Count}.", id);
        if (connectors[0].Flow == ConnectorFlow.Out || connectors[1].Flow == ConnectorFlow.In)
            throw new PrefabFormatException("prefab.invalid-value", path + "/connectors",
                "The first road end is the entry (flow 'in' or 'both'), the second the exit ('out' or 'both').", id);

        return new PrefabVariant
        {
            When = when,
            Blocks = blocks,
            ConnectorBlocks = connectorBlocks,
            Shape = new CatalogBlock
            {
                Id = id,
                GameName = id,
                Role = BlockRole.Normal,
                Directions = directions,
                Cells = cells,
                Connectors = connectors,
                Sources = [],
            },
        };
    }

    /// <summary>A road end on a spot where the block itself has one must agree with it.</summary>
    private static void CheckAgainstBlock(CatalogConnector connector, PrefabBlock block, string path, string id)
    {
        var own = Placement.Place(block.Block, block.X, block.Y, block.Z, block.Direction).Connectors
            .FirstOrDefault(c => c.Cell == connector.Cell && c.Side == connector.Side);
        if (own is null)
            return; // e.g. a stunt block without road ends: the prefab is the only source
        var flowFits = connector.Flow switch
        {
            ConnectorFlow.In => own.CanEnter,
            ConnectorFlow.Out => own.CanExit,
            _ => own.Flow == ConnectorFlow.Both,
        };
        if (own.Type != connector.Type || own.Incline != connector.Incline || !flowFits)
            throw new PrefabFormatException("prefab.invalid-value", path,
                $"The road end doesn't agree with block '{block.Block.Id}' there (type {own.Type}, flow {Name(own.Flow)}, incline {Name(own.Incline)}).", id);
    }

    private static string Describe(IReadOnlyDictionary<string, ParamValue> when) =>
        when.Count == 0 ? "no parameters" : string.Join(", ", when.Select(w => $"{w.Key} = {w.Value}"));

    private static string Name<T>(T value) where T : struct, System.Enum => value.ToString().ToLowerInvariant();

    // ---------------------------------------------------------------- helpers

    /// <summary>Typed access to one object's fields, with error paths and the prefab id for messages.</summary>
    private readonly record struct Reader(Dictionary<string, JsonElement> Fields, string Path, string? PrefabId)
    {
        public JsonElement? Optional(string name) => Fields.TryGetValue(name, out var value) ? value : null;

        public JsonElement Required(string name) =>
            Fields.TryGetValue(name, out var value)
                ? value
                : throw new PrefabFormatException("prefab.missing-field", Path + "/" + name, $"Missing required field '{name}'.", PrefabId);

        public int RequiredInt(string name) => Int(Required(name), Path + "/" + name, PrefabId);

        public int? OptionalInt(string name) => Optional(name) is { } value ? Int(value, Path + "/" + name, PrefabId) : null;

        public string RequiredText(string name) => NonEmpty(Text(Required(name), Path + "/" + name, PrefabId), Path + "/" + name, PrefabId);

        public string? OptionalText(string name) =>
            Optional(name) is { } value ? NonEmpty(Text(value, Path + "/" + name, PrefabId), Path + "/" + name, PrefabId) : null;

        public Direction Direction(string name)
        {
            var text = RequiredText(name);
            return System.Enum.GetNames<Direction>().Contains(text, StringComparer.Ordinal)
                ? System.Enum.Parse<Direction>(text)
                : throw new PrefabFormatException("prefab.invalid-value", Path + "/" + name,
                    $"Unknown direction '{text}'. Allowed: {string.Join(", ", System.Enum.GetNames<Direction>())}.", PrefabId);
        }

        /// <summary>An enum written in lowercase in the file, e.g. "both" for <see cref="ConnectorFlow.Both"/>.</summary>
        public T Enum<T>(string name) where T : struct, System.Enum
        {
            var text = RequiredText(name);
            foreach (var value in System.Enum.GetValues<T>())
                if (value.ToString().ToLowerInvariant() == text)
                    return value;
            var allowed = System.Enum.GetNames<T>().Select(n => n.ToLowerInvariant());
            throw new PrefabFormatException("prefab.invalid-value", Path + "/" + name,
                $"Unknown value '{text}'. Allowed: {string.Join(", ", allowed)}.", PrefabId);
        }
    }

    private static IEnumerable<(JsonElement Element, string Path)> Array(JsonElement element, string path, string? prefabId, bool allowEmpty)
    {
        if (element.ValueKind != JsonValueKind.Array)
            throw WrongType(path, "an array", element, prefabId);
        if (!allowEmpty && element.GetArrayLength() == 0)
            throw new PrefabFormatException("prefab.invalid-value", path, "Must not be empty.", prefabId);
        return element.EnumerateArray().Select((e, i) => (e, $"{path}/{i}")).ToList();
    }

    /// <summary>The object's fields by name; unknown and duplicate fields are errors.</summary>
    private static Dictionary<string, JsonElement> Fields(JsonElement element, string path, string[] allowed, string? prefabId)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw WrongType(path, "an object", element, prefabId);
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + property.Name.Replace("~", "~0").Replace("/", "~1");
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new PrefabFormatException("prefab.unknown-field", fieldPath,
                    $"Unknown field '{property.Name}'. Allowed: {string.Join(", ", allowed)}.", prefabId);
            if (!fields.TryAdd(property.Name, property.Value))
                throw new PrefabFormatException("prefab.duplicate-field", fieldPath, $"Field '{property.Name}' appears more than once.", prefabId);
        }
        return fields;
    }

    /// <summary>A parameter value: a string or an integer.</summary>
    private static ParamValue Value(JsonElement element, string path, string? prefabId) => element.ValueKind switch
    {
        JsonValueKind.String => NonEmpty(element.GetString()!, path, prefabId),
        JsonValueKind.Number => Int(element, path, prefabId),
        _ => throw WrongType(path, "a string or an integer", element, prefabId),
    };

    private static string NonEmpty(string text, string path, string? prefabId) =>
        text.Length > 0 ? text : throw new PrefabFormatException("prefab.invalid-value", path, "Must not be empty.", prefabId);

    private static string Text(JsonElement value, string path, string? prefabId) =>
        value.ValueKind == JsonValueKind.String ? value.GetString()! : throw WrongType(path, "a string", value, prefabId);

    private static int Int(JsonElement value, string path, string? prefabId)
    {
        if (value.ValueKind != JsonValueKind.Number)
            throw WrongType(path, "an integer", value, prefabId);
        var raw = value.GetRawText();
        if (raw.Contains('.') || raw.Contains('e') || raw.Contains('E') || !value.TryGetInt32(out var number))
            throw new PrefabFormatException("prefab.wrong-type", path, $"Expected an integer, got {raw}.", prefabId);
        return number;
    }

    private static PrefabFormatException WrongType(string path, string expected, JsonElement actual, string? prefabId) =>
        new("prefab.wrong-type", path, $"Expected {expected}, got {actual.ValueKind.ToString().ToLowerInvariant()}.", prefabId);
}
