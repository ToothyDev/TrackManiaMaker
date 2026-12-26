using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// The prefabs of one environment (docs/prefab-format.md): multi-block arrangements that road
/// ends can't guarantee (loops, stunt blocks; decision 61), read from a map built in the game.
/// </summary>
public sealed record PrefabLibrary
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public required string Environment { get; init; }
    public required IReadOnlyList<Prefab> Prefabs { get; init; }

    /// <summary>The prefab with this id, or null.</summary>
    public Prefab? Find(string id) => Prefabs.FirstOrDefault(p => p.Id == id);

    /// <summary>A library with no prefabs, for tracks made of blocks only.</summary>
    public static PrefabLibrary Empty(string environment) => new() { Environment = environment, Prefabs = [] };
}

public sealed record Prefab
{
    public required string Id { get; init; }
    public string? Description { get; init; }

    /// <summary>How often the random generator picks this prefab, relative to catalog blocks (0 = never; decision 85).</summary>
    public int Weight { get; init; } = 1;

    public required IReadOnlyList<PrefabParam> Params { get; init; }
    public required IReadOnlyList<PrefabVariant> Variants { get; init; }
    public required IReadOnlyList<CatalogSource> Sources { get; init; }
    public IReadOnlyList<string> Unconfirmed { get; init; } = [];

    /// <summary>How the car must arrive (decision 81); null = any way.</summary>
    public PrefabApproach? Approach { get; init; }

    /// <summary>How the road must go on after the exit (decision 82); null = any way.</summary>
    public PrefabApproach? Departure { get; init; }

    /// <summary>Whether any parameter weighs its options (else the generator tries every variant alike).</summary>
    public bool WeighsOptions => Params.Any(p => p.Weights is not null);

    /// <summary>How often the generator tries <paramref name="variant"/>: the product of its options' weights (decision 161).</summary>
    public int VariantWeight(PrefabVariant variant) => Params.Aggregate(1, (w, p) => w * p.Weight(variant.When[p.Name]));

    /// <summary>
    /// The variant a spec piece's <paramref name="values"/> pick (missing parameters use their
    /// default), or an error message naming the offending parameter.
    /// </summary>
    public (PrefabVariant? Variant, string? Error, string? Param) Resolve(IReadOnlyDictionary<string, ParamValue>? values)
    {
        foreach (var name in (values?.Keys ?? []).Order(StringComparer.Ordinal))
        {
            var param = Params.FirstOrDefault(p => p.Name == name);
            if (param is null)
                return (null, Params.Count == 0
                    ? $"Prefab '{Id}' has no parameters."
                    : $"Prefab '{Id}' has no parameter '{name}'. Parameters: {string.Join(", ", Params.Select(p => p.Name))}.", name);
            if (!param.Options.Contains(values![name]))
                return (null, $"'{values[name]}' is not an option of '{name}'. Options: {string.Join(", ", param.Options)}.", name);
        }

        var chosen = Params.ToDictionary(p => p.Name, p => values is not null && values.TryGetValue(p.Name, out var v) ? v : p.Default);
        return (Variants.Single(v => v.Matches(chosen)), null, null);
    }
}

/// <summary>
/// How the car must arrive at a prefab (or leave it): after (before) at least
/// <see cref="StraightCells"/> cells of straight road, or straight out of (into) a curve that
/// turns the way parameter <see cref="CurveParam"/> says ("left"/"right"). With
/// <see cref="TightCornersOnly"/> only a tight corner needs those cells (decision 235).
/// </summary>
public sealed record PrefabApproach(int StraightCells, string? CurveParam, bool TightCornersOnly = false);

/// <summary>
/// A <see cref="PrefabApproach"/> for one variant: <paramref name="CurveTurn"/> is the way a curve may turn
/// ("left"/"right"; null = no curve is enough).
/// </summary>
public readonly record struct ApproachRule(int StraightCells, string? CurveTurn, bool TightCornersOnly = false);

/// <summary>
/// A parameter: its allowed values (all integers or all strings) and the default; <see cref="Weights"/> (task 10.7h, decision
/// 161), one per option: how often the generator tries each (null: all alike).
/// </summary>
public sealed record PrefabParam(string Name, IReadOnlyList<ParamValue> Options, ParamValue Default, IReadOnlyList<int>? Weights = null)
{
    /// <summary>The weight of <paramref name="option"/> (1 without weights).</summary>
    public int Weight(ParamValue option) => Weights is null ? 1 : Weights[Options.ToList().IndexOf(option)];
}

/// <summary>
/// One arrangement of a prefab. <see cref="Shape"/> is how it looks from outside: a block with
/// all its cells and its 2 road ends (entry, exit), placed and connected like any catalog
/// block. <see cref="Blocks"/> are the blocks inside, in driving order.
/// </summary>
public sealed record PrefabVariant
{
    public required IReadOnlyDictionary<string, ParamValue> When { get; init; }
    public required IReadOnlyList<PrefabBlock> Blocks { get; init; }

    /// <summary>Index in <see cref="Blocks"/> of the block each road end of <see cref="Shape"/> is on.</summary>
    public required IReadOnlyList<int> ConnectorBlocks { get; init; }

