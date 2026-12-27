using System.Runtime.InteropServices;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// Reusing the last run on the same thread (task 11.5, decision 186): the generator simulates its track again for every
/// piece it tries, and all but the end of the line comes out the same. Each run keeps what it worked out per point, and
/// the next run takes over the part that cannot differ:
/// <list type="bullet">
/// <item>the backward pass is worked out from the end only until it meets the last run's values where nothing before
///   differs (each point's value depends only on the next one and its own inputs);</item>
/// <item>the forward pass resumes at the last step whose predecessors read only points before the first difference,
///   with the state saved there; each step notes the furthest point it read (a flight looks far ahead).</item>
/// </list>
/// Every value is then worked out by the same operations from the same inputs, so the run comes out bit for bit the same.
/// </summary>
public static partial class SpeedSimulation
{
    /// <summary>What the forward pass carries from one step to the next, as it was at a step's start.</summary>
    private readonly record struct ForwardState(double Time, double BoostUntil, double Boost, double? Coast, int Piece0, int Effect0, int Gate0,
        (double V0, double S0, double S1, double Keep)? OnWall, int StuckAt, int Flights, int Problems, int Grounded, int TooFast);

    /// <summary>What a flight found in the grid (the pieces' cells, the area walls): a later run reuses it only if the grid still says so.</summary>
    private sealed record FlightLookups(bool NoSolid, bool NoWalls, (bool Wall, GridCell Cell, int Found)[] Cells)
    {
        public bool Holds(IReadOnlyDictionary<GridCell, int>? solid, IReadOnlyDictionary<GridCell, int>? walls)
        {
            if (NoSolid != solid is null || NoWalls != walls is null)
                return false;
            foreach (var (wall, cell, found) in Cells)
                if (((wall ? walls : solid)!.TryGetValue(cell, out var now) ? now : -1) != found)
                    return false;
            return true;
        }
    }

    /// <summary>A piece as the passes read it.</summary>
    private struct PieceInput
    {
        public CatalogBlock Block;
        public PieceKind Kind;
        public int First;
        public bool Area, Shift, Higher, JumpFrom, Prefab;
        public string? EntryBlock;

        // What follows from those:
        public BlockPhysics? Physics;
        /// <summary>The block's measured top speed (km/h), if it has one.</summary>
        public double? MaxKmh;
        /// <summary>Its road's acceleration, grip and what cornering costs (dirt has its own, decision 223; not where a measured top speed replaces the grip formula: the share of the grip used isn't known there).</summary>
        public PhysicsCurve Acceleration, Grip;
        public PhysicsCurve? Loss;
        /// <summary>The grade the car takes off at beyond the road's, when it leaves the piece through its upper road end and the block has a launch.</summary>
        public double? Launch;
        /// <summary>The speed (km/h) its entry block must be entered at, if it has one. A piece whose wall run starts at its entry on the same block (a road loop) has it judged there.</summary>
        public double? EntryMin;
    }

    /// <summary>
    /// The last run on this thread: its inputs, worked out per point and piece, and what each round of it found (per <see cref="BoostCase"/>). The next
    /// run's inputs are written over it from the first point that differs on (decision 239), so a run costs what is new.
    /// </summary>
    private sealed class KeptRun
    {
        /// <summary>The run went through: the next may build on it.</summary>
        public bool Whole;
        private PhysicsTable? physics;
        private double startKmh;
        private int count, n;
        /// <summary>The line's points (the first <see cref="n"/>; not changed before the run after the next).</summary>
        private LinePoint[] points = [];
        private readonly List<(int Piece, int First, int Last)> gates = [];
        private readonly List<(int Piece, int First, int Last, double Below, double Above)> rings = [];
        // How many pieces, and how many points, before each one drive onto a turbo whose strength varies.
        private int variesFrom = int.MaxValue;

