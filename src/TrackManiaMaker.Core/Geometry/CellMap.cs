using System.Collections;
using System.Runtime.CompilerServices;
using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Geometry;

/// <summary>
/// Which piece (0 or up) fills each cell of the map, as a flat array over it (decision 239): the generator looks up dozens of cells for every
/// piece it tries, several times faster than in a dictionary. Cells outside the map are never filled; filling one throws.
/// </summary>
public sealed class CellMap : IReadOnlyDictionary<GridCell, int>
{
    private readonly int sizeX, sizeY, sizeZ;
    // The piece + 1 (0 = free).
    private readonly short[] owners;

    public int Count { get; private set; }

    public CellMap(CatalogGrid grid)
    {
        (sizeX, sizeY, sizeZ) = (grid.SizeX, grid.SizeY, grid.SizeZ);
        owners = new short[sizeX * sizeY * sizeZ];
    }

    /// <summary>A copy of <paramref name="other"/>.</summary>
    public CellMap(CellMap other)
    {
        (sizeX, sizeY, sizeZ, Count) = (other.sizeX, other.sizeY, other.sizeZ, other.Count);
        owners = (short[])other.owners.Clone();
    }

    /// <summary>The piece that fills a cell, or −1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int At(int x, int y, int z) => (uint)x < (uint)sizeX && (uint)y < (uint)sizeY && (uint)z < (uint)sizeZ ? owners[(y * sizeZ + z) * sizeX + x] - 1 : -1;

    public bool TryGetValue(GridCell cell, out int piece) => (piece = At(cell.X, cell.Y, cell.Z)) >= 0;

    public bool ContainsKey(GridCell cell) => At(cell.X, cell.Y, cell.Z) >= 0;

    public int this[GridCell cell]
    {
        get => At(cell.X, cell.Y, cell.Z) is >= 0 and var piece ? piece : throw new KeyNotFoundException();
        set
        {
            ref var owner = ref Slot(cell);
            Count += owner == 0 ? 1 : 0;
            owner = checked((short)(value + 1));
        }
    }

    /// <summary>Fills a cell unless it is already filled; whether it was free.</summary>
    public bool TryAdd(GridCell cell, int piece)
    {
        ref var owner = ref Slot(cell);
        if (owner != 0)
            return false;
        owner = checked((short)(piece + 1));
        Count++;
        return true;
    }

    public void Remove(GridCell cell)
    {
        ref var owner = ref Slot(cell);
        Count -= owner == 0 ? 0 : 1;
        owner = 0;
    }

    private ref short Slot(GridCell cell)
    {
        if ((uint)cell.X >= (uint)sizeX || (uint)cell.Y >= (uint)sizeY || (uint)cell.Z >= (uint)sizeZ)
            throw new ArgumentOutOfRangeException(nameof(cell), $"{cell} lies outside the map.");
        return ref owners[(cell.Y * sizeZ + cell.Z) * sizeX + cell.X];
    }

    public IEnumerator<KeyValuePair<GridCell, int>> GetEnumerator()
    {
        for (var i = 0; i < owners.Length; i++)
            if (owners[i] != 0)
                yield return new(new GridCell(i % sizeX, i / (sizeX * sizeZ), i / sizeX % sizeZ), owners[i] - 1);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public IEnumerable<GridCell> Keys => this.Select(c => c.Key);
    public IEnumerable<int> Values => this.Select(c => c.Value);
}
