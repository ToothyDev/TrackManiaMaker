using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// One point of the driving line, about every metre: which piece it is in, the horizontal
/// distance driven from the start (m), the road's height (m), its grade (rise per metre, in
/// driving direction), its vertical curvature (1/m; negative = crest), and the radius (m) the
/// car turns on there (0 = straight). <see cref="Effect"/>: the block whose effect (a turbo)
/// starts here although the piece doesn't change, e.g. a turbo strip in an area (decision 97).
/// <see cref="Gap"/>: there is no road here, the car jumps over it (task 9.5); the point belongs to
/// the piece it jumps from, its height and grade run straight from that piece's exit to the next
/// piece's entry, and at the first point of a gap the grade is the one the car takes off at.
/// <see cref="X"/>, <see cref="Z"/>: where the point is (m, on the racing line). <see cref="Wall"/>: the
/// point is on a walled turn (a wallride, task 10.5): the car rides the wall round the corner, and
/// this block's physics (the area's quarter pipe) says how. <see cref="Ride"/>: the point is where the car comes over
/// from its lane to such a wall or goes back (task 10.5d): it drifts across, no grip limit.
/// </summary>
public readonly record struct LinePoint(int Piece, double S, double Height, double Grade, double Curvature, double TurnRadius, string? Effect = null,
    bool Gap = false, double X = 0, double Z = 0, string? Wall = null, bool Ride = false);

/// <summary>What a piece means for driving: a curve, a gate (checkpoint, finish) or plain road.</summary>
public enum PieceKind
{
    Road,
    Curve,
    Gate,
}

/// <summary>
/// The line a car drives along a track (decision 75). First the road's centre line, from the
/// catalog's shapes alone:
/// <list type="bullet">
/// <item>road ends sit in the middle of a cell side, at the height of the cell's floor;</item>
/// <item>a piece whose exit points the same way as its entry is straight, a quarter turn is
///   a circle arc through both ends (GT curve 2: radius 1.5 cells, the 1 × 1 corner: 0.5);</item>
/// <item>heights follow a smooth curve (cubic) from the entry's height and grade to the
///   exit's, where a sloped road end has the table's <c>slopeGrade</c>.</item>
/// </list>
/// Then the racing line: the centre line smoothed (a moving average over ± <c>lineSmoothing</c>
/// metres, a few times), then pulled back to at most <c>lineOffset</c> from the centre, so
/// drivers cut corners and drive straight through zigzags, as they do in the game.
/// Distances and turn radii come from the racing line, heights from the centre line.
/// An area piece (decision 94) brings its own line: its centre line is that line, flat, or
/// through its slopes' row boundaries (decision 101) as a smooth curve between them, like a
/// row of slope blocks. A checkpoint inside an area (decision 104) is a gate over the line's
/// points in its cell.
/// </summary>
public sealed class DrivingLine
{
    /// <summary>Largest distance (m) between two points of the centre line.</summary>
    public const double Step = 1.0;

    /// <summary>How often the moving average is applied; 4 box filters ≈ a smooth bell-shaped one.</summary>
    public const int SmoothingPasses = 4;

    /// <summary>Points (each side) used to measure how sharply the racing line turns.</summary>
    public const int RadiusSpan = 6;

    /// <summary>Turns wider than this radius (m) count as straight.</summary>
    public const double StraightRadius = 10_000;

    private DrivingLine(IReadOnlyList<LinePoint> points, IReadOnlyList<PieceKind> kinds, IReadOnlyList<int> firstPoint, IReadOnlyList<(int Piece, int First, int Last)> gates,
        IReadOnlyList<bool> areas, IReadOnlyList<bool> leavesHigher, IReadOnlyList<bool> shifts)
    {
        Shifts = shifts;
        Points = points;
        Kinds = kinds;
        FirstPoint = firstPoint;
        Gates = gates;
        Areas = areas;
        LeavesHigher = leavesHigher;
    }

    public IReadOnlyList<LinePoint> Points { get; }

    /// <summary>Per piece: curve, gate or plain road.</summary>
    public IReadOnlyList<PieceKind> Kinds { get; }

    /// <summary>Per piece: index of its first point (its entry). The last piece ends at the last point.</summary>
    public IReadOnlyList<int> FirstPoint { get; }

    /// <summary>
    /// The gates the car passes, in driving order: the piece and the first and last point under
    /// the gate — a whole checkpoint or finish piece, or a checkpoint inside an area (decision 104).
    /// </summary>
    public IReadOnlyList<(int Piece, int First, int Last)> Gates { get; }