        public PieceInput[] Pieces = [];
        /// <summary>Speed limit at every point (m/s).</summary>
        public double[] Limit = [];
        /// <summary>
        /// A pipe loop's line only carries the car across its cells (task 10.7a): where its block has a measured path (wallPath), each step of the run
        /// counts that much longer for the time (the car goes up and over the top). The path grows by wallClimb metres per metre the run climbs or
        /// drops (task 10.7j: a lane swap's). And each step of a ride takes wallTime times longer than its speed gives (task 10.3b: a road loop's dips at the top).
        /// </summary>
        public double[] Stretch = [], Slower = [];
        /// <summary>
        /// On a stunt's wall the driver doesn't brake (decision 237): how many times the next point's speed the car has at a point there (it loses
        /// wallExit evenly, in v², along the run); 0 = off the wall, where it can brake. Nor does it brake before a stunt below the speed the stunt
        /// must be entered at (m/s); 0 = no such speed.
        /// </summary>
        public double[] Hold = [], KeepUp = [];
        /// <summary>The walled rides, in driving order: their first and last point.</summary>
        public readonly List<(int From, int To)> WallRuns = [];
        /// <summary>What the rounds correct: where the car can't brake, how fast it may go over a crest (infinite = as fast as it likes), and which points of both are set.</summary>
        public bool[] NoBrake = [];
        public double[] CrestMax = [];
        /// <summary>What a round's braking points were before the run now worked them out again (from the first that differs on).</summary>
        public double[] BackBefore = [];
        public readonly List<(int From, int To)> Corrections = [];
        public bool[] Barriers = [];
        private bool[] nearWall = [];
        private int[] before = [], after = [];
        public readonly List<RoundState>[] Rounds = [[], [], []];

        /// <summary>Whether the car drives onto a turbo whose strength varies (a roulette).</summary>
        public bool BoostVaries => variesFrom < n;

        // The metres of each piece, and how many of the first pieces have them.
        private double[] metres = [];
        private int measured;

        /// <summary>The metres the car drives on each piece: they depend on the line only, not on its speed.</summary>
        public ReadOnlySpan<double> MetresPerPiece()
        {
            if (metres.Length < count)
                Array.Resize(ref metres, Pieces.Length);
            for (; measured < count; measured++)
            {
                var last = measured + 1 < count ? Pieces[measured + 1].First : n - 1;
                var sum = 0.0;
                for (var i = Pieces[measured].First; i < last; i++)
                {
                    var (d, _) = Step(points[i], points[i + 1]);
                    sum += d * Stretch[i];
                }
                metres[measured] = sum;
            }
            return metres.AsSpan(0, count);
        }

        public void ClearCorrections()
        {
            foreach (var (from, to) in Corrections)
            {
                CrestMax[from] = double.PositiveInfinity;
                Array.Clear(NoBrake, from, to - from + 1);
            }
            Corrections.Clear();
        }

        /// <summary>Room for <paramref name="size"/> points, keeping what is there.</summary>
        private void Ensure(int size)
        {
            if (Limit.Length >= size)
                return;
            size = Math.Max(size, Limit.Length * 2);
            Array.Resize(ref Limit, size);
            Array.Resize(ref Stretch, size);
            Array.Resize(ref Slower, size);
            Array.Resize(ref Hold, size);
            Array.Resize(ref KeepUp, size);
            Array.Resize(ref NoBrake, size);
            Array.Resize(ref BackBefore, size);
            Array.Resize(ref nearWall, size);
            Array.Resize(ref before, size);
            Array.Resize(ref after, size);
            var had = CrestMax.Length;
            Array.Resize(ref CrestMax, size);
            Array.Fill(CrestMax, double.PositiveInfinity, had, size - had);
        }

