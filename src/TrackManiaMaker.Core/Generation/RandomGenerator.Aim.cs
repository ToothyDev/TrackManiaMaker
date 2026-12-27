using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

/// <summary>
/// Aiming for a crossing (issue #41, decision 225): by chance a track hardly ever comes back at a straight it could cross, so a
/// share of the tracks (<see cref="TrackType.Crossings"/>, <see cref="TrackType.Bridges"/>) looks for a short way there and drives it before anything else.
/// </summary>
public static partial class RandomGenerator
{
    /// <summary>Offset of the aiming's random stream from the seed: a track that doesn't aim is drawn as before.</summary>
    private const long AimStream = 0x4149_4D00_0000L;

    /// <summary>The share of the wanted time (percent) from which a track aims, drawn between these, how often it looks for a way, and what one look may cost.</summary>
    private const int EarliestAim = 20, LatestAim = 50, AimTries = 40, AimPlacements = 10_000, AimPieces = 9;

    /// <summary>
    /// On areas a way is one layout of up to this many quarter turns with straights between, drawn this often per look; the straight
    /// before the turns and the last one, which crosses, are up to so long (cells), those between the turns too. At most so many of
    /// a look's draws are laid out, and so many of those that fit are simulated.
    /// </summary>
    private const int AimTurns = 3, AimDraws = 40_000, LongestAimStraight = 14, MinCrossingCells = 7, MaxCrossingCells = 14, MaxBetweenTurns = 8, AimLayouts = 24, AimedAreas = 3;

    /// <summary>One way through a block, entered at the origin's side: from its entry to its exit.</summary>
    private sealed record Move(Part Part, CatalogBlock Block, Direction Direction, int Entry, WorldConnector Exit, GridCell EntryCell);

    /// <summary>Every way through the plain blocks of <paramref name="parts"/>, by the kind and side of the road end it is entered by.</summary>
    private static Dictionary<(string Type, Incline Incline, Direction Side), List<Move>> Moves(BlockCatalog catalog, IEnumerable<Part> parts)
    {
        var moves = new Dictionary<(string, Incline, Direction), List<Move>>();
        foreach (var part in parts.Where(p => p.Prefab is null && p.Area is null))
            foreach (var (block, _) in part.Shapes)
            {
                if (catalog.IsRing(block) || block.Connectors.Any(c => catalog.IntoAir(c.Type)))
                    continue;
                foreach (var direction in block.Directions)
                {
                    var placed = Placement.Place(block, 0, 0, 0, direction);
                    foreach (var entry in placed.Connectors.Where(e => Enterable(block, e)))
                        foreach (var exit in TrackPath.Exits(placed, entry))
                        {
                            var key = (entry.Type, entry.Incline, entry.Side);
                            if (!moves.TryGetValue(key, out var list))
                                moves[key] = list = [];
                            list.Add(new Move(part, block, direction, entry.Index, exit, entry.Cell));
                        }
                }
            }
        return moves;
    }

    private sealed partial class Walk
    {
        // Whether this spot's track may cross itself on one level (players can lose their way there, so as rarely as in real maps), and whether it aims for a bridge.
        private readonly bool mayLevel = type is null || aims.Next(100) < type.Crossings, aimsBridge = type is not null && aims.Next(100) < type.Bridges;
        // From when (s) this spot aims for a crossing (never if for none), the looks left, and the way it follows: its pieces, the first one's index in the path.
        private double AimAt => type is not null && (mayLevel || aimsBridge) ? aimFrom : double.PositiveInfinity;
        private readonly double aimFrom = seconds * (EarliestAim + aims.Next(LatestAim - EarliestAim)) / 100.0;
        private int aimsLeft = AimTries;
        private (int Start, List<Candidate> Pieces)? plan;

        /// <summary>One piece of a way looked at: where it leads, the pieces before it, and whether a checkpoint is among them.</summary>
        private sealed record Reached(Reached? Before, Candidate? Piece, Turned? Turned, WorldConnector Exit, int Depth, bool Gate);