    /// <summary>Per piece: an area (it brings its own line, decision 94).</summary>
    public IReadOnlyList<bool> Areas { get; }

    /// <summary>
    /// Per piece: the car leaves it through a road end whose surface is higher than the one it
    /// came in through (e.g. platform to road; decision 105: such a block may launch the car).
    /// </summary>
    public IReadOnlyList<bool> LeavesHigher { get; }

    /// <summary>
    /// Per piece: plain road that shifts sideways (a diagonal): the car steers through it, so a
    /// flight must not pass over it or land just before it, like a curve (task 8.14).
    /// </summary>
    public IReadOnlyList<bool> Shifts { get; }

    /// <summary>
    /// The jumps (task 9.5), in driving order: the piece the car jumps from, the first point of the
    /// gap (the piece's exit, where the car takes off) and the first point after it (the next
    /// piece's entry).
    /// </summary>
    public IReadOnlyList<(int Piece, int First, int Entry)> Jumps { get; private init; } = [];

    /// <summary>
    /// The rings the car flies through (task 9.17, decision 132), in driving order: the piece and its
    /// first and last point, and how far (m) below and above its road ends the car may pass (its opening,
    /// from the physics table). A ring has no road: its points are gap points, part of the jump from the
    /// piece before it to the piece after it.
    /// </summary>
    public IReadOnlyList<(int Piece, int First, int Last, double Below, double Above)> Rings { get; private init; } = [];

    /// <summary>
    /// Builds the line for a track whose pieces all join (the geometry checks passed):
    /// <paramref name="links"/>[i] = (exit of piece i, entry of piece i + 1).
    /// </summary>
    public static DrivingLine Build(
        IReadOnlyList<CatalogBlock> blocks,
        IReadOnlyList<(WorldConnector Exit, WorldConnector Entry)> links,
        PhysicsTable physics,
        IReadOnlyList<IReadOnlyList<(double X, double Z)>?>? lines = null,
        IReadOnlyList<IReadOnlyList<(int Point, string Block)>?>? effects = null,
        IReadOnlyList<IReadOnlyList<(int Point, int Level, Incline Incline)>?>? knots = null,
        IReadOnlyList<IReadOnlyList<(int From, int To, string Block)>?>? gates = null,
        IReadOnlyList<IReadOnlyList<LineRow>?>? rows = null,
        IReadOnlyList<IReadOnlyList<(int From, int To, string Block)>?>? walls = null,
        IReadOnlyList<IReadOnlyList<(int From, int To)>?>? rides = null)
    {
        if (blocks.Count < 2 || links.Count != blocks.Count - 1)
            throw new ArgumentException("A driving line needs a start, a finish and a link between each two pieces.");
        var ends = new List<(WorldConnector?, WorldConnector?)>();
        for (var i = 0; i < blocks.Count; i++)
            ends.Add((i > 0 ? links[i - 1].Entry : null, i + 1 < blocks.Count ? links[i].Exit : null));
        return FromEnds(blocks, ends, physics, lines, effects, knots, gates, rows, walls, rides);
    }