        /// <summary>
        /// Takes a new run's inputs over, and marks in every round the first point whose inputs may differ from the last run's: the point itself, the pieces and
        /// gates it lies in (a piece counts from its first point), its limits, or what a wall ride does there; 0 when nothing can be reused.
        /// </summary>
        public void Update(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable table, double start, IReadOnlyList<string>? entryBlocks, IReadOnlyList<bool>? prefabs)
        {
            var pts = line.PointArray;
            var (oldPoints, oldN, oldCount) = (points, n, count);
            // (the same array: the last run's line was written over, nothing is left to compare with)
            var usable = Whole && !ReferenceEquals(oldPoints, pts) && ReferenceEquals(physics, table) && Bits(startKmh) == Bits(start);
            Whole = false;
            (physics, startKmh, points, n, count) = (table, start, pts, line.PointCount, blocks.Count);
            Ensure(n);
            var same = 0;
            if (usable)
            {
                same = Math.Min(n, oldN);
                for (var i = ReferenceEquals(line.SameAs.From, oldPoints) ? line.SameAs.Count : 0; i < same; i++)
                    if (!SameBits(pts[i], oldPoints[i]))
                        same = i;
            }
            same = UpdatePieces(line, blocks, entryBlocks, prefabs, usable ? oldCount : 0, same);
            same = Math.Min(same, FirstDifference(line.GateArray, gates, static (a, b) => a == b, static g => g.First));
            same = Math.Min(same, FirstDifference(line.Rings, rings, static (a, b) => a.Piece == b.Piece && a.First == b.First && a.Last == b.Last
                && Bits(a.Below) == Bits(b.Below) && Bits(a.Above) == Bits(b.Above), static r => r.First));
            // (a turbo that varies counts from its piece's first point, or its own along an area's line)
            if (variesFrom >= same)
            {
                variesFrom = int.MaxValue;
                bool Varies(string id) => table.Block(id)?.TurboWeakest is not null;
                for (var piece = 0; piece < count && variesFrom == int.MaxValue; piece++)
                    if (Pieces[piece].Physics?.TurboWeakest is not null)
                        variesFrom = Pieces[piece].First;
                for (var i = same; i < Math.Min(n, variesFrom); i++)
                    if (pts[i].Effect is { } id && Varies(id))
                        variesFrom = i;
            }
            var limits = UpdateLimits(line, oldPoints, oldN, same);
            same = Math.Min(limits, UpdateRides(same));
            while (measured > 0 && !(measured < count && Pieces[measured].First < same))
                measured--;
            foreach (var rounds in Rounds)
                foreach (var round in rounds)
                    (round.Valid, round.BrakesValid) = (Math.Min(round.Valid, same), Math.Min(round.BrakesValid, same));
        }

        /// <summary>The pieces; returns <paramref name="same"/>, or the first point before it of a piece that isn't the last run's (its first <paramref name="known"/> pieces can be).</summary>
        private int UpdatePieces(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<string>? entryBlocks, IReadOnlyList<bool>? prefabs, int known, int same)
        {
            if (Pieces.Length < count)
            {
                Array.Resize(ref Pieces, Math.Max(count, 2 * Pieces.Length));
                Array.Resize(ref Barriers, Pieces.Length);
            }
            var (table, pts) = (physics!, points);
            var (kinds, first, areas, shifts, higher, jumps) = (line.KindArray, line.FirstPointArray, line.AreaArray, line.ShiftArray, line.HigherArray, line.Jumps);
            var jump = 0;
            for (var k = 0; k < count; k++)
            {
                ref var p = ref Pieces[k];
                var (block, entryBlock, prefab) = (blocks[k], entryBlocks?[k], prefabs?[k] == true);
                // A piece that ends at a jump (a ramp's lip, task 9.5): the car takes off at its exit, so its
                // modelled rise (a smooth curve up to the lip, which bends over at the end) starts no crest flight.
                while (jump < jumps.Count && jumps[jump].Piece < k)
                    jump++;
                var jumpFrom = jump < jumps.Count && jumps[jump].Piece == k;
                var kept = k < known;
                if (kept && ReferenceEquals(p.Block, block) && p.Kind == kinds[k] && p.First == first[k] && p.Area == areas[k] && p.Shift == shifts[k] && p.Higher == higher[k]
                    && p.JumpFrom == jumpFrom && p.Prefab == prefab && p.EntryBlock == entryBlock && first[k] < same)
                    continue;
                same = Math.Min(same, kept ? Math.Min(p.First, first[k]) : first[k]);
                var facts = table.Block(block.Id);
                var id = entryBlock ?? block.Id;
                var max = facts?.MaxSpeed?.Value;
                p = new PieceInput
                {
                    Block = block, Kind = kinds[k], First = first[k], Area = areas[k], Shift = shifts[k], Higher = higher[k], JumpFrom = jumpFrom, Prefab = prefab, EntryBlock = entryBlock,
                    Physics = facts, MaxKmh = max, Acceleration = table.AccelerationOn(block.Id), Grip = table.CornerGripOn(block.Id), Loss = max is null ? table.CorneringLossOn(block.Id) : null,
                    Launch = higher[k] ? facts?.Launch?.Value : null,
                    EntryMin = pts[first[k]].Wall != id ? table.Block(id)?.MinEntrySpeed?.Value : null,
                };
            }
            if (count < known)
                same = Math.Min(same, Pieces[count].First);
            return same;
        }

