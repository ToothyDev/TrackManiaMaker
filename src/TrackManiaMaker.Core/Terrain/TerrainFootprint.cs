using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Terrain;

/// <summary>What a placed piece asks of the ground (issue #37, decision 221), column by column.</summary>
public sealed class TerrainFootprint
{
    /// <summary>Ground a block needs: at height <see cref="Y"/> (the ground block's y), of this surface and shape.</summary>
    public readonly record struct Need(int X, int Z, int Y, TerrainSurface Surface, int Low);

    public List<Need> Needs { get; } = [];

    /// <summary>Columns with something at ground level that stands on bare or flat ground alike.</summary>
    public List<(int X, int Z)> Free { get; } = [];

    /// <summary>The lowest cell of each column the piece doesn't stand in the ground with: the ground must stay below it.</summary>
    public List<(int X, int Z, int Y)> Above { get; } = [];

    /// <summary>Whether a block at height <paramref name="y"/> asks for ground (one that stands on bare ground too doesn't, at ground level).</summary>
    public static bool Needed(CatalogBlock block, int y, CatalogGrid grid) => block.Terrain is { } t && !(t.BareGround && y == grid.GroundY);

    /// <summary>A block placed at (x, y, z).</summary>
    public void Add(CatalogBlock block, int x, int y, int z, Direction direction, CatalogGrid grid)
    {
        var toWorld = Placement.Transform(block.Cells, x, y, z, direction);
        var own = new HashSet<(int, int)>();
        if (Needed(block, y, grid))
            foreach (var need in block.Terrain!.Cells)
            {
                var at = toWorld(need.Cell);
                own.Add((at.X, at.Z));
                Needs.Add(new Need(at.X, at.Z, at.Y, need.Surface, TerrainShape.Turn(need.Low, (int)direction)));
            }
        AddCells(block.Cells.Select(toWorld), grid, own);
    }

    /// <summary>An area: its cells, and at ground level the ring round them, where its border goes.</summary>
    public void AddArea(IReadOnlyList<GridCell> cells, CatalogGrid grid)
    {
        AddCells(cells, grid, []);
        var free = Free.ToHashSet();
        foreach (var (x, z) in Free.ToList())
            foreach (var (dx, dz) in TerrainShape.Offsets)
                if (free.Add((x + dx, z + dz)) && x + dx >= 0 && x + dx < grid.SizeX && z + dz >= 0 && z + dz < grid.SizeZ)
                    Free.Add((x + dx, z + dz));
    }

    private void AddCells(IEnumerable<GridCell> cells, CatalogGrid grid, HashSet<(int, int)> own)
    {
        var lowest = new Dictionary<(int X, int Z), int>();
        var order = new List<(int X, int Z)>();
        foreach (var c in cells)
        {
            if (own.Contains((c.X, c.Z)))
                continue;
            if (lowest.TryAdd((c.X, c.Z), c.Y))
                order.Add((c.X, c.Z));
            else
                lowest[(c.X, c.Z)] = Math.Min(lowest[(c.X, c.Z)], c.Y);
        }
        foreach (var column in order)
        {
            Above.Add((column.X, column.Z, lowest[column]));
            if (lowest[column] == grid.GroundY)
                Free.Add(column);
        }
    }
}
