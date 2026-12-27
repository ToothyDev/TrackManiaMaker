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
        IReadOnlyList<bool>? prefabs = null) =>
        RunIf(null, line, blocks, physics, startKmh, entryBlocks, solid, walls, prefabs)!;

    /// <summary>
    /// <see cref="Run(DrivingLine, IReadOnlyList{CatalogBlock}, PhysicsTable, double, IReadOnlyList{string}?, IReadOnlyDictionary{GridCell, int}?, IReadOnlyDictionary{GridCell, int}?, IReadOnlyList{bool}?)"/>,
    /// unless <paramref name="worthIt"/>, given the metres the car drives on each piece (known without a simulation), says no: null then.
    /// </summary>
    internal static SpeedProfile? RunIf(
        Func<ReadOnlySpan<double>, bool>? worthIt,
        DrivingLine line,
        IReadOnlyList<CatalogBlock> blocks,
        PhysicsTable physics,
        double startKmh,
        IReadOnlyList<string>? entryBlocks,
        IReadOnlyDictionary<GridCell, int>? solid,
        IReadOnlyDictionary<GridCell, int>? walls,
        IReadOnlyList<bool>? prefabs)
    {
        var kept = Kept ??= new KeptRun();
        kept.Update(line, blocks, physics, startKmh, entryBlocks, prefabs);
        if (worthIt?.Invoke(kept.MetresPerPiece()) == false)
        {
            // (the rounds know up to where they still hold: the next run builds on them)
            kept.Whole = true;
            return null;
        }
        var typical = Run(BoostCase.Typical, kept, line, blocks, physics, startKmh, solid, walls);
        if (!kept.BoostVaries)
        {
            kept.Whole = true;
            return typical;
        }
        // Each rule break once: as the typical run breaks it, else the weakest, else the strongest.
        var problems = typical.Problems.ToList();
        foreach (var boost in (BoostCase[])[BoostCase.Weakest, BoostCase.Strongest])
            foreach (var p in Run(boost, kept, line, blocks, physics, startKmh, solid, walls).Problems)
                if (!problems.Any(q => q.Boost != boost && q.PieceIndex == p.PieceIndex && q.Kind == p.Kind))
                    problems.Add(p with { Boost = boost });
        kept.Whole = true;
        return typical with { Problems = [.. problems.OrderBy(p => p.PieceIndex).ThenBy(p => p.Kind, StringComparer.Ordinal)] };
    }

    /// <summary>One run, with the turbos that vary boosting as in <paramref name="boostCase"/>.</summary>
    private static SpeedProfile Run(
        BoostCase boostCase,
        KeptRun kept,
        DrivingLine line,
        IReadOnlyList<CatalogBlock> blocks,
        PhysicsTable physics,
        double startKmh,
        IReadOnlyDictionary<GridCell, int>? solid,
        IReadOnlyDictionary<GridCell, int>? walls)
    {
        var pts = line.PointArray;
        var n = line.PointCount;
        double g = physics.Gravity;
        var gs = physics.AlongSlopeGravity;
        double Brake(double ms) => physics.Braking.At(ms * PhysicsTable.KmhPerMs);
        var vMax = physics.MaxSpeed / PhysicsTable.KmhPerMs;
        var margin = physics.Margins.CurveSpeed.Value;
        var (inputs, pieceCount) = (kept.Pieces, blocks.Count);
        var (kinds, firstPoint) = (line.KindArray, line.FirstPointArray);
        var (limit, stretch, slower, hold, keepUp) = (kept.Limit, kept.Stretch, kept.Slower, kept.Hold, kept.KeepUp);
        var rounds = kept.Rounds[(int)boostCase];
        // The launches (decision 105): the driver doesn't brake before or in a launching block for
        // what lies beyond it (task 8.14; the bend of the next piece reaches back into it, but the
        // car is in the air there), unless the car turns out too slow to fly there.
        var barriers = kept.Barriers;
        for (var piece = 0; piece < pieceCount; piece++)
            barriers[piece] = piece + 1 < pieceCount && inputs[piece].Launch is not null;
        // Points where the car can't brake: in the air, or settling after a landing (flights that
        // reached road too fast; the driver then brakes before the takeoff instead, task 8.14).
        // And the fastest the driver goes over a crest that would make the car land too steeply (decision 216).
        var (noBrake, crestMax) = (kept.NoBrake, kept.CrestMax);
        kept.ClearCorrections();

        double[] back = [];
        RoundState rs = null!;
        var (same, firstBrake) = (0, 0);
        for (var round = 0; ; round++)
        {
            // The round works in the storage of the last run that came this far, which still holds what that found (task 11.5), and up to
            // which point its inputs are this one's (its braking points too).
            if (rounds.Count <= round)
                rounds.Add(new RoundState());
            rs = rounds[round];
            rs.Ensure(n, pieceCount);
            same = rs.Valid;
            for (var piece = 0; piece < pieceCount && same > 0; piece++)
                if (piece >= rs.Barriers || rs.Barrier[piece] != barriers[piece])
                {
                    same = Math.Min(same, firstPoint[piece]);
                    break;
                }
            Array.Copy(barriers, rs.Barrier, pieceCount);
            rs.Barriers = pieceCount;
            var sameBrakes = Math.Min(same, rs.BrakesValid);
            (rs.Valid, rs.BrakesValid) = (0, 0); // (should this run fail, nothing half made is reused)

            // Backward pass: the fastest speed at each point from which the car can still brake
            // down to every later limit (assuming the wheels stay on the road). Each point's value depends only on the
            // next one's and its own inputs: where it meets the last run's value and nothing before differs, the rest
            // still holds the last run's values, which are this run's.
            back = rs.Back;
            var backBefore = kept.BackBefore;
            backBefore[n - 1] = back[n - 1];
            back[n - 1] = limit[n - 1];
            var equal = n - 1 < sameBrakes && Bits(back[n - 1]) == Bits(backBefore[n - 1]);
            firstBrake = equal ? n : n - 1;
            for (var i = n - 2; i >= 0 && !(i + 1 < sameBrakes && equal); i--)
            {
                backBefore[i] = back[i];
                back[i] = BackAt(i);
                equal = i < sameBrakes && Bits(back[i]) == Bits(backBefore[i]);
                if (!equal)
                    firstBrake = i;
            }
            var result = Forward();
            (rs.Valid, rs.BrakesValid) = (int.MaxValue, int.MaxValue);
            // A crest flight (not a launch) that reached road too fast or too steeply: the driver brakes before it.
            var corrects = result.Grounded.Count == 0 && round < MaxRounds;
            if (rs.Corrected(corrects) is var differs and < int.MaxValue)
                for (var later = round + 1; later < rounds.Count; later++)
                    rounds[later].BrakesValid = Math.Min(rounds[later].BrakesValid, differs);
            if (result.Grounded.Count > 0)
            {
                foreach (var grounded in result.Grounded)
                    barriers[grounded] = false;
                continue;
            }
            var more = false;
            if (corrects)
                foreach (var (from, to, max) in result.TooFast)
                {
                    kept.Corrections.Add((from, to));
                    for (var j = from + 1; j <= to; j++)
                        more |= !noBrake[j] && (noBrake[j] = true);
                    if (max < crestMax[from])
                        (crestMax[from], more) = (max, true);
                }
            if (!more)
                return result.Profile;
        }

        // What a car cornering on dirt loses of its acceleration: it slides (decision 223).
        double CorneringLoss(in LinePoint p, double speed) =>
            inputs[p.Piece].Loss is { } loss && p.TurnRadius > 0
                ? loss.At(speed * speed / p.TurnRadius / inputs[p.Piece].Grip.At(speed * PhysicsTable.KmhPerMs))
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
            var gates = line.GateArray;
            // The walled turn the car is on (task 10.5): its speed going in, where it starts and ends (m), and the share kept.
            (double V0, double S0, double S1, double Keep)? onWall = null;
            // The furthest point the steps so far read (the start speed reads the backward pass's first value).
            var read = 0;

            // Resume the last run's pass at the last step it can be taken over from (task 11.5): the flights over gaps
            // before it must still find the same grid cells filled.
            var resumedAt = 0;
            var step = rs.ResumeAt(same, firstBrake, kept.BackBefore);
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
                    if (piece != p.Piece || inputs[piece].Physics is not { } effect)
                        continue;
                    if (effect.TurboAt(boostCase) is { } strength && physics.Turbo is { } turbo)
                        (boost, boostUntil) = (strength, time + turbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                    if (effect.FreeWheel is { } fw)
                        coast = fw;
                }
                piece0 = Math.Max(piece0, p.Piece);
                // A block along an area's line (a turbo strip, decision 97); a flight may have skipped some.
                for (; effect0 <= i0; effect0++)
                    if (pts[effect0].Effect is { } id && physics.Block(id) is { } along
                        && along.TurboAt(boostCase) is { } alongStrength && physics.Turbo is { } alongTurbo)
                        (boost, boostUntil) = (alongStrength, time + alongTurbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                // A checkpoint inside an area (decision 104) turns the engine back on too; a flight may have skipped it.
                for (; gate0 < gates.Length && gates[gate0].First <= i0; gate0++)
                    if (kinds[gates[gate0].Piece] != PieceKind.Gate)
                        coast = null;

                // A launch (decision 105): leaving a block through its upper road end at its launch grade;
                // inside such a block the measured launch replaces the crest of the modelled rise.
                var launch = p.Piece > 0 && firstPoint[p.Piece] == i0 && inputs[p.Piece - 1].Launch is { } launched ? (p.Grade + launched, p.Piece - 1) : default((double Grade, int Piece)?);
                // A gap (task 9.5): the car takes off at the piece's exit, at the exit's grade (and
                // the block's launch, if it has one).
                var jump = p.Gap && (i0 == 0 || !pts[i0 - 1].Gap);
                if (jump)
                    launch = (p.Grade + (inputs[p.Piece].Launch ?? 0), p.Piece);
                // (On a wall or a pipe loop the wall holds the car: a loop's climb starts no crest flight, task 10.7a.)
                if (launch is not null || (i0 > 0 && !p.Gap && p.Wall is null && !inputs[p.Piece].JumpFrom && inputs[p.Piece].Launch is null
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
                        if (inputs[f.TakeoffPiece].Area && !f.Jump)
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
                    var wallPhysics = physics.Block(p.Wall!);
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
                    : inputs[p.Piece].Acceleration.At(speed * PhysicsTable.KmhPerMs) - CorneringLoss(p, speed);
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
            var hit = new bool[pieceCount];
            foreach (var f in flights)
            {
                if (f.CurveHit is { } curveHit)
                    hit[curveHit] = true;
                if (f.SpeedHit is { } speedHit)
                    hit[speedHit] = true;
            }
            var taken = 0;
            if (step >= 0)
                while (taken + 1 < pieceCount && taken + 1 < rs.PieceSpeeds.Count && firstPoint[taken + 1] <= resumedAt
                    && firstPoint[taken + 1] < same && hit[taken] == rs.Hit[taken])
                    taken++;
            var pieces = new List<PieceSpeed>(pieceCount);
            double totalSeconds = 0, totalMetres = 0;
            var forwardProblems = problems.Count;
            pieces.AddRange(CollectionsMarshal.AsSpan(rs.PieceSpeeds)[..taken]);
            if (taken > 0)
            {
                (totalSeconds, totalMetres, var keptProblems) = rs.PieceTotals[taken - 1];
                problems.AddRange(CollectionsMarshal.AsSpan(rs.PieceProblems)[..keptProblems]);
            }
            rs.PieceTotals.RemoveRange(taken, rs.PieceTotals.Count - taken);
            (rs.PieceSpeeds, rs.Hit) = (pieces, hit);
            for (var piece = taken; piece < pieceCount; piece++)
            {
                var first = firstPoint[piece];
                var last = piece + 1 < pieceCount ? firstPoint[piece + 1] : n - 1;
                double seconds = 0, metres = 0, air = 0, min = double.MaxValue, max = 0, lim = double.MaxValue;
                for (var i = first; i <= last; i++)
                {
                    min = Math.Min(min, v[i]);
                    max = Math.Max(max, v[i]);
                    if (i < last || piece + 1 == pieceCount)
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

                if (kinds[piece] == PieceKind.Curve && !hit[piece])
                {
                    double Allowed(int i) => boostOver[i] ? limit[i] / margin : limit[i];
                    var worst = first;
                    for (var i = first + 1; i < last; i++)
                        if (v[i] - Allowed(i) > v[worst] - Allowed(worst))
                            worst = i;
                    // A prefab's limit is only a rough guess (the wallride is modelled as a flat curve):
                    // where a boost keeps the car above it, it isn't judged (decision 126).
                    if ((v[worst] - Allowed(worst)) * kmh > ToleranceKmh && !(boostOver[worst] && inputs[piece].Prefab))
                        problems.Add(new PhysicsProblem("curve-speed", piece, v[worst] * kmh, Allowed(worst) * kmh));
                }
                if (inputs[piece].EntryMin is { } minEntry)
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
            // (looked for on the rides: the last point on one of its wall's blocks)
            foreach (var (rideFrom, rideTo) in kept.WallRuns)
            for (var i = rideFrom; i <= rideTo && i + 1 < n && (stuckAt < 0 || i < stuckAt); i++)
            {
                if (pts[i].Wall is not { } ride || (pts[i + 1].Wall == ride && pts[i + 1].Piece == pts[i].Piece)
                    || physics.Landing is not { } settle || physics.Block(ride) is not { ExitSlip: { } exitSlip } rp)
                    continue;
                var exitImpact = rp.ExitImpact!.Value;
                var room = settle.Settle(physics.Margins.LandingClearance, exitSlip, exitImpact);
                for (var j = i + 1; j < n && pts[j].S < pts[i].S + room; j++)
                {
                    var starts = pts[j].Piece != pts[j - 1].Piece && (kinds[pts[j].Piece] == PieceKind.Curve
                        || (inputs[pts[j].Piece].Shift && pts[j].S - pts[i].S < physics.Margins.LandingClearance));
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

