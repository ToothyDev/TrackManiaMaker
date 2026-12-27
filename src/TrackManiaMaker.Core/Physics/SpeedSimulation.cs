using System.Runtime.InteropServices;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// Simulates a "natural" run along a <see cref="DrivingLine"/> (task 7.2, decision 76), a
/// pure function of the line and the physics table:
/// <list type="bullet">
/// <item>the driver starts standing still and keeps full throttle
///   (<see cref="PhysicsTable.Acceleration"/> minus the slope's pull,
///   <see cref="PhysicsTable.AlongSlopeGravity"/> × its sine, decision 102); a turbo gives its
///   boost acceleration for its boost time, and after a free wheel block the engine is off
///   (the car coasts) until the next checkpoint (decision 89); braking during a boost only
///   takes the braking minus the boost off, and the driver doesn't brake before a turbo for what
///   lies after its boost (decision 126), so a turbo right before a tight turn fails; where the
///   boost keeps the car faster than the driver aimed for, a curve is judged by its limit
///   without the curve-speed margin;</item>
/// <item>they brake (<see cref="PhysicsTable.Braking"/>) as late as possible so that every
///   curve is taken at its limit — the sideways grip over the driven radius, times the
///   curve-speed margin — or at a block's measured <c>maxSpeed</c>, which also holds on the
///   plain road next to it where the racing line already bends into it (task 7.9);</item>
/// <item>they don't brake for crests: where the road bends down faster than gravity can pull
///   the car along (speed² × curvature &gt; gravity), the car flies; in the air it can't
///   brake or steer, and after landing it keeps its speed along the road;</item>
/// <item>they never brake before a launch for what lies beyond it (task 8.14: none of 102 fast
///   platform-to-road passes in the replays did): the launch is taken at full speed, unless
///   the car is too slow to fly there;</item>
/// <item>they never brake on a stunt's wall (decision 237): the car keeps its measured share of the speed there. They slow
///   down before the stunt for what lies beyond it, but not below its minimum entry speed;</item>
/// <item>a flight that passes over a curve or a diagonal, or lands closer to one than the landing
///   clearance, breaks a rule, and so does one that passes over road it would have to steer
///   or brake for, or lands with too little road left to brake down to what follows (after
///   the landing clearance), and so does one that passes a checkpoint or the finish higher
///   than the gate, and so does any flight taking off inside a platform area (decision 105: the
///   car must stay on the floor there); so does arriving at a curve too fast (after a flight), a block entered
///   slower than its minimum speed, or a climb the car can't make.</item>
/// <item>where a piece's exit leads into a gap (task 9.5, decision 124), the car takes off there at
///   the exit's grade and flies, at full throttle as over a launch: the driver doesn't brake before
///   it for what lies beyond. It must reach the road after the gap even at the <c>jumpSpeed</c>
///   share of its speed (<c>jump-short</c>), meet the road it lands on no steeper than
///   <c>landingAngle</c> (<c>jump-landing</c>) and fly through no cell another piece fills
///   (<c>jump-blocked</c>); the rules for flights above judge the rest. A ring checkpoint on the
///   flight (task 9.17) has no road: the car flies through it, and must pass through its opening
///   at its speed and at the <c>jumpSpeed</c> share of it (<c>jump-ring</c>).</item>
/// <item>a car that slows to a stop on a climb is <c>stuck</c>: it never gets past that point, so no flight and no rule behind it
///   is reported (issue #113).</item>
/// <item>where the car drives onto a turbo whose strength varies (a roulette, issue #36, decision 220), the
///   track is run three times, with all of them at their typical, weakest and strongest: the speeds and the
///   time are the typical run's, but no run may break a rule.</item>
/// </list>
/// </summary>
public static partial class SpeedSimulation
{
    /// <summary>Speed differences below this (km/h) are rounding, not rule breaks.</summary>
    public const double ToleranceKmh = 0.5;

    /// <summary>How often the run is redone with the driver braking before crest flights that landed too fast.</summary>
    private const int MaxRounds = 8;

    /// <summary>Speeds (m/s) at or below this are standing still: no time passes over a step, and a car that slows to it is stuck.</summary>
    private const double Standstill = 1e-6;

    /// <param name="startKmh">Speed at the line's first point: 0 at the start; the generator
    /// passes the known speed when it simulates only the last pieces of a track.</param>
    /// <param name="entryBlocks">Per piece, the block whose <c>minEntrySpeed</c> applies: for a
    /// prefab, the block its entry road end is on (e.g. the first loop half); null = the piece's own.</param>
    /// <param name="solid">The grid cells the track's pieces fill, and which piece fills each: a jump
    /// over a gap must not fly into one (task 9.5). Null = not checked.</param>
    /// <param name="walls">The grid cells areas' border walls can stand in, and whose they are
    /// (<see cref="Areas.AreaBorders.WallCells"/>): a jump must not fly into one anywhere on its flight. Null = not checked.</param>
    /// <param name="prefabs">Per piece, whether it is a prefab simulated as one piece (a loop or wallride): its curve
    /// limit is only a rough guess, so a boost that keeps the car above it is not an error there (decision 126). Null = none.</param>
    public static SpeedProfile Run(
        DrivingLine line,
        IReadOnlyList<CatalogBlock> blocks,
        PhysicsTable physics,
        double startKmh = 0,
        IReadOnlyList<string>? entryBlocks = null,
        IReadOnlyDictionary<GridCell, int>? solid = null,
        IReadOnlyDictionary<GridCell, int>? walls = null,
        IReadOnlyList<bool>? prefabs = null)
    {
        var kept = Kept ??= [new(), new(), new()];
        var typical = Run(BoostCase.Typical, kept[(int)BoostCase.Typical], line, blocks, physics, startKmh, entryBlocks, solid, walls, prefabs);
        if (!BoostVaries(line, blocks, physics))
        {
            // A kept run is only good for the very next line: its points may be written over after that.
            kept[(int)BoostCase.Weakest].Forget();
            kept[(int)BoostCase.Strongest].Forget();
            return typical;
        }
        // Each rule break once: as the typical run breaks it, else the weakest, else the strongest.
        var problems = typical.Problems.ToList();
        foreach (var boost in (BoostCase[])[BoostCase.Weakest, BoostCase.Strongest])
            foreach (var p in Run(boost, kept[(int)boost], line, blocks, physics, startKmh, entryBlocks, solid, walls, prefabs).Problems)
                if (!problems.Any(q => q.Boost != boost && q.PieceIndex == p.PieceIndex && q.Kind == p.Kind))
                    problems.Add(p with { Boost = boost });
        return typical with { Problems = [.. problems.OrderBy(p => p.PieceIndex).ThenBy(p => p.Kind, StringComparer.Ordinal)] };
    }

