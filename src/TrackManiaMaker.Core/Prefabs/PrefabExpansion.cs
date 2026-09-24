using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// One game block of a track, where the game stores it. <see cref="BlockIndex"/> is its index
/// in the prefab's blocks, or null when the spec piece is a single block (decision 62).
/// </summary>
public sealed record ExpandedBlock(int PieceIndex, int? BlockIndex, CatalogBlock Block, int X, int Y, int Z, Direction Direction);

/// <summary>
/// Prefab piece → its blocks in the world (docs/prefab-format.md, "Placing a prefab in a
/// spec"): the whole prefab is turned and shifted like one big block, and every block inside
/// moves and turns with it.
/// </summary>
public static class PrefabExpansion
{
    /// <summary>
    /// The blocks of <paramref name="variant"/> placed as <paramref name="piece"/>, in driving
    /// order: as listed, or last to first when the prefab is entered through its exit
    /// (<paramref name="reversed"/>, only possible when both road ends are <c>both</c>).
    /// </summary>
    public static IReadOnlyList<ExpandedBlock> Expand(int pieceIndex, SpecPiece piece, PrefabVariant variant, bool reversed = false)
    {
        var toWorld = Placement.Transform(variant.Shape.Cells, piece.X, piece.Y, piece.Z, piece.Direction);
        var blocks = variant.Blocks.Select((b, i) =>
        {
            // The game stores a block at the smallest x/z of its cells, at its own y level.
            var cells = b.Cells.Select(toWorld).ToList();
            return new ExpandedBlock(pieceIndex, i, b.Block, cells.Min(c => c.X), piece.Y + b.Y, cells.Min(c => c.Z),
                Placement.Turn(b.Direction, (int)piece.Direction));
        }).ToList();
        if (reversed)
            blocks.Reverse();
        return blocks;
    }
}
