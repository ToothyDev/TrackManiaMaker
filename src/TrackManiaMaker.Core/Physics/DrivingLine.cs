using System.Runtime.CompilerServices;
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
public sealed partial class DrivingLine
{
    /// <summary>Largest distance (m) between two points of the centre line.</summary>
    public const double Step = 1.0;

    /// <summary>How often the moving average is applied; 4 box filters ≈ a smooth bell-shaped one.</summary>
    public const int SmoothingPasses = 4;

    /// <summary>Points (each side) used to measure how sharply the racing line turns.</summary>
    public const int RadiusSpan = 6;

    /// <summary>Turns wider than this radius (m) count as straight.</summary>
    public const double StraightRadius = 10_000;

    private DrivingLine(LinePoint[] points, int count, PieceKind[] kinds, int[] firstPoint, bool[] areas, bool[] leavesHigher, bool[] shifts)
    {
        (PointArray, PointCount) = (points, count);
        Points = points.Length == count ? points : new ArraySegment<LinePoint>(points, 0, count);
        (KindArray, FirstPointArray, AreaArray, HigherArray, ShiftArray) = (kinds, firstPoint, areas, leavesHigher, shifts);
    }

    public IReadOnlyList<LinePoint> Points { get; }

    /// <summary><see cref="Points"/> as an array (its first <see cref="PointCount"/> elements), for the speed passes to read in place.</summary>
    internal LinePoint[] PointArray { get; }
    internal int PointCount { get; }

    /// <summary>The lists per piece below as arrays, for the speed passes.</summary>
    internal PieceKind[] KindArray { get; }
    internal int[] FirstPointArray { get; }
    internal bool[] AreaArray { get; }
    internal bool[] HigherArray { get; }
    internal bool[] ShiftArray { get; }

    /// <summary>
    /// The first <c>Count</c> points are copies of the line <c>From</c>'s (the last racing line made on this thread, task 11.4):
    /// the speed simulation need not compare them (task 11.5).
    /// </summary>
    internal (LinePoint[]? From, int Count) SameAs { get; private init; }

    /// <summary>Per piece: curve, gate or plain road.</summary>
    public IReadOnlyList<PieceKind> Kinds => KindArray;

    /// <summary>Per piece: index of its first point (its entry). The last piece ends at the last point.</summary>
    public IReadOnlyList<int> FirstPoint => FirstPointArray;

    /// <summary>
    /// The gates the car passes, in driving order: the piece and the first and last point under
    /// the gate — a whole checkpoint or finish piece, or a checkpoint inside an area (decision 104).
    /// </summary>
    public IReadOnlyList<(int Piece, int First, int Last)> Gates => GateArray;
    internal (int Piece, int First, int Last)[] GateArray { get; private init; } = [];

    /// <summary>Per piece: an area (it brings its own line, decision 94).</summary>
    public IReadOnlyList<bool> Areas => AreaArray;

    /// <summary>
    /// Per piece: the car leaves it through a road end whose surface is higher than the one it
    /// came in through (e.g. platform to road; decision 105: such a block may launch the car).
    /// </summary>
    public IReadOnlyList<bool> LeavesHigher => HigherArray;