    /// <summary>
    /// Builds the line through the given road ends of each piece: no entry = the start (the
    /// line begins at the spawn point), no exit = the finish (it ends at the finish line).
    /// A last piece with an exit ends the line at that exit (an unfinished track). Where a piece's
    /// exit doesn't meet the next piece's entry (not in the same place, or not at the same height:
    /// a ramp's lip), the car jumps (task 9.5): gap points run straight from the one to the other.
    /// <paramref name="lines"/>: per piece, an area's own line in cells (null = from its road ends);
    /// <paramref name="effects"/>: per piece, blocks along that line whose effect the car gets
    /// (index of the line point where it starts, block id); <paramref name="knots"/>: per piece,
    /// where that line climbs or falls (index of the line point, level above the entry, incline);
    /// <paramref name="gates"/>: per piece, checkpoints along that line (indices of the line points
    /// entering and leaving the checkpoint's cell, block id); <paramref name="rows"/>: per piece, the
    /// road under each point of that line where it crosses slopes at an angle (decision 110);
    /// <paramref name="walls"/>: per piece, walled turns along that line (indices of the line points
    /// where they start and end, the block whose physics applies; task 10.5); <paramref name="rides"/>: per piece, where the
    /// car comes over to such a wall and goes back (indices of the line points, task 10.5d).
    /// </summary>
    public static DrivingLine FromEnds(
        IReadOnlyList<CatalogBlock> blocks,
        IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends,
        PhysicsTable physics,
        IReadOnlyList<IReadOnlyList<(double X, double Z)>?>? lines = null,
        IReadOnlyList<IReadOnlyList<(int Point, string Block)>?>? effects = null,
        IReadOnlyList<IReadOnlyList<(int Point, int Level, Incline Incline)>?>? knots = null,
        IReadOnlyList<IReadOnlyList<(int From, int To, string Block)>?>? gates = null,
        IReadOnlyList<IReadOnlyList<LineRow>?>? rows = null,
        IReadOnlyList<IReadOnlyList<(int From, int To, string Block)>?>? walls = null,
        IReadOnlyList<IReadOnlyList<(int From, int To)>?>? rides = null)
    {
        if (blocks.Count < 2 || ends.Count != blocks.Count)
            throw new ArgumentException("A driving line needs at least 2 pieces and the road ends of each.");

        // Each piece's road first, so the centre line's list is made at about its final size
        // (the generator simulates thousands of tracks; growing it cost more than filling it, task 11.3).
        var segments = new SegmentShape[blocks.Count];
        var estimate = 1;
        for (var i = 0; i < blocks.Count; i++)
        {
            var area = lines?[i] is not null && ends[i] is { Entry: not null, Exit: not null };
            var segment = area
                ? AreaSegment(ends[i].Entry!, ends[i].Exit!, lines![i]!, knots?[i], rows?[i], physics)
                : Segment(ends[i].Entry, ends[i].Exit, physics);
            // A bump (task 9.21, decision 133): its road dips between its road ends.
            if (!area && ends[i] is { Entry: not null, Exit: not null } && physics.Blocks.TryGetValue(blocks[i].Id, out var bumpPhysics) && bumpPhysics.Dip is { } dip)
                segment = segment with { Dip = dip };
            segments[i] = segment;
            estimate += Math.Max(1, (int)Math.Ceiling(segment.Length / Step - 1e-9));
        }
        var centre = ScratchCentre ??= [];
        centre.Clear();
        centre.EnsureCapacity(estimate + estimate / 8);
        var kinds = new List<PieceKind>();
        var firstPoint = new List<int>();
        var gatePoints = new List<(int Piece, int First, int Last)>();
        var areas = new List<bool>();
        var leavesHigher = new List<bool>();
        var shifts = new List<bool>();
        var jumps = new List<(int Piece, int First, int Entry)>();
        var rings = new List<(int Piece, int First, int Last, double Below, double Above)>();
        for (var i = 0; i < blocks.Count; i++)
        {
            var ring = physics.Blocks.TryGetValue(blocks[i].Id, out var ringPhysics) && ringPhysics is { RingBelow: not null, RingAbove: not null };
            var area = lines?[i] is not null && ends[i] is { Entry: not null, Exit: not null };
            var segment = segments[i];
            areas.Add(area);
            shifts.Add(segment.Shifts);
            leavesHigher.Add(ends[i] is { Entry: { } inEnd, Exit: { } outEnd } && Height(outEnd, physics) > Height(inEnd, physics) + 1e-6);
            kinds.Add(segment.Radius > 0 || segment.Complex ? PieceKind.Curve
                : blocks[i].Role is BlockRole.Checkpoint or BlockRole.Finish ? PieceKind.Gate
                : PieceKind.Road);
            firstPoint.Add(centre.Count);

            var n = Math.Max(1, (int)Math.Ceiling(segment.Length / Step - 1e-9));
            var last = i + 1 == blocks.Count;
            var effectAt = new Dictionary<int, string>();
            if (effects?[i] is { } pieceEffects && segment.Poly is { } poly)
                foreach (var (point, block) in pieceEffects)
                    effectAt.TryAdd(Math.Clamp((int)Math.Ceiling(poly.Along(point) / segment.Length * n - 1e-9), 0, n - 1), block);
            if (gates?[i] is { } pieceGates && segment.Poly is { } gatePoly)
                foreach (var (from, to, _) in pieceGates)
                    gatePoints.Add((i, centre.Count + Math.Clamp((int)Math.Ceiling(gatePoly.Along(from) / segment.Length * n - 1e-9), 0, n - 1),
                        centre.Count + Math.Clamp((int)Math.Floor(gatePoly.Along(to) / segment.Length * n + 1e-9), 0, n - (last ? 0 : 1))));
            else if (ring)
                rings.Add((i, centre.Count, centre.Count + n - (last ? 0 : 1), ringPhysics!.RingBelow!.Value, ringPhysics.RingAbove!.Value));
            else if (kinds[i] == PieceKind.Gate)
                gatePoints.Add((i, centre.Count, centre.Count + n - (last ? 0 : 1)));
            var wallFrom = new List<(int From, int To, string Block)>();
            if (walls?[i] is { } pieceWalls && segment.Poly is { } wallPoly)
                foreach (var (from, to, block) in pieceWalls)
                    wallFrom.Add((Math.Clamp((int)Math.Ceiling(wallPoly.Along(from) / segment.Length * n - 1e-9), 0, n),
                        Math.Clamp((int)Math.Floor(wallPoly.Along(to) / segment.Length * n + 1e-9), 0, n), block));
            var rideFrom = new List<(int From, int To)>();
            if (rides?[i] is { } pieceRides && segment.Poly is { } ridePoly)
                foreach (var (from, to) in pieceRides)
                    rideFrom.Add((Math.Clamp((int)Math.Floor(ridePoly.Along(from) / segment.Length * n + 1e-9), 0, n),
                        Math.Clamp((int)Math.Ceiling(ridePoly.Along(to) / segment.Length * n - 1e-9), 0, n)));
            for (var k = 0; k < n + (last ? 1 : 0); k++)
            {
                string? wall = null;
                foreach (var w in wallFrom)
                    if (k >= w.From && k <= w.To)
                        wall = w.Block;
                var ride = false;
                foreach (var r in rideFrom)
                    ride |= k >= r.From && k <= r.To;
                centre.Add(segment.At(i, (double)k / n) with { Effect = effectAt.GetValueOrDefault(k), Gap = ring, Wall = wall, Ride = ride });
            }

            if (!last && ends[i].Exit is { } exit && ends[i + 1].Entry is { } entry && IsGap(exit, entry, physics))
            {
                var (ax, az) = Point(exit, physics.CellWidth);
                var (bx, bz) = Point(entry, physics.CellWidth);
                var (h0, h1) = (Height(exit, physics), Height(entry, physics));
                var length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                // (right after a ring the car is in the air already: no gap point where there is no gap)
                var m = ring && length <= 1e-9 ? 0 : Math.Max(1, (int)Math.Ceiling(length / Step - 1e-9));
                var slope = length > 1e-9 ? (h1 - h0) / length : 0;
                jumps.Add((i, centre.Count, centre.Count + m));
                for (var k = 0; k < m; k++)
                    centre.Add(new CentrePoint(i, ax + (bx - ax) * k / m, az + (bz - az) * k / m, h0 + (h1 - h0) * k / m,
                        k == 0 ? Grade(exit, physics) : slope, 0, Gap: true));
            }
        }
        return new DrivingLine(Race(centre, physics), kinds, firstPoint, gatePoints, areas, leavesHigher, shifts) { Jumps = jumps, Rings = rings };
    }

