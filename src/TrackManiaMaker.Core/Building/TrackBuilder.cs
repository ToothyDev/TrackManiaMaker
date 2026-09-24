using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Building;

/// <summary>A spec that can't be turned into map blocks (e.g. a block id the catalog doesn't have).</summary>
public sealed class BuildException(string checkId, string message, int? pieceIndex = null) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public int? PieceIndex { get; } = pieceIndex;
}

/// <summary>
/// Turns a track spec into the blocks of a map (task 3.6). Every piece already has its grid
/// position and rotation as the game stores them (decision 39), so the builder looks up
/// the game name and variant in the catalog, sets the ground flag and picks sub-variants.
/// Whether the pieces connect is the validator's job (task 4.3), not the builder's.
/// </summary>
public static class TrackBuilder
{
    /// <summary>Sub-variant of a variant block at either end of a run of the same block (decision 35).</summary>
    public const byte SubVariantRunEnd = 2;

    /// <summary>Sub-variant of a variant block with the same block before and after it (decision 35).</summary>
    public const byte SubVariantRunMiddle = 0;

    public static IReadOnlyList<MapBlock> ToBlocks(TrackSpec spec, BlockCatalog catalog)
    {
        if (spec.Environment != catalog.Environment)
            throw new BuildException("build.environment",
                $"The spec is for '{spec.Environment}' but the catalog is for '{catalog.Environment}'.");

        var blocks = new CatalogBlock[spec.Pieces.Count];
        for (var i = 0; i < spec.Pieces.Count; i++)
        {
            var piece = spec.Pieces[i];
            if (piece.Block is null)
                throw new BuildException("build.prefab-not-supported", $"Piece {i} is a prefab ('{piece.Prefab}'); prefabs come in Phase 6.", i);
            blocks[i] = catalog.Find(piece.Block)
                ?? throw new BuildException("build.unknown-block", $"Piece {i}: block '{piece.Block}' is not in the {catalog.Environment} catalog.", i);
        }

        var result = new List<MapBlock>(spec.Pieces.Count);
        for (var i = 0; i < spec.Pieces.Count; i++)
        {
            var piece = spec.Pieces[i];
            var block = blocks[i];
            result.Add(new MapBlock(
                block.GameName, piece.X, piece.Y, piece.Z, piece.Direction.ToString(),
                IsGround: piece.Y == catalog.Grid.GroundY,
                Variant: (byte)block.Variant,
                SubVariant: SubVariant(blocks, i)));
        }
        return result;
    }

    /// <summary>
    /// The editor stores a sub-variant for "smart" road blocks (those with a variant) that
    /// only changes their textures slightly. Observed (decision 35): 2 next to a different
    /// block, 0 between two of the same. Other cases are unknown (open question 2); this rule
    /// reproduces the user's hand-built straight exactly and the curve map but for one block.
    /// Blocks without a variant always get 0, as in both reference maps.
    /// </summary>
    private static byte SubVariant(CatalogBlock[] blocks, int i)
    {
        if (blocks[i].Variant == 0)
            return 0;
        var sameBefore = i > 0 && blocks[i - 1].Id == blocks[i].Id;
        var sameAfter = i < blocks.Length - 1 && blocks[i + 1].Id == blocks[i].Id;
        return sameBefore && sameAfter ? SubVariantRunMiddle : SubVariantRunEnd;
    }

    /// <summary>A map UID seed that is the same for the same spec (FNV-1a over the spec's stable JSON).</summary>
    public static int UidSeed(TrackSpec spec)
    {
        var hash = 2166136261u;
        foreach (var b in SpecJson.Write(spec))
            hash = (hash ^ b) * 16777619u;
        return (int)(hash & int.MaxValue);
    }
}