        /// <summary>The speed limits; returns <paramref name="same"/>, or the first point before it whose limit differs from the last run's (its points: <paramref name="oldPoints"/>).</summary>
        private int UpdateLimits(DrivingLine line, LinePoint[] oldPoints, int oldN, int same)
        {
            var (table, pts, limit) = (physics!, points, Limit);
            var vMax = table.MaxSpeed / PhysicsTable.KmhPerMs;
            var margin = table.Margins.CurveSpeed.Value;
            // A block's measured top speed (km/h) as the speed limit (m/s) of its points: with the curve-speed margin.
            double BlockLimit(double maxKmh) => Math.Min(vMax, margin * maxKmh / PhysicsTable.KmhPerMs);
            // The grip formula is solved once per radius: a curve's points mostly share one (task 11.1).
            var (lastRadius, lastCurveSpeed, lastGrip) = (double.NaN, 0.0, table.CornerGrip);
            // A walled turn (task 10.5): the wall holds the car, so no grip limit on it, nor where the
            // racing line bends into it and out of it on the same piece (the car rides the pipes' foot there), nor where
            // it comes over from its lane and goes back (it drifts across, task 10.5d). A wall run that starts at its piece's
            // entry or ends at its exit (a road pipe loop, task 10.7d) holds the car on the next or previous piece as well.
            // Not on a curve of its own there (decision 235): a corner right before or after a stunt is taken at its grip like any other.
            var kinds = line.KindArray;
            bool OwnCurve(int piece) => kinds[piece] == PieceKind.Curve;
            var reach = table.LineSmoothing.Value * DrivingLine.SmoothingPasses;
            // A point's limit depends only on the points up to reach metres away (and the next one): where they all lie before
            // the first point that differs from the last run's (in either run), it is the last run's (task 11.5).
            var from = 0;
            if (same > 0)
            {
                var differs = Math.Min(same < n ? pts[same].S : double.PositiveInfinity, same < oldN ? oldPoints[same].S : double.PositiveInfinity);
                from = same - 1;
                while (from > 0 && !(differs - pts[from - 1].S > reach))
                    from--;
            }
            // (a wall or curve further back than reach from the first point worked out counts as none)
            var (lastWall0, lastCurve0) = (-1, -1);
            for (var j = from - 1; j >= 0 && pts[from].S - pts[j].S <= reach && (lastWall0 < 0 || lastCurve0 < 0); j--)
            {
                if (lastWall0 < 0 && pts[j].Wall is not null)
                    lastWall0 = j;
                if (lastCurve0 < 0 && kinds[pts[j].Piece] == PieceKind.Curve)
                    lastCurve0 = j;
            }
            for (int i = from, lastWall = lastWall0; i < n; i++)
            {
                if (pts[i].Wall is not null)
                    lastWall = i;
                nearWall[i] = pts[i].Ride || lastWall >= 0 && (pts[lastWall].Piece == pts[i].Piece || !OwnCurve(pts[i].Piece) && lastWall + 1 < n && pts[lastWall + 1].Piece != pts[lastWall].Piece)
                    && pts[i].S - pts[lastWall].S <= reach;
            }
            for (int i = n - 1, nextWall = -1; i >= from; i--)
            {
                if (pts[i].Wall is not null)
                    nextWall = i;
                nearWall[i] |= nextWall >= 0 && (pts[nextWall].Piece == pts[i].Piece || !OwnCurve(pts[i].Piece) && nextWall > 0 && pts[nextWall - 1].Piece != pts[nextWall].Piece)
                    && pts[nextWall].S - pts[i].S <= reach;
            }
            for (int i = from, lastCurve = lastCurve0; i < n; i++)
                before[i] = lastCurve = kinds[pts[i].Piece] == PieceKind.Curve ? i : lastCurve;
            for (int i = n - 1, nextCurve = -1; i >= from; i--)
                after[i] = nextCurve = kinds[pts[i].Piece] == PieceKind.Curve ? i : nextCurve;
            var first = same;
            for (var i = from; i < n; i++)
            {
                ref readonly var p = ref pts[i];
                ref readonly var piece = ref Pieces[p.Piece];
                var l = vMax;
                // A block's measured top speed replaces the grip formula there (banked curves hold the
                // car far better than flat grip, decision 90).
                if (piece.MaxKmh is { } max)
                    l = BlockLimit(max);
                else if (p.TurnRadius > 0 && !nearWall[i])
                {
                    if (p.TurnRadius != lastRadius || !ReferenceEquals(piece.Grip, lastGrip))
                        (lastRadius, lastCurveSpeed, lastGrip) = (p.TurnRadius, KnownCurveSpeed(piece.Grip, p.TurnRadius), piece.Grip);
                    l = Math.Min(l, margin * lastCurveSpeed);
                    // The racing line starts a curve's bend on the plain road before it (and ends it after):
                    // there the nearest curve's own limit applies, so a banked corner's measured top speed
                    // reaches onto its neighbours instead of the flat grip formula (task 7.9: in the replays
                    // drivers are as fast on the block before a banked corner as in it).
                    // It only ever raises the limit there (decision 211): where the line barely bends yet, the grip formula allows more
                    // than the curve itself, and a launch before a curve must not count as braked for it.
                    if (piece.Kind != PieceKind.Curve)
                    {
                        var (b, a) = (before[i], after[i]);
                        var nearest = b < 0 ? a : a < 0 ? b : p.S - pts[b].S <= pts[a].S - p.S ? b : a;
                        if (nearest >= 0 && Math.Abs(pts[nearest].S - p.S) <= reach && Pieces[pts[nearest].Piece].MaxKmh is { } curveMax)
                            l = Math.Max(l, BlockLimit(curveMax));
                    }
                }
                if (i < first && Bits(l) != Bits(limit[i]))
                    first = i;
                limit[i] = l;
            }
            return first;
        }

