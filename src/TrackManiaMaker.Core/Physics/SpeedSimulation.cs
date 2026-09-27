using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Speeds (km/h), time (s), length (m) and air time of one piece in a simulated run.</summary>
public sealed record PieceSpeed(
    int PieceIndex,
    double EntryKmh,
    double ExitKmh,
    double MinKmh,
    double MaxKmh,
    double LimitKmh,
    double Seconds,
    double Metres,
    double AirborneMetres);

/// <summary>
/// The car leaves the road at <see cref="TakeoffPiece"/> at <see cref="SpeedKmh"/>, flies
/// <see cref="Metres"/> (horizontally), up to <see cref="Height"/> above the road, and lands in
/// <see cref="LandingPiece"/> (null = not before the finish line) at <see cref="LandingKmh"/>.
/// <see cref="CurveHit"/>: the first curve or diagonal it flies over or lands closer to than the landing
/// clearance, with <see cref="CurveGap"/> = metres from the landing to that curve (negative =
/// flown over). <see cref="GateMissed"/>: the first checkpoint or finish it flies over higher
/// than the gate, at <see cref="GateHeight"/> above the road. <see cref="SpeedHit"/>: the piece
/// the car reaches worst too fast (task 8.14) at <see cref="SpeedHitKmh"/>: flown over (it can't
/// steer in the air) or landed on faster than its limit, or too soon after landing to brake
/// down to its limit in time; <see cref="SpeedHitLimitKmh"/> = that limit, or in the last case
/// the fastest the car could have landed at and still braked in time.
/// </summary>
public sealed record Flight(
    int TakeoffPiece,
    double SpeedKmh,
    double Metres,
    double Height,
    int? LandingPiece,
    double LandingKmh,
    int? CurveHit = null,
    double CurveGap = 0,
    int? GateMissed = null,
    double GateHeight = 0,
    int? SpeedHit = null,
    double SpeedHitKmh = 0,
    double SpeedHitLimitKmh = 0);

/// <summary>
/// A place where the simulated run breaks a physics rule. <see cref="Kind"/>: <c>landing</c>,
/// <c>landing-speed</c>, <c>gate-overflight</c>, <c>area-takeoff</c>, <c>curve-speed</c>, <c>min-speed</c> or <c>stuck</c>.
/// </summary>
public sealed record PhysicsProblem(string Kind, int PieceIndex, double ActualKmh, double LimitKmh, Flight? Flight = null);

/// <summary>The simulated run of a track: per piece, flights, rule breaks and the estimated driving time.</summary>
public sealed record SpeedProfile(
    IReadOnlyList<PieceSpeed> Pieces,
    IReadOnlyList<Flight> Flights,
    IReadOnlyList<PhysicsProblem> Problems,
    double Seconds,
    double Metres);

/// <summary>
/// Simulates a "natural" run along a <see cref="DrivingLine"/> (task 7.2, decision 76), a
/// pure function of the line and the physics table:
/// <list type="bullet">
/// <item>the driver starts standing still and keeps full throttle
///   (<see cref="PhysicsTable.Acceleration"/> minus the slope's pull,
///   <see cref="PhysicsTable.AlongSlopeGravity"/> × its sine, decision 102); a turbo gives its
///   boost acceleration for its boost time, and after a free wheel block the engine is off
///   (the car coasts) until the next checkpoint (decision 89);</item>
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
/// <item>a flight that passes over a curve or a diagonal, or lands closer to one than the landing
///   clearance, breaks a rule, and so does one that passes over road it would have to steer
///   or brake for, or lands with too little road left to brake down to what follows (after
///   the landing clearance), and so does one that passes a checkpoint or the finish higher
///   than the gate, and so does any flight taking off inside a platform area (decision 105: the
///   car must stay on the floor there); so does arriving at a curve too fast (after a flight), a block entered
///   slower than its minimum speed, or a climb the car can't make.</item>
/// </list>
/// </summary>
public static class SpeedSimulation
{
    /// <summary>Speed differences below this (km/h) are rounding, not rule breaks.</summary>
    public const double ToleranceKmh = 0.5;

