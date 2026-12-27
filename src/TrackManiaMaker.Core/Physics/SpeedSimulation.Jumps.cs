using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Physics;

public static partial class SpeedSimulation
{
    /// <summary>The cells a flight looks up while it is followed (each thread's own; the flight keeps an exactly sized copy).</summary>
    [ThreadStatic] private static List<(bool Wall, GridCell Cell, int Found)>? LookupScratch;

    /// <summary>
    /// A flight (gravity and air drag, <see cref="AirPath"/>) from point <paramref name="from"/> at <paramref name="speed"/> (m/s),
    /// following the line's horizontal direction. Marks the points in the air, sets their
    /// speeds and returns where the car lands; null when it never gets more than the bump
    /// height above the road (a bump, not a flight).
    /// </summary>
    private static (Flight Flight, int LandingPoint)? Fly(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable physics, int from, double speed, bool[] airborne, double[] v,
        double[] limit, double[] back, out int read, out FlightLookups? lookups, (double Grade, int Piece)? launch = null, bool jump = false, IReadOnlyDictionary<GridCell, int>? solid = null,
        IReadOnlyDictionary<GridCell, int>? walls = null)
    {
        var pts = line.PointArray;
        var n = line.PointCount;
        // The furthest point read (n: up to the line's end), and the grid cells looked up, for a later run to reuse this (task 11.5).
        read = from + 1;
        var cells = LookupScratch ??= [];
        cells.Clear();
        var start = pts[from];
        var startGrade = launch?.Grade ?? start.Grade;
        var cos = 1 / Math.Sqrt(1 + startGrade * startGrade);
        // (a car standing at a gap still falls into it: the smallest speed keeps the sums finite)
        var drag = physics.AirDrag?.Value ?? 0;
        var path = new AirPath(Math.Max(speed * cos, 1e-3), speed * startGrade * cos, physics.Gravity, drag);
        var highest = 0.0;
        var landing = -1;
        var overGap = jump;
        int? shortPiece = null;
        var neededSpeed = 0.0;
        GridCell? blocked = null;
        var blockedPiece = -1;
        var blockedByWall = false;
        double cellWidth = physics.CellWidth, cellHeight = physics.CellHeight;
        int Level(double z) => (int)Math.Floor(z / cellHeight);
        // Looks the cell up in the grid (walls or pieces), notes what it found for a later run, and returns whose it is (-1 = nobody's).
        int Look(bool wall, IReadOnlyDictionary<GridCell, int> grid, GridCell cell)
        {
            var owner = grid.TryGetValue(cell, out var found) ? found : -1;
            cells.Add((wall, cell, owner));
            return owner;
        }
        // No flight goes into a border wall (task 9.5) or another piece, over a gap or not (decision 212): the cells from the car
        // at the jumpSpeed share of its speed (as low as the road) up to the headroom above it at full speed must be free. The
        // pieces it follows, from the one before its takeoff (it may just have left that) to the one after the point, are judged
        // by the rules below; over a gap only the next piece is.
        var slower = path.Scaled(physics.Margins.JumpSpeed.Value);
        var headroom = physics.Margins.Headroom?.Value ?? 0;
        // (the last cells found free, and for which piece: the points lie closer than the cells, so most of them only see the same again)
        (GridCell Low, int High, int Piece, bool Gap, bool Pieces) free = (default, -1, -1, false, false);
        void CheckWay(int j, double z)
        {
            var road = pts[j].Height;
            if (blocked is not null || (z <= road && !pts[j].Gap))
                return;
            // (the slower path only matters where it may be in a lower cell than the full speed's)
            var low = GridCell.At(pts[j].X, z, pts[j].Z, cellWidth, cellHeight);
            if (Level(Math.Min(z, road)) != low.Y)
                low = low with { Y = Level(Math.Min(z, Math.Max(road, start.Height + slower.Height(pts[j].S - start.S)))) };
            var high = Level(z + headroom);
            var pieces = !pts[j].Gap || pts[j - 1].Gap;
            if (low.X == free.Low.X && low.Z == free.Low.Z && low.Y >= free.Low.Y && high <= free.High && pts[j].Piece == free.Piece && pts[j].Gap == free.Gap && pieces == free.Pieces)
                return;
            for (var cell = low; cell.Y <= high && blocked is null; cell = cell with { Y = cell.Y + 1 })
            {
                if (walls is not null && Look(true, walls, cell) is >= 0 and var area)
                    (blocked, blockedPiece, blockedByWall) = (cell, area, true);
                else if (solid is not null && pieces && Look(false, solid, cell) is >= 0 and var other
                    && (pts[j].Gap ? other != pts[j].Piece : other < (launch?.Piece ?? start.Piece) - 1 || other > pts[j].Piece + 1))
                    (blocked, blockedPiece) = (cell, other);
            }
            free = (low, high, pts[j].Piece, pts[j].Gap, pieces);
        }
        for (var j = from + 1; j < n; j++)
        {
            var z = start.Height + path.Height(pts[j].S - start.S);
            read = j;
            CheckWay(j, z);
            if (pts[j].Gap)
            {
                // No road to land on (task 9.5); nothing else may be in the way.
                overGap = true;
                highest = Math.Max(highest, z - pts[j].Height);
                continue;
            }
            if (pts[j - 1].Gap && shortPiece is null)
            {
                // The road after a gap: reached even at the jumpSpeed share of the takeoff speed?
                var min = JumpSpeed(start.Height, startGrade, pts[j].S - start.S, pts[j].Height, physics.Gravity, drag);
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
        if (landing < 0)
            read = n;
        lookups = overGap || cells.Count > 0 ? new FlightLookups(solid is null, walls is null, cells.Count == 0 ? [] : cells.ToArray()) : null;
        if (highest <= physics.BumpHeight && !overGap)
            return null;

        var end = landing < 0 ? n - 1 : landing;
        var dEnd = pts[end].S - start.S;
        var (vhEnd, vzEnd) = (path.HorizontalSpeed(dEnd), path.VerticalSpeed(dEnd));
        for (var j = from + 1; j <= end; j++)
        {
            airborne[j] = j < end || landing < 0;
            v[j] = path.Speed(pts[j].S - start.S);
        }
        if (landing >= 0)
        {
            // Keep the part of the velocity that points along the road.
            var roadCos = 1 / Math.Sqrt(1 + pts[landing].Grade * pts[landing].Grade);
            v[landing] = Math.Max(0, vhEnd * roadCos + vzEnd * pts[landing].Grade * roadCos);
        }

        // How the car touches down (decision 183): it keeps the spin it took off with, so it lands turned against its path by
        // that spin × its airtime, and hits the road with the part of its velocity across the road. Settling takes the
        // landing clearance plus room for both.
        var clearUntil = pts[end].S + (landing < 0 ? 0 : physics.Margins.LandingClearance);
        var intoRoad = landing < 0 ? 0 : SpeedIntoRoad(vhEnd, vzEnd, pts[landing].Grade);
        double slip = 0, impact = 0, room = landing < 0 ? 0 : physics.Margins.LandingClearance.Value;
        if (landing >= 0 && physics.Landing is { } settle)
        {
            var takeoff = launch?.Piece ?? start.Piece;
            var spin = TakeoffSpin(line, blocks, physics, settle, takeoff, pts[Math.Min(from + 1, end)].Piece);
            slip = Math.Min(90, spin * path.Time(dEnd) * 180 / Math.PI);
            impact = intoRoad * settle.HitShare;
            room = settle.Settle(room, slip, impact);
        }

        // Curves and stunts flown over or starting before the car has settled after landing: it can't steer or ride a wall
        // well while it still slides and bounces (decision 183; a stunt is where a ride starts). Diagonals don't mind (real
        // runs keep their speed there either way): they only need the landing clearance.
        var settleUntil = Math.Max(pts[end].S + room, clearUntil);
        int? curve = null;
        var gap = 0.0;
        var stunt = false;
        // (a launch takes off at the next piece's entry, so that piece counts too)
        var after = launch is null ? start.Piece + 1 : start.Piece;
        var next = after;
        for (; next < line.KindArray.Length; next++)
        {
            read = Math.Max(read, line.FirstPointArray[next]);
            var pieceStart = pts[line.FirstPointArray[next]].S;
            if (pieceStart >= settleUntil)
                break;
            if (line.KindArray[next] == PieceKind.Curve || (line.ShiftArray[next] && pieceStart < clearUntil))
            {
                // (a prefab ridden as a stunt, e.g. a loop, may also count as a curve next)
                (curve, gap, stunt) = (next, pieceStart - pts[end].S, pts[line.FirstPointArray[next]].Wall is not null);
                break;
            }
        }
        if (next == line.KindArray.Length)
            read = n;
        if (landing >= 0)
            for (var j = from + 1; ; j++)
            {
                read = Math.Max(read, j);
                if (j >= n || pts[j].S >= settleUntil)
                    break;
                if (curve is not null && pts[j].S >= pts[end].S + gap)
                    break;
                if (pts[j].Wall is { } wall && (pts[j - 1].Wall != wall || pts[j - 1].Piece != pts[j].Piece))
                {
                    (curve, gap, stunt) = (pts[j].Piece, pts[j].S - pts[end].S, true);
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
            for (; j < n && pts[j].S < clearUntil; j++)
                Hit(j, v[landing], limit[j]);
            read = Math.Max(read, j);
            if (j < n && v[landing] > back[j])
            {
                // The limit it can't brake down to: where the backward pass stops braking.
                var k = j;
                while (k + 1 < n && back[k] < limit[k])
                    k++;
                read = Math.Max(read, k + 1);
                var needed = v[landing] - back[j];
                if (needed * PhysicsTable.KmhPerMs > Math.Max(ToleranceKmh, hitKmh - hitLimit))
                    (speedHit, hitKmh, hitLimit) = (pts[k].Piece, v[landing] * PhysicsTable.KmhPerMs, (v[landing] - needed) * PhysicsTable.KmhPerMs);
            }
        }

        // Gates flown over: the car is higher than the gate above every point under it (a gate piece, decision 104: or a checkpoint in an area).
        int? gate = null;
        var gateHeight = 0.0;
        foreach (var (piece, first, last) in line.GateArray)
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
                lowest = Math.Min(lowest, start.Height + path.Height(pts[j].S - start.S) - pts[j].Height);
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
                var shared = path.Scaled(share);
                for (var j = first; j <= Math.Min(last, end); j++)
                {
                    var rel = start.Height + shared.Height(pts[j].S - start.S) - pts[j].Height;
                    var off = rel > above ? rel - above : rel < -below ? rel + below : 0;
                    if (Math.Abs(off) > Math.Abs(ringOffset) + 1e-9)
                        (ringMissed, ringOffset) = (piece, off);
                }
            }
        }

        // How steeply the car meets the road it lands on (task 9.5).
        var angle = landing >= 0 ? LandingDegrees(vhEnd, vzEnd, pts[landing].Grade) : 0;

        var kmh = PhysicsTable.KmhPerMs;
        var flight = new Flight(launch?.Piece ?? start.Piece, speed * kmh, pts[end].S - start.S, highest,
            landing < 0 ? null : pts[landing].Piece, landing < 0 ? 0 : v[landing] * kmh, curve, gap, room, slip, impact, stunt, gate, gateHeight, speedHit, hitKmh, hitLimit,
            jump, overGap, shortPiece, neededSpeed * kmh, angle, blocked, blockedPiece, blockedByWall, ringMissed, ringOffset, intoRoad, landing >= 0 && pts[landing].Grade > 0);
        return (flight, end);
    }

    /// <summary>The angle (degrees) between the car's path as it lands and the road: the path's below the horizontal, less the road's.</summary>
    private static double LandingDegrees(double horizontal, double vertical, double grade) =>
        (PortableMath.Atan2(-vertical, horizontal) + PortableMath.Atan(grade)) * 180 / Math.PI;

    /// <summary>The part of the car's speed (m/s) straight into the road it lands on.</summary>
    private static double SpeedIntoRoad(double horizontal, double vertical, double grade) =>
        Math.Max(0, (horizontal * grade - vertical) / Math.Sqrt(1 + grade * grade));

    /// <summary>Whether a flight not over a gap meets the road steeper than it may (decision 216).</summary>
    private static bool LandsTooSteeply(PhysicsTable physics, double degrees) =>
        physics.Margins.FlightLandingAngle is { } steepest && degrees > steepest.Value + 1e-9;

    /// <summary>Whether a flight not over a gap hits climbing road harder than it may (decision 230).</summary>
    private static bool HitsUphillTooHard(PhysicsTable physics, double intoRoad, bool uphill) =>
        uphill && physics.Margins.UphillLandingSpeed is { } hardest && intoRoad > hardest.Value + 1e-9;

    /// <summary>
    /// The fastest speed (m/s, in steps of 2 % down from <paramref name="speed"/>) at which the car, taking off from the crest at
    /// point <paramref name="from"/>, meets the road neither too steeply (decision 216) nor, uphill, too hard (decision 230); at the least
    /// the speed that keeps it on the road there. <paramref name="read"/> = the furthest point looked at (the line's end: its length).
    /// </summary>
    private static double FlatEnough(DrivingLine line, PhysicsTable physics, int from, double speed, out int read)
    {
        var pts = line.PointArray;
        read = from + 1;
        ref readonly var start = ref pts[from];
        var cos = 1 / Math.Sqrt(1 + start.Grade * start.Grade);
        var grounded = Math.Sqrt(physics.Gravity * cos / -start.Curvature);
        var drag = physics.AirDrag?.Value ?? 0;
        // Slower the car falls sooner: it never lands further on than at a higher speed. So the first, fastest flight is followed, and noted for each
        // point on its way how fast the car must be to pass above it (decision 239).
        var clears = ClearSpeeds;
        var last = -1;
        for (var at = speed; at > grounded; at *= 0.98)
        {
            var path = new AirPath(at * cos, at * start.Grade * cos, physics.Gravity, drag);
            var j = from + 1;
            if (last < 0)
            {
                while (j < line.PointCount && start.Height + path.Height(pts[j].S - start.S) > pts[j].Height)
                    j++;
                read = Math.Max(read, j);
                if (j == line.PointCount)
                    return at;
                last = j;
                if (clears is null || clears.Length < last - from)
                    ClearSpeeds = clears = new (double, double)[Math.Max(last - from, 256)];
                for (var k = from + 1; k < last; k++)
                    clears[k - from] = ClearSpeed(start.Height + start.Grade * (pts[k].S - start.S) - pts[k].Height, pts[k].S - start.S, physics.Gravity, drag);
            }
            else
                while (j < last)
                {
                    var (falls, flies) = clears![j - from];
                    if (path.Vh <= falls || path.Vh < flies && !(start.Height + path.Height(pts[j].S - start.S) > pts[j].Height))
                        break;
                    j++;
                }
            var d = pts[j].S - start.S;
            var (vh, vz, grade) = (path.HorizontalSpeed(d), path.VerticalSpeed(d), pts[j].Grade);
            if (!LandsTooSteeply(physics, LandingDegrees(vh, vz, grade)) && !HitsUphillTooHard(physics, SpeedIntoRoad(vh, vz, grade), grade > 0))
                return at;
        }
        return grounded;
    }

    // Reused by every crest a thread looks at.
    [ThreadStatic]
    private static (double Falls, double Flies)[]? ClearSpeeds;

    /// <summary>
    /// The horizontal speeds (m/s) up to which a car taking off surely doesn't, and from which it surely does pass above a point <paramref name="d"/> metres on that
    /// lies <paramref name="below"/> metres under its takeoff direction. Between the two only the path itself tells (<see cref="AirPath.Height"/>).
    /// </summary>
    public static (double Falls, double Flies) ClearSpeed(double below, double d, double gravity, double drag)
    {
        // (too close to tell from rounded numbers)
        if (below < 1e-3)
            return (0, double.PositiveInfinity);
        // It falls g d²/v² · (1/2 + u/3 + u²/4 + …) by there, u = drag · d / v: at least the first two, at most 1/2 + u / (3 (1 − u)).
        var k = gravity * d * d / below;
        var slowest = Math.Sqrt(k / 2);
        var u = drag * d / slowest;
        if (u >= 1)
            return (slowest * (1 - 1e-9), double.PositiveInfinity);
        var fastest = Math.Sqrt(k * (0.5 + u / (3 * (1 - u))));
        return (Math.Sqrt(k * (0.5 + drag * d / fastest / 3)) * (1 - 1e-9), fastest * (1 + 1e-9));
    }

    /// <summary>
    /// How fast the car spins about its up axis leaving the road (rad/s, decision 183): a block's own <c>takeoffSpin</c> where it
    /// takes off from it or onto it (a tilted road twisting away under the car), else the table's spin for a curve, a diagonal or
    /// plain road.
    /// </summary>
    private static double TakeoffSpin(DrivingLine line, IReadOnlyList<CatalogBlock> blocks, PhysicsTable physics, LandingPhysics settle, int takeoff, int next)
    {
        double? own = null;
        foreach (var piece in new[] { takeoff, next })
            if (physics.Block(blocks[piece].Id)?.TakeoffSpin is { } s)
                own = Math.Max(own ?? 0, s);
        if (own is { } spin)
            return spin;
        return line.KindArray[takeoff] == PieceKind.Curve ? settle.CurveSpin : line.ShiftArray[takeoff] ? settle.DiagonalSpin : settle.RoadSpin;
    }

    /// <summary>
    /// The slowest speed (m/s) at which a car taking off at <paramref name="h0"/> (m) with grade
    /// <paramref name="grade"/> is still at or above <paramref name="h1"/> after <paramref name="d"/>
    /// metres (horizontally) of flight with air drag <paramref name="drag"/> (<see cref="AirPath"/>);
    /// infinite when no speed will do.
    /// </summary>
    public static double JumpSpeed(double h0, double grade, double d, double h1, double gravity, double drag = 0)
    {
        var rise = h0 + grade * d - h1;
        if (d <= 1e-9)
            return rise >= -1e-9 ? 0 : double.PositiveInfinity;
        if (rise <= 0)
            return double.PositiveInfinity;
        var cos = Math.Sqrt(1 + grade * grade);
        var vh = Math.Sqrt(gravity * d * d / (2 * rise));
        if (drag <= 0)
            return vh * cos;
        // With drag no closed form: the height reached grows with the speed, so bisect.
        bool Reaches(double speed) => h0 + AirPath.Of(speed, grade, gravity, drag).Height(d) >= h1;
        var (lo, hi) = (0.0, vh * cos);
        while (!Reaches(hi))
            (lo, hi) = (hi, hi * 2);
        for (var k = 0; k < 60 && hi - lo > 1e-9 * hi; k++)
        {
            var mid = (lo + hi) / 2;
            if (Reaches(mid))
                hi = mid;
            else
                lo = mid;
        }
        return hi;
    }
}