    /// <summary>
    /// The road across a slope row as the line reads it (decision 101): height, grade and
    /// curvature at <paramref name="t"/> (0–1) of the way from the edge at <paramref name="h0"/>
    /// (grade <paramref name="g0"/>) to the one at <paramref name="h1"/>, <paramref name="l"/> m apart.
    /// </summary>
    internal static (double H, double Dh, double Ddh) RowProfile(double h0, double h1, double g0, double g1, double l, double t) =>
        SegmentShape.Hermite(h0, h1, g0, g1, l, t);

    /// <summary>
    /// Whether the car jumps from <paramref name="exit"/> to <paramref name="entry"/> (task 9.5): they
    /// aren't the two sides of one joint, or the road surface isn't at the same height there (a ramp's lip).
    /// </summary>
    private static bool IsGap(WorldConnector exit, WorldConnector entry, PhysicsTable physics) =>
        entry.Cell != exit.Target || entry.Side != Placement.Opposite(exit.Side) || Math.Abs(Height(exit, physics) - Height(entry, physics)) > 0.01;

    /// <summary>
    /// <see cref="FromEnds"/>' centre line, kept for the next call on the same thread: the generator
    /// simulates thousands of tracks, and a list this big each time kept the garbage collector busy
    /// (task 11.3). Only the racing line made from it leaves <see cref="FromEnds"/>.
    /// </summary>
    [ThreadStatic] private static List<CentrePoint>? ScratchCentre;

    /// <summary>A point of the road's centre line: position (m) and height profile.</summary>
    private readonly record struct CentrePoint(int Piece, double X, double Z, double Height, double Grade, double Curvature, string? Effect = null, bool Gap = false, string? Wall = null, bool Ride = false);