    /// <summary>How often the run is redone with the driver braking before crest flights that landed too fast.</summary>
    private const int MaxRounds = 8;

    /// <param name="startKmh">Speed at the line's first point: 0 at the start; the generator
    /// passes the known speed when it simulates only the last pieces of a track.</param>
    /// <param name="entryBlocks">Per piece, the block whose <c>minEntrySpeed</c> applies: for a
    /// prefab, the block its entry road end is on (e.g. the first loop half); null = the piece's own.</param>
    public static SpeedProfile Run(
        DrivingLine line,
        IReadOnlyList<CatalogBlock> blocks,
        PhysicsTable physics,
        double startKmh = 0,
        IReadOnlyList<string>? entryBlocks = null)
    {
        var pts = line.Points;
        var n = pts.Count;
        double g = physics.Gravity;
        var gs = physics.AlongSlopeGravity;
        double Brake(double ms) => physics.Braking.At(ms * PhysicsTable.KmhPerMs);
        var vMax = physics.MaxSpeed / PhysicsTable.KmhPerMs;
        var margin = physics.Margins.CurveSpeed.Value;

        // Speed limit at every point (m/s). Each piece's measured top speed is looked up once, and
        // the grip formula solved once per radius: a curve's points mostly share one (task 11.1).
        var limit = new double[n];
        var pieceMax = new double?[blocks.Count];
        for (var k = 0; k < blocks.Count; k++)
            pieceMax[k] = physics.Blocks.TryGetValue(blocks[k].Id, out var bp) && bp.MaxSpeed is { } m ? (double)m : null;
        var (lastRadius, lastCurveSpeed) = (double.NaN, 0.0);
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            var l = vMax;
            // A block's measured top speed replaces the grip formula there (banked curves hold the
            // car far better than flat grip, decision 90).
            if (pieceMax[p.Piece] is { } max)
                l = Math.Min(l, margin * max / PhysicsTable.KmhPerMs);
            else if (p.TurnRadius > 0)
            {
                if (p.TurnRadius != lastRadius)
                    (lastRadius, lastCurveSpeed) = (p.TurnRadius, CurveSpeed(physics.CornerGrip, p.TurnRadius));
                l = Math.Min(l, margin * lastCurveSpeed);
            }
            limit[i] = l;
        }