        /// <summary>The next piece of the way to a crossing, when the track aims for one and is on it (or has just found one).</summary>
        private IEnumerable<Candidate> Planned(Candidate last, WorldConnector[] exits)
        {
            if (times[^1] < AimAt || path.Any(c => c.Crosses is not null) || shared.Count > 0 || flying[^1])
                yield break;
            if (plan is { } old && !(path.Count >= old.Start && path.Count < old.Start + old.Pieces.Count
                && Enumerable.Range(old.Start, path.Count - old.Start).All(k => ReferenceEquals(path[k].Piece, old.Pieces[k - old.Start].Piece))))
                plan = null;
            var looking = plan is null && aimsLeft > 0;
            if (looking)
            {
                aimsLeft--;
                if (WayToCrossing(last, exits) is { } way)
                    plan = (path.Count, way);
            }
            // (only by the joint the validator follows, as in Attach)
            if (plan is { } on && on.Pieces[path.Count - on.Start] is var next
                && TrackPath.Joint(last.Placed, last.Entry, next.Placed, catalog.IntoAir) is { Jump: false } joint && joint.Entry.Index == next.Entry!.Index)
                yield return next;
            else if (plan is null && looking)
                foreach (var part in middle)
                    if (part.Area is { } area && exits.Where(e => e.Incline == Incline.Flat && catalog.Fits(e.Type, area.ConnectorType)).ToList() is { Count: > 0 } onto)
                        foreach (var way in AreasToCrossing(last, part, area, onto))
                        {
                            plan = (path.Count, way);
                            yield return way[0];
                        }
        }

        /// <summary>
        /// The way of the fewest blocks from the track's end to a crossing with an earlier piece, as far as the grid tells (the
        /// physics judges each piece as it is laid): breadth first, common blocks first; null when there is none near.
        /// </summary>
        private List<Candidate>? WayToCrossing(Candidate last, WorldConnector[] exits)
        {
            // (a type that lays areas crosses there, AreasToCrossing: looking on its few roads too made it a seventh slower for no crossing in 48 tracks)
            if (middle.Any(p => p.Area is not null) || !path.Skip(1).Any(c => straights.Contains(c.Block.Id)))
                return null;
            // Each look prefers the blocks in another weighted order, so ways differ.
            var order = moves.Values.SelectMany(l => l).Select(m => m.Part).Distinct().OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            var weights = order.Select(p => p.Weight).ToList();
            WeightedShuffle(order, weights, aims);
            var rank = order.Select((p, i) => (p, i)).ToDictionary(t => t.p, t => t.i);
            var sorted = new Dictionary<(string, Incline, Direction), List<Move>>();
            List<Move> From(WorldConnector exit)
            {
                var key = (exit.Type, exit.Incline, exit.Side);
                if (!sorted.TryGetValue(key, out var list))
                    sorted[key] = list = [.. moves.Where(m => m.Key.Side == Placement.Opposite(exit.Side) && m.Key.Incline == Placement.Reverse(exit.Incline) && catalog.Fits(exit.Type, m.Key.Type))
                        .SelectMany(m => m.Value).OrderBy(m => rank[m.Part])];
                return list;
            }

            var seen = new HashSet<(GridCell, Direction, string, Incline, bool)>();
            var queue = new Queue<Reached>();
            foreach (var exit in exits)
                queue.Enqueue(new Reached(null, null, null, exit, 0, false));
            var placements = AimPlacements;
            while (queue.TryDequeue(out var at))
                foreach (var move in From(at.Exit))
                {
                    if (--placements < 0)
                        return null;
                    var target = at.Exit.Target;
                    var (x, y, z) = (target.X - move.EntryCell.X, target.Y - move.EntryCell.Y, target.Z - move.EntryCell.Z);
                    var exit = move.Exit with { Cell = new GridCell(move.Exit.Cell.X + x, move.Exit.Cell.Y + y, move.Exit.Cell.Z + z) };
                    var gate = at.Gate || move.Block.Role == BlockRole.Checkpoint;
                    if (!InMap(exit.Target) || !FitsPlacement(move.Block, y) || !seen.Add((exit.Cell, exit.Side, exit.Type, exit.Incline, gate)))
                        continue;
                    var turned = shapes.Of(move.Block, null).Facing(move.Direction);
                    if (!Free(turned, x, y, z, at))
                        continue;
                    var placed = turned.At(x, y, z);
                    var piece = new Reached(at, Shaped(move.Block, null, null, PieceOf(move.Part, move.Block, null, null, x, y, z, move.Direction), placed, placed.Connectors[move.Entry]),
                        turned, exit, at.Depth + 1, gate);
                    // It must run straight on past the crossing.
                    if (CrossingAt(exit, gate, aimed: true) is var (_, first, second) && !first.Placed.Cells.Any(c => OnWay(piece, c))
                        && LeadsOn(second) && !second.Exits.Any(e => OnWay(piece, e.Target)))
                        return [.. Way(piece)];
                    if (piece.Depth < AimPieces && !solid.ContainsKey(exit.Target))
                        queue.Enqueue(piece);
                }
            return null;
        }