    /// <summary>Smooths the centre line into the racing line and measures distances and turn radii along it.</summary>
    private static List<LinePoint> Race(List<CentrePoint> centre, PhysicsTable physics)
    {
        var n = centre.Count;

        // Continue the line straight beyond both ends, so the moving average isn't cut off there.
        var window = physics.LineSmoothing.Value;
        var pad = (int)Math.Ceiling(window * SmoothingPasses / Step);
        var (sx, sz) = Unit(centre[1].X - centre[0].X, centre[1].Z - centre[0].Z);
        var (ex, ez) = Unit(centre[n - 1].X - centre[n - 2].X, centre[n - 1].Z - centre[n - 2].Z);
        var m = n + 2 * pad;
        var x = new double[m];
        var z = new double[m];
        for (var i = 0; i < m; i++)
        {
            if (i < pad)
                (x[i], z[i]) = (centre[0].X - sx * Step * (pad - i), centre[0].Z - sz * Step * (pad - i));
            else if (i >= pad + n)
                (x[i], z[i]) = (centre[n - 1].X + ex * Step * (i - pad - n + 1), centre[n - 1].Z + ez * Step * (i - pad - n + 1));
            else
                (x[i], z[i]) = (centre[i - pad].X, centre[i - pad].Z);
        }
        var cs = new double[m];
        for (var i = 1; i < m; i++)
            cs[i] = cs[i - 1] + Math.Sqrt(Sq(x[i] - x[i - 1]) + Sq(z[i] - z[i - 1]));

        if (window > 0)
        {
            for (var pass = 0; pass < SmoothingPasses; pass++)
            {
                var (nx, nz) = (new double[m], new double[m]);
                int lo = 0, hi = 0;
                double sumX = 0, sumZ = 0;
                for (var i = 0; i < m; i++)
                {
                    while (hi < m && cs[hi] <= cs[i] + window) { sumX += x[hi]; sumZ += z[hi]; hi++; }
                    while (cs[lo] < cs[i] - window) { sumX -= x[lo]; sumZ -= z[lo]; lo++; }
                    (nx[i], nz[i]) = (sumX / (hi - lo), sumZ / (hi - lo));
                }
                (x, z) = (nx, nz);
            }
        }
        x = x[pad..(pad + n)];
        z = z[pad..(pad + n)];

        // Never further from the centre line than the offset limit (once, after smoothing:
        // clamping between passes makes the line trace the road's inner edge).
        var offset = physics.LineOffset.Value;
        for (var i = 0; i < n; i++)
        {
            var (dx, dz) = (x[i] - centre[i].X, z[i] - centre[i].Z);
            var d = Math.Sqrt(dx * dx + dz * dz);
            if (d > offset)
                (x[i], z[i]) = (centre[i].X + dx * offset / d, centre[i].Z + dz * offset / d);
        }

        var points = new List<LinePoint>(n);
        double s = 0;
        for (var i = 0; i < n; i++)
        {
            if (i > 0)
                s += Math.Sqrt(Sq(x[i] - x[i - 1]) + Sq(z[i] - z[i - 1]));
            var (a, b) = (Math.Max(0, i - RadiusSpan), Math.Min(n - 1, i + RadiusSpan));
            var radius = Circumradius(x[a], z[a], x[i], z[i], x[b], z[b]);
            var c = centre[i];
            points.Add(new LinePoint(c.Piece, s, c.Height, c.Grade, c.Curvature, radius >= StraightRadius ? 0 : radius, c.Effect, c.Gap, x[i], z[i], c.Wall, c.Ride));
        }
        return points;
    }

