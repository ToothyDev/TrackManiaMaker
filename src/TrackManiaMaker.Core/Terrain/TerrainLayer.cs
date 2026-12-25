using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Terrain;

/// <summary>The ground under a whole track, and its blocks (issue #37, decision 221).</summary>
public static class TerrainLayer
{
    /// <summary>What piece <paramref name="index"/> asks of the ground: its own block, a prefab's blocks, or an area's cells.</summary>
    public static TerrainFootprint Footprint(int index, SpecPiece piece, CatalogBlock block, PrefabVariant? variant, IReadOnlyList<GridCell> cells, CatalogGrid grid)
    {
        var footprint = new TerrainFootprint();
        if (piece.Area is not null)
            footprint.AddArea(cells, grid);
        else if (variant is null)
            footprint.Add(block, piece.X, piece.Y, piece.Z, piece.Direction, grid);
        else
            foreach (var b in PrefabExpansion.Expand(index, piece, variant))
                footprint.Add(b.Block, b.X, b.Y, b.Z, b.Direction, grid);
        return footprint;
    }

    /// <summary>The ground of a track; null when no piece needs any. Pieces that can't be resolved are left out.</summary>
    public static TerrainSolver? Solve(TrackSpec spec, BlockCatalog catalog, IReadOnlyList<CatalogBlock?> blocks, IReadOnlyList<PrefabVariant?> variants, IReadOnlyList<PlacedBlock?> placed)
    {
        if (catalog.Terrain is not { } terrain)
            return null;
        var pieces = blocks.Select((b, i) => b is null || placed[i] is not { } p ? new TerrainFootprint()
            : Footprint(i, spec.Pieces[i], b, variants[i], p.Cells, catalog.Grid)).ToList();
        return pieces.Any(p => p.Needs.Count > 0) ? new TerrainSolver(catalog.Grid, terrain, pieces) : null;
    }

    /// <summary>
    /// Which of a block's <paramref name="looks"/> (sub-variants that only look different) it gets in a cell. The editor picks at
    /// random; this varies from cell to cell and is always the same for a cell (decisions 221, 224).
    /// </summary>
    public static byte Look(int x, int z, int looks) => (byte)((x * 7 + z * 13) % looks);

    /// <summary>The ground blocks, one per cell that has any, row by row. Their looks vary with the cell.</summary>
    public static List<MapBlock> Blocks(TerrainSolver ground, CatalogTerrain terrain, CatalogGrid grid)
    {
        var blocks = new List<MapBlock>();
        for (var z = 0; z < grid.SizeZ; z++)
            for (var x = 0; x < grid.SizeX; x++)
            {
                if (ground.HeightAt(x, z) is not { } y)
                    continue;
                if (ground.LowAt(x, z) is var low && low == 0)
                {
                    blocks.Add(new MapBlock(terrain.Flat, x, y, z, nameof(Direction.North), IsGround: true));
                    continue;
                }
                var tile = terrain.Tiles[low];
                var border = y < grid.GroundY;
                blocks.Add(new MapBlock(border ? terrain.Border : terrain.Hill, x, y, z, tile.Direction.ToString(), IsGround: true,
                    Variant: (byte)tile.Variant, SubVariant: Look(x, z, border ? tile.BorderLooks : tile.HillLooks)));
            }
        return blocks;
    }
}