    /// <summary>Whether the car drives onto a turbo whose strength varies (a roulette).</summary>
    private static bool BoostVaries(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable physics)
    {
        bool Varies(string id) => physics.Blocks.TryGetValue(id, out var b) && b.TurboWeakest is not null;
        for (var piece = 0; piece < blocks.Count; piece++)
            if (Varies(blocks[piece].Id))
                return true;
        var pts = line.PointArray;
        for (var i = 0; i < line.PointCount; i++)
            if (pts[i].Effect is { } id && Varies(id))
                return true;
        return false;
    }

    /// <summary>One run, with the turbos that vary boosting as in <paramref name="boostCase"/>.</summary>
    private static SpeedProfile Run(
        BoostCase boostCase,
        KeptRuns keptRuns,
        DrivingLine line,
        IReadOnlyList<CatalogBlock> blocks,
        PhysicsTable physics,
        double startKmh,
        IReadOnlyList<string>? entryBlocks,
        IReadOnlyDictionary<GridCell, int>? solid,
        IReadOnlyDictionary<GridCell, int>? walls,
        IReadOnlyList<bool>? prefabs)
    {
        var pts = line.PointArray;
        var n = line.PointCount;
        double g = physics.Gravity;
        var gs = physics.AlongSlopeGravity;
        double Brake(double ms) => physics.Braking.At(ms * PhysicsTable.KmhPerMs);
        var vMax = physics.MaxSpeed / PhysicsTable.KmhPerMs;
        var margin = physics.Margins.CurveSpeed.Value;
        // A block's measured top speed (km/h) as the speed limit (m/s) of its points: with the curve-speed margin.
        double BlockLimit(double maxKmh) => Math.Min(vMax, margin * maxKmh / PhysicsTable.KmhPerMs);
        // This run's inputs and passes are kept for the next run on this thread, which reuses what comes out the same (task 11.5).
        var (prior, run) = (keptRuns.Last, keptRuns.Spare ?? new RunState());
        (keptRuns.Last, keptRuns.Spare) = (null, null); // (should this run fail, nothing half made is reused)
        run.Ensure(n);
        (run.Physics, run.StartKmh, run.N) = (physics, startKmh, n);

        // A piece that ends at a jump (a ramp's lip, task 9.5): the car takes off at its exit, so its
        // modelled rise (a smooth curve up to the lip, which bends over at the end) starts no crest flight.
        var jumpsFrom = new bool[blocks.Count];
        foreach (var j in line.Jumps)
            jumpsFrom[j.Piece] = true;
        // What the passes read, to tell where the last run's work still holds.
        (run.Points, run.SameAs) = (pts, line.SameAs);
        run.Pieces.Clear();
        for (var piece = 0; piece < blocks.Count; piece++)
            run.Pieces.Add(new PieceInput(blocks[piece], line.Kinds[piece], line.FirstPoint[piece], line.Areas[piece], line.Shifts[piece],
                line.LeavesHigher[piece], jumpsFrom[piece], entryBlocks?[piece], prefabs?[piece]));
        run.Gates.Clear();
        run.Gates.AddRange(line.Gates);
        run.Rings.Clear();
        run.Rings.AddRange(line.Rings);
        var samePoints = run.SamePoints(prior);

        // Speed limit at every point (m/s). Each piece's measured top speed is looked up once, and
        // the grip formula solved once per radius: a curve's points mostly share one (task 11.1).
        var limit = run.Limit;
        var pieceMax = new double?[blocks.Count];
        for (var k = 0; k < blocks.Count; k++)
            pieceMax[k] = physics.Blocks.TryGetValue(blocks[k].Id, out var bp) && bp.MaxSpeed is { } m ? (double)m : null;
        // Dirt has its own acceleration and grip (decision 223): each piece's, looked up once.
        var accelerations = new PhysicsCurve[blocks.Count];
        var grips = new PhysicsCurve[blocks.Count];
        var losses = new PhysicsCurve?[blocks.Count];
        for (var k = 0; k < blocks.Count; k++)
        {
            (accelerations[k], grips[k]) = (physics.AccelerationOn(blocks[k].Id), physics.CornerGripOn(blocks[k].Id));
            // (not where a measured top speed replaces the grip formula: the share of the grip used isn't known there)
            losses[k] = pieceMax[k] is null ? physics.CorneringLossOn(blocks[k].Id) : null;
        }
        var (lastRadius, lastCurveSpeed, lastGrip) = (double.NaN, 0.0, physics.CornerGrip);
        // A walled turn (task 10.5): the wall holds the car, so no grip limit on it, nor where the
        // racing line bends into it and out of it on the same piece (the car rides the pipes' foot there), nor where
        // it comes over from its lane and goes back (it drifts across, task 10.5d). A wall run that starts at its piece's
        // entry or ends at its exit (a road pipe loop, task 10.7d) holds the car on the next or previous piece as well.
        // Not on a curve of its own there (decision 235): a corner right before or after a stunt is taken at its grip like any other.
        bool OwnCurve(int piece) => line.Kinds[piece] == PieceKind.Curve;
        var reach = physics.LineSmoothing.Value * DrivingLine.SmoothingPasses;
        // A point's limit depends only on the points up to reach metres away (and the next one): where they all lie before
        // the first point that differs from the last run's (in either run), it is the last run's (task 11.5).
        var keptLimits = 0;
        if (samePoints > 0)
        {
            var differs = Math.Min(samePoints < n ? pts[samePoints].S : double.PositiveInfinity,
                samePoints < prior!.N ? prior.Points[samePoints].S : double.PositiveInfinity);
            while (keptLimits + 1 < samePoints && differs - pts[keptLimits].S > reach)
                keptLimits++;
            Array.Copy(prior.Limit, limit, keptLimits);
        }
        // (a wall or curve further back than reach from the first point worked out counts as none)
        var (lastWall0, lastCurve0) = (-1, -1);
        for (var j = keptLimits - 1; j >= 0 && pts[keptLimits].S - pts[j].S <= reach && (lastWall0 < 0 || lastCurve0 < 0); j--)
        {
            if (lastWall0 < 0 && pts[j].Wall is not null)
                lastWall0 = j;
            if (lastCurve0 < 0 && line.Kinds[pts[j].Piece] == PieceKind.Curve)
                lastCurve0 = j;
        }
        var nearWall = run.NearWall;
        for (int i = keptLimits, lastWall = lastWall0; i < n; i++)
        {
            if (pts[i].Wall is not null)
                lastWall = i;
            nearWall[i] = pts[i].Ride || lastWall >= 0 && (pts[lastWall].Piece == pts[i].Piece || !OwnCurve(pts[i].Piece) && lastWall + 1 < n && pts[lastWall + 1].Piece != pts[lastWall].Piece)
                && pts[i].S - pts[lastWall].S <= reach;
        }
        for (int i = n - 1, nextWall = -1; i >= keptLimits; i--)
        {
            if (pts[i].Wall is not null)
                nextWall = i;
            nearWall[i] |= nextWall >= 0 && (pts[nextWall].Piece == pts[i].Piece || !OwnCurve(pts[i].Piece) && nextWall > 0 && pts[nextWall - 1].Piece != pts[nextWall].Piece)
                && pts[nextWall].S - pts[i].S <= reach;
        }
        for (var i = keptLimits; i < n; i++)
        {
            ref readonly var p = ref pts[i];
            var l = vMax;
            // A block's measured top speed replaces the grip formula there (banked curves hold the
            // car far better than flat grip, decision 90).
            if (pieceMax[p.Piece] is { } max)
                l = BlockLimit(max);
            else if (p.TurnRadius > 0 && !nearWall[i])
            {
                if (p.TurnRadius != lastRadius || !ReferenceEquals(grips[p.Piece], lastGrip))
                    (lastRadius, lastCurveSpeed, lastGrip) = (p.TurnRadius, KnownCurveSpeed(grips[p.Piece], p.TurnRadius), grips[p.Piece]);
                l = Math.Min(l, margin * lastCurveSpeed);
            }
            limit[i] = l;
        }

        // The racing line starts a curve's bend on the plain road before it (and ends it after):
        // there the nearest curve's own limit applies, so a banked corner's measured top speed
        // reaches onto its neighbours instead of the flat grip formula (task 7.9: in the replays
        // drivers are as fast on the block before a banked corner as in it).
        // It only ever raises the limit there (decision 211): where the line barely bends yet, the grip formula allows more
        // than the curve itself, and a launch before a curve must not count as braked for it.
        var (before, after) = (run.Before, run.After);
        for (int i = keptLimits, lastCurve = lastCurve0; i < n; i++)
            before[i] = lastCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : lastCurve;
        for (int i = n - 1, nextCurve = -1; i >= keptLimits; i--)
            after[i] = nextCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : nextCurve;
        for (var i = keptLimits; i < n; i++)
        {
            ref readonly var p = ref pts[i];
            if (p.TurnRadius <= 0 || pieceMax[p.Piece] is not null || line.Kinds[p.Piece] == PieceKind.Curve || nearWall[i])
                continue;
            var (b, a) = (before[i], after[i]);
            var nearest = b < 0 ? a : a < 0 ? b : p.S - pts[b].S <= pts[a].S - p.S ? b : a;
            if (nearest >= 0 && Math.Abs(pts[nearest].S - p.S) <= reach && pieceMax[pts[nearest].Piece] is { } max)
                limit[i] = Math.Max(limit[i], BlockLimit(max));
        }

        // The launches (decision 105): the driver doesn't brake before or in a launching block for
        // what lies beyond it (task 8.14; the bend of the next piece reaches back into it, but the
        // car is in the air there), unless the car turns out too slow to fly there.
        // Per piece, whether it launches the car (looked up once, not at every point, task 11.3).
        var launches = new bool[blocks.Count];
        for (var piece = 0; piece < blocks.Count; piece++)
            launches[piece] = Launches(line, blocks, physics, piece);
        var barriers = new bool[blocks.Count];
        for (var piece = 0; piece + 1 < blocks.Count; piece++)
            barriers[piece] = launches[piece];
        // A pipe loop's line only carries the car across its cells (task 10.7a): where its block has a measured path
        // (wallPath), each step of the run counts that much longer for the time (the car goes up and over the top).
        // The path grows by wallClimb metres per metre the run climbs or drops (task 10.7j: a lane swap's).
        var stretch = run.Stretch;
        Array.Fill(stretch, 1.0, 0, n);
        // And each step of a ride takes wallTime times longer than its speed gives (task 10.3b: a road loop's dips at the top).
        var slower = run.Slower;
        Array.Fill(slower, 1.0, 0, n);
        for (var i = 0; i < n; i++)
        {
            if (!WallRun(pts, n, i, out var end) || physics.Blocks.GetValueOrDefault(pts[i].Wall!) is not { } runPhysics)
                continue;
            if (runPhysics.WallTime is { } runTime)
                for (var k = i; k < end; k++)
                    slower[k] = runTime.Value;
            if (runPhysics.WallPath is not { } runPath)
                continue;
            // Spread over the run's sloped length, the length its steps are counted along: a loop that climbs
            // (a gap loop, 5–8 levels over 2 cells) takes wallPath in all, not wallPath × slope (task 10.7g).
            var runLength = 0.0;
            for (var k = i; k < end; k++)
                runLength += Step(pts[k], pts[k + 1]).Distance;
            var path = runPath.Value + (runPhysics.WallClimb?.Value ?? 0) * Math.Abs(pts[end].Height - pts[i].Height);
            if (runLength > 0)
                for (var k = i; k < end; k++)
                    stretch[k] = Math.Max(1, path / runLength);
        }
        // On a stunt's wall the driver doesn't brake (decision 237): how many times the next point's speed the car has at a point there
        // (it loses wallExit evenly, in v², along the run); 0 = off the wall, where it can brake.
        var hold = run.Hold;
        Array.Clear(hold, 0, n);
        // Nor does it brake before a stunt below the speed the stunt must be entered at (m/s); 0 = no such speed.
        var keepUp = run.KeepUp;
        Array.Clear(keepUp, 0, n);
        double Needed(double minKmh) => minKmh * physics.Margins.MinSpeed / PhysicsTable.KmhPerMs;
        for (var i = 0; i < n; i++)
        {
            if (!WallRun(pts, n, i, out var end))
                continue;
            var runPhysics = physics.Blocks.GetValueOrDefault(pts[i].Wall!);
            if (runPhysics?.MinEntrySpeed is { } wallMin)
                keepUp[i] = Needed(wallMin);
            var length = pts[end].S - pts[i].S;
            if (length <= 0)
                continue;
            var keep = runPhysics?.WallExit?.Value ?? 1;
            for (var k = i; k < end; k++)
                hold[k] = WallShare((pts[k].S - pts[i].S) / length, keep) / WallShare((pts[k + 1].S - pts[i].S) / length, keep);
            if (end + 1 < n && pts[end + 1].Wall is not null)
                hold[end] = 1;
        }
        for (var piece = 0; piece < blocks.Count; piece++)
            if (EntryMin(piece) is { } entryMin)
                keepUp[line.FirstPoint[piece]] = Math.Max(keepUp[line.FirstPoint[piece]], Needed(entryMin));
        // Points where the car can't brake: in the air, or settling after a landing (flights that
        // reached road too fast; the driver then brakes before the takeoff instead, task 8.14).
        var noBrake = run.NoBrake;
        Array.Clear(noBrake, 0, n);
        // The fastest the driver goes over a crest that would make the car land too steeply (decision 216).
        var crestMax = run.CrestMax;
        Array.Fill(crestMax, double.PositiveInfinity, 0, n);
        var sameInputs = run.SameLimits(prior, samePoints, keptLimits);

        double[] back = [];
        RoundState rs = null!;
        var same = 0;
        for (var round = 0; ; round++)
        {
            // The round works in the last run's round's storage, which still holds what that found (task 11.5).
            var reused = prior is not null && round < prior.RoundCount;
            rs = run.Take(prior, round, reused, n);
            run.RoundCount = round + 1;
            // Up to which point this round's inputs are the last run's (its braking points too).
            same = reused ? sameInputs : 0;
            for (var piece = 0; piece < blocks.Count && same > 0; piece++)
                if (piece >= rs.Barrier.Count || rs.Barrier[piece] != barriers[piece])
                    same = Math.Min(same, line.FirstPoint[piece]);
            rs.Barrier.Clear();
            for (var piece = 0; piece < blocks.Count; piece++)
                rs.Barrier.Add(barriers[piece]);
            for (var i = 0; i < same; i++)
                if (noBrake[i] != rs.NoBrake[i] || Bits(crestMax[i]) != Bits(rs.CrestMax[i]))
                    same = i;
            Array.Copy(noBrake, rs.NoBrake, n);
            Array.Copy(crestMax, rs.CrestMax, n);
            rs.N = n;

            // Backward pass: the fastest speed at each point from which the car can still brake
            // down to every later limit (assuming the wheels stay on the road). Each point's value depends only on the
            // next one's and its own inputs: where it meets the last run's value and nothing before differs, the rest
            // still holds the last run's values, which are this run's.
            back = rs.Back;
            var was = back[n - 1];
            back[n - 1] = limit[n - 1];
            var equal = n - 1 < same && Bits(back[n - 1]) == Bits(was);
            var backSame = equal ? n : n - 1;
            for (var i = n - 2; i >= 0 && !(i + 1 < same && equal); i--)
            {
                was = back[i];
                back[i] = BackAt(i);
                equal = i < same && Bits(back[i]) == Bits(was);
                if (!equal)
                    backSame = i;
            }
            same = Math.Min(same, backSame);
            var result = Forward();
            if (result.Grounded.Count > 0)
            {
                foreach (var grounded in result.Grounded)
                    barriers[grounded] = false;
                continue;
            }
            // A crest flight (not a launch) that reached road too fast or too steeply: the driver brakes before it.
            var more = false;
            if (round < MaxRounds)
                foreach (var (from, to, max) in result.TooFast)
                {
                    for (var j = from + 1; j <= to; j++)
                        more |= !noBrake[j] && (noBrake[j] = true);
                    if (max < crestMax[from])
                        (crestMax[from], more) = (max, true);
                }
            if (!more)
            {
                (keptRuns.Last, keptRuns.Spare) = (run, prior);
                return result.Profile;
            }
        }

        // The speed (km/h) a piece's entry block must be entered at, if it has one. A piece whose wall run starts at its entry on
        // the same block (a road loop) has it judged there.
        double? EntryMin(int piece)
        {
            var id = entryBlocks?[piece] ?? blocks[piece].Id;
            return pts[line.FirstPoint[piece]].Wall != id && physics.Blocks.TryGetValue(id, out var bp) && bp.MinEntrySpeed is { } min ? (double)min : null;
        }

        // What a car cornering on dirt loses of its acceleration: it slides (decision 223).
        double CorneringLoss(in LinePoint p, double speed) =>
            losses[p.Piece] is { } loss && p.TurnRadius > 0
                ? loss.At(speed * speed / p.TurnRadius / grips[p.Piece].At(speed * PhysicsTable.KmhPerMs))
                : 0;

        double BackAt(int i)
        {
            // Over a gap the car is in the air, and it takes off at full throttle (task 9.5).
            if (barriers[pts[i].Piece] || pts[i].Gap)
                return vMax;
            // On a wall the car can't brake: it must come in slower by what the ride costs it (decision 237).
            if (hold[i] > 0)
                return AtMost(i, back[i + 1] * hold[i]);
            if (noBrake[i + 1])
            {
                // No braking in the air, and falling adds speed: the car must take off slower
                // by what the drop gives it (task 7.9: a crest before a fast banked corner).
                var drop = pts[i].Height - pts[i + 1].Height;
                return AtMost(i, Math.Sqrt(Math.Max(0, back[i + 1] * back[i + 1] - 2 * g * Math.Max(0, drop))));
            }
            var (d, sin) = Step(pts[i], pts[i + 1]);
            return AtMost(i, Math.Sqrt(Math.Max(0, back[i + 1] * back[i + 1] + 2 * (Brake(back[i + 1]) + gs * sin) * d)));
        }

        // The speed at a point from which the car can slow to what comes later, but not below what a stunt there needs, nor above the point's own limits.
        double AtMost(int i, double slowable) => Math.Min(Math.Min(limit[i], crestMax[i]), Math.Max(keepUp[i], slowable));

        // Forward pass: full throttle, braking only where the backward pass says so, flights at crests.
        // Grounded = the launching pieces the car left without flying.
        // TooFast = the points from takeoff to the end of the landing clearance of crest flights
        // that reached road too fast, and the fastest (m/s) to take off at (infinite unless they landed too steeply).
        (SpeedProfile Profile, List<int> Grounded, List<(int From, int To, double Max)> TooFast) Forward()
        {
            var (grounded, tooFast, flights, problems) = (rs.Grounded, rs.TooFast, rs.Flights, rs.Problems);
            var v = rs.V;
            // Points where a boost kept the car faster than the driver meant to go (task 9.9): there
            // the curve-speed margin is used up and a curve is judged by its limit itself.
            var boostOver = rs.BoostOver;
            var airborne = rs.Airborne;
            var stuckAt = -1;
            var i0 = 0;
            double time = 0, boostUntil = 0, boost = 0; // boost = the turbo's strength while it lasts
            double? coast = null; // engine off after free wheel: the car's deceleration on flat road
            var piece0 = -1;
            var effect0 = 0;
            var gate0 = 0;
            // The walled turn the car is on (task 10.5): its speed going in, where it starts and ends (m), and the share kept.
            (double V0, double S0, double S1, double Keep)? onWall = null;
            // The furthest point the steps so far read (the start speed reads the backward pass's first value).
            var read = 0;

            // Resume the last run's pass at the last step it can be taken over from (task 11.5): the flights over gaps
            // before it must still find the same grid cells filled.
            var resumedAt = 0;
            var step = same > 0 ? rs.ResumeAt(same) : -1;
            for (var f = 0; step >= 0 && f < rs.Saved[step].Flights; f++)
                if (rs.Lookups[f] is { } lookups && !lookups.Holds(solid, walls))
                {
                    step = rs.ResumeAt(Math.Min(same, rs.FlightFrom[f]));
                    break;
                }
            rs.Resume(step);
            if (step >= 0)
            {
                var st = rs.Saved[step];
                (i0, read, resumedAt) = (rs.Starts[step], rs.ReadBefore[step], rs.Starts[step]);
                (time, boostUntil, boost, coast, piece0, effect0, gate0, onWall, stuckAt) =
                    (st.Time, st.BoostUntil, st.Boost, st.Coast, st.Piece0, st.Effect0, st.Gate0, st.OnWall, st.StuckAt);
            }
            else
                v[0] = Math.Min(startKmh / PhysicsTable.KmhPerMs, back[0]);
            Array.Clear(boostOver, i0 + 1, n - i0 - 1);
            Array.Clear(airborne, i0 + 1, n - i0 - 1);
            if (i0 == 0)
                (boostOver[0], airborne[0]) = (false, false);

            while (i0 < n - 1)
            {
                (rs.Starts[rs.Steps], rs.ReadBefore[rs.Steps]) = (i0, read);
                rs.Saved[rs.Steps++] = new ForwardState(time, boostUntil, boost, coast, piece0, effect0, gate0, onWall, stuckAt,
                    flights.Count, problems.Count, grounded.Count, tooFast.Count);
                read = Math.Max(read, i0 + 1);
                ref readonly var p = ref pts[i0];
                var speed = v[i0];

                // Entering pieces (a flight may skip some): a checkpoint turns the engine back on,
                // a turbo or free wheel the car drives onto starts its effect (decision 89).
                for (var piece = piece0 + 1; piece <= p.Piece; piece++)
                {
                    if (blocks[piece].Role == BlockRole.Checkpoint)
                        coast = null;
                    if (piece != p.Piece || !physics.Blocks.TryGetValue(blocks[piece].Id, out var effect))
                        continue;
                    if (effect.TurboAt(boostCase) is { } strength && physics.Turbo is { } turbo)
                        (boost, boostUntil) = (strength, time + turbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                    if (effect.FreeWheel is { } fw)
                        coast = fw;
                }
                piece0 = Math.Max(piece0, p.Piece);
                // A block along an area's line (a turbo strip, decision 97); a flight may have skipped some.
                for (; effect0 <= i0; effect0++)
                    if (pts[effect0].Effect is { } id && physics.Blocks.TryGetValue(id, out var along)
                        && along.TurboAt(boostCase) is { } alongStrength && physics.Turbo is { } alongTurbo)
                        (boost, boostUntil) = (alongStrength, time + alongTurbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                // A checkpoint inside an area (decision 104) turns the engine back on too; a flight may have skipped it.
                for (; gate0 < line.Gates.Count && line.Gates[gate0].First <= i0; gate0++)
                    if (line.Kinds[line.Gates[gate0].Piece] != PieceKind.Gate)
                        coast = null;

                // A launch (decision 105): leaving a block through its upper road end at its launch grade;
                // inside such a block the measured launch replaces the crest of the modelled rise.
                var launch = LaunchAt(line, blocks, physics, i0);
                // A gap (task 9.5): the car takes off at the piece's exit, at the exit's grade (and
                // the block's launch, if it has one).
                var jump = p.Gap && (i0 == 0 || !pts[i0 - 1].Gap);
                if (jump)
                    launch = (p.Grade + (launches[p.Piece] ? LaunchGrade(blocks, physics, p.Piece) : 0), p.Piece);
                // (On a wall or a pipe loop the wall holds the car: a loop's climb starts no crest flight, task 10.7a.)
                if (launch is not null || (i0 > 0 && !p.Gap && p.Wall is null && !jumpsFrom[p.Piece] && !launches[p.Piece]
                    && p.Curvature < 0 && speed * speed * -p.Curvature > g / Math.Sqrt(1 + p.Grade * p.Grade)))
                {
                    var flight = Fly(line, blocks, physics, i0, speed, airborne, v, limit, back, out var flightRead, out var lookups, launch, jump, solid, walls);
                    read = Math.Max(read, flightRead);
                    if (flight is null && launch is { Piece: var launcher } && barriers[launcher])
                        grounded.Add(launcher);
                    if (flight is not null)
                    {
                        var f = flight.Value.Flight;
                        flights.Add(f);
                        rs.FlightFrom.Add(i0);
                        rs.Lookups.Add(lookups);
                        if (f.CurveHit is not null)
                            problems.Add(Broken("landing", f));
                        // A crest flight that reaches road too fast is braked for in the next round; also when it lands with
                        // the landing clearance to the next curve but not the room to settle (decision 183), as braking makes it
                        // land sooner and straighter. Over a curve or within the clearance it stays an error (decision 108).
                        if (f.SpeedHit is not null && (f.CurveHit is null || f.CurveGap >= physics.Margins.LandingClearance))
                        {
                            if (f.CurveHit is null)
                                problems.Add(new PhysicsProblem("landing-speed", f.TakeoffPiece, f.SpeedHitKmh, f.SpeedHitLimitKmh, f));
                            if (launch is null)
                            {
                                var settled = flight.Value.LandingPoint;
                                var clear = pts[settled].S + physics.Margins.LandingClearance.Value;
                                while (settled + 1 < n && pts[settled + 1].S < clear)
                                    settled++;
                                read = Math.Max(read, settled + 1);
                                tooFast.Add((i0, settled, double.PositiveInfinity));
                            }
                        }
                        if (f.GateMissed is not null)
                            problems.Add(Broken("gate-overflight", f));
                        if (line.Areas[f.TakeoffPiece] && !f.Jump)
                            problems.Add(Broken("area-takeoff", f));
                        if (f.ShortPiece is not null)
                            problems.Add(Broken("jump-short", f, f.NeededKmh));
                        else if (f.Gap && f.LandingPiece is not null && f.LandingAngle > physics.Margins.LandingAngle.Value + 1e-9)
                            problems.Add(Broken("jump-landing", f));
                        // Off a crest or a launch (decisions 216 and 230): a crest is braked for in the next round, a launch isn't.
                        else if (!f.Gap && f.LandingPiece is not null
                            && (LandsTooSteeply(physics, f.LandingAngle) || HitsUphillTooHard(physics, f.IntoRoad, f.Uphill)))
                        {
                            problems.Add(Broken(LandsTooSteeply(physics, f.LandingAngle) ? "landing-angle" : "uphill-landing", f));
                            if (launch is null)
                                // (all of the crest at once: held back at one point only, the car takes off at the next)
                                for (var j = i0; j < n - 1 && pts[j] is { Curvature: < 0, Gap: false, Wall: null }; j++)
                                {
                                    var max = FlatEnough(line, physics, j, speed, out var looked);
                                    read = Math.Max(read, looked);
                                    if (max < speed)
                                        tooFast.Add((j, j, max));
                                }
                        }
                        if (f.Blocked is not null)
                            problems.Add(Broken("jump-blocked", f));
                        if (f.RingMissed is { } ring)
                            problems.Add(new PhysicsProblem("jump-ring", ring, f.SpeedKmh, 0, f));
                        var grade = launch?.Grade ?? p.Grade;
                        time += AirPath.Of(Math.Max(Standstill, speed), grade, physics).Time(f.Metres);
                        i0 = flight.Value.LandingPoint;
                        continue;
                    }
                }

                // Onto a walled turn (task 10.5, decision 142): it must be entered fast enough, and round it
                // the car keeps the measured share of its speed, losing it evenly (in v²) along the corner; it doesn't brake there,
                // whatever comes after it (decision 237). A run starts
                // afresh on each piece: one stunt's ride right after another's (a road loop after a pipe loop) is its own.
                if (WallRun(pts, n, i0, out var end))
                {
                    read = Math.Max(read, end + 1);
                    var wallPhysics = physics.Blocks.GetValueOrDefault(p.Wall!);
                    onWall = (speed, p.S, pts[end].S, wallPhysics?.WallExit?.Value ?? 1);
                    if (wallPhysics?.MinEntrySpeed is { } wallMin && speed * PhysicsTable.KmhPerMs < wallMin * physics.Margins.MinSpeed - ToleranceKmh)
                        problems.Add(new PhysicsProblem("min-speed", p.Piece, speed * PhysicsTable.KmhPerMs, wallMin * physics.Margins.MinSpeed));
                }
                if (pts[i0 + 1].Wall is not null && onWall is { } wallRun && wallRun.S1 > wallRun.S0)
                {
                    var (wallDist, _) = Step(p, pts[i0 + 1]);
                    var share = Math.Clamp((pts[i0 + 1].S - wallRun.S0) / (wallRun.S1 - wallRun.S0), 0, 1);
                    var wallNext = wallRun.V0 * WallShare(share, wallRun.Keep);
                    v[i0 + 1] = wallNext;
                    var wallAvg = (speed + wallNext) / 2;
                    time += Seconds(wallDist * stretch[i0], wallAvg, slower[i0]);
                    i0++;
                    continue;
                }
                onWall = null;

                var (dist, s) = Step(p, pts[i0 + 1]);
                // Braking doesn't cancel a boost, the two add up (task 9.9, decision 126): braking on a
                // turbo only slows the car by the braking minus the boost; below ~200 km/h it still speeds up.
                var boosted = time < boostUntil ? boost * physics.Turbo!.Acceleration.At(speed * PhysicsTable.KmhPerMs) : 0;
                var engine = time < boostUntil ? boosted
                    : coast is { } c ? -c
                    : accelerations[p.Piece].At(speed * PhysicsTable.KmhPerMs) - CorneringLoss(p, speed);
                var accel = engine - gs * s;
                var next = Math.Sqrt(Math.Max(0, speed * speed + 2 * accel * dist));
                if (next > back[i0 + 1])
                    next = Math.Max(back[i0 + 1], Math.Sqrt(Math.Max(0, speed * speed - 2 * (Brake(speed) - boosted + gs * s) * dist)));
                boostOver[i0 + 1] = next > back[i0 + 1] && (time < boostUntil || boostOver[i0]);
                next = Math.Min(next, vMax);
                if (next <= Standstill && stuckAt < 0)
                    stuckAt = i0;
                v[i0 + 1] = next;
                time += Seconds(dist, (speed + next) / 2);
                i0++;
            }

            // (the profile gets its own lists: this round's are the next runs' to reuse)
            (flights, problems) = ([.. flights], [.. problems]);

            // Rule checks per piece. The pieces before the point this pass resumed at (and before the first changed
            // input), which no flight hits otherwise than last time, come out as in the last run (task 11.5).
            var hit = new bool[blocks.Count];
            foreach (var f in flights)
            {
                if (f.CurveHit is { } curveHit)
                    hit[curveHit] = true;
                if (f.SpeedHit is { } speedHit)
                    hit[speedHit] = true;
            }
            var kept = 0;
            if (step >= 0)
                while (kept + 1 < blocks.Count && kept + 1 < rs.PieceSpeeds.Count && line.FirstPoint[kept + 1] <= resumedAt
                    && line.FirstPoint[kept + 1] < same && hit[kept] == rs.Hit[kept])
                    kept++;
            var pieces = new List<PieceSpeed>(blocks.Count);
            double totalSeconds = 0, totalMetres = 0;
            var forwardProblems = problems.Count;
            pieces.AddRange(CollectionsMarshal.AsSpan(rs.PieceSpeeds)[..kept]);
            if (kept > 0)
            {
                (totalSeconds, totalMetres, var keptProblems) = rs.PieceTotals[kept - 1];
                problems.AddRange(CollectionsMarshal.AsSpan(rs.PieceProblems)[..keptProblems]);
            }
            rs.PieceTotals.RemoveRange(kept, rs.PieceTotals.Count - kept);
            (rs.PieceSpeeds, rs.Hit) = (pieces, hit);
            for (var piece = kept; piece < blocks.Count; piece++)
            {
                var first = line.FirstPoint[piece];
                var last = piece + 1 < blocks.Count ? line.FirstPoint[piece + 1] : n - 1;
                double seconds = 0, metres = 0, air = 0, min = double.MaxValue, max = 0, lim = double.MaxValue;
                for (var i = first; i <= last; i++)
                {
                    min = Math.Min(min, v[i]);
                    max = Math.Max(max, v[i]);
                    if (i < last || piece + 1 == blocks.Count)
                        lim = Math.Min(lim, limit[i]);
                    if (i == last)
                        break;
                    var (d, _) = Step(pts[i], pts[i + 1]);
                    d *= stretch[i];
                    seconds += Seconds(d, (v[i] + v[i + 1]) / 2, slower[i]);
                    metres += d;
                    if (airborne[i + 1])
                        air += pts[i + 1].S - pts[i].S;
                }
                totalSeconds += seconds;
                totalMetres += metres;
                var kmh = PhysicsTable.KmhPerMs;
                pieces.Add(new PieceSpeed(piece, v[first] * kmh, v[last] * kmh, min * kmh, max * kmh,
                    Math.Min(lim, vMax) * kmh, seconds, metres, air));

                if (line.Kinds[piece] == PieceKind.Curve && !flights.Any(f => f.CurveHit == piece || f.SpeedHit == piece))
                {
                    double Allowed(int i) => boostOver[i] ? limit[i] / margin : limit[i];
                    var worst = Enumerable.Range(first, Math.Max(1, last - first)).MaxBy(i => v[i] - Allowed(i));
                    // A prefab's limit is only a rough guess (the wallride is modelled as a flat curve):
                    // where a boost keeps the car above it, it isn't judged (decision 126).
                    if ((v[worst] - Allowed(worst)) * kmh > ToleranceKmh && !(boostOver[worst] && prefabs?[piece] == true))
                        problems.Add(new PhysicsProblem("curve-speed", piece, v[worst] * kmh, Allowed(worst) * kmh));
                }
                if (EntryMin(piece) is { } minEntry)
                {
                    var needed = minEntry * physics.Margins.MinSpeed;
                    if (v[first] * kmh < needed - ToleranceKmh)
                        problems.Add(new PhysicsProblem("min-speed", piece, v[first] * kmh, needed));
                }
                rs.PieceTotals.Add((totalSeconds, totalMetres, problems.Count - forwardProblems));
            }
            rs.PieceProblems = problems[forwardProblems..];
            if (stuckAt >= 0)
            {
                // The car never gets past this point: nothing behind it is judged (issue #113). Only the profile's own lists are cut:
                // the next run may get further and still take this run's flights over.
                var stuckPiece = pts[stuckAt].Piece;
                var flown = rs.FlightFrom.Count(from => from <= stuckAt);
                var never = flights[flown..];
                flights.RemoveRange(flown, never.Count);
                problems.RemoveAll(p => p.PieceIndex > stuckPiece || (p.Flight is { } f && never.Contains(f)));
                problems.Add(new PhysicsProblem("stuck", stuckPiece, 0, 0));
            }

            // A ride that ends in the air (a gap loop up, decision 183) lands the car on the road after it as measured: no curve,
            // diagonal or stunt before it has settled.
            for (var i = 0; i + 1 < n && (stuckAt < 0 || i < stuckAt); i++)
            {
                if (pts[i].Wall is not { } ride || (pts[i + 1].Wall == ride && pts[i + 1].Piece == pts[i].Piece)
                    || physics.Landing is not { } settle || !physics.Blocks.TryGetValue(ride, out var rp) || rp.ExitSlip is not { } exitSlip)
                    continue;
                var exitImpact = rp.ExitImpact!.Value;
                var room = settle.Settle(physics.Margins.LandingClearance, exitSlip, exitImpact);
                for (var j = i + 1; j < n && pts[j].S < pts[i].S + room; j++)
                {
                    var starts = pts[j].Piece != pts[j - 1].Piece && (line.Kinds[pts[j].Piece] == PieceKind.Curve
                        || (line.Shifts[pts[j].Piece] && pts[j].S - pts[i].S < physics.Margins.LandingClearance));
                    var stunt = pts[j].Wall is { } w && (pts[j - 1].Wall != w || pts[j - 1].Piece != pts[j].Piece);
                    if (!starts && !stunt)
                        continue;
                    var landed = new Flight(pts[i].Piece, v[i] * PhysicsTable.KmhPerMs, 0, 0, pts[i].Piece, v[i] * PhysicsTable.KmhPerMs,
                        CurveHit: pts[j].Piece, CurveGap: pts[j].S - pts[i].S, CurveRoom: room, Slip: exitSlip, Impact: exitImpact, StuntHit: !starts);
                    problems.Add(new PhysicsProblem("ride-landing", pts[i].Piece, landed.SpeedKmh, 0, landed));
                    break;
                }
            }
            problems.Sort((a, b) => a.PieceIndex != b.PieceIndex ? a.PieceIndex.CompareTo(b.PieceIndex) : string.CompareOrdinal(a.Kind, b.Kind));
            return (new SpeedProfile(pieces, flights, problems, stuckAt >= 0 ? double.PositiveInfinity : totalSeconds, totalMetres), grounded, tooFast);
        }
    }

    /// <summary>
    /// The fastest speed (m/s) on a turn of this radius: v² = grip(v) × radius. Grip grows with
    /// speed (downforce), so this is solved by repeating v = √(grip(v) × radius).
    /// </summary>
    public static double CurveSpeed(PhysicsCurve grip, double radius)
    {
        var v = Math.Sqrt(grip.At(0) * radius);
        for (var k = 0; k < 30; k++)
        {
            var next = Math.Sqrt(Math.Max(0, grip.At(v * PhysicsTable.KmhPerMs)) * radius);
            if (Math.Abs(next - v) < 1e-6)
                return next;
            v = next;
        }
        return v;
    }

    /// <summary>
    /// <see cref="CurveSpeed"/>, remembered per radius on this thread (task 11.5): the generator simulates its track again for
    /// every piece it tries, and the racing line before the new piece comes out the same, so its radii repeat.
    /// </summary>
    private static double KnownCurveSpeed(PhysicsCurve grip, double radius)
    {
        // One memory per grip curve: a dirt track goes back and forth between two (decision 223).
        CurveSpeeds ??= new(ReferenceEqualityComparer.Instance);
        if (!CurveSpeeds.TryGetValue(grip, out var speeds))
        {
            if (CurveSpeeds.Count >= MaxGrips) // (tables no longer used, e.g. a test's)
                CurveSpeeds.Clear();
            CurveSpeeds[grip] = speeds = [];
        }
        if (speeds.Count >= MaxCurveSpeeds)
            speeds.Clear();
        var key = Bits(radius);
        if (!speeds.TryGetValue(key, out var v))
            speeds[key] = v = CurveSpeed(grip, radius);
        return v;
    }

    private const int MaxCurveSpeeds = 1 << 16;
    private const int MaxGrips = 4;
    [ThreadStatic] private static Dictionary<PhysicsCurve, Dictionary<long, double>>? CurveSpeeds;

    /// <summary>Road length between two points and the sine of its slope.</summary>
    private static (double Distance, double Sin) Step(in LinePoint a, in LinePoint b)
    {
        var ds = b.S - a.S;
        var dh = b.Height - a.Height;
        var d = Math.Sqrt(ds * ds + dh * dh);
        return (d, d > 0 ? dh / d : 0);
    }

    /// <summary>Seconds to drive <paramref name="metres"/> at an average speed (m/s), <paramref name="slower"/> times what that gives; none when standing still.</summary>
    private static double Seconds(double metres, double avgSpeed, double slower = 1) => avgSpeed > Standstill ? metres / avgSpeed * slower : 0;

    /// <summary>Whether a walled ride starts at point <paramref name="i"/> (one afresh on each piece), and if so its last point <paramref name="end"/>.</summary>
    private static bool WallRun(LinePoint[] pts, int n, int i, out int end)
    {
        end = i;
        if (pts[i].Wall is null || (i > 0 && pts[i - 1].Wall is not null && pts[i - 1].Piece == pts[i].Piece))
            return false;
        while (end + 1 < n && pts[end + 1].Wall is not null && pts[end + 1].Piece == pts[i].Piece)
            end++;
        return true;
    }

    /// <summary>The share of its entry speed the car still has <paramref name="along"/> (0–1) a walled ride that keeps <paramref name="keep"/> in all: lost evenly in v².</summary>
    private static double WallShare(double along, double keep) => Math.Sqrt(1 - along * (1 - keep * keep));

    /// <summary>A rule a flight breaks, at the piece it takes off from.</summary>
    private static PhysicsProblem Broken(string kind, Flight f, double limitKmh = 0) => new(kind, f.TakeoffPiece, f.SpeedKmh, limitKmh, f);
}