        // Set while a way that brings its own checkpoint is judged: no crossing needs one on the track so far.
        private bool bringsGate;

        /// <summary>
        /// Ways over <paramref name="area"/> to a crossing with an earlier area (<see cref="Crossings.Cross"/>): a layout that turns round and
        /// crosses with its last straight, after a straight with a checkpoint where the track has none yet. Drawn at random, sized for
        /// the car's speed, and laid out only where the driving line fits.
        /// </summary>
        private IEnumerable<List<Candidate>> AreasToCrossing(Candidate last, Part part, CatalogArea area, List<WorldConnector> exits)
        {
            if (TurnFit(exitKmh[^1] + AreaSpeedHeadroomKmh) is not { } fit)
                yield break;
            var width = WidthBefore() ?? UsualWidth(area);
            fit = Math.Max(fit, width + 1);
            // Where a band this wide may cross: the earlier areas at this level, those a checkpoint lies after if there are any.
            var targets = Enumerable.Range(1, path.Count - 1).Where(k => path[k].Layout?.Area.Id == area.Id).ToList();
            var crossed = CrossedCells(targets.Where(CheckpointSince), exits[0].Cell.Y, width);
            var gate = crossed.Count == 0 && area.Checkpoints.Count > 0;
            if (gate)
                crossed = CrossedCells(targets, exits[0].Cell.Y, width);
            if (crossed.Count == 0)
                yield break;
            foreach (var way in Ways())
                yield return way;

            IEnumerable<List<Candidate>> Ways()
            {
                var (laid, fitting) = (0, 0);
                // The straights and the turns between them: straight, turn, straight, …
                var cells = new int[2 * AimTurns + 1];
                for (var draw = 0; draw < AimDraws && laid < AimLayouts && fitting < AimedAreas; draw++)
                {
                    var exit = exits[aims.Next(exits.Count)];
                    var turns = 1 + aims.Next(AimTurns);
                    var left = aims.Next(2) == 0;
                    cells[0] = (gate ? 1 : 0) + aims.Next(LongestAimStraight);
                    for (var t = 1; t <= turns; t++)
                        (cells[2 * t - 1], cells[2 * t]) = (fit + aims.Next(TurnWidening.Length),
                            t == turns ? MinCrossingCells + aims.Next(MaxCrossingCells - MinCrossingCells + 1) : aims.Next(MaxBetweenTurns));
                    if (!CrossesOnWay(cells.AsSpan(0, 2 * turns + 1), left, exit, crossed, beside: width / 2 + 1))
                        continue;
                    var steps = new List<AreaStep>();
                    for (var i = 0; i <= 2 * turns; i++)
                        if (i % 2 == 0)
                            AddStraight(steps, cells[i]);
                        else
                            steps.Add(new AreaStep(left ? AreaTurn.Left : AreaTurn.Right, cells[i]));
                    bringsGate = gate;
                    var way = FootprintFits(area, AreaLayouts.Footprint(steps), exit) ? LaidWay(last, part, area, width, steps, exit, gate, ref laid) : null;
                    bringsGate = false;
                    if (way is null)
                        continue;
                    fitting++;
                    yield return way;
                }
            }
        }

        /// <summary>The way of <paramref name="steps"/> laid out from <paramref name="exit"/> on, its first straight with a checkpoint at its end as a piece of its own when <paramref name="gate"/>; null when it doesn't fit.</summary>
        private List<Candidate>? LaidWay(Candidate last, Part part, CatalogArea area, int width, List<AreaStep> steps, WorldConnector exit, bool gate, ref int laid)
        {
            var way = new List<Candidate>();
            if (gate)
            {
                var straight = new List<AreaStep>();
                AddStraight(straight, steps[0].Cells - 1);
                straight.Add(new AreaStep(AreaTurn.Straight, 1, Checkpoint: area.Checkpoints[0].Id));
                if (Lay(last, straight, exit) is not { } first)
                    return null;
                way.Add(first);
                steps = steps[1..];
                (last, exit) = (first, first.Exits[0]);
            }
            laid++;
            if (Lay(last, steps, exit) is not { } crossing || gate && crossing.Placed.Cells.ToHashSet().Overlaps(way[0].Placed.Cells))
                return null;
            way.Add(crossing);
            return way;

            Candidate? Lay(Candidate after, List<AreaStep> path, WorldConnector from)
            {
                if (LayOut(area, width, path, 0) is not { } layout)
                    return null;
                var ways = new List<Way>();
                shapes.AddWays(part, 0, layout.Shape, layout.Variant, from, ways);
                foreach (var way in ways)
                    if (Joins(after.Exits, Array.IndexOf(after.Exits, from), way) && Placed(part, way, from, layout) is { } option && Fits(option))
                        return option;
                return null;
            }
        }

