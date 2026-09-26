using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Catalog;

/// <summary>
/// The block catalog of one environment (docs/catalog-format.md): the game blocks the tool
/// may use, with their cells and connectors in the block's own North-facing grid.
/// </summary>
public sealed record BlockCatalog
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public required string Environment { get; init; }
    public required CatalogGrid Grid { get; init; }
    public required IReadOnlyList<string> ConnectorTypes { get; init; }

    /// <summary>
    /// Connector types that join each other instead of themselves (decision 84): the game's
    /// banked road ends come as a Left and a Right clip, and a Left end always meets a Right one.
    /// </summary>
    public IReadOnlyList<(string A, string B)> ConnectorPairs { get; init; } = [];
    public required IReadOnlyList<CatalogBlock> Blocks { get; init; }

    /// <summary>The block with this id, or null.</summary>
    public CatalogBlock? Find(string id) => Blocks.FirstOrDefault(b => b.Id == id);

    /// <summary>
    /// Whether a road end of type <paramref name="a"/> fits one of type <paramref name="b"/>:
    /// the two types of a pair fit each other; any other type fits only itself.
    /// </summary>
    public bool Fits(string a, string b)
    {
        foreach (var (x, y) in ConnectorPairs)
            if (a == x || a == y)
                return (a == x && b == y) || (a == y && b == x);
        return a == b;
    }
}

/// <summary>Map size in cells and the <c>y</c> of blocks standing on the ground.</summary>
public sealed record CatalogGrid(int SizeX, int SizeY, int SizeZ, int GroundY);

public sealed record CatalogBlock
{
    public required string Id { get; init; }
    public required string GameName { get; init; }
    public required BlockRole Role { get; init; }
    public int Variant { get; init; }
    public required IReadOnlyList<Direction> Directions { get; init; }
    public BlockPlacement Placement { get; init; } = BlockPlacement.Any;

    /// <summary>Index into <see cref="Connectors"/> of the connector meant as the entry, if the block has an intended orientation.</summary>
    public int? IntendedEntry { get; init; }

    public required IReadOnlyList<GridCell> Cells { get; init; }
    public required IReadOnlyList<CatalogConnector> Connectors { get; init; }
    public int? Cost { get; init; }

    /// <summary>How often the random generator picks this block, relative to the others (0 = never; decision 85).</summary>
    public int Weight { get; init; } = 1;

    public string? Description { get; init; }
    public required IReadOnlyList<CatalogSource> Sources { get; init; }

    /// <summary>Names of fields whose values are inferred, not confirmed (information only, decision 46).</summary>
    public IReadOnlyList<string> Unconfirmed { get; init; } = [];
}

/// <summary>A grid position in cells.</summary>
public readonly record struct GridCell(int X, int Y, int Z);

/// <summary>
/// Where a car can drive in or out: a cell, the side of it the road passes, the connector
/// type, the allowed direction and how the road is tilted there (seen driving out).
/// </summary>
public sealed record CatalogConnector(GridCell Cell, Direction Side, string Type, ConnectorFlow Flow, Incline Incline = Incline.Flat);

public sealed record CatalogSource(string Type, string Ref, string? Note);

public enum BlockRole
{
    Start,
    Finish,
    Checkpoint,
    Normal,
}

public enum BlockPlacement
{
    Any,
    Ground,
    Air,
}

public enum ConnectorFlow
{
    In,
    Out,
    Both,
}

/// <summary>Road tilt at a connector, seen when driving out through it (decision 52).</summary>
public enum Incline
{
    Flat,
    Up,
    Down,
}