    public required CatalogBlock Shape { get; init; }

    /// <summary>
    /// The driving line through an area piece (decision 94), in cells from the grid origin
    /// (x, z), entry to exit; null for prefabs, whose line follows their road ends.
    /// </summary>
    public IReadOnlyList<(double X, double Z)>? Line { get; init; }

    /// <summary>
    /// Blocks along an area's line whose effect the car gets (a turbo strip, decision 97): the
    /// index in <see cref="Line"/> of the point where the line reaches the block, and its id.
    /// </summary>
    public IReadOnlyList<(int Point, string Block)>? LineEffects { get; init; }

    /// <summary>
    /// Where an area's line climbs or falls (a slope, decision 101): the index in <see cref="Line"/>
    /// of a point at a row boundary, the road's level there (levels above the entry) and which way
    /// it slopes driving on; between two such points the height follows a smooth curve. Null = flat.
    /// </summary>
    public IReadOnlyList<(int Point, int Level, Incline Incline)>? LineKnots { get; init; }

    /// <summary>
    /// The road under each point of an area's <see cref="Line"/> when it crosses slopes at an angle
    /// (banks and sideways slopes, task 8.9, decision 110; then <see cref="LineKnots"/> is null):
    /// one entry per line point. Null = the knots (or flat) describe the heights.
    /// </summary>
    public IReadOnlyList<LineRow>? LineRows { get; init; }

    /// <summary>
    /// Checkpoints along an area's line (decision 104): the indices in <see cref="Line"/> of the
    /// points where the line enters and leaves the checkpoint's cell, and its block id. The car
    /// passes the gate between them, like a checkpoint piece. Null = none.
    /// </summary>
    public IReadOnlyList<(int From, int To, string Block)>? LineGates { get; init; }

    /// <summary>
    /// Walled turns along an area's line (a wallride, task 10.5, decision 142): the indices in
    /// <see cref="Line"/> of the points where the turn starts and ends, and a block. The car
    /// rides the wall round the corner there instead of turning on the floor; the block is the area's
    /// quarter pipe, whose physics says how (its measured entry speed and speed kept). Null = none.
    /// </summary>
    public IReadOnlyList<(int From, int To, string Block)>? LineWalls { get; init; }

    /// <summary>
    /// Where the car comes over from its lane to a walled turn's wall and goes back (task 10.5d, decision 149): the
    /// indices in <see cref="Line"/> of the points where it leaves its lane and where it is back in it. It drifts
    /// across at full speed there (the user's replays), so the grip limit doesn't hold it. Null = none.
    /// </summary>
    public IReadOnlyList<(int From, int To)>? LineRides { get; init; }

    /// <summary>
    /// The prefab's approach rule for this variant (null = any way).
    /// </summary>
    public ApproachRule? Approach { get; init; }

    /// <summary>The same for the road after the exit (decision 82).</summary>
    public ApproachRule? Departure { get; init; }

    /// <summary>
    /// The variant as placed by a spec piece: its <see cref="Line"/>, in the prefab's own grid, moved to
    /// the world (a layout's line, a road wallride's, task 10.5c); unchanged when it has none.
    /// </summary>
    public PrefabVariant Placed(SpecPiece piece) => Line is null ? this
        : this with { Line = [.. Line.Select(Placement.TransformPoint(Shape.Cells, piece.X, piece.Z, piece.Direction))] };

    public bool Matches(IReadOnlyDictionary<string, ParamValue> values) =>
        When.Count == values.Count && When.All(w => values.TryGetValue(w.Key, out var v) && v == w.Value);
}

/// <summary>
/// A catalog block inside a prefab, at its stored position in the prefab's North-facing grid; <see cref="Skin"/>: the picture it
/// shows, one of its catalog <see cref="CatalogBlock.Skins"/> (task 10.7f), or none.
/// </summary>
public sealed record PrefabBlock(CatalogBlock Block, int X, int Y, int Z, Direction Direction, string? Skin = null)
{
    /// <summary>Its cells in the prefab's grid.</summary>
    public IReadOnlyList<GridCell> Cells => Placement.Place(Block, X, Y, Z, Direction).Cells;
}

/// <summary>
/// The road under one point of an area's line (task 8.9, decision 110): a slope row crossed at
/// any angle, from its edge 0 (<see cref="Level0"/>, levels above the area's entry, and the slope
/// there: <see cref="Grade0"/> = +1 rising towards edge 1, −1 falling, 0 flat) to its edge 1;
/// <see cref="T"/> = where the point lies between them (0–1) and <see cref="Rate"/> = how fast T
/// grows per cell driven along the line (1 straight across towards edge 1, 0 along the row).
/// Heights across a row follow the same smooth curve as a slope block driven straight
/// (decision 101). Flat floor: both levels equal, both grades 0.
/// </summary>
public readonly record struct LineRow(int Level0, int Grade0, int Level1, int Grade1, double T, double Rate)
{
    /// <summary>Flat floor at <paramref name="level"/>.</summary>
    public static LineRow Flat(int level) => new(level, 0, level, 0, 0, 0);
}