    /// <summary>
    /// Per piece: plain road that shifts sideways (a diagonal): the car steers through it, so a
    /// flight must not pass over it or land just before it, like a curve (task 8.14).
    /// </summary>
    public IReadOnlyList<bool> Shifts => ShiftArray;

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
    /// <paramref name="reusePoints"/>: the line is only read until the next one but one is made on this thread; its points
    /// are then written over (decision 201: the generator makes thousands, each a few hundred kB).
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
        IReadOnlyList<IReadOnlyList<(int From, int To)>?>? rides = null,
        bool reusePoints = false)
    {
        if (blocks.Count < 2 || ends.Count != blocks.Count)
            throw new ArgumentException("A driving line needs at least 2 pieces and the road ends of each.");
        var pieces = new LinePiece[blocks.Count];
        for (var i = 0; i < pieces.Length; i++)
            pieces[i] = new LinePiece(blocks[i], ends[i].Entry, ends[i].Exit, lines?[i], effects?[i], knots?[i], gates?[i], rows?[i], walls?[i], rides?[i]);
        return FromPieces(pieces, physics, reusePoints);
    }

    /// <summary>What one piece brings to the line (see <see cref="FromEnds"/>).</summary>
    internal readonly record struct LinePiece(CatalogBlock Block, WorldConnector? Entry, WorldConnector? Exit, IReadOnlyList<(double X, double Z)>? Line, IReadOnlyList<(int Point, string Block)>? Effects,
        IReadOnlyList<(int Point, int Level, Incline Incline)>? Knots, IReadOnlyList<(int From, int To, string Block)>? Gates, IReadOnlyList<LineRow>? Rows,
        IReadOnlyList<(int From, int To, string Block)>? Walls, IReadOnlyList<(int From, int To)>? Rides)
    {
        /// <summary>It has its own line: an area.</summary>
        public bool IsArea => Line is not null && Entry is not null && Exit is not null;

        /// <summary>Whether two pieces are made of the very same parts.</summary>
        public bool Same(in LinePiece o) => ReferenceEquals(Block, o.Block) && ReferenceEquals(Entry, o.Entry) && ReferenceEquals(Exit, o.Exit) && ReferenceEquals(Line, o.Line)
            && ReferenceEquals(Effects, o.Effects) && ReferenceEquals(Knots, o.Knots) && ReferenceEquals(Gates, o.Gates) && ReferenceEquals(Rows, o.Rows)
            && ReferenceEquals(Walls, o.Walls) && ReferenceEquals(Rides, o.Rides);
    }

    /// <summary>
    /// <see cref="FromEnds"/>. The generator simulates its track again for every piece it tries: the pieces that lead as in the last call on this
    /// thread are taken over from it, so a call costs what is new (decision 239).
    /// </summary>
    internal static DrivingLine FromPieces(ReadOnlySpan<LinePiece> pieces, PhysicsTable physics, bool reusePoints)
    {
        var memo = Memo is { } kept && ReferenceEquals(kept.Physics, physics) ? kept : Memo = new PieceMemo(physics);
        memo.Trim();
        // The centre line is written straight into the last call's (kept per thread, like the racing line's state): a piece whose
        // points are the same array as last time at the same place is skipped, others are compared and copied.
        var r = Acquire(physics);
        var same = r.SamePieces(pieces, physics);
        // (the last of them again: whether the car jumps from it depends on the next piece)
        var start = Math.Max(0, same - 1);
        r.EnsurePieces(pieces.Length, start);
        var fill = new Fill { Sync = true, Pos = start > 0 ? r.First[start] : 0 };
        for (var i = start; i < pieces.Length; i++)
        {
            ref readonly var piece = ref pieces[i];
            var blockPhysics = physics.Block(piece.Block.Id);
            var ring = blockPhysics is { RingBelow: not null, RingAbove: not null };
            var area = piece.IsArea;
            SegmentShape segment;
            if (i < same)
                segment = r.Segments[i];
            else
            {
                var key = new SegmentKey(piece.Entry, piece.Exit, piece.Line, piece.Knots, piece.Rows, piece.Block.Id);
                if (!memo.Segments.TryGetValue(key, out segment!))
                {
                    segment = area
                        ? AreaSegment(piece.Entry!, piece.Exit!, piece.Line!, piece.Knots, piece.Rows, physics)
                        : Segment(piece.Entry, piece.Exit, physics);
                    // A bump (task 9.21, decision 133): its road dips between its road ends; a wavy one rises (decision 221).
                    if (!area && piece is { Entry: not null, Exit: not null } && blockPhysics is not null && (blockPhysics.Dip ?? blockPhysics.Hump) is { } height)
                        segment = segment with { Dip = blockPhysics.Hump is null ? height : -height, Waves = (int)(blockPhysics.Humps?.Value ?? 1) };
                    memo.Segments[key] = segment;
                }
            }
            (r.Pieces[i], r.Segments[i], r.Areas[i], r.Shifts[i], r.First[i]) = (piece, segment, area, segment.Shifts, fill.Pos);
            r.Higher[i] = piece is { Entry: { } inEnd, Exit: { } outEnd } && Height(outEnd, physics) > Height(inEnd, physics) + 1e-6;
            r.Kinds[i] = segment.Radius > 0 || segment.Complex ? PieceKind.Curve
                : piece.Block.Role is BlockRole.Checkpoint or BlockRole.Finish ? PieceKind.Gate
                : PieceKind.Road;

            var n = Math.Max(1, (int)Math.Ceiling(segment.Length / Step - 1e-9));
            var last = i + 1 == pieces.Length;
            var lastStep = n - (last ? 0 : 1); // (the last piece's end point is its own, the others end where the next piece begins)
            if (piece.Gates is { } pieceGates && segment.Poly is not null)
                foreach (var (from, to, _) in pieceGates)
                    r.Gates.Add((i, fill.Pos + Math.Clamp(segment.StepFrom(from, n), 0, n - 1),
                        fill.Pos + Math.Clamp(segment.StepUpTo(to, n), 0, lastStep)));
            else if (ring)
                r.Rings.Add((i, fill.Pos, fill.Pos + lastStep, blockPhysics!.RingBelow!.Value, blockPhysics.RingAbove!.Value));
            else if (r.Kinds[i] == PieceKind.Gate)
                r.Gates.Add((i, fill.Pos, fill.Pos + lastStep));
            var pointsKey = new PointsKey(segment, i, last, ring, piece.Effects, piece.Walls, piece.Rides);
            if (!memo.Points.TryGetValue(pointsKey, out var piecePoints))
                memo.Points[pointsKey] = piecePoints = PiecePoints(segment, i, n, last, ring, piece.Effects, piece.Walls, piece.Rides);
            r.PutPiece(ref fill, i, piecePoints);

            if (!last && piece.Exit is { } exit && pieces[i + 1].Entry is { } entry && IsGap(exit, entry, physics))
            {
                var (ax, az) = Point(exit, physics.CellWidth);
                var (bx, bz) = Point(entry, physics.CellWidth);
                var (h0, h1) = (Height(exit, physics), Height(entry, physics));
                var length = Hypot(bx - ax, bz - az);
                // (right after a ring the car is in the air already: no gap point where there is no gap)
                var m = ring && length <= 1e-9 ? 0 : Math.Max(1, (int)Math.Ceiling(length / Step - 1e-9));
                var slope = length > 1e-9 ? (h1 - h0) / length : 0;
                r.Jumps.Add((i, fill.Pos, fill.Pos + m));
                for (var k = 0; k < m; k++)
                    r.Put(ref fill, new CentrePoint(i, ax + (bx - ax) * k / m, az + (bz - az) * k / m, h0 + (h1 - h0) * k / m,
                        k == 0 ? Grade(exit, physics) : slope, 0, Gap: true));
            }
        }
        var (points, sameAs) = Race(r, fill.Sync ? Math.Min(fill.Pos, r.N) : fill.Same, fill.Pos, reusePoints);
        r.Keep(pieces.Length, physics);
        return new DrivingLine(points, fill.Pos, r.Kinds[..pieces.Length], r.First[..pieces.Length], r.Areas[..pieces.Length], r.Higher[..pieces.Length], r.Shifts[..pieces.Length])
        {
            GateArray = r.Gates.ToArray(),
            Jumps = r.Jumps.Count == 0 ? [] : r.Jumps.ToArray(),
            Rings = r.Rings.Count == 0 ? [] : r.Rings.ToArray(),
            SameAs = sameAs,
        };
    }

    /// <summary>
    /// Piece <paramref name="i"/>'s points of the centre line, <paramref name="n"/> steps along its
    /// <paramref name="segment"/> (and its end point too if it is the <paramref name="last"/> piece),
    /// with the blocks whose effect the car gets, the walls and the rides along it.
    /// </summary>
    private static CentrePoint[] PiecePoints(SegmentShape segment, int i, int n, bool last, bool ring, IReadOnlyList<(int Point, string Block)>? effects,
        IReadOnlyList<(int From, int To, string Block)>? walls, IReadOnlyList<(int From, int To)>? rides)
    {
        var effectAt = new Dictionary<int, string>();
        if (effects is not null && segment.Poly is not null)
            foreach (var (point, block) in effects)
                effectAt.TryAdd(Math.Clamp(segment.StepFrom(point, n), 0, n - 1), block);
        var wallFrom = new List<(int From, int To, string Block)>();
        if (walls is not null && segment.Poly is not null)
            foreach (var (from, to, block) in walls)
                wallFrom.Add((Math.Clamp(segment.StepFrom(from, n), 0, n), Math.Clamp(segment.StepUpTo(to, n), 0, n), block));
        var rideFrom = new List<(int From, int To)>();
        if (rides is not null && segment.Poly is not null)
            foreach (var (from, to) in rides)
                rideFrom.Add((Math.Clamp(segment.StepUpTo(from, n), 0, n), Math.Clamp(segment.StepFrom(to, n), 0, n)));
        var points = new CentrePoint[n + (last ? 1 : 0)];
        for (var k = 0; k < points.Length; k++)
        {
            string? wall = null;
            foreach (var w in wallFrom)
                if (k >= w.From && k <= w.To)
                    wall = w.Block;
            var ride = false;
            foreach (var r in rideFrom)
                ride |= k >= r.From && k <= r.To;
            points[k] = segment.At(i, (double)k / n) with { Effect = effectAt.GetValueOrDefault(k), Gap = ring, Wall = wall, Ride = ride };
        }
        return points;
    }

    /// <summary>
    /// Each piece's road and centre points from earlier calls on this thread (task 11.4): the generator simulates its
    /// track again for every piece it tries, the pieces before unchanged. Exact: the same inputs give the same values.
    /// Keys hold the pieces' lines, knots and the like by reference (a candidate's own lists).
    /// </summary>
    [ThreadStatic] private static PieceMemo? Memo;

    private sealed class PieceMemo(PhysicsTable physics)
    {
        /// <summary>Entries kept before starting over (a generator run tries tens of thousands of pieces).</summary>
        private const int Limit = 20_000;

        public PhysicsTable Physics { get; } = physics;
        public Dictionary<SegmentKey, SegmentShape> Segments { get; } = [];
        public Dictionary<PointsKey, CentrePoint[]> Points { get; } = new(PointsKey.Comparer);

        public void Trim()
        {
            if (Segments.Count > Limit || Points.Count > Limit)
            {
                Segments.Clear();
                Points.Clear();
            }
        }
    }

    /// <summary>What a piece's road depends on (the block for a bump's dip).</summary>
    private readonly record struct SegmentKey(WorldConnector? Entry, WorldConnector? Exit, object? Line, object? Knots, object? Rows, string Block);

    /// <summary>What a piece's centre points depend on besides its road (that one compared by reference: it comes from <see cref="PieceMemo.Segments"/>).</summary>
    private readonly record struct PointsKey(SegmentShape Segment, int Piece, bool Last, bool Ring, object? Effects, object? Walls, object? Rides)
    {
        public static readonly IEqualityComparer<PointsKey> Comparer = new ByReference();

        private sealed class ByReference : IEqualityComparer<PointsKey>
        {
            public bool Equals(PointsKey a, PointsKey b) => ReferenceEquals(a.Segment, b.Segment) && a.Piece == b.Piece && a.Last == b.Last && a.Ring == b.Ring
                && ReferenceEquals(a.Effects, b.Effects) && ReferenceEquals(a.Walls, b.Walls) && ReferenceEquals(a.Rides, b.Rides);

            public int GetHashCode(PointsKey k) => HashCode.Combine(RuntimeHelpers.GetHashCode(k.Segment), k.Piece, k.Last, RuntimeHelpers.GetHashCode(k.Effects));
        }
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

    /// <summary>A point of the road's centre line: position (m) and height profile.</summary>
    private readonly record struct CentrePoint(int Piece, double X, double Z, double Height, double Grade, double Curvature, string? Effect = null, bool Gap = false, string? Wall = null, bool Ride = false);

    /// <summary>
    /// Smooths the centre line into the racing line and measures distances and turn radii along it.
    /// Where the centre line starts as the last call's on this thread (the generator simulates its track again for
    /// every piece it tries), the work on the part that comes out the same is kept (task 11.4): each moving-average
    /// pass resumes where its window first reaches a changed point, with the running sums it had there, so every
    /// value is worked out by the same operations as before and comes out bit for bit the same.
    /// </summary>
    private static (LinePoint[] Points, (LinePoint[]? From, int Count) SameAs) Race(RaceState r, int same, int n, bool reusePoints)
    {
        var centre = r.Centre;
        var (window, offset, pad) = (r.Window, r.Offset, r.Pad);
        var m = n + 2 * pad;
        r.Ensure(m);

        // How many points lead as last time (counted while the centre line was written): the padding before them is the same if the first two are.
        if (same < 2)
            same = 0;
        var valid = same == 0 ? 0 : pad + same;
        if (same == n && n == r.N)
            valid = m;

        // Continue the line straight beyond both ends, so the moving average isn't cut off there.
        var (sx, sz) = Unit(centre[1].X - centre[0].X, centre[1].Z - centre[0].Z);
        var (ex, ez) = Unit(centre[n - 1].X - centre[n - 2].X, centre[n - 1].Z - centre[n - 2].Z);
        var (x, z, cs) = (r.X[0], r.Z[0], r.Cs);
        for (var i = valid; i < m; i++)
        {
            if (i < pad)
                (x[i], z[i]) = (centre[0].X - sx * Step * (pad - i), centre[0].Z - sz * Step * (pad - i));
            else if (i >= pad + n)
                (x[i], z[i]) = (centre[n - 1].X + ex * Step * (i - pad - n + 1), centre[n - 1].Z + ez * Step * (i - pad - n + 1));
            else
                (x[i], z[i]) = (centre[i - pad].X, centre[i - pad].Z);
        }
        for (var i = Math.Max(1, valid); i < m; i++)
            cs[i] = cs[i - 1] + Hypot(x[i] - x[i - 1], z[i] - z[i - 1]);

        var passes = window > 0 ? SmoothingPasses : 0;
        for (var pass = 0; pass < passes; pass++)
        {
            var (inX, inZ, outX, outZ) = (r.X[pass], r.Z[pass], r.X[pass + 1], r.Z[pass + 1]);
            var (los, his, sumsX, sumsZ) = (r.Lo[pass], r.Hi[pass], r.SumX[pass], r.SumZ[pass]);
            // Kept: the points whose window ended before the first changed input (it read nothing past it).
            var from = 0;
            if (valid >= m)
                from = m;
            else
                // (the windows' ends only grow along the line: looked for from the back, near which the change is)
                for (from = Math.Min(valid, r.M); from > 0 && his[from - 1] >= valid;)
                    from--;
            int lo = 0, hi = 0;
            double sumX = 0, sumZ = 0;
            if (from > 0 && from < m)
                (lo, hi, sumX, sumZ) = (los[from - 1], his[from - 1], sumsX[from - 1], sumsZ[from - 1]);
            for (var i = from; i < m; i++)
            {
                while (hi < m && cs[hi] <= cs[i] + window) { sumX += inX[hi]; sumZ += inZ[hi]; hi++; }
                while (cs[lo] < cs[i] - window) { sumX -= inX[lo]; sumZ -= inZ[lo]; lo++; }
                (outX[i], outZ[i]) = (sumX / (hi - lo), sumZ / (hi - lo));
                (los[i], his[i], sumsX[i], sumsZ[i]) = (lo, hi, sumX, sumZ);
            }
            valid = from;
        }
        var (fx, fz) = (r.X[passes], r.Z[passes]);

        // Never further from the centre line than the offset limit (once, after smoothing:
        // clamping between passes makes the line trace the road's inner edge). Then the distance
        // along it and the turn radius, which reads RadiusSpan points either side.
        var keep = Math.Clamp(Math.Min(valid - pad, same) - RadiusSpan, 0, Math.Min(n, r.PointsN));
        if (valid >= m)
            keep = n;
        var (lx, lz) = (r.LineX, r.LineZ);
        for (var i = Math.Max(0, keep - RadiusSpan); i < n; i++)
        {
            var (px, pz) = (fx[pad + i], fz[pad + i]);
            var (dx, dz) = (px - centre[i].X, pz - centre[i].Z);
            var d = Hypot(dx, dz);
            (lx[i], lz[i]) = d > offset ? (centre[i].X + dx * offset / d, centre[i].Z + dz * offset / d) : (px, pz);
        }

        // The array of the line before the last one, if nobody else holds it: it has the first points of both already.
        var (points, has) = reusePoints && r.SparePoints is { } spare && spare.Length >= n ? (spare, Math.Min(r.SpareSame, keep)) : (new LinePoint[reusePoints ? n + n / 2 : n], 0);
        Array.Copy(r.Points, has, points, has, keep - has);
        var s = keep > 0 ? r.Points[keep - 1].S : 0;
        for (var i = keep; i < n; i++)
        {
            if (i > 0)
                s += Hypot(lx[i] - lx[i - 1], lz[i] - lz[i - 1]);
            var (a, b) = (Math.Max(0, i - RadiusSpan), Math.Min(n - 1, i + RadiusSpan));
            var radius = Circumradius(lx[a], lz[a], lx[i], lz[i], lx[b], lz[b]);
            ref readonly var c = ref centre[i];
            points[i] = new LinePoint(c.Piece, s, c.Height, c.Grade, c.Curvature, radius >= StraightRadius ? 0 : radius, c.Effect, c.Gap, lx[i], lz[i], c.Wall, c.Ride);
        }

        r.N = n;
        r.M = m;
        var copied = r.Points;
        // (a line handed out for good is never written over, nor is anything the speed simulation may still compare with)
        (r.SparePoints, r.SpareSame) = reusePoints && r.PointsReusable ? (copied, keep) : (null, 0);
        (r.Points, r.PointsN, r.PointsReusable) = (points, n, reusePoints);
        return (points, (keep > 0 ? copied : null, keep));
    }

    /// <summary>Whether two centre points are the same down to the bit (a −0 and a 0 can lead elsewhere).</summary>
    private static bool SameBits(in CentrePoint a, in CentrePoint b) =>
        a.Piece == b.Piece && Bits(a.X) == Bits(b.X) && Bits(a.Z) == Bits(b.Z) && Bits(a.Height) == Bits(b.Height) && Bits(a.Grade) == Bits(b.Grade)
        && Bits(a.Curvature) == Bits(b.Curvature) && a.Effect == b.Effect && a.Gap == b.Gap && a.Wall == b.Wall && a.Ride == b.Ride;

    private static long Bits(double v) => BitConverter.DoubleToInt64Bits(v);

    /// <summary><see cref="Race"/>'s last call on this thread: its centre line, every pass's points and running sums, and its racing line.</summary>
    [ThreadStatic] private static RaceState? Smoothing;

    /// <summary>The state kept for this physics table's smoothing settings (a new one when they change).</summary>
    private static RaceState Acquire(PhysicsTable physics)
    {
        var window = physics.LineSmoothing.Value;
        var offset = physics.LineOffset.Value;
        var pad = (int)Math.Ceiling(window * SmoothingPasses / Step);
        return Smoothing is { } kept && kept.Window == window && kept.Offset == offset && kept.Pad == pad ? kept : Smoothing = new RaceState(window, offset, pad);
    }

    /// <summary>Where the centre line stands while it is written: points so far, how many lead as last time, and whether all of them still do.</summary>
    private struct Fill
    {
        public int Pos;
        public int Same;
        public bool Sync;
    }

    private sealed class RaceState(double window, double offset, int pad)
    {
        /// <summary>The last call's pieces and what they came to (the first <see cref="piecesN"/>; nothing kept of a call that failed).</summary>
        public LinePiece[] Pieces = [];
        public SegmentShape[] Segments = [];
        public PieceKind[] Kinds = [];
        public int[] First = [];
        public bool[] Areas = [], Higher = [], Shifts = [];
        public readonly List<(int Piece, int First, int Last)> Gates = [];
        public readonly List<(int Piece, int First, int Entry)> Jumps = [];
        public readonly List<(int Piece, int First, int Last, double Below, double Above)> Rings = [];
        /// <summary>The piece arrays (and where they began) the kept centre line was made of, to skip copying them again.</summary>
        private CentrePoint[]?[] pieceArr = [];
        private int[] pieceStart = [];
        private int piecesN;
        private PhysicsTable? physics;

        /// <summary>How many of <paramref name="pieces"/> lead as in the last call (its last piece, and theirs, end the line and don't count).</summary>
        public int SamePieces(ReadOnlySpan<LinePiece> pieces, PhysicsTable table)
        {
            var same = 0;
            if (ReferenceEquals(physics, table) && N > 0)
                while (same < piecesN - 1 && same < pieces.Length - 1 && pieces[same].Same(Pieces[same]))
                    same++;
            return same;
        }

        /// <summary>Room for <paramref name="count"/> pieces, those before <paramref name="from"/> kept.</summary>
        public void EnsurePieces(int count, int from)
        {
            if (Pieces.Length < count)
            {
                var size = Math.Max(count, Math.Max(16, Pieces.Length * 2));
                Array.Resize(ref Pieces, size);
                Array.Resize(ref Segments, size);
                Array.Resize(ref Kinds, size);
                Array.Resize(ref First, size);
                Array.Resize(ref Areas, size);
                Array.Resize(ref Higher, size);
                Array.Resize(ref Shifts, size);
                Array.Resize(ref pieceArr, size);
                Array.Resize(ref pieceStart, size);
            }
            Cut(Gates, from, static g => g.Piece);
            Cut(Jumps, from, static j => j.Piece);
            Cut(Rings, from, static g => g.Piece);
            (writtenN, piecesN) = (piecesN, 0);
        }

        /// <summary>The call went through: the next one may take over its first <paramref name="count"/> pieces.</summary>
        public void Keep(int count, PhysicsTable table) => (piecesN, physics) = (count, table);

        // The last call's pieces while this one is under way.
        private int writtenN;

        private static void Cut<T>(List<T> list, int from, Func<T, int> piece)
        {
            var n = list.Count;
            while (n > 0 && piece(list[n - 1]) >= from)
                n--;
            list.RemoveRange(n, list.Count - n);
        }

        private CentrePoint[] centreStore = [];

        /// <summary>The next points of the centre line: leaves sync with the last call's at the first point that differs bit for bit.</summary>
        private void Write(ref Fill f, ReadOnlySpan<CentrePoint> pts)
        {
            var k = 0;
            if (f.Sync)
            {
                var stored = centreStore;
                while (k < pts.Length && f.Pos + k < N && SameBits(pts[k], stored[f.Pos + k]))
                    k++;
                if (k == pts.Length)
                {
                    f.Pos += k;
                    return;
                }
                f.Sync = false;
                f.Same = f.Pos + k;
                N = 0; // (the kept state is overwritten from here)
            }
            if (centreStore.Length < f.Pos + pts.Length)
                Array.Resize(ref centreStore, Math.Max(f.Pos + pts.Length, centreStore.Length * 2));
            pts[k..].CopyTo(centreStore.AsSpan(f.Pos + k));
            f.Pos += pts.Length;
        }

        public void Put(ref Fill f, in CentrePoint p) => Write(ref f, new ReadOnlySpan<CentrePoint>(in p));

        public void PutPiece(ref Fill f, int i, CentrePoint[] pts)
        {
            if (f.Sync && i < writtenN && ReferenceEquals(pieceArr[i], pts) && pieceStart[i] == f.Pos && f.Pos + pts.Length <= N)
            {
                f.Pos += pts.Length;
                return;
            }
            pieceArr[i] = pts;
            pieceStart[i] = f.Pos;
            Write(ref f, pts);
        }

        public double Window { get; } = window;
        public double Offset { get; } = offset;
        public int Pad { get; } = pad;
        public int N { get; set; }
        public int M { get; set; }
        public CentrePoint[] Centre => centreStore;
        /// <summary>The last racing line (its first <see cref="PointsN"/> points), and whether its array may be written over later.</summary>
        public LinePoint[] Points { get; set; } = [];
        public int PointsN { get; set; }
        public bool PointsReusable { get; set; }
        /// <summary>The array of the line before the last one, to be written over, and how many of its first points are the last line's.</summary>
        public LinePoint[]? SparePoints { get; set; }
        public int SpareSame { get; set; }
        public double[][] X { get; } = new double[SmoothingPasses + 1][];
        public double[][] Z { get; } = new double[SmoothingPasses + 1][];
        public double[] Cs { get; private set; } = [];
        public int[][] Lo { get; } = new int[SmoothingPasses][];
        public int[][] Hi { get; } = new int[SmoothingPasses][];
        public double[][] SumX { get; } = new double[SmoothingPasses][];
        public double[][] SumZ { get; } = new double[SmoothingPasses][];
        public double[] LineX { get; private set; } = [];
        public double[] LineZ { get; private set; } = [];

        /// <summary>Room for <paramref name="m"/> padded points, what is kept copied over.</summary>
        public void Ensure(int m)
        {
            if (Cs.Length >= m)
                return;
            var size = Math.Max(m, Cs.Length * 2);
            static T[] Grow<T>(T[]? a, int size)
            {
                var b = new T[size];
                a?.CopyTo(b, 0);
                return b;
            }
            for (var p = 0; p <= SmoothingPasses; p++)
                (X[p], Z[p]) = (Grow(X[p], size), Grow(Z[p], size));
            for (var p = 0; p < SmoothingPasses; p++)
                (Lo[p], Hi[p], SumX[p], SumZ[p]) = (Grow(Lo[p], size), Grow(Hi[p], size), Grow(SumX[p], size), Grow(SumZ[p], size));
            Cs = Grow(Cs, size);
            (LineX, LineZ) = (Grow(LineX, size), Grow(LineZ, size));
        }
    }

    /// <summary>Radius of the circle through three points (infinite when they lie on a line).</summary>
    private static double Circumradius(double ax, double az, double bx, double bz, double cx, double cz)
    {
        var ab = Hypot(bx - ax, bz - az);
        var bc = Hypot(cx - bx, cz - bz);
        var ca = Hypot(ax - cx, az - cz);
        var cross = Math.Abs((bx - ax) * (cz - az) - (bz - az) * (cx - ax));
        return cross < 1e-9 ? double.PositiveInfinity : ab * bc * ca / (2 * cross);
    }

    private static double Hypot(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);

    private static (double X, double Z) Unit(double x, double z)
    {
        var d = Hypot(x, z);
        return d > 0 ? (x / d, z / d) : (0, 1);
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
