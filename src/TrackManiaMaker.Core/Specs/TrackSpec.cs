namespace TrackManiaMaker.Core.Specs;

/// <summary>
/// A track spec: the central description of one track (docs/spec-format.md). Pieces are
/// in driving order, start first, each with its grid position and rotation.
/// </summary>
public sealed record TrackSpec
{
    /// <summary>The only format version this code reads and writes.</summary>
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public string? Name { get; init; }
    public required string Environment { get; init; }
    public string? TrackType { get; init; }
    public SpecGenerator? Generator { get; init; }
    public required IReadOnlyList<SpecPiece> Pieces { get; init; }

    /// <summary>The track type's id: the spec's own, or the one it was generated with, as asked for ("race", or "race/banked" for a subtype); null = none.</summary>
    public string? StyleId => TrackType ?? Option("type");

    /// <summary><see cref="StyleId"/>, also with the subtype the seed picked.</summary>
    public string? FullStyleId => TrackType is null && Option("subtype") is { } subtype ? $"{StyleId}/{subtype}" : StyleId;

    private string? Option(string name) => Generator?.Options?.TryGetValue(name, out var option) == true ? option.Text : null;
}

/// <summary>Who made a spec and the inputs to make it again (same inputs = same spec).</summary>
public sealed record SpecGenerator
{
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required int Seed { get; init; }
    public IReadOnlyDictionary<string, ParamValue>? Options { get; init; }
}

/// <summary>
/// One piece of a track: a single catalog block, a prefab or an area (exactly one of
/// <see cref="Block"/>/<see cref="Prefab"/>/<see cref="Area"/> is set), placed on the grid as
/// the game stores it. An area (decision 94) also has a <see cref="Width"/> and a <see cref="Path"/>.
/// </summary>
public sealed record SpecPiece
{
    public string? Block { get; init; }
    public string? Prefab { get; init; }

    /// <summary>Catalog area kind (e.g. the platform floor): a wide surface laid along <see cref="Path"/>.</summary>
    public string? Area { get; init; }

    /// <summary>An area's width in cells across the driving line.</summary>
    public int? Width { get; init; }

    /// <summary>
    /// Cells an area's band is moved to the left of its line (negative = right); null = 0, the
    /// band centred as the layout rule puts it.
    /// </summary>
    public int? Shift { get; init; }

