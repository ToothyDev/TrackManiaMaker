using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Geometry;

/// <summary>A catalog connector at its place in the world grid; <see cref="Index"/> is its index in the catalog entry.</summary>
public sealed record WorldConnector(int Index, GridCell Cell, Direction Side, string Type, ConnectorFlow Flow, Incline Incline)
{
    public bool CanEnter => Flow is ConnectorFlow.In or ConnectorFlow.Both;
    public bool CanExit => Flow is ConnectorFlow.Out or ConnectorFlow.Both;

    /// <summary>The cell a car driving out through this connector arrives in.</summary>
    public GridCell Target => Placement.Neighbour(Cell, Side);
}

/// <summary>A block placed in the world: the cells it covers and its connectors.</summary>
public sealed record PlacedBlock(IReadOnlyList<GridCell> Cells, IReadOnlyList<WorldConnector> Connectors);

/// <summary>
/// Grid geometry (docs/catalog-format.md, "Rotation"): North = +Z, East = −X; a block placed
/// East/South/West is its North version turned right 1/2/3 times, shifted so its smallest
/// x and z are the stored coordinate (decisions 33, 38, 49).
/// </summary>
public static class Placement
{
    public static PlacedBlock Place(CatalogBlock block, int x, int y, int z, Direction direction)
    {
        var turns = (int)direction;
        var toWorld = Transform(block.Cells, x, y, z, direction);
        var cells = block.Cells.Select(toWorld).ToList();
        var connectors = block.Connectors
            .Select((c, i) => new WorldConnector(i, toWorld(c.Cell), Turn(c.Side, turns), c.Type, c.Flow, c.Incline))
            .ToList();
        return new PlacedBlock(cells, connectors);
    }

    /// <summary>
    /// Local → world position for a shape with these local cells stored at (x, y, z) facing
    /// <paramref name="direction"/>: turn, shift the smallest x/z to 0, add the stored position.
    /// </summary>
    public static Func<GridCell, GridCell> Transform(IReadOnlyList<GridCell> cells, int x, int y, int z, Direction direction)
    {
        var turns = (int)direction;
        var turned = cells.Select(c => TurnRight(c, turns)).ToList();
        var minX = turned.Min(c => c.X);
        var minZ = turned.Min(c => c.Z);
        return local =>
        {
            var t = TurnRight(local, turns);
            return new GridCell(x + t.X - minX, y + t.Y, z + t.Z - minZ);
        };
    }

    /// <summary>
    /// The same move as <see cref="Transform"/> for a point inside the grid (x, z in cells, not
    /// rounded): a cell's middle goes to the middle of the cell <see cref="Transform"/> gives.
    /// </summary>
    public static Func<(double X, double Z), (double X, double Z)> TransformPoint(IReadOnlyList<GridCell> cells, int x, int z, Direction direction)
    {
        var turns = (int)direction;
        var turned = cells.Select(c => TurnRight(c, turns)).ToList();
        var minX = turned.Min(c => c.X);
        var minZ = turned.Min(c => c.Z);
        return p =>
        {
            var (px, pz) = p;
            for (var i = 0; i < turns; i++)
                (px, pz) = (1 - pz, px);
            return (x + px - minX, z + pz - minZ);
        };
    }

    public static PlacedBlock Place(CatalogBlock block, SpecPiece piece) => Place(block, piece.X, piece.Y, piece.Z, piece.Direction);

    /// <summary>(x, z) turned right once is (−z, x): North (+Z) becomes East (−X).</summary>
    private static GridCell TurnRight(GridCell c, int turns)
    {
        var (x, z) = (c.X, c.Z);
        for (var i = 0; i < turns; i++)
            (x, z) = (-z, x);
        return new GridCell(x, c.Y, z);
    }

    public static Direction Turn(Direction d, int rightTurns) => (Direction)(((int)d + rightTurns) % 4);

    public static Direction Opposite(Direction d) => Turn(d, 2);

    public static GridCell Neighbour(GridCell c, Direction side) => side switch
    {
        Direction.North => c with { Z = c.Z + 1 },
        Direction.East => c with { X = c.X - 1 },
        Direction.South => c with { Z = c.Z - 1 },
        _ => c with { X = c.X + 1 },
    };

    /// <summary>The same slope seen from the other direction: up ↔ down.</summary>
    public static Incline Reverse(Incline incline) => incline switch
    {
        Incline.Up => Incline.Down,
        Incline.Down => Incline.Up,
        _ => Incline.Flat,
    };
}