        /// <summary>The walled rides and what they do to the points on them; returns the first point worked out again (at most <paramref name="same"/>).</summary>
        private int UpdateRides(int same)
        {
            var (table, pts) = (physics!, points);
            // A ride is the last run's if all its points and the one after it are.
            var from = same;
            while (WallRuns.Count > 0 && WallRuns[^1].To + 1 >= same)
            {
                from = Math.Min(from, WallRuns[^1].From);
                WallRuns.RemoveAt(WallRuns.Count - 1);
            }
            Array.Fill(Stretch, 1.0, from, n - from);
            Array.Fill(Slower, 1.0, from, n - from);
            Array.Clear(Hold, from, n - from);
            Array.Clear(KeepUp, from, n - from);
            double Needed(double minKmh) => minKmh * table.Margins.MinSpeed / PhysicsTable.KmhPerMs;
            for (var i = from; i < n; i++)
            {
                if (!WallRun(pts, n, i, out var end))
                    continue;
                WallRuns.Add((i, end));
                var facts = table.Block(pts[i].Wall!);
                if (facts?.WallTime is { } runTime)
                    for (var k = i; k < end; k++)
                        Slower[k] = runTime.Value;
                if (facts?.WallPath is { } runPath)
                {
                    // Spread over the run's sloped length, the length its steps are counted along: a loop that climbs
                    // (a gap loop, 5–8 levels over 2 cells) takes wallPath in all, not wallPath × slope (task 10.7g).
                    var runLength = 0.0;
                    for (var k = i; k < end; k++)
                        runLength += Step(pts[k], pts[k + 1]).Distance;
                    var path = runPath.Value + (facts.WallClimb?.Value ?? 0) * Math.Abs(pts[end].Height - pts[i].Height);
                    if (runLength > 0)
                        for (var k = i; k < end; k++)
                            Stretch[k] = Math.Max(1, path / runLength);
                }
                if (facts?.MinEntrySpeed is { } wallMin)
                    KeepUp[i] = Needed(wallMin);
                var length = pts[end].S - pts[i].S;
                if (length > 0)
                {
                    var keep = facts?.WallExit?.Value ?? 1;
                    for (var k = i; k < end; k++)
                        Hold[k] = WallShare((pts[k].S - pts[i].S) / length, keep) / WallShare((pts[k + 1].S - pts[i].S) / length, keep);
                    if (end + 1 < n && pts[end + 1].Wall is not null)
                        Hold[end] = 1;
                }
                i = end;
            }
            for (var piece = count - 1; piece >= 0 && Pieces[piece].First >= from; piece--)
                if (Pieces[piece].EntryMin is { } entryMin)
                    KeepUp[Pieces[piece].First] = Math.Max(KeepUp[Pieces[piece].First], Needed(entryMin));
            return from;
        }

