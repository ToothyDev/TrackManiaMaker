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
/// One piece of a track: a single catalog block or a prefab (exactly one of
/// <see cref="Block"/>/<see cref="Prefab"/> is set), placed on the grid as the game stores it.
/// </summary>
public sealed record SpecPiece
{
    public string? Block { get; init; }
    public string? Prefab { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Z { get; init; }
    public required Direction Direction { get; init; }
    public IReadOnlyDictionary<string, ParamValue>? Params { get; init; }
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