        /// <summary>
        /// The cells of path pieces <paramref name="targets"/> the line of a band <paramref name="width"/> cells wide may go through where it
        /// crosses them at level <paramref name="y"/> (its borders too), and whether it runs North–South there.
        /// </summary>
        private HashSet<(int X, int Z, bool NorthSouth)> CrossedCells(IEnumerable<int> targets, int y, int width)
        {
            var columns = new HashSet<(int X, int Z, bool NorthSouth)>();
            foreach (var k in targets)
                foreach (var ((x, z), column) in Crossable(k, null))
                    if (column.Y == y && !shared.Contains(new GridCell(x, y, z)))
                        columns.Add((x, z, !column.NorthSouth));
            var beside = width / 2 + 1;
            return [.. columns.Where(c => Enumerable.Range(-beside, 2 * beside + 1).All(b => columns.Contains(c.NorthSouth ? (c.X + b, c.Z, true) : (c.X, c.Z + b, false))))];
        }

        /// <summary>
        /// A way of straights and turns (<paramref name="cells"/>, by turns) from <paramref name="exit"/> on keeps its corners in the map, and its last
        /// straight goes through <paramref name="crossed"/> cells and otherwise only free ones: cheap to follow, and most draws miss.
        /// </summary>
        private bool CrossesOnWay(ReadOnlySpan<int> cells, bool left, WorldConnector exit, HashSet<(int X, int Z, bool NorthSouth)> crossed, int beside)
        {
            var (hx, hz) = Placement.Step(exit.Side);
            var (x, z) = (exit.Target.X, exit.Target.Z);
            for (var i = 0; i < cells.Length - 1; i++)
            {
                var n = cells[i];
                if (i % 2 == 0)
                {
                    (x, z) = (x + hx * n, z + hz * n);
                    continue;
                }
                // (from the turn's first cell to the one after it: n − 1 cells ahead, n to the side)
                var (sx, sz) = left ? (hz, -hx) : (-hz, hx);
                // (the band reaches out at the turn's outside, beyond where it ends and beside where it starts)
                if (!InMap(new GridCell(x + hx * (n - 1 + beside), exit.Cell.Y, z + hz * (n - 1 + beside))) || !InMap(new GridCell(x - sx * beside, exit.Cell.Y, z - sz * beside)))
                    return false;
                (x, z, hx, hz) = (x + hx * (n - 1) + sx * n, z + hz * (n - 1) + sz * n, sx, sz);
            }
            var n1 = cells[^1];
            if (!InMap(new GridCell(x + hx * (n1 - 1), exit.Cell.Y, z + hz * (n1 - 1))))
                return false;
            var crosses = false;
            for (var k = 0; k < n1; k++)
            {
                var (cx, cz) = (x + hx * k, z + hz * k);
                if (crossed.Contains((cx, cz, hx == 0)))
                {
                    // (clear of the turn before it, and through before the straight ends)
                    if (k == 0 || k == n1 - 1)
                        return false;
                    crosses = true;
                }
                else if (solid.ContainsKey(new GridCell(cx, exit.Cell.Y, cz)))
                    return false;
            }
            return crosses;
        }

        private static bool OnWay(Reached? way, GridCell cell)
        {
            for (; way?.Piece is { } piece; way = way.Before)
            {
                var move = way.Turned!.MoveTo(piece.Piece.X, piece.Piece.Y, piece.Piece.Z);
                foreach (ref readonly var local in way.Turned.Cells)
                    if (move.Of(local) == cell)
                        return true;
            }
            return false;
        }

        /// <summary>Whether a shape there lies in the map, on no cell the track or the <paramref name="way"/> before it has.</summary>
        private bool Free(Turned turned, int x, int y, int z, Reached way)
        {
            var move = turned.MoveTo(x, y, z);
            foreach (ref readonly var local in turned.Cells)
                if (move.Of(local) is var cell && (!InMap(cell) || solid.ContainsKey(cell) || OnWay(way, cell)))
                    return false;
            return true;
        }

        private static IEnumerable<Candidate> Way(Reached end)
        {
            var way = new List<Candidate>();
            for (var at = end; at.Piece is { } piece; at = at.Before!)
                way.Add(piece);
            way.Reverse();
            return way;
        }
    }
}
