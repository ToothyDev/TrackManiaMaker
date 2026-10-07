using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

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
/// Jumps over gaps (task 9.5): <see cref="Jump"/> = it takes off at a gap (the piece's exit leads
/// into the air); <see cref="Gap"/> = it crosses a gap (a jump, or a crest flight carried over one).
/// <see cref="ShortPiece"/>: the piece after a gap that the car doesn't reach with margin — at
/// <see cref="JumpSpeed"/> of its takeoff speed it would fall short of that piece's road (or it does
/// even at full speed); <see cref="NeededKmh"/> = the takeoff speed that would do (infinite = none).
/// <see cref="LandingAngle"/>: after a gap, how steeply (degrees) the car meets the road it lands on.
/// <see cref="Blocked"/>: over a gap, the first grid cell the car would fly into that another piece
/// fills, and <see cref="BlockedPiece"/> that piece (−1 = unknown); or, anywhere on a jump's flight,
/// a cell an area's border wall can stand in (<see cref="BlockedByWall"/>, <see cref="BlockedPiece"/> = the area).
/// <see cref="RingMissed"/>: the first ring (task 9.17) the car doesn't fly through the opening of, at its
/// speed or at the <c>jumpSpeed</c> share of it; <see cref="RingOffset"/> = how far (m) it passes above
/// the opening's top (positive) or below its bottom (negative), the worse of the two speeds.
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
    double SpeedHitLimitKmh = 0,
    bool Jump = false,
    bool Gap = false,
    int? ShortPiece = null,
    double NeededKmh = 0,
    double LandingAngle = 0,
    GridCell? Blocked = null,
    int BlockedPiece = -1,
    bool BlockedByWall = false,
    int? RingMissed = null,
    double RingOffset = 0);

