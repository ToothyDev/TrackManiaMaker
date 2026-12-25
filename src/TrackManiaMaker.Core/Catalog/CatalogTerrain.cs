using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Catalog;

/// <summary>
/// The environment's ground blocks (issue #37, decision 221): <see cref="Flat"/> ground, the <see cref="Border"/> round a
/// patch at ground level and the <see cref="Hill"/> flank of a higher one (<see cref="Step"/> levels up from its foot and as many
/// high), as game names. <see cref="Tiles"/>: the variant and direction of a border or hill piece by which of its neighbours lie
/// lower (<see cref="TerrainShape"/>); it holds every shape. <see cref="Clip"/>: the cap on an open road end of
/// <see cref="ClipConnectorTypes"/> that faces flat ground.
/// </summary>
public sealed record CatalogTerrain(string Flat, string Border, string Hill, int Step, string Clip, IReadOnlyList<string> ClipConnectorTypes,
    IReadOnlyDictionary<int, TerrainTile> Tiles);

/// <summary>A border or hill piece; <see cref="BorderLooks"/> and <see cref="HillLooks"/>: how many sub-variants (looks only) the game has of it.</summary>
public sealed record TerrainTile(int Variant, Direction Direction, int BorderLooks, int HillLooks);

/// <summary>What a block stands on, block facing North. <see cref="BareGround"/>: at ground level it also stands on the bare ground.</summary>
public sealed record BlockTerrain(IReadOnlyList<TerrainNeed> Cells, bool BareGround);

/// <summary>
/// The ground one column of a block needs: at <see cref="Cell"/> (its y = the ground block's, counted from the block's), of this
/// surface, with exactly these neighbours lower (<see cref="TerrainShape"/>; 0 for flat ground).
/// </summary>
public sealed record TerrainNeed(GridCell Cell, TerrainSurface Surface, int Low);

public enum TerrainSurface
{
    Flat,
    Border,
    Hill,
}

/// <summary>
/// The shape of a ground piece: a bit per neighbour that lies lower, clockwise from North (bit 0). A diagonal neighbour only counts
/// where both cells beside it are at least as high, as in the game's pieces.
/// </summary>
public static class TerrainShape
{
    /// <summary>The bits' names in the catalog file.</summary>
    public static readonly string[] Names = ["North", "NorthEast", "East", "SouthEast", "South", "SouthWest", "West", "NorthWest"];

    /// <summary>The neighbours' offsets, as <see cref="Names"/>.</summary>
    public static readonly (int X, int Z)[] Offsets = [(0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1)];

    /// <summary>Drops the diagonals that don't count.</summary>
    public static int Reduce(int low)
    {
        for (var i = 1; i < 8; i += 2)
            if ((low & (1 << (i - 1) | 1 << (i + 1) % 8)) != 0)
                low &= ~(1 << i);
        return low;
    }

    /// <summary>The shape turned right.</summary>
    public static int Turn(int low, int rightTurns)
    {
        var by = rightTurns % 4 * 2;
        return (low << by | low >> (8 - by)) & 0xFF;
    }
}
