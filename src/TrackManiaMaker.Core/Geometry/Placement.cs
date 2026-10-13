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
        var cells = new PlacedCells(block.Cells, x, y, z, direction, TurnedMin(block.Cells, direction));
        var stored = new List<GridCell>(cells.Count);
        for (var i = 0; i < cells.Count; i++)
            stored.Add(cells[i]);
        return new PlacedBlock(stored, Connectors(block, cells));
    }

    /// <summary>
    /// The same as <see cref="Place(CatalogBlock, int, int, int, Direction)"/>, with the block's
    /// <see cref="TurnedMin"/> for <paramref name="direction"/> known already; its cells aren't
    /// stored but worked out each time they are read. The generator places far more candidates
    /// than it keeps, and an area's shape has thousands of cells (task 11.3).
    /// </summary>
    public static PlacedBlock PlaceLazily(CatalogBlock block, int x, int y, int z, Direction direction, (int MinX, int MinZ) turnedMin)
    {
        var cells = new PlacedCells(block.Cells, x, y, z, direction, turnedMin);
        return new PlacedBlock(cells, Connectors(block, cells));
    }

    private static List<WorldConnector> Connectors(CatalogBlock block, PlacedCells cells)
    {
        var connectors = new List<WorldConnector>(block.Connectors.Count);
        for (var i = 0; i < block.Connectors.Count; i++)
        {
            var c = block.Connectors[i];
            connectors.Add(new WorldConnector(i, cells.ToWorld(c.Cell), Turn(c.Side, cells.Turns), c.Type, c.Flow, c.Incline));
        }
        return connectors;
    }

    /// <summary>
    /// The smallest x and z of <paramref name="cells"/> turned to face <paramref name="direction"/>:
    /// placing shifts them to the stored coordinate.
    /// </summary>
    public static (int MinX, int MinZ) TurnedMin(IReadOnlyList<GridCell> cells, Direction direction)
    {
        if (cells.Count == 0)
            throw new InvalidOperationException("A shape needs at least one cell.");
        var turns = (int)direction;
        var (minX, minZ) = (int.MaxValue, int.MaxValue);
        foreach (var c in cells)
        {
            var t = TurnRight(c, turns);
            (minX, minZ) = (Math.Min(minX, t.X), Math.Min(minZ, t.Z));
        }
        return (minX, minZ);
    }

    /// <summary>A shape's cells placed at (x, y, z) facing a direction, each worked out when read.</summary>
    private sealed class PlacedCells(IReadOnlyList<GridCell> local, int x, int y, int z, Direction direction, (int MinX, int MinZ) min) : IReadOnlyList<GridCell>
    {
        public int Turns { get; } = (int)direction;

        public GridCell ToWorld(GridCell cell)
        {
            var t = TurnRight(cell, Turns);
            return new GridCell(x + t.X - min.MinX, y + t.Y, z + t.Z - min.MinZ);
        }

        public int Count => local.Count;

        public GridCell this[int index] => ToWorld(local[index]);

        public IEnumerator<GridCell> GetEnumerator()
        {
            for (var i = 0; i < local.Count; i++)
                yield return ToWorld(local[i]);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// Local → world position for a shape with these local cells stored at (x, y, z) facing
    /// <paramref name="direction"/>: turn, shift the smallest x/z to 0, add the stored position.
    /// </summary>
    public static Func<GridCell, GridCell> Transform(IReadOnlyList<GridCell> cells, int x, int y, int z, Direction direction) =>
        new PlacedCells(cells, x, y, z, direction, TurnedMin(cells, direction)).ToWorld;

    /// <summary>
    /// The same move as <see cref="Transform"/> for a point inside the grid (x, z in cells, not
    /// rounded): a cell's middle goes to the middle of the cell <see cref="Transform"/> gives.
    /// </summary>
    public static Func<(double X, double Z), (double X, double Z)> TransformPoint(IReadOnlyList<GridCell> cells, int x, int z, Direction direction)
    {
        var turns = (int)direction;
        var (minX, minZ) = TurnedMin(cells, direction);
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

    /// <summary>A shape's local cell turned to face <paramref name="direction"/> (before placing shifts it).</summary>
    public static GridCell Turned(GridCell c, Direction direction) => TurnRight(c, (int)direction);

    public static Direction Turn(Direction d, int rightTurns) => (Direction)(((int)d + rightTurns) % 4);

    public static Direction Opposite(Direction d) => Turn(d, 2);

    public static GridCell Neighbour(GridCell c, Direction side)
    {
        var (dx, dz) = Step(side);
        return c with { X = c.X + dx, Z = c.Z + dz };
    }

    /// <summary>One cell towards <paramref name="d"/> in (x, z): North = +Z, East = −X.</summary>
    public static (int X, int Z) Step(Direction d) => d switch
    {
        Direction.North => (0, 1),
        Direction.East => (-1, 0),
        Direction.South => (0, -1),
        _ => (1, 0),
    };

    /// <summary>The direction of a one-cell step (dx, dz); anything else is West.</summary>
    public static Direction Facing(int dx, int dz) => (dx, dz) switch
    {
        (0, 1) => Direction.North,
        (-1, 0) => Direction.East,
        (0, -1) => Direction.South,
        _ => Direction.West,
    };

    /// <summary>The same slope seen from the other direction: up ↔ down.</summary>
    public static Incline Reverse(Incline incline) => incline switch
    {
        Incline.Up => Incline.Down,
        Incline.Down => Incline.Up,
        _ => Incline.Flat,
    };
}
