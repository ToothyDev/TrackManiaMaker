using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

/// <summary>
/// The track crossing itself (issue #41, decision 225): a plain straight already laid becomes a crossing block, or a bridge
/// (never laid for anything else: with one road driven the other is cut off), when the track comes back at it from the side, and drives straight through it a second time; platform areas cross on one level.
/// </summary>
public static partial class RandomGenerator
{
    /// <summary>
    /// A game block two roads go straight through: <see cref="First"/> the one already laid, <see cref="Second"/> the one that
    /// crosses it, each the catalog's block with only that road's two ends. <see cref="Bridge"/>: one lies over the other.
    /// </summary>
    private sealed record CrossingKind(CatalogBlock First, CatalogBlock Second, bool Bridge, int Weight);

    /// <summary>
    /// The catalog's crossings: every two flat straight roads at a right angle through one game block (one catalog block with
    /// four ends, or two that are the same game block: a bridge; the user's maps have no such pair on one level), the most used first.
    /// </summary>
    private static List<CrossingKind> CrossingKinds(BlockCatalog catalog)
    {
        var roads = catalog.Blocks.Where(b => b.Role == BlockRole.Normal && b.IntendedEntry is null && b.Cells.All(c => c.X == 0 && c.Z == 0)).SelectMany(StraightRoads).ToList();
        return [.. (from a in roads
            from b in roads
            where a.Block.GameName == b.Block.GameName && a.Block.Variant == b.Block.Variant && a.Block.Cells.SequenceEqual(b.Block.Cells)
                && (a.Block.Id == b.Block.Id || Crossings.IsBridge(a.Road, b.Road)) && a.Road.Connectors[0].Side != b.Road.Connectors[0].Side && a.Road.Connectors[0].Side != b.Road.Connectors[1].Side
            select new CrossingKind(a.Road, b.Road, Crossings.IsBridge(a.Road, b.Road), a.Block.Weight + b.Block.Weight)).OrderByDescending(k => k.Weight)];
    }

    /// <summary>Each pair of opposite flat two-way road ends of a one-column block, as a block with just these two.</summary>
    private static IEnumerable<(CatalogBlock Block, CatalogBlock Road)> StraightRoads(CatalogBlock block)
    {
        var ends = block.Connectors.Where(c => c.Flow == ConnectorFlow.Both && c.Incline == Incline.Flat).ToList();
        foreach (var a in ends)
            foreach (var b in ends)
                if (a.Side < b.Side && b.Side == Placement.Opposite(a.Side) && a.Cell == b.Cell && a.Type == b.Type)
                    yield return (block, block with { Connectors = [a, b] });
    }

    /// <summary>
    /// The plain straights that may become a crossing: straight blocks of a game block that has a variant with four road ends
    /// (a "smart" road), not a turbo, a bump or one with fences.
    /// </summary>
    private static HashSet<string> PlainStraights(BlockCatalog catalog)
    {
        var smart = catalog.Blocks.Where(b => b.Role == BlockRole.Normal && b.Connectors.Select(c => c.Side).Distinct().Count() == 4).Select(b => b.GameName).ToHashSet();
        return [.. catalog.Blocks.Where(b => b.Role == BlockRole.Normal && b.Connectors.Count == 2 && smart.Contains(b.GameName) && StraightRoads(b).Any()).Select(b => b.Id)];
    }

    private sealed partial class Walk
    {
        // The cells two pieces share: a third may not.
        private readonly HashSet<GridCell> shared = [];
        // The columns of each area so far that another may cross, and whether the car jumped out of it (worked out when first needed).
        private readonly List<(bool ExitJump, Dictionary<(int X, int Z), Crossings.Column> Columns)?> crossable = [];

