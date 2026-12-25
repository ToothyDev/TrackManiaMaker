using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// Where a track may drive through cells it already fills (issue #41, decision 225): the same crossing block driven twice,
/// each time through other road ends, or two platform areas that cross at a right angle on one level. The builder lays what
/// two pieces share once. Everything else that shares a cell is an overlap.
/// </summary>
public static class Crossings
{
    /// <summary>A column of an area another area may cross: its floor's level, and whether the area runs North–South there.</summary>
    public readonly record struct Column(int Y, bool NorthSouth);

    /// <summary>
    /// Whether two pieces are the same block of the map: one game block at one place. Their catalog blocks may differ (a
    /// bridge is one block per road through it).
    /// </summary>
    public static bool SameBlock(CatalogBlock a, SpecPiece atA, CatalogBlock b, SpecPiece atB) =>
        atA.Block is not null && atB.Block is not null && a.GameName == b.GameName && a.Variant == b.Variant && a.Role == b.Role
        && (atA.X, atA.Y, atA.Z, atA.Direction) == (atB.X, atB.Y, atB.Z, atB.Direction);

    /// <summary>
    /// Whether the roads through a block lie one above the other, so no car can turn off one onto the other: it is more than a
    /// level high, and the two roads' ends are of different types.
    /// </summary>
    public static bool IsBridge(CatalogBlock a, CatalogBlock b) =>
        a.Cells.Select(c => c.Y).Distinct().Count() > 1 && !a.Connectors.Any(c => b.Connectors.Any(d => d.Type == c.Type));

    /// <summary>
    /// Whether <paramref name="block"/> is one of the two roads of a bridge. Alone it leaves the other road without its ends (a
    /// tunnel under a road that starts and stops in the air), so a track lays it only where it drives both.
    /// </summary>
    public static bool IsHalfBridge(BlockCatalog catalog, CatalogBlock block) =>
        catalog.Blocks.Any(b => b.Id != block.Id && b.GameName == block.GameName && b.Variant == block.Variant && b.Cells.SequenceEqual(block.Cells) && IsBridge(block, b)
            // (level roads: a platform slope driven along or across is one floor)
            && block.Connectors.Concat(b.Connectors).All(c => c.Incline == Incline.Flat));

    /// <summary>Pieces <paramref name="i"/> and <paramref name="j"/>, the same block, are each driven through two road ends, four in all.</summary>
    public static bool EndsApart(TrackPath path, int i, int j)
    {
        var ends = Ends(path, i).Concat(Ends(path, j)).ToHashSet();
        return ends.Count == 4;
    }

    private static IEnumerable<(GridCell, Direction)> Ends(TrackPath path, int piece)
    {
        if (piece > 0 && path.Links[piece - 1]?.Entry is { } entry)
            yield return (entry.Cell, entry.Side);
        if (piece < path.Links.Count && path.Links[piece]?.Exit is { } exit)
            yield return (exit.Cell, exit.Side);
    }

    /// <summary>
    /// The columns (world x, z) of an area piece that another area may cross (<see cref="AreaLayout.Straights"/>). The row the
    /// car lands in or takes off from (<paramref name="entryJump"/>, <paramref name="exitJump"/>) is none: its end is open.
    /// </summary>
    public static Dictionary<(int X, int Z), Column> Columns(AreaLayout layout, SpecPiece piece, bool entryJump, bool exitJump)
    {
        var toWorld = Placement.Transform(layout.Shape.Cells, piece.X, piece.Y, piece.Z, piece.Direction);
        var turned = (int)piece.Direction % 2 == 1;
        var (exit, side) = (layout.Shape.Connectors[1].Cell, layout.Shape.Connectors[1].Side);
        var (hx, hz) = Placement.Step(side);
        var columns = new Dictionary<(int X, int Z), Column>();
        foreach (var (cell, northSouth) in layout.Straights)
        {
            if (entryJump && cell.Z == 0 || exitJump && (cell.X - exit.X) * hx + (cell.Z - exit.Z) * hz == 0)
                continue;
            var at = toWorld(cell);
            columns[(at.X, at.Z)] = new Column(at.Y, northSouth != turned);
        }
        return columns;
    }

    /// <summary>Whether two areas cross in a column: both run straight there, at a right angle, their floors on one level.</summary>
    public static bool Cross(Dictionary<(int X, int Z), Column> a, Dictionary<(int X, int Z), Column> b, GridCell cell) =>
        a.TryGetValue((cell.X, cell.Z), out var ca) && b.TryGetValue((cell.X, cell.Z), out var cb) && ca.Y == cb.Y && ca.NorthSouth != cb.NorthSouth;
}