        /// <summary>
        /// Where a list first differs from the last run's: the point (<paramref name="first"/>) at which the first entry that isn't <paramref name="equal"/> starts
        /// (the earlier of the two entries, where one list has run out); <see cref="int.MaxValue"/> if they are the same. The last run's becomes this one.
        /// </summary>
        private static int FirstDifference<T>(IReadOnlyList<T> now, List<T> before, Func<T, T, bool> equal, Func<T, int> first)
        {
            var i = 0;
            while (i < now.Count && i < before.Count && equal(now[i], before[i]))
                i++;
            if (i == now.Count && i == before.Count)
                return int.MaxValue;
            var differs = Math.Min(i < now.Count ? first(now[i]) : int.MaxValue, i < before.Count ? first(before[i]) : int.MaxValue);
            before.RemoveRange(i, before.Count - i);
            for (; i < now.Count; i++)
                before.Add(now[i]);
            return differs;
        }
    }

    [ThreadStatic] private static KeptRun? Kept;

    /// <summary>One round of a run: its braking points, both passes, and the forward pass's state at every step.</summary>
    private sealed class RoundState
    {
        /// <summary>Up to which point the inputs of the last run that came to this round are still the current ones.</summary>
        public int Valid;
        /// <summary>The same for what only its braking points depend on: also what the rounds before it corrected.</summary>
        public int BrakesValid;
        public int Barriers;
        public bool[] Barrier = [];
        public double[] Back = [], V = [];
        public bool[] BoostOver = [], Airborne = [];
        public int Steps;
        /// <summary>Per step: the point it starts at, the furthest point the steps before it read, and the state it starts with.</summary>
        public int[] Starts = [], ReadBefore = [];
        public ForwardState[] Saved = [];
        public List<Flight> Flights = [];
        /// <summary>Per flight: the point it takes off at, and what it found in the grid.</summary>
        public List<int> FlightFrom = [];
        public List<FlightLookups?> Lookups = [];
        public List<PhysicsProblem> Problems = [];
        public List<int> Grounded = [];
        public List<(int, int, double)> TooFast = [];
        /// <summary>The rule checks per piece: its speeds, the driving time, length and rule breaks up to and with it, and whether a flight hits it.</summary>
        public List<PieceSpeed> PieceSpeeds = [];
        public List<(double Seconds, double Metres, int Problems)> PieceTotals = [];
        public List<PhysicsProblem> PieceProblems = [];
        public bool[] Hit = [];

        /// <summary>What the round corrected for the next ones: the flights that landed too fast or too steeply.</summary>
        private readonly List<(int From, int To, double Max)> corrections = [];

        /// <summary>
        /// The round is over: what it corrects (nothing unless <paramref name="corrects"/>), and the first point at which that differs from what it
        /// corrected before; <see cref="int.MaxValue"/> if it doesn't.
        /// </summary>
        public int Corrected(bool corrects)
        {
            var now = corrects ? TooFast.Count : 0;
            var i = 0;
            while (i < now && i < corrections.Count && TooFast[i].Item1 == corrections[i].From && TooFast[i].Item2 == corrections[i].To && Bits(TooFast[i].Item3) == Bits(corrections[i].Max))
                i++;
            var differs = int.MaxValue;
            for (var k = i; k < corrections.Count; k++)
                differs = Math.Min(differs, corrections[k].From);
            corrections.RemoveRange(i, corrections.Count - i);
            for (; i < now; i++)
            {
                differs = Math.Min(differs, TooFast[i].Item1);
                corrections.Add(TooFast[i]);
            }
            return differs;
        }