        // The racing line starts a curve's bend on the plain road before it (and ends it after):
        // there the nearest curve's own limit applies, so a banked corner's measured top speed
        // reaches onto its neighbours instead of the flat grip formula (task 7.9: in the replays
        // drivers are as fast on the block before a banked corner as in it).
        var reach = physics.LineSmoothing.Value * DrivingLine.SmoothingPasses;
        var (before, after) = (new int[n], new int[n]);
        for (int i = 0, lastCurve = -1; i < n; i++)
            before[i] = lastCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : lastCurve;
        for (int i = n - 1, nextCurve = -1; i >= 0; i--)
            after[i] = nextCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : nextCurve;
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            if (p.TurnRadius <= 0 || pieceMax[p.Piece] is not null || line.Kinds[p.Piece] == PieceKind.Curve)
                continue;
            var (b, a) = (before[i], after[i]);
            var nearest = b < 0 ? a : a < 0 ? b : p.S - pts[b].S <= pts[a].S - p.S ? b : a;
            if (nearest >= 0 && Math.Abs(pts[nearest].S - p.S) <= reach && pieceMax[pts[nearest].Piece] is { } max)
                limit[i] = Math.Min(vMax, margin * max / PhysicsTable.KmhPerMs);
        }

        // The launches (decision 105): the driver doesn't brake before or in a launching block for
        // what lies beyond it (task 8.14; the bend of the next piece reaches back into it, but the
        // car is in the air there), unless the car turns out too slow to fly there.
        var barriers = new SortedSet<int>();
        for (var piece = 0; piece + 1 < blocks.Count; piece++)
            if (Launches(line, blocks, physics, piece))
                barriers.Add(piece);
        // Points where the car can't brake: in the air, or settling after a landing (flights that
        // reached road too fast; the driver then brakes before the takeoff instead, task 8.14).
        var noBrake = new bool[n];
        var back = new double[n];
        for (var round = 0; ; round++)
        {
            // Backward pass: the fastest speed at each point from which the car can still brake
            // down to every later limit (assuming the wheels stay on the road).
            back[n - 1] = limit[n - 1];
            for (var i = n - 2; i >= 0; i--)
            {
                if (barriers.Contains(pts[i].Piece))
                {
                    back[i] = vMax;
                    continue;
                }
                if (noBrake[i + 1])
                {
                    // No braking in the air, and falling adds speed: the car must take off slower
                    // by what the drop gives it (task 7.9: a crest before a fast banked corner).
                    var drop = pts[i].Height - pts[i + 1].Height;
                    back[i] = Math.Min(limit[i], Math.Sqrt(Math.Max(0, back[i + 1] * back[i + 1] - 2 * g * Math.Max(0, drop))));
                    continue;
                }
                var (d, sin) = Step(pts[i], pts[i + 1]);
                back[i] = Math.Min(limit[i], Math.Sqrt(Math.Max(0, back[i + 1] * back[i + 1] + 2 * (Brake(back[i + 1]) + gs * sin) * d)));
            }
            var result = Forward();
            if (result.Grounded.Count > 0)
            {
                barriers.ExceptWith(result.Grounded);
                continue;
            }
            // A crest flight (not a launch) that reached road too fast: the driver brakes before it.
            var more = false;
            if (round < MaxRounds)
                foreach (var (from, to) in result.TooFast)
                    for (var j = from + 1; j <= to; j++)
                        more |= !noBrake[j] && (noBrake[j] = true);
            if (!more)
                return result.Profile;
        }

        // Forward pass: full throttle, braking only where the backward pass says so, flights at crests.
        // Grounded = the launching pieces the car left without flying.
        // TooFast = the points from takeoff to the end of the landing clearance of crest flights
        // that reached road too fast.
        (SpeedProfile Profile, List<int> Grounded, List<(int From, int To)> TooFast) Forward()
        {
            var grounded = new List<int>();
            var tooFast = new List<(int, int)>();
            var v = new double[n];
            v[0] = Math.Min(startKmh / PhysicsTable.KmhPerMs, back[0]);
            var airborne = new bool[n];
            var flights = new List<Flight>();
            var problems = new List<PhysicsProblem>();
            var stuckAt = -1;
            var i0 = 0;
            double time = 0, boostUntil = 0, boost = 0; // boost = the turbo's strength while it lasts
            double? coast = null; // engine off after free wheel: the car's deceleration on flat road
            var piece0 = -1;
            var effect0 = 0;
            var gate0 = 0;
            while (i0 < n - 1)
            {
                var p = pts[i0];
                var speed = v[i0];

                // Entering pieces (a flight may skip some): a checkpoint turns the engine back on,
                // a turbo or free wheel the car drives onto starts its effect (decision 89).
                for (var piece = piece0 + 1; piece <= p.Piece; piece++)
                {
                    if (blocks[piece].Role == BlockRole.Checkpoint)
                        coast = null;
                    if (piece != p.Piece || !physics.Blocks.TryGetValue(blocks[piece].Id, out var effect))
                        continue;
                    if (effect.Turbo is { } strength && physics.Turbo is { } turbo)
                        (boost, boostUntil) = (strength, time + turbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                    if (effect.FreeWheel is { } fw)
                        coast = fw;
                }
                piece0 = Math.Max(piece0, p.Piece);
                // A block along an area's line (a turbo strip, decision 97); a flight may have skipped some.
                for (; effect0 <= i0; effect0++)
                    if (pts[effect0].Effect is { } id && physics.Blocks.TryGetValue(id, out var along)
                        && along.Turbo is { } alongStrength && physics.Turbo is { } alongTurbo)
                        (boost, boostUntil) = (alongStrength, time + alongTurbo.Seconds.At(speed * PhysicsTable.KmhPerMs));
                // A checkpoint inside an area (decision 104) turns the engine back on too; a flight may have skipped it.
                for (; gate0 < line.Gates.Count && line.Gates[gate0].First <= i0; gate0++)
                    if (line.Kinds[line.Gates[gate0].Piece] != PieceKind.Gate)
                        coast = null;

                // A launch (decision 105): leaving a block through its upper road end at its launch grade;
                // inside such a block the measured launch replaces the crest of the modelled rise.
                var launch = LaunchAt(line, blocks, physics, i0);
                if (launch is not null || (i0 > 0 && !Launches(line, blocks, physics, p.Piece)
                    && p.Curvature < 0 && speed * speed * -p.Curvature > g / Math.Sqrt(1 + p.Grade * p.Grade)))
                {
                    var flight = Fly(line, physics, i0, speed, airborne, v, limit, back, launch);
                    if (flight is null && launch is { Piece: var launcher } && barriers.Contains(launcher))
                        grounded.Add(launcher);
                    if (flight is not null)
                    {
                        var f = flight.Value.Flight;
                        flights.Add(f);
                        if (f.CurveHit is not null)
                            problems.Add(new PhysicsProblem("landing", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        else if (f.SpeedHit is not null)
                        {
                            problems.Add(new PhysicsProblem("landing-speed", f.TakeoffPiece, f.SpeedHitKmh, f.SpeedHitLimitKmh, f));
                            if (launch is null)
                            {
                                var settled = flight.Value.LandingPoint;
                                var clear = pts[settled].S + physics.Margins.LandingClearance.Value;
                                while (settled + 1 < n && pts[settled + 1].S < clear)
                                    settled++;
                                tooFast.Add((i0, settled));
                            }
                        }
                        if (f.GateMissed is not null)
                            problems.Add(new PhysicsProblem("gate-overflight", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        if (line.Areas[f.TakeoffPiece])
                            problems.Add(new PhysicsProblem("area-takeoff", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        var grade = launch?.Grade ?? p.Grade;
                        time += f.Metres / Math.Max(1e-6, speed / Math.Sqrt(1 + grade * grade));
                        i0 = flight.Value.LandingPoint;
                        continue;
                    }
                }

                var (dist, s) = Step(p, pts[i0 + 1]);
                var engine = time < boostUntil ? boost * physics.Turbo!.Acceleration.At(speed * PhysicsTable.KmhPerMs)
                    : coast is { } c ? -c
                    : physics.Acceleration.At(speed * PhysicsTable.KmhPerMs);
                var accel = engine - gs * s;
                var next = Math.Sqrt(Math.Max(0, speed * speed + 2 * accel * dist));
                if (next > back[i0 + 1])
                    next = Math.Max(back[i0 + 1], Math.Sqrt(Math.Max(0, speed * speed - 2 * (Brake(speed) + gs * s) * dist)));
                next = Math.Min(next, vMax);
                if (next <= 1e-6 && stuckAt < 0)
                    stuckAt = i0;
                v[i0 + 1] = next;
                var avg = (speed + next) / 2;
                time += avg > 1e-6 ? dist / avg : 0;
                i0++;
            }

            // Rule checks per piece.
            var pieces = new List<PieceSpeed>();
            double totalSeconds = 0, totalMetres = 0;
            for (var piece = 0; piece < blocks.Count; piece++)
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
                    var avg = (v[i] + v[i + 1]) / 2;
                    seconds += avg > 1e-6 ? d / avg : 0;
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
                    var worst = Enumerable.Range(first, Math.Max(1, last - first)).MaxBy(i => v[i] - limit[i]);
                    if ((v[worst] - limit[worst]) * kmh > ToleranceKmh)
                        problems.Add(new PhysicsProblem("curve-speed", piece, v[worst] * kmh, limit[worst] * kmh));
                }
                if (physics.Blocks.TryGetValue(entryBlocks?[piece] ?? blocks[piece].Id, out var bp) && bp.MinEntrySpeed is { } minEntry)
                {
                    var needed = minEntry * physics.Margins.MinSpeed;
                    if (v[first] * kmh < needed - ToleranceKmh)
                        problems.Add(new PhysicsProblem("min-speed", piece, v[first] * kmh, needed));
                }
            }
            if (stuckAt >= 0)
                problems.Add(new PhysicsProblem("stuck", pts[stuckAt].Piece, 0, 0));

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

    /// <summary>Road length between two points and the sine of its slope.</summary>
    private static (double Distance, double Sin) Step(LinePoint a, LinePoint b)
    {
        var ds = b.S - a.S;
        var dh = b.Height - a.Height;
        var d = Math.Sqrt(ds * ds + dh * dh);
        return (d, d > 0 ? dh / d : 0);
    }

    /// <summary>
    /// A ballistic flight from point <paramref name="from"/> at <paramref name="speed"/> (m/s),
    /// following the line's horizontal direction. Marks the points in the air, sets their
    /// speeds and returns where the car lands; null when it never gets more than the bump
    /// height above the road (a bump, not a flight).
    /// </summary>
    /// <summary>
    /// The launch at point <paramref name="i"/>, if it is the joint where the car leaves a block
    /// with a launch through its upper road end: the grade it takes off at and that block.
    /// </summary>
    /// <summary>Whether the car leaves this piece through its upper road end and the block has a launch.</summary>
    private static bool Launches(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable physics, int piece) =>
        line.LeavesHigher[piece] && physics.Blocks.TryGetValue(blocks[piece].Id, out var bp) && bp.Launch is not null;

    private static (double Grade, int Piece)? LaunchAt(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable physics, int i)
    {
        var piece = line.Points[i].Piece - 1;
        if (piece < 0 || line.FirstPoint[piece + 1] != i || !Launches(line, blocks, physics, piece))
            return null;
        return (line.Points[i].Grade + physics.Blocks[blocks[piece].Id].Launch!.Value, piece);
    }

    private static (Flight Flight, int LandingPoint)? Fly(DrivingLine line, PhysicsTable physics, int from, double speed, bool[] airborne, double[] v,
        double[] limit, double[] back, (double Grade, int Piece)? launch = null)
    {
        var pts = line.Points;
        var start = pts[from];
        var startGrade = launch?.Grade ?? start.Grade;
        var cos = 1 / Math.Sqrt(1 + startGrade * startGrade);
        var vh = speed * cos;
        var vz = speed * startGrade * cos;
        double g = physics.Gravity;
        var highest = 0.0;
        var landing = -1;
        for (var j = from + 1; j < pts.Count; j++)
        {
            var t = (pts[j].S - start.S) / vh;
            var z = start.Height + vz * t - g * t * t / 2;
            if (z <= pts[j].Height)
            {
                landing = j;
                break;
            }
            highest = Math.Max(highest, z - pts[j].Height);
        }
        if (highest <= physics.BumpHeight)
            return null;

        var end = landing < 0 ? pts.Count - 1 : landing;
        var tEnd = (pts[end].S - start.S) / vh;
        var vzEnd = vz - g * tEnd;
        for (var j = from + 1; j <= end; j++)
        {
            var tj = (pts[j].S - start.S) / vh;
            var vzj = vz - g * tj;
            airborne[j] = j < end || landing < 0;
            v[j] = Math.Sqrt(vh * vh + vzj * vzj);
        }
        if (landing >= 0)
        {
            // Keep the part of the velocity that points along the road.
            var roadCos = 1 / Math.Sqrt(1 + pts[landing].Grade * pts[landing].Grade);
            v[landing] = Math.Max(0, vh * roadCos + vzEnd * pts[landing].Grade * roadCos);
        }

        // Curves flown over or starting within the clearance after landing.
        var clearUntil = pts[end].S + (landing < 0 ? 0 : physics.Margins.LandingClearance);
        int? curve = null;
        var gap = 0.0;
        // (a launch takes off at the next piece's entry, so that piece counts too)
        var after = launch is null ? start.Piece + 1 : start.Piece;
        for (var piece = after; piece < line.Kinds.Count; piece++)
        {
            var pieceStart = pts[line.FirstPoint[piece]].S;
            if (pieceStart >= clearUntil)
                break;
            if (line.Kinds[piece] == PieceKind.Curve || line.Shifts[piece])
            {
                (curve, gap) = (piece, pieceStart - pts[end].S);
                break;
            }
        }

        // Road reached too fast (task 8.14): flown over faster than it can be driven (no steering
        // in the air), within the landing clearance faster than it can be driven, or, from the
        // clearance's end, with too little road left to brake down to what follows. The worst counts.
        int? speedHit = null;
        double hitKmh = 0, hitLimit = 0;
        void Hit(int j, double at, double max)
        {
            if ((at - max) * PhysicsTable.KmhPerMs > Math.Max(ToleranceKmh, hitKmh - hitLimit))
                (speedHit, hitKmh, hitLimit) = (pts[j].Piece, at * PhysicsTable.KmhPerMs, max * PhysicsTable.KmhPerMs);
        }
        for (var j = from + 1; j <= end; j++)
            Hit(j, v[j], limit[j]);
        if (landing >= 0)
        {
            var j = landing + 1;
            for (; j < pts.Count && pts[j].S < clearUntil; j++)
                Hit(j, v[landing], limit[j]);
            if (j < pts.Count && v[landing] > back[j])
            {
                // The limit it can't brake down to: where the backward pass stops braking.
                var k = j;
                while (k + 1 < pts.Count && back[k] < limit[k])
                    k++;
                var needed = v[landing] - back[j];
                if (needed * PhysicsTable.KmhPerMs > Math.Max(ToleranceKmh, hitKmh - hitLimit))
                    (speedHit, hitKmh, hitLimit) = (pts[k].Piece, v[landing] * PhysicsTable.KmhPerMs, (v[landing] - needed) * PhysicsTable.KmhPerMs);
            }
        }

        // Gates flown over: the car is higher than the gate above every point under it (a gate piece, decision 104: or a checkpoint in an area).
        int? gate = null;
        var gateHeight = 0.0;
        foreach (var (piece, first, last) in line.Gates)
        {
            if (first < from || (first == from && launch is null))
                continue;
            if (first > end || gate is not null)
                break;
            var lowest = double.PositiveInfinity;
            for (var j = first; j <= last; j++)
            {
                if (j > end || (j == end && landing >= 0))
                {
                    lowest = 0; // back on the road inside the gate piece
                    break;
                }
                var tj = (pts[j].S - start.S) / vh;
                lowest = Math.Min(lowest, start.Height + vz * tj - g * tj * tj / 2 - pts[j].Height);
            }
            if (lowest > physics.GateHeight)
                (gate, gateHeight) = (piece, lowest);
        }

        var kmh = PhysicsTable.KmhPerMs;
        var flight = new Flight(launch?.Piece ?? start.Piece, speed * kmh, pts[end].S - start.S, highest,
            landing < 0 ? null : pts[landing].Piece, landing < 0 ? 0 : v[landing] * kmh, curve, gap, gate, gateHeight, speedHit, hitKmh, hitLimit);
        return (flight, end);
    }
}
