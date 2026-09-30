using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

/// <summary>Built map blocks as cells: a block covers its catalog block's cells, placed and turned like it.</summary>
internal static class BuiltBlocks
{
    public static IReadOnlyList<GridCell> Cells(MapBlock b, BlockCatalog catalog) =>
        Placement.Place(catalog.Blocks.First(c => c.GameName == b.Name), b.X, b.Y, b.Z, Enum.Parse<Direction>(b.Direction)).Cells;

    /// <summary>
    /// No two blocks share a cell. Blocks may share their stored position: a curved border piece's
    /// position is its smallest x/z, which need not be one of its cells (real maps put floor there).
    /// </summary>
    public static void AssertNoOverlap(IReadOnlyList<MapBlock> blocks, BlockCatalog catalog)
    {
        var seen = new Dictionary<GridCell, MapBlock>();
        foreach (var b in blocks)
            foreach (var c in Cells(b, catalog))
                Assert.True(seen.TryAdd(c, b), $"{b.Name} at ({b.X}, {b.Y}, {b.Z}) overlaps {(seen.TryGetValue(c, out var o) ? o.Name : "")} in ({c.X}, {c.Y}, {c.Z})");
    }
}