        /// <summary>Room for <paramref name="n"/> points and <paramref name="pieces"/> pieces, keeping what is there.</summary>
        public void Ensure(int n, int pieces)
        {
            if (Barrier.Length < pieces)
                Array.Resize(ref Barrier, Math.Max(pieces, 2 * Barrier.Length));
            if (Back.Length >= n)
                return;
            var size = Math.Max(n, Back.Length * 2);
            Array.Resize(ref Back, size);
            Array.Resize(ref V, size);
            Array.Resize(ref BoostOver, size);
            Array.Resize(ref Airborne, size);
            Array.Resize(ref Starts, size);
            Array.Resize(ref ReadBefore, size);
            Array.Resize(ref Saved, size);
        }

        /// <summary>
        /// The last step of this round a run can resume at when its inputs are the same before point <paramref name="same"/>:
        /// every step before it read only points before that. -1 = none.
        /// </summary>
        public int ResumeAt(int same)
        {
            int lo = 0, hi = Steps - 1, found = -1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                if (ReadBefore[mid] < same)
                    (found, lo) = (mid, mid + 1);
                else
                    hi = mid - 1;
            }
            return found;
        }

        /// <summary>
        /// The last step of this round a run can resume at when its inputs are the same before point <paramref name="same"/> but its braking points only before
        /// <paramref name="firstBrake"/> (<paramref name="before"/>: what they were): most only move where the car is far too slow to brake, and
        /// a step it drove more slowly than both the old and the new one goes as it went (decision 239). -1 = none.
        /// </summary>
        public int ResumeAt(int same, int firstBrake, double[] before)
        {
            var last = same > 0 ? ResumeAt(same) : -1;
            if (last < 0 || firstBrake >= same)
                return last;
            // (one that isn't reached: with the car at the old one it may have braked for it)
            bool Below(int j) => j < firstBrake || V[j] < before[j] && V[j] <= Back[j];
            if (!Below(0))
                return -1;
            var step = Math.Max(0, firstBrake > 0 ? ResumeAt(firstBrake) : 0);
            for (; step < last; step++)
            {
                var to = Starts[step + 1];
                if (Saved[step + 1].Flights > Saved[step].Flights)
                {
                    // A flight looks at the braking points it lands before: whether the car comes down faster than they allow.
                    var fine = true;
                    for (var j = to + 1; j <= ReadBefore[step + 1] && fine; j++)
                        fine = V[to] <= Back[j] && (j < firstBrake || V[to] <= before[j]);
                    if (!fine && ReadBefore[step + 1] >= firstBrake)
                        break;
                }
                // (a ride on a wall doesn't brake)
                else if (Saved[step + 1].OnWall is null && !Below(to))
                    break;
            }
            return step;
        }

        /// <summary>Keeps the first <paramref name="step"/> steps and what they found (-1: nothing), to go on from there.</summary>
        public void Resume(int step)
        {
            var state = step >= 0 ? Saved[step] : default;
            Steps = Math.Max(0, step);
            Flights.RemoveRange(state.Flights, Flights.Count - state.Flights);
            FlightFrom.RemoveRange(state.Flights, FlightFrom.Count - state.Flights);
            Lookups.RemoveRange(state.Flights, Lookups.Count - state.Flights);
            Problems.RemoveRange(state.Problems, Problems.Count - state.Problems);
            Grounded.RemoveRange(state.Grounded, Grounded.Count - state.Grounded);
            TooFast.RemoveRange(state.TooFast, TooFast.Count - state.TooFast);
        }
    }
    /// <summary>Whether two line points are the same down to the bit (a −0 and a 0 can lead elsewhere).</summary>
    private static bool SameBits(in LinePoint a, in LinePoint b) =>
        a.Piece == b.Piece && Bits(a.S) == Bits(b.S) && Bits(a.Height) == Bits(b.Height) && Bits(a.Grade) == Bits(b.Grade)
        && Bits(a.Curvature) == Bits(b.Curvature) && Bits(a.TurnRadius) == Bits(b.TurnRadius) && a.Effect == b.Effect && a.Gap == b.Gap
        && Bits(a.X) == Bits(b.X) && Bits(a.Z) == Bits(b.Z) && a.Wall == b.Wall && a.Ride == b.Ride;

    private static long Bits(double v) => BitConverter.DoubleToInt64Bits(v);
}