/// <summary>
/// A place where the simulated run breaks a physics rule. <see cref="Kind"/>: <c>landing</c>,
/// <c>landing-speed</c>, <c>gate-overflight</c>, <c>area-takeoff</c>, <c>curve-speed</c>, <c>min-speed</c>, <c>stuck</c>,
/// or for jumps over gaps (task 9.5) <c>jump-short</c>, <c>jump-landing</c>, <c>jump-blocked</c> or
/// (on the ring's piece, task 9.17) <c>jump-ring</c>.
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
        // A walled turn (task 10.5): the wall holds the car, so no grip limit on it, nor where the
        // racing line bends into it and out of it on the same piece (the car rides the pipes' foot there), nor where
        // it comes over from its lane and goes back (it drifts across, task 10.5d). A wall run that starts at its piece's
        // entry or ends at its exit (a road pipe loop, task 10.7d) holds the car on the next or previous piece as well.
        var reach = physics.LineSmoothing.Value * DrivingLine.SmoothingPasses;
        var nearWall = new bool[n];
        for (int i = 0, lastWall = -1; i < n; i++)
        {
            if (pts[i].Wall is not null)
                lastWall = i;
            nearWall[i] = pts[i].Ride || lastWall >= 0 && (pts[lastWall].Piece == pts[i].Piece || lastWall + 1 < n && pts[lastWall + 1].Piece != pts[lastWall].Piece)
                && pts[i].S - pts[lastWall].S <= reach;
        }
        for (int i = n - 1, nextWall = -1; i >= 0; i--)
        {
            if (pts[i].Wall is not null)
                nextWall = i;
            nearWall[i] |= nextWall >= 0 && (pts[nextWall].Piece == pts[i].Piece || nextWall > 0 && pts[nextWall - 1].Piece != pts[nextWall].Piece)
                && pts[nextWall].S - pts[i].S <= reach;
        }
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            var l = vMax;
            // A block's measured top speed replaces the grip formula there (banked curves hold the
            // car far better than flat grip, decision 90).
            if (pieceMax[p.Piece] is { } max)
                l = Math.Min(l, margin * max / PhysicsTable.KmhPerMs);
            else if (p.TurnRadius > 0 && !nearWall[i])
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
        var (before, after) = (new int[n], new int[n]);
        for (int i = 0, lastCurve = -1; i < n; i++)
            before[i] = lastCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : lastCurve;
        for (int i = n - 1, nextCurve = -1; i >= 0; i--)
            after[i] = nextCurve = line.Kinds[pts[i].Piece] == PieceKind.Curve ? i : nextCurve;
        for (var i = 0; i < n; i++)
        {
            var p = pts[i];
            if (p.TurnRadius <= 0 || pieceMax[p.Piece] is not null || line.Kinds[p.Piece] == PieceKind.Curve || nearWall[i])
                continue;
            var (b, a) = (before[i], after[i]);
            var nearest = b < 0 ? a : a < 0 ? b : p.S - pts[b].S <= pts[a].S - p.S ? b : a;
            if (nearest >= 0 && Math.Abs(pts[nearest].S - p.S) <= reach && pieceMax[pts[nearest].Piece] is { } max)
                limit[i] = Math.Min(vMax, margin * max / PhysicsTable.KmhPerMs);
        }

        // The launches (decision 105): the driver doesn't brake before or in a launching block for
        // what lies beyond it (task 8.14; the bend of the next piece reaches back into it, but the
        // car is in the air there), unless the car turns out too slow to fly there.
        // A piece that ends at a jump (a ramp's lip, task 9.5): the car takes off at its exit, so its
        // modelled rise (a smooth curve up to the lip, which bends over at the end) starts no crest flight.
        var jumpsFrom = line.Jumps.Select(j => j.Piece).ToHashSet();
        // Per piece, whether it launches the car (looked up once, not at every point, task 11.3).
        var launches = new bool[blocks.Count];
        for (var piece = 0; piece < blocks.Count; piece++)
            launches[piece] = Launches(line, blocks, physics, piece);
        var barriers = new SortedSet<int>();
        for (var piece = 0; piece + 1 < blocks.Count; piece++)
            if (Launches(line, blocks, physics, piece))
                barriers.Add(piece);
        // A pipe loop's line only carries the car across its cells (task 10.7a): where its block has a measured path
        // (wallPath), each step of the run counts that much longer for the time (the car goes up and over the top).
        // The path grows by wallClimb metres per metre the run climbs or drops (task 10.7j: a lane swap's).
        var stretch = new double[n];
        Array.Fill(stretch, 1.0);
        // And each step of a ride takes wallTime times longer than its speed gives (task 10.3b: a road loop's dips at the top).
        var slower = new double[n];
        Array.Fill(slower, 1.0);
        for (var i = 0; i < n; i++)
        {
            if (pts[i].Wall is not { } runBlock || (i > 0 && pts[i - 1].Wall is not null && pts[i - 1].Piece == pts[i].Piece) || physics.Blocks.GetValueOrDefault(runBlock) is not { } runPhysics)
                continue;
            var end = i;
            while (end + 1 < n && pts[end + 1].Wall is not null && pts[end + 1].Piece == pts[i].Piece)
                end++;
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
                // Over a gap the car is in the air, and it takes off at full throttle (task 9.5).
                if (barriers.Contains(pts[i].Piece) || pts[i].Gap)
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
            // Points where a boost kept the car faster than the driver meant to go (task 9.9): there
            // the curve-speed margin is used up and a curve is judged by its limit itself.
            var boostOver = new bool[n];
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
            // The walled turn the car is on (task 10.5): its speed going in, where it starts and ends (m), and the share kept.
            (double V0, double S0, double S1, double Keep)? onWall = null;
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
                // A gap (task 9.5): the car takes off at the piece's exit, at the exit's grade (and
                // the block's launch, if it has one).
                var jump = p.Gap && (i0 == 0 || !pts[i0 - 1].Gap);
                if (jump)
                    launch = (p.Grade + (Launches(line, blocks, physics, p.Piece) ? physics.Blocks[blocks[p.Piece].Id].Launch!.Value : 0), p.Piece);
                // (On a wall or a pipe loop the wall holds the car: a loop's climb starts no crest flight, task 10.7a.)
                if (launch is not null || (i0 > 0 && !p.Gap && p.Wall is null && !jumpsFrom.Contains(p.Piece) && !launches[p.Piece]
                    && p.Curvature < 0 && speed * speed * -p.Curvature > g / Math.Sqrt(1 + p.Grade * p.Grade)))
                {
                    var flight = Fly(line, physics, i0, speed, airborne, v, limit, back, launch, jump, solid, walls);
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
                        if (line.Areas[f.TakeoffPiece] && !f.Jump)
                            problems.Add(new PhysicsProblem("area-takeoff", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        if (f.ShortPiece is not null)
                            problems.Add(new PhysicsProblem("jump-short", f.TakeoffPiece, f.SpeedKmh, f.NeededKmh, f));
                        else if (f.Gap && f.LandingPiece is not null && f.LandingAngle > physics.Margins.LandingAngle.Value + 1e-9)
                            problems.Add(new PhysicsProblem("jump-landing", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        if (f.Blocked is not null)
                            problems.Add(new PhysicsProblem("jump-blocked", f.TakeoffPiece, f.SpeedKmh, 0, f));
                        if (f.RingMissed is { } ring)
                            problems.Add(new PhysicsProblem("jump-ring", ring, f.SpeedKmh, 0, f));
                        var grade = launch?.Grade ?? p.Grade;
                        time += f.Metres / Math.Max(1e-6, speed / Math.Sqrt(1 + grade * grade));
                        i0 = flight.Value.LandingPoint;
                        continue;
                    }
                }

                // Onto a walled turn (task 10.5, decision 142): it must be entered fast enough, and round it
                // the car keeps the measured share of its speed, losing it evenly (in v²) along the corner. A run starts
                // afresh on each piece: one stunt's ride right after another's (a road loop after a pipe loop) is its own.
                if (p.Wall is { } wallBlock && (i0 == 0 || pts[i0 - 1].Wall is null || pts[i0 - 1].Piece != p.Piece))
                {
                    var end = i0;
                    while (end + 1 < n && pts[end + 1].Wall is not null && pts[end + 1].Piece == p.Piece)
                        end++;
                    var wallPhysics = physics.Blocks.GetValueOrDefault(wallBlock);
                    onWall = (speed, p.S, pts[end].S, wallPhysics?.WallExit?.Value ?? 1);
                    if (wallPhysics?.MinEntrySpeed is { } wallMin && speed * PhysicsTable.KmhPerMs < wallMin * physics.Margins.MinSpeed - ToleranceKmh)
                        problems.Add(new PhysicsProblem("min-speed", p.Piece, speed * PhysicsTable.KmhPerMs, wallMin * physics.Margins.MinSpeed));
                }
                if (pts[i0 + 1].Wall is not null && onWall is { } wallRun && wallRun.S1 > wallRun.S0)
                {
                    var (wallDist, _) = Step(p, pts[i0 + 1]);
                    var share = Math.Clamp((pts[i0 + 1].S - wallRun.S0) / (wallRun.S1 - wallRun.S0), 0, 1);
                    var wallNext = Math.Min(Math.Sqrt(wallRun.V0 * wallRun.V0 * (1 - share * (1 - wallRun.Keep * wallRun.Keep))), back[i0 + 1]);
                    v[i0 + 1] = wallNext;
                    var wallAvg = (speed + wallNext) / 2;
                    time += wallAvg > 1e-6 ? wallDist * stretch[i0] / wallAvg * slower[i0] : 0;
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
                    : physics.Acceleration.At(speed * PhysicsTable.KmhPerMs);
                var accel = engine - gs * s;
                var next = Math.Sqrt(Math.Max(0, speed * speed + 2 * accel * dist));
                if (next > back[i0 + 1])
                    next = Math.Max(back[i0 + 1], Math.Sqrt(Math.Max(0, speed * speed - 2 * (Brake(speed) - boosted + gs * s) * dist)));
                boostOver[i0 + 1] = next > back[i0 + 1] && (time < boostUntil || boostOver[i0]);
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
                    d *= stretch[i];
                    var avg = (v[i] + v[i + 1]) / 2;
                    seconds += avg > 1e-6 ? d / avg * slower[i] : 0;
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
                // A piece whose wall run starts at its entry on the same block (a road loop) was judged there already.
                var entryBlock = entryBlocks?[piece] ?? blocks[piece].Id;
                if (pts[first].Wall != entryBlock && physics.Blocks.TryGetValue(entryBlock, out var bp) && bp.MinEntrySpeed is { } minEntry)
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
        double[] limit, double[] back, (double Grade, int Piece)? launch = null, bool jump = false, IReadOnlyDictionary<GridCell, int>? solid = null,
        IReadOnlyDictionary<GridCell, int>? walls = null)
    {
        var pts = line.Points;
        var start = pts[from];
        var startGrade = launch?.Grade ?? start.Grade;
        var cos = 1 / Math.Sqrt(1 + startGrade * startGrade);
        // (a car standing at a gap still falls into it: the smallest speed keeps the sums finite)
        var vh = Math.Max(speed * cos, 1e-3);
        var vz = speed * startGrade * cos;
        double g = physics.Gravity;
        var highest = 0.0;
        var landing = -1;
        var overGap = jump;
        int? shortPiece = null;
        var neededSpeed = 0.0;
        GridCell? blocked = null;
        var blockedPiece = -1;
        var blockedByWall = false;
        double cellWidth = physics.CellWidth, cellHeight = physics.CellHeight;
        GridCell CellAt(int j, double z) =>
            new((int)Math.Floor(pts[j].X / cellWidth), (int)Math.Floor(z / cellHeight), (int)Math.Floor(pts[j].Z / cellWidth));
        for (var j = from + 1; j < pts.Count; j++)
        {
            var t = (pts[j].S - start.S) / vh;
            var z = start.Height + vz * t - g * t * t / 2;
            // A jump flies into no border wall, over the gap or the pieces on either side of it (task 9.5).
            if (jump && walls is not null && blocked is null && walls.TryGetValue(CellAt(j, z), out var area))
                (blocked, blockedPiece, blockedByWall) = (CellAt(j, z), area, true);
            if (pts[j].Gap)
            {
                // No road to land on (task 9.5); nothing else may be in the way.
                overGap = true;
                highest = Math.Max(highest, z - pts[j].Height);
                if (solid is not null && blocked is null && pts[j - 1].Gap)
                {
                    var cell = CellAt(j, z);
                    if (solid.TryGetValue(cell, out var other) && other != pts[j].Piece)
                        (blocked, blockedPiece) = (cell, other);
                }
                continue;
            }
            if (pts[j - 1].Gap && shortPiece is null)
            {
                // The road after a gap: reached even at the jumpSpeed share of the takeoff speed?
                var min = JumpSpeed(start.Height, startGrade, pts[j].S - start.S, pts[j].Height, g);
                if (speed * physics.Margins.JumpSpeed.Value < min - 1e-9)
                    (shortPiece, neededSpeed) = (pts[j].Piece, min / physics.Margins.JumpSpeed.Value);
                if (z < pts[j].Height)
                {
                    // Short: it hits the front of the road beyond the gap (or falls past it); the run goes on from there.
                    landing = j;
                    break;
                }
            }
            if (z <= pts[j].Height)
            {
                landing = j;
                break;
            }
            highest = Math.Max(highest, z - pts[j].Height);
        }
        if (highest <= physics.BumpHeight && !overGap)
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

        // Rings flown through (task 9.17, decision 132): at every point of the ring the car is inside its
        // opening, at its speed and at the jumpSpeed share of it (a jump mustn't only work at one speed).
        int? ringMissed = null;
        var ringOffset = 0.0;
        foreach (var (piece, first, last, below, above) in line.Rings)
        {
            if (first <= from || first > end || ringMissed is not null)
                continue;
            foreach (var share in new[] { 1.0, physics.Margins.JumpSpeed.Value })
            {
                for (var j = first; j <= Math.Min(last, end); j++)
                {
                    var tj = (pts[j].S - start.S) / (vh * share);
                    var rel = start.Height + vz * share * tj - g * tj * tj / 2 - pts[j].Height;
                    var off = rel > above ? rel - above : rel < -below ? rel + below : 0;
                    if (Math.Abs(off) > Math.Abs(ringOffset) + 1e-9)
                        (ringMissed, ringOffset) = (piece, off);
                }
            }
        }

        // How steeply the car meets the road it lands on after a gap (task 9.5): its path's angle
        // below the horizontal, less the road's.
        var angle = landing >= 0 && overGap
            ? (Math.Atan2(-vzEnd, vh) + Math.Atan(pts[landing].Grade)) * 180 / Math.PI
            : 0;

        var kmh = PhysicsTable.KmhPerMs;
        var flight = new Flight(launch?.Piece ?? start.Piece, speed * kmh, pts[end].S - start.S, highest,
            landing < 0 ? null : pts[landing].Piece, landing < 0 ? 0 : v[landing] * kmh, curve, gap, gate, gateHeight, speedHit, hitKmh, hitLimit,
            jump, overGap, shortPiece, neededSpeed * kmh, angle, blocked, blockedPiece, blockedByWall, ringMissed, ringOffset);
        return (flight, end);
    }

    /// <summary>
    /// The slowest speed (m/s) at which a car taking off at <paramref name="h0"/> (m) with grade
    /// <paramref name="grade"/> is still at or above <paramref name="h1"/> after <paramref name="d"/>
    /// metres (horizontally) of free flight; infinite when no speed will do.
    /// </summary>
    public static double JumpSpeed(double h0, double grade, double d, double h1, double gravity)
    {
        var rise = h0 + grade * d - h1;
        if (d <= 1e-9)
            return rise >= -1e-9 ? 0 : double.PositiveInfinity;
        if (rise <= 0)
            return double.PositiveInfinity;
        var vh = Math.Sqrt(gravity * d * d / (2 * rise));
        return vh * Math.Sqrt(1 + grade * grade);
    }
}