    /// <summary>An area's driving line, from its entry: straight runs and quarter turns.</summary>
    public IReadOnlyList<AreaStep>? Path { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Z { get; init; }
    public required Direction Direction { get; init; }
    public IReadOnlyDictionary<string, ParamValue>? Params { get; init; }
}

/// <summary>
/// One step of an area's driving line: <see cref="AreaTurn.Straight"/> = <see cref="Cells"/>
/// cells straight on; <see cref="AreaTurn.Left"/>/<see cref="AreaTurn.Right"/> = a quarter turn
/// the size of a GT curve of <see cref="Cells"/> × <see cref="Cells"/> (radius Cells − ½ cells).
/// A straight step may name a <see cref="Floor"/>: a strip of that catalog block across the
/// whole width instead of the area's own floor, e.g. a turbo (task 8.6, decision 97), or only
/// <see cref="Across"/> cells of it, the line's own and those next to it (task 8.18, decision 122), or a
/// <see cref="Slope"/>: its rows climb or fall across the whole width, from flat to flat
/// (slope start, slope straights, slope end; task 8.8, decision 101), or a
/// <see cref="Checkpoint"/>: that catalog block replaces the floor on the one cell of the step's
/// first row the line passes (task 8.7, decision 104).
/// A turn may have a <see cref="Bank"/> (task 8.9, decision 110): that many slope rows on the
/// outside of its end, rising outwards, across the whole area there, topped by a wall; the line
/// crosses them as it turns (a banked turn). A banked turn may name a banked turbo as its
/// <see cref="Floor"/> or a banked <see cref="Checkpoint"/> (task 8.15): that block replaces the
/// slope straight the line runs along at the turn's end; a banked turbo may cover <see cref="Along"/>
/// cells along that row and <see cref="Across"/> rows across the bank (task 8.24, decision 123; both 1 by default). A banked turn
/// that isn't the first half of a hairpin is a banked curve (issue #83, decision 231): with <see cref="RunOut"/> the line comes back
/// down off the bank over that many cells after the turn, onto the floor beside the bank's foot; with <see cref="RunIn"/> the bank
/// lies where the turn starts instead and the line first moves up onto it over that many cells. A straight step may lay its <see cref="Slope"/>
/// sideways, on one <see cref="Side"/> (decision 110): <see cref="Rows"/> slope rows beside the
/// band that the line crosses sideways to a band as wide on their far side, higher or lower.
/// A turn may be <see cref="Wall"/>ed (task 10.5, decisions 142 and 144): its outside is lined with the
/// area's quarter pipes carrying a wall of that many levels (stacked from the area's walls), the
/// curved corner wall stacked as high at the corner; the pipes run on <see cref="RunIn"/> cells beside
/// the straight before the turn and <see cref="RunOut"/> cells beside the one after it (both 0 by
/// default). The floor is a lane along each row of pipes, the two lanes parted by an empty diagonal at
/// the corner and nothing inside it: the car must ride the wall round the corner (a wallride).
/// A walled turn may be a <see cref="UTurn"/> (task 10.5d): a smooth 180° wallride, two corner walls side by
/// side at its far end with no wall between them; <see cref="Cells"/> is then the corner walls' size (3),
/// and the line comes back on a lane right beside the one it came in on.
/// A walled corner's curved wall has a <see cref="Radius"/> (task 10.5f, decision 153): 3 (the default) or 2, the
/// size of the area's corner parts it is stacked from; a smooth 180° is radius 3.
/// A flat straight step may have a <see cref="Pipe"/> (task 10.6, decision 155): the area's quarter pipes in a row
/// beside the band on that side, one per cell of the step, in place of the border, with a <see cref="Wall"/> of that
/// many levels on them (none by default). The line stays on the band: the car may brush the pipes (the user's maps).
/// A plain straight step of 2 may be a pipe <see cref="Loop"/>: a lane-swap loop to the left or right (task 10.7a) or a gap
/// loop in the same lane (task 10.7b), the car coming out <see cref="Climb"/> levels higher (or lower). A gap loop driven up
/// may show an <see cref="Arrow"/> (task L2, decision 190): the area's sign with the up arrow at the foot of its front column's wall.
/// A turn of size 1 on a 1-wide band may be a <see cref="Turnaround"/> (task 10.10): a row of that many quarter pipes with
/// loop ends beside the straight before it, a 2-wide catch of the same columns across the lanes' end facing back, and the
/// line coming back on the lane right beside the one it came in on (the turn's side). Its <see cref="Catch"/> is 2 wide (the
/// default) or 1 wide (the row then stands beside the lane back, the catch across that lane only), and it may lay a
/// <see cref="Checkpoint"/> in the lane back where the user's maps put it. With a <see cref="Ramp"/> (issue #25, decision 208) the
/// car comes down onto a small ramp there: in the checkpoint's cell, or in front of a ring checkpoint it hops through.
/// </summary>
public sealed record AreaStep(AreaTurn Turn, int Cells, string? Floor = null, AreaSlopeWay? Slope = null, string? Checkpoint = null,
    int? Bank = null, AreaSide? Side = null, int? Rows = null, int? Across = null, int? Along = null,
    int? Wall = null, int? RunIn = null, int? RunOut = null, bool? UTurn = null, int? Radius = null, AreaSide? Pipe = null,
    AreaLoop? Loop = null, int? Climb = null, int? Turnaround = null, int? Catch = null, bool? Arrow = null, bool? Ramp = null);

/// <summary>
/// A pipe loop on an area's straight: a lane-swap loop to the lane on the left or right (task 10.7a, decision 156), or a gap
/// loop (task 10.7b, decision 157), which comes out in the same lane through a gap in its front column.
/// </summary>
public enum AreaLoop
{
    Left,
    Right,
    Gap,
}

/// <summary>Which side of the driving line a sideways slope or a row of quarter pipes lies on.</summary>
public enum AreaSide
{
    Left,
    Right,
}

public enum AreaSlopeWay
{
    Up,
    Down,
}

public enum AreaTurn
{
    Straight,
    Left,
    Right,
}

/// <summary>Block rotation as the game names it. North = +Z, East = −X (decisions 33, 38).</summary>
public enum Direction
{
    North,
    East,
    South,
    West,
}

/// <summary>A parameter or generator-option value: a string or an integer (never a decimal).</summary>
public readonly record struct ParamValue
{
    private ParamValue(string? text, int? number) => (Text, Number) = (text, number);

    /// <summary>Set when the value is a string.</summary>
    public string? Text { get; }

    /// <summary>Set when the value is an integer.</summary>
    public int? Number { get; }

    public static implicit operator ParamValue(string text) => new(text ?? throw new ArgumentNullException(nameof(text)), null);
    public static implicit operator ParamValue(int number) => new(null, number);

    public override string ToString() => Text ?? Number!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