    /// <summary>Radius of the circle through three points (infinite when they lie on a line).</summary>
    private static double Circumradius(double ax, double az, double bx, double bz, double cx, double cz)
    {
        var ab = Math.Sqrt(Sq(bx - ax) + Sq(bz - az));
        var bc = Math.Sqrt(Sq(cx - bx) + Sq(cz - bz));
        var ca = Math.Sqrt(Sq(ax - cx) + Sq(az - cz));
        var cross = Math.Abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax));
        return cross < 1e-9 ? double.PositiveInfinity : ab * bc * ca / (2 * cross);
    }

    private static double Sq(double v) => v * v;

    private static (double X, double Z) Unit(double x, double z)
    {
        var d = Math.Sqrt(x * x + z * z);
        return d > 0 ? (x / d, z / d) : (0, 1);
    }

    /// <summary>One piece of the centre line: where it starts, which way it goes, how it turns and climbs.</summary>
    private sealed record SegmentShape(
        double Length, double Radius, (double X, double Z) Start, (double X, double Z) HeadingIn, (double X, double Z) HeadingOut,
        double H0, double H1, double G0, double G1, bool Complex = false, Polyline? Poly = null,
        IReadOnlyList<(double S, double H, double G)>? Knots = null, bool Shifts = false,
        IReadOnlyList<(double S, double H, double G, double C)>? Surface = null, double Dip = 0)
    {
        /// <summary>
        /// The point at fraction <paramref name="t"/> of the piece: cubic Hermite for the heights,
        /// from entry to exit or, with <see cref="Knots"/>, between the two around it; minus a bump's
        /// <see cref="Dip"/>, a cosine from road end to road end (decision 133).
        /// </summary>
        public CentrePoint At(int piece, double t)
        {
            var (h, dh, ddh) = Surface is { Count: > 1 } surface ? SurfaceAt(surface, t * Length)
                : Knots is { Count: > 1 } knots ? Profile(knots, t * Length) : Hermite(H0, H1, G0, G1, Length, t);
            if (Dip > 0)
            {
                var w = 2 * Math.PI / Length;
                h -= Dip / 2 * (1 - Math.Cos(w * t * Length));
                dh -= Dip / 2 * w * Math.Sin(w * t * Length);
                ddh -= Dip / 2 * w * w * Math.Cos(w * t * Length);
            }

            double x, z;
            if (Poly is { } poly)
                (x, z) = poly.At(t * Length);
            else if (Radius == 0)
                (x, z) = (Start.X + HeadingIn.X * t * Length, Start.Z + HeadingIn.Z * t * Length);
            else
            {
                // Quarter circle turning from HeadingIn towards HeadingOut; its centre lies Radius towards HeadingOut.
                var angle = t * Math.PI / 2;
                var (cx, cz) = (Start.X + HeadingOut.X * Radius, Start.Z + HeadingOut.Z * Radius);
                x = cx - Radius * HeadingOut.X * Math.Cos(angle) + Radius * HeadingIn.X * Math.Sin(angle);
                z = cz - Radius * HeadingOut.Z * Math.Cos(angle) + Radius * HeadingIn.Z * Math.Sin(angle);
            }
            return new CentrePoint(piece, x, z, h, dh, ddh);
        }

        private static (double H, double Dh, double Ddh) Profile(IReadOnlyList<(double S, double H, double G)> knots, double s)
        {
            var k = 1;
            while (k < knots.Count - 1 && knots[k].S < s)
                k++;
            var (a, b) = (knots[k - 1], knots[k]);
            var l = b.S - a.S;
            return l < 1e-9 ? (b.H, b.G, 0) : Hermite(a.H, b.H, a.G, b.G, l, Math.Clamp((s - a.S) / l, 0, 1));
        }

        /// <summary>
        /// Heights between the line's points from their heights and grades (smooth); the
        /// curvature is the road's own, interpolated, not that of the height profile: a line
        /// curving over a plane slope rises and falls without a crest (decision 110).
        /// </summary>
        private static (double H, double Dh, double Ddh) SurfaceAt(IReadOnlyList<(double S, double H, double G, double C)> surface, double s)
        {
            // The first row from 1 on at or past s (the last if none): S only grows along the line, so
            // a binary search finds it (an area's line has hundreds of rows, task 11.3).
            var (k, hi) = (1, surface.Count - 1);
            while (k < hi)
            {
                var mid = (k + hi) / 2;
                if (surface[mid].S < s)
                    k = mid + 1;
                else
                    hi = mid;
            }
            var (a, b) = (surface[k - 1], surface[k]);
            var l = b.S - a.S;
            if (l < 1e-9)
                return (b.H, b.G, b.C);
            var t = Math.Clamp((s - a.S) / l, 0, 1);
            var (h, dh, _) = Hermite(a.H, b.H, a.G, b.G, l, t);
            return (h, dh, a.C + (b.C - a.C) * t);
        }

        public static (double H, double Dh, double Ddh) Hermite(double h0, double h1, double g0, double g1, double l, double t)
        {
            var (t2, t3) = (t * t, t * t * t);
            var h = (2 * t3 - 3 * t2 + 1) * h0 + (t3 - 2 * t2 + t) * l * g0 + (-2 * t3 + 3 * t2) * h1 + (t3 - t2) * l * g1;
            var dh = ((6 * t2 - 6 * t) * h0 + (3 * t2 - 4 * t + 1) * l * g0 + (-6 * t2 + 6 * t) * h1 + (3 * t2 - 2 * t) * l * g1) / l;
            var ddh = ((12 * t - 6) * h0 + (6 * t - 4) * l * g0 + (-12 * t + 6) * h1 + (6 * t - 2) * l * g1) / (l * l);
            return (h, dh, ddh);
        }
    }

    /// <summary>A line given as points (m), walked by distance along it.</summary>
    private sealed class Polyline
    {
        private readonly (double X, double Z)[] points;
        private readonly double[] along;

        public Polyline(IReadOnlyList<(double X, double Z)> points)
        {
            this.points = [.. points];
            along = new double[this.points.Length];
            for (var i = 1; i < this.points.Length; i++)
                along[i] = along[i - 1] + Math.Sqrt(Sq(this.points[i].X - this.points[i - 1].X) + Sq(this.points[i].Z - this.points[i - 1].Z));
        }

        public double Length => along[^1];

        /// <summary>Distance (m) along the line to its point <paramref name="index"/>.</summary>
        public double Along(int index) => along[Math.Clamp(index, 0, along.Length - 1)];

        /// <summary>Total change of direction (radians) along the line.</summary>
        public double Turning()
        {
            double sum = 0;
            for (var i = 2; i < points.Length; i++)
            {
                var a = Math.Atan2(points[i - 1].Z - points[i - 2].Z, points[i - 1].X - points[i - 2].X);
                var b = Math.Atan2(points[i].Z - points[i - 1].Z, points[i].X - points[i - 1].X);
                sum += Math.Abs(Math.IEEERemainder(b - a, 2 * Math.PI));
            }
            return sum;
        }

        public (double X, double Z) At(double s)
        {
            var i = Array.BinarySearch(along, s);
            if (i >= 0)
                return points[i];
            i = ~i;
            if (i <= 0)
                return points[0];
            if (i >= points.Length)
                return points[^1];
            var f = (s - along[i - 1]) / (along[i] - along[i - 1]);
            return (points[i - 1].X + f * (points[i].X - points[i - 1].X), points[i - 1].Z + f * (points[i].Z - points[i - 1].Z));
        }
    }

    /// <summary>
    /// An area piece: along its own line (cells → m), flat at its entry's height or through its
    /// knots (slopes, decision 101: level above the entry and incline at a line point, with the
    /// area's surface height and slope grade); a curve when the line turns.
    /// </summary>
    private static SegmentShape AreaSegment(WorldConnector entry, WorldConnector exit, IReadOnlyList<(double X, double Z)> line,
        IReadOnlyList<(int Point, int Level, Incline Incline)>? knots, IReadOnlyList<LineRow>? rows, PhysicsTable physics)
    {
        var width = physics.CellWidth.Value;
        var poly = new Polyline([.. line.Select(p => (p.X * width, p.Z * width))]);
        var d = Heading(Placement.Opposite(entry.Side));
        double HeightAt(int level) => (entry.Cell.Y + level) * physics.CellHeight + physics.SurfaceHeight(entry.Type);
        List<(double S, double H, double G, double C)>? surface = null;
        if (rows is { Count: > 1 })
        {
            // Across a slope row as across a slope block (decision 101), at the angle the line crosses
            // it; a row sloped at both edges (a slope straight) is a plane: it bends nowhere.
            var grade = physics.SurfaceGrade(entry.Type);
            surface = [.. rows.Select((r, i) =>
            {
                var (h, dh, ddh) = SegmentShape.Hermite(HeightAt(r.Level0), HeightAt(r.Level1), r.Grade0 * grade, r.Grade1 * grade, width, r.T);
                return (poly.Along(i), h, dh * r.Rate, r.Grade0 != 0 && r.Grade1 != 0 ? 0 : ddh * r.Rate * r.Rate);
            })];
        }
        List<(double S, double H, double G)>? profile = null;
        if (knots is { Count: > 0 })
        {
            profile = [(0, Height(entry, physics), 0)];
            profile.AddRange(knots.Select(k => (poly.Along(k.Point), HeightAt(k.Level), Sign(k.Incline) * physics.SurfaceGrade(entry.Type))));
            profile.Add((poly.Length, Height(exit, physics), 0));
        }
        return new SegmentShape(poly.Length, 0, poly.At(0), d, Heading(exit.Side),
            Height(entry, physics), Height(exit, physics), 0, 0, Complex: poly.Turning() > 0.1, Poly: poly, Knots: profile, Surface: surface);
    }

    private static SegmentShape Segment(WorldConnector? entry, WorldConnector? exit, PhysicsTable physics)
    {
        double width = physics.CellWidth;

        if (entry is null && exit is null)
            throw new ArgumentException("A piece needs an entry or an exit.");
        if (entry is null)
        {
            // The start: from the spawn point straight to the exit.
            ArgumentNullException.ThrowIfNull(exit);
            var h = Height(exit, physics);
            var g = Grade(exit, physics);
            var (px, pz) = Point(exit, width);
            var d = Heading(exit.Side);
            var run = physics.StartRun.Value;
            return new SegmentShape(run, 0, (px - d.X * run, pz - d.Z * run), d, d, h - g * run, h, g, g);
        }
        if (exit is null)
        {
            // The finish: from the entry straight to the finish line.
            var h = Height(entry, physics);
            var g = -Grade(entry, physics);
            var d = Heading(Placement.Opposite(entry.Side));
            return new SegmentShape(physics.FinishRun, 0, Point(entry, width), d, d, h, h + g * physics.FinishRun, g, g);
        }

        var (ex, ez) = Point(entry, width);
        var (xx, xz) = Point(exit, width);
        var chord = Math.Sqrt((xx - ex) * (xx - ex) + (xz - ez) * (xz - ez));
        var headingIn = Placement.Opposite(entry.Side);
        var headingOut = exit.Side;
        double length, radius;
        var (hx, hz) = Heading(headingIn);
        var alongIn = (xx - ex) * hx + (xz - ez) * hz;
        bool complex;
        if (headingOut != headingIn && headingOut != Placement.Opposite(headingIn) && Math.Abs(alongIn - chord / Math.Sqrt(2)) < 1e-6)
        {
            // A quarter turn whose ends lie on one circle: a curve.
            radius = chord / Math.Sqrt(2);
            length = Math.PI / 2 * radius;
            complex = false;
        }
        else
        {
            // Straight on (a diagonal shifts sideways less than it goes forward: plain road, the
            // racing line limits its speed), or something a single arc can't describe (a prefab
            // such as a loop or a wallride that comes out beside or behind where it went in): a
            // straight line between its road ends, at least one cell long, and a hazard like a
            // curve (decision 79).
            var sideways = Math.Sqrt(Math.Max(0, chord * chord - alongIn * alongIn));
            complex = headingIn != headingOut || alongIn <= sideways + 1e-6;
            (length, radius) = (Math.Max(chord, complex ? width : 0), 0);
        }

        var dIn = radius == 0 && chord > 0 ? ((xx - ex) / chord, (xz - ez) / chord) : Heading(headingIn);
        return new SegmentShape(length, radius, (ex, ez), dIn, Heading(headingOut),
            Height(entry, physics), Height(exit, physics),
            -Grade(entry, physics), Grade(exit, physics), complex, Shifts: !complex && radius == 0 && chord > alongIn + 1e-6);
    }

    /// <summary>Unit vector of a direction in (x, z): North = +Z, East = −X.</summary>
    private static (double X, double Z) Heading(Direction d) => d switch
    {
        Direction.North => (0, 1),
        Direction.East => (-1, 0),
        Direction.South => (0, -1),
        _ => (1, 0),
    };

    /// <summary>The middle of the connector's cell side, in metres.</summary>
    private static (double X, double Z) Point(WorldConnector c, double width)
    {
        var (dx, dz) = Heading(c.Side);
        return ((c.Cell.X + 0.5 + dx / 2) * width, (c.Cell.Z + 0.5 + dz / 2) * width);
    }

    /// <summary>Height (m) of the road surface at a road end: its cell's floor plus its surface's height (decision 88).</summary>
    public static double EndHeight(WorldConnector c, PhysicsTable physics) => Height(c, physics);

    /// <summary>Grade (rise per metre) driving out through a road end (a ramp's lip: the grade the car takes off at).</summary>
    public static double EndGrade(WorldConnector c, PhysicsTable physics) => Grade(c, physics);

    private static double Height(WorldConnector c, PhysicsTable physics) => c.Cell.Y * physics.CellHeight + physics.SurfaceHeight(c.Type);

    /// <summary>Grade (rise per metre) driving out through a road end: its surface's slope grade, signed by its incline.</summary>
    private static double Grade(WorldConnector c, PhysicsTable physics) => Sign(c.Incline) * physics.SurfaceGrade(c.Type);

    /// <summary>+1 when the road rises driving out through this road end, −1 when it falls.</summary>
    private static int Sign(Incline incline) => incline switch
    {
        Incline.Up => 1,
        Incline.Down => -1,
        _ => 0,
    };
}