        /// <summary>
        /// The plain straight the road end <paramref name="exit"/> runs into from the side, turned into a crossing, and the road
        /// through it; null when there is none, or the crossing needs a checkpoint between its two visits and has none
        /// (<paramref name="gate"/>: one is on the way there). <paramref name="aimed"/>: only of the kinds this track aims for.
        /// </summary>
        private (int At, Candidate First, Candidate Second)? CrossingAt(WorldConnector exit, bool gate = false, bool aimed = false)
        {
            if (exit.Incline != Incline.Flat || !solid.TryGetValue(exit.Target, out var at) || at == 0 || at >= path.Count - 1 || shared.Contains(exit.Target))
                return null;
            var old = path[at];
            if (!straights.Contains(old.Block.Id) || old.Variant is not null || old.Jump || path[at + 1].Jump || (int)old.Entry!.Side % 2 == (int)exit.Side % 2)
                return null;
            foreach (var kind in crossings)
            {
                if (kind.Bridge ? aimed && !aimsBridge : !mayLevel || path.Any(c => c.Crosses is { } x && !Crossings.IsBridge(x.New.Block, c.Block)))
                    continue;
                foreach (var direction in kind.First.Directions)
                {
                    var (x, y, z) = (old.Piece.X, old.Piece.Y, old.Piece.Z);
                    var first = Place(kind.First, x, y, z, direction);
                    var entry = first.Connectors.FirstOrDefault(c => c.Side == old.Entry.Side);
                    if (entry is null || entry.Cell != old.Entry.Cell || entry.Type != old.Entry.Type)
                        continue;
                    var second = Place(kind.Second, x, y, z, direction);
                    var into = second.Connectors.FirstOrDefault(c => c.Side == Placement.Opposite(exit.Side));
                    if (into is null || into.Cell != exit.Target || !catalog.Fits(exit.Type, into.Type)
                        || first.Cells.Any(c => !InMap(c) || solid.TryGetValue(c, out var owner) && owner != at)
                        || !FitsPlacement(kind.First, y) || !kind.Bridge && !gate && !CheckpointSince(at))
                        continue;
                    Candidate On(CatalogBlock block, PlacedBlock placed, WorldConnector entered) =>
                        new(block, null, new SpecPiece { Block = block.Id, X = x, Y = y, Z = z, Direction = direction }, placed, entered);
                    return (at, On(kind.First, first, entry), On(kind.Second, second, into));
                }
            }
            return null;
        }

        /// <summary>A checkpoint piece lies between piece <paramref name="at"/> and the next one: the way from there back to it can't be left out.</summary>
        private bool CheckpointSince(int at)
        {
            for (var k = path.Count - 1; k > at; k--)
                if (path[k].Block.Role == BlockRole.Checkpoint || path[k].Variant?.LineGates is not null)
                    return true;
            return false;
        }

        /// <summary>The crossing straight ahead of a road end of <paramref name="last"/>, if any (nothing else can follow there but a jump).</summary>
        private IEnumerable<Candidate> CrossingOptions(IEnumerable<WorldConnector> exits)
        {
            foreach (var exit in exits)
                if (CrossingAt(exit) is var (at, first, second))
                    yield return second with { Crosses = (at, path[at], first) };
        }

        /// <summary>The columns of path piece <paramref name="at"/>, an area, that another may cross.</summary>
        private Dictionary<(int X, int Z), Crossings.Column> Crossable(int at, Candidate? next)
        {
            var exitJump = (at + 1 < path.Count ? path[at + 1] : next)?.Jump == true;
            if (crossable[at] is not { } known || known.ExitJump != exitJump)
                crossable[at] = known = (exitJump, Crossings.Columns(path[at].Layout!, path[at].Piece, path[at].Jump, exitJump));
            return known.Columns;
        }

        /// <summary>Whether an area of kind <paramref name="area"/> driven towards <paramref name="heading"/> may cross the track in <paramref name="cell"/>, which piece <paramref name="at"/> fills.</summary>
        private bool MayCross(CatalogArea area, GridCell cell, Direction heading, int at) =>
            MayCrossAreas && path[at].Layout is { } layout && layout.Area.Id == area.Id && !shared.Contains(cell) && (bringsGate || CheckpointSince(at))
            && Crossable(at, null).TryGetValue((cell.X, cell.Z), out var column) && column.Y == cell.Y && column.NorthSouth != ((int)heading % 2 == 0);

        /// <summary>
        /// <paramref name="c"/> shares cells only where it crosses the track so far on one level (the validator's
        /// <c>geometry.overlap</c>, <c>track.crossing-shortcut</c>): <paramref name="own"/> its columns that may, worked out at the first shared cell.
        /// </summary>
        private bool CrossesIn(Candidate c, GridCell cell, int at, ref Dictionary<(int X, int Z), Crossings.Column>? own)
        {
            if (c.Crosses is { } crosses)
                return crosses.At == at;
            if (!MayCrossAreas || c.Layout is not { } layout || path[at].Layout is not { } other || other.Area.Id != layout.Area.Id || shared.Contains(cell) || !bringsGate && !CheckpointSince(at))
                return false;
            own ??= Crossings.Columns(layout, c.Piece, c.Jump, exitJump: false);
            return Crossings.Cross(Crossable(at, c), own, cell);
        }

        /// <summary>This track may cross itself on one level, and hasn't yet (or is in the middle of it).</summary>
        private bool MayCrossAreas => mayLevel && (shared.Count == 0 || EndsInCrossing(path[^1]));

        /// <summary>The track so far ends in the middle of a crossing with an earlier area: it goes straight on through it, never off it by a jump.</summary>
        private bool EndsInCrossing(Candidate last) =>
            last.Layout is not null && TrackPath.Exits(last.Placed, last.Entry).Any(e => shared.Contains(e.Cell));
    }
}
