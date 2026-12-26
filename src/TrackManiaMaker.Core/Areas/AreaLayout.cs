using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Areas;

/// <summary>
/// An area piece laid out in its own grid (decision 94): entered from the South into cell
/// (0, 0, 0), driving North (+Z); West (+X) is on the left. <see cref="Shape"/> is how it looks
/// from outside (its floor cells, the empty cells above them, an entry and an exit road end),
/// placed and connected like a prefab; <see cref="Variant"/> holds the blocks inside it (floor,
/// slopes and the borders beside the slopes). <see cref="Floor"/>, <see cref="Ring"/> and
/// <see cref="Ends"/>, each cell at its level (y): the cells that count as flat floor for the
/// border pieces (a slope's start and end rows at the level of their flat side), the border
/// ring beside the flat floor's sides (part of the shape) and the cells beyond its two ends
/// that get border pieces when free (<see cref="AreaBorders"/>): the row behind the entry
/// (<see cref="EntryEnd"/>) and the row beyond the exit (<see cref="ExitEnd"/>).
/// </summary>
public sealed record AreaLayout(CatalogArea Area, int Width, int Shift, IReadOnlyList<AreaStep> Path, CatalogBlock Shape, PrefabVariant Variant,
    IReadOnlyList<GridCell> Floor, IReadOnlyList<GridCell> Ring, IReadOnlyList<GridCell> EntryEnd, IReadOnlyList<GridCell> ExitEnd,
    IReadOnlyList<GridCell>? SquareCorners = null)
{
    /// <summary>Ring cells whose inner corner takes the square piece, never the diagonal one (beside a sloped turn's top row end, decision 198).</summary>
    public IReadOnlyList<GridCell> Square => SquareCorners ?? [];

    /// <summary>Both end rows.</summary>
    public IEnumerable<GridCell> Ends => EntryEnd.Concat(ExitEnd);

    /// <summary>The cells another area may cross, and whether this one runs North–South there (issue #41, decision 225); worked out when first asked for.</summary>
    public IReadOnlyList<(GridCell Cell, bool NorthSouth)> Straights => straights ??= AreaLayouts.Straights(this);
    private IReadOnlyList<(GridCell Cell, bool NorthSouth)>? straights;

    /// <summary>Whether the line turns at all (then it counts as a curve for the physics).</summary>
    public bool Turns => Path.Any(s => s.Turn != AreaTurn.Straight);
}

/// <summary>
/// Lays out area pieces (docs/spec-format.md, "Areas"): the driving line follows the path from
/// the middle of the entry cell's South side; every cell within the band around it is floor.
/// The band is <c>width</c> cells across on a straight; the cells beyond the line's own are
/// split between both sides, the extra one on the inside of the first turn (the right on a
/// straight path). A quarter turn of size N has radius N − ½ cells, so it ends in the middle
/// of a cell side again, where the next piece can join (like the game's GT curves). A shift
/// moves the band sideways by whole cells (positive = left), e.g. to keep a platform inside
/// the map along its edge. A sloped straight step (decision 101) lays the area's slope pieces
/// in rows across the whole band: slope start, slope straights, slope end (up; turned round
/// and in reverse order down), with the slope border pieces beside each row. A sideways slope
/// lays such rows along a straight step beside the band, the line changing lanes over them; a
/// banked turn turns the rows at its end's outside into a bank (decision 110).
/// </summary>
public static partial class AreaLayouts
{
    /// <summary>Distance (cells) between the points of the line; every one marks its own cell.</summary>
    private const double Step = 0.025;

    /// <summary>Every how many line points the band across the line is marked (0.1 cells apart).</summary>
    private const int BandEvery = 4;

    /// <summary>Every how many of those points one is kept for the driving line (4 m on a 32 m grid).</summary>
    private const int LineEvery = 5;

    /// <summary>Distance (cells) between offsets across the line when marking the band.</summary>
    private const double AcrossStep = 0.1;

    /// <summary>
    /// How far (cells) from the top edge of a sloped turn's rows the car starts the turn: it keeps
    /// to the band's inside, next to the edge, and crosses the slope end at a flatter angle
    /// (decision 121; fast descents in the user's replays cross 0–0.7 cells beside it, a third of
    /// the tight ones within 0.2).
    /// </summary>
    public const double SlopedTurnEdgeGap = 0.25;

    /// <summary>
    /// The band a walled turn needs (decision 145): its lanes end at their last quarter pipe and the
    /// crossing square is empty. Wider, the lanes would end short of the pipes (a gap in the wall); a
    /// 1-cell band's straight before would reach beside the corner wall. The user's maps: lanes of 1–2
    /// cells beside the pipes at a corner. Provisional, like the corner floor it follows from (decision 145).
    /// </summary>
    public const int WalledWidth = 2;

    /// <summary>Most slope rows a bank or sideways slope may have (decision 110; real banks have 2–5).</summary>
    public const int MaxSideRows = 6;

    /// <summary>Most cells a banked turbo may cover along its row (decision 123; real banks: 1–6, a few 7).</summary>
    public const int MaxBankAlong = 6;

    /// <summary>
    /// Cells a banked curve's line moves over between its bank of <paramref name="rows"/> rows and the floor beside it (issue #83,
    /// decision 231): the band then lies a cell further in than the row at the bank's foot, so that row ends with the bank in
    /// the square corner of decision 198 and no floor runs into the bank's side border.
    /// </summary>
    public static int BankClear(int rows) => rows + 1;

    /// <summary>The lowest wall of a walled turn, in levels (user, decisions 66 and 143: a 1-high corner is "much too precise").</summary>
    public const int MinWallHeight = 2;

    /// <summary>
    /// A walled turn's curved corner wall: radius 3 unless its step says 2 (task 10.5f, decision 153; the user's maps stand
    /// both on the circuit quarter pipes, 357 and 139 corners). Its wall physics are the pipe's for radius 3 (decision 142)
    /// and its lowest corner part's for any other (radius 2 is taken slower, decision 152).
    /// </summary>
    public const int DefaultWallRadius = 3;

    /// <summary>The block whose wall physics (minEntrySpeed, wallExit) a walled turn of <paramref name="radius"/> has (task 10.5f).</summary>
    public static string WallPhysicsBlock(AreaStunt stunt, int radius) =>
        radius == DefaultWallRadius ? stunt.Pipe.Id : stunt.CornersOf(radius).MinBy(AreaStunt.Height)!.Id;

    /// <summary>
    /// How the car rides a walled turn (task 10.5d, decision 149; 31 replay runs round radius-3 corner walls, the
    /// medians; the curved wall's radius is the turn's, 3 or 2): how far from the wall's face the car's centre rides (cells, ~1.3 m),
    /// how far before the curved wall it is on the wall and how far after it it leaves (cells along the face), and
    /// over how many cells it comes over from its lane and goes back.
    /// </summary>
    internal const double WallHug = 0.04, WallOn = 1.5, WallOff = 1.8, WallBlend = 7;

    /// <summary>
    /// How far the car's line is off a walled turn's face at <paramref name="s"/> cells along it (the curved wall from 0 to
    /// <paramref name="end"/>): WallHug from WallOn before it to WallOff after it, a smooth step from and back to the
    /// <paramref name="lane"/> outside that, squeezed by <paramref name="squeezeIn"/> and <paramref name="squeezeOut"/> (≤ 1)
    /// where the road before or after is shorter than the move (decision 149).
    /// </summary>
    internal static double WallOffset(double s, double end, double squeezeIn, double squeezeOut, double lane) =>
        WallHug + (lane - WallHug) * (s < -WallOn * squeezeIn ? RoadLayout.Smooth((-WallOn * squeezeIn - s) / (WallBlend * squeezeIn))
            : s > end + WallOff * squeezeOut ? RoadLayout.Smooth((s - end - WallOff * squeezeOut) / (WallBlend * squeezeOut)) : 0);

    /// <summary>How far (cells) the car's move to the wall reaches before the curved wall (<see cref="WallOn"/> + <see cref="WallBlend"/>) and after it (<see cref="WallOff"/> + <see cref="WallBlend"/>).</summary>
    private const double WallLeadIn = WallOn + WallBlend, WallLeadOut = WallOff + WallBlend;

    /// <summary>
    /// The straight cells after a walled turn that always give the car room to drift back into its lane (task 10.5d
    /// step 4): the straight line needed after the curved wall, WallOff + WallBlend, which ends at or before the turn's end.
    /// </summary>
    public static readonly int WalledRoom = (int)Math.Ceiling(WallLeadOut);

    /// <summary>
    /// A lane-swap pipe loop (task 10.7a, decision 156): its two rows, the entry pipe one cell past the exit pipe (the user's
    /// maps, 255 of 256). Its lanes are 1 cell wide (the cells beside them in the user's maps: mostly nothing or a border).
    /// </summary>
    public const int LoopCells = 2;

    /// <summary>
    /// A gap loop (task 10.7b, decision 157): its gap road stands a level above the platform floor the car lands on past the
    /// front column (a road's surface lies a level above a platform's: the exit pipe on its road is the road-level pipe, as in
    /// the user's maps), and one level of air lies over the road in the gap (7 of the 15 with walls, the others none).
    /// </summary>
    public const int GapRoadAbove = 1, GapHole = 1;

    /// <summary>How high the wall on a gap loop's front pipe is, up to the gap road, for a climb of <paramref name="climb"/>.</summary>
    public static int GapWallBelow(AreaStunt stunt, int climb) => climb + GapRoadAbove - stunt.WallLevel;

    /// <summary>The skin name of a gap loop's arrow (task L2, decision 190): the area's stunt sign showing it points up.</summary>
    public const string GapArrowSkin = "up";

    /// <summary>
    /// Whether a gap loop driven up <paramref name="climb"/> levels can show the up arrow (task L2, decision 190): the wall on its
    /// front pipe is tall enough for the area's stunt sign with a <see cref="GapArrowSkin"/> skin at its foot.
    /// </summary>
    public static bool GapArrowFits(AreaStunt stunt, int climb) =>
        climb > 0 && GapWallBelow(stunt, climb) is var below && below > 0
        && AreaStunt.SignedStack(stunt, below, GapArrowSkin) is [(_, not null), ..];

    /// <summary>How high the wall over a gap loop's gap is, up to the loop end, level with the exit pipe's.</summary>
    public static int GapWallAbove(AreaStunt stunt) => AreaStunt.Height(stunt.Gap!.Pipe) - 1 - GapHole;

    /// <summary>
    /// A gap loop driven down (task 10.7c, decision 158), as the user's maps build it from a platform floor: two levels of air
    /// over the upper floor in the front column (the car flies through over the wall's top), walls over them up to the loop
    /// end, which lies a pipe's height over the upper floor, level with the second pipe's standing on that floor's level.
    /// </summary>
    public const int GapDownHole = 2;

    /// <summary>How high the wall on a gap loop driven down's front pipe is, up to the upper floor, for a drop of <paramref name="drop"/>.</summary>
    public static int GapDownWallBelow(AreaStunt stunt, int drop) => drop + 1 - stunt.WallLevel;

    /// <summary>How high the wall over a gap loop driven down's gap is, up to the loop end.</summary>
    public static int GapDownWallAbove(AreaStunt stunt) => AreaStunt.Height(stunt.Pipe) - 1 - GapDownHole;

    /// <summary>
    /// The physics a gap loop's ride has (in the physics table): driven up its exit pipe's (decision 157), driven down (task
    /// 10.7c, decision 158) the exit pipe's <c>down</c> values (that build has no part of its own).
    /// </summary>
    public static string GapPhysicsBlock(AreaStunt stunt, bool down) => stunt.Gap!.Pipe.Id + (down ? Physics.BlockPhysics.DownSuffix : "");

    /// <summary>
    /// From how many levels up a lane-swap pipe loop rides with its loop end's <c>climb</c> physics (task 10.7e, decision 160):
    /// the user's lane-swap loops climbing 5–9 levels need more speed and keep less of it (the slowest of 12 replay runs 422
    /// km/h, 0.79 kept) than those climbing up to 4 (304 km/h, 0.84). Drops ride as a level loop: the roof is as high over
    /// the entry.
    /// </summary>
    public const int HighLoopClimb = 5;

    /// <summary>
    /// A turnaround (task 10.10, decision 169): its size (the two 1-cell lanes side by side) and the fewest quarter pipes in its row
    /// (the user's maps: 5–11, median 8; the car rides up the row from ~6 cells before the catch).
    /// </summary>
    public const int TurnaroundSize = 1, MinTurnaroundRow = 5;

    /// <summary>
    /// Where a turnaround with a 2-wide catch has its checkpoint (decision 170; the user's maps: 5 of 12 two-wide catches with
    /// a checkpoint near, 6 cells back): in the lane back, this many cells back from the catch, with two of the area's signs
    /// back to back in the lane in beside it and one cell nearer the catch, so the car can't come back past it on that lane.
    /// 3 (decision 172; the user: 3 cells nearer the catch "just feels more natural", and leaves more of the row to get on).
    /// </summary>
    public const int TurnaroundGate = 3;

    /// <summary>
    /// The fewest cells a 2-wide catch's lane back has with a ramp (issue #25, decision 208): the ramp at the checkpoint (or the
    /// ring after it) and the two cells the car lands on (the user's runs off a small ramp: in the air for 0.8–2.2 cells).
    /// </summary>
    public const int TurnaroundRampRoom = TurnaroundGate + 2;

    /// <summary>Whether a turnaround's checkpoint is the ring the car hops through off its ramp (issue #25), not one of the area's checkpoints.</summary>
    internal static bool HopRing(CatalogArea area, AreaStep step) =>
        step is { Turnaround: not null, Ramp: true, Checkpoint: { } id } && area.Stunt?.Hop?.Ring.Id == id;

    /// <summary>
    /// How the car drives a turnaround (decision 169; the user's 38 replay runs, cells from the lanes' end and across from the
    /// entry lane's middle towards the exit lane): it leaves its lane TurnaroundOff cells before the end, is over the row
    /// (TurnaroundOnRow past its middle) TurnaroundBlend cells later, reaches TurnaroundReach into the catch and comes down onto the exit
    /// lane. Its physics span (the measured wallPath) runs from TurnaroundSpan cells before the end going in to as far coming back.
    /// </summary>
    internal const double TurnaroundOff = 8.5, TurnaroundBlend = 4, TurnaroundOnRow = 0.4, TurnaroundReach = 0.95, TurnaroundSpan = 7.5;

    /// <summary>A 1-wide catch's car comes in from the lane further out (decision 170): it leaves it earlier and takes longer to reach the row.</summary>
    internal const double TurnaroundOffFar = 12.5, TurnaroundBlendFar = 7.5;

    /// <summary>How far before the lanes' end the car leaves its lane for a turnaround's row (2-wide catch, 1-wide).</summary>
    public const double TurnaroundLeave = TurnaroundOff, TurnaroundLeaveFar = TurnaroundOffFar;

    /// <summary>The physics a lane-swap pipe loop with loop end <paramref name="topId"/> climbing <paramref name="climb"/> levels has.</summary>
    public static string LoopPhysicsBlock(string topId, int climb) => topId + (climb >= HighLoopClimb ? Physics.BlockPhysics.ClimbSuffix : "");

    /// <summary>
    /// How many of a strip's <paramref name="extra"/> cells beyond the line's own lie on its left
    /// and right: as evenly as the band's <paramref name="left"/> and <paramref name="right"/>
    /// cells allow, an odd one on the side with more (the left if both have as many).
    /// </summary>
    private static (int Left, int Right) Spread(int extra, int left, int right)
    {
        var toLeft = Math.Min(left, (extra + (left >= right ? 1 : 0)) / 2);
        var toRight = Math.Min(right, extra - toLeft);
        return (extra - toRight, toRight);
    }

    /// <summary>
    /// Which way <paramref name="block"/> (a bank turbo or checkpoint, task 8.15) faces in a bank
    /// row rising towards <paramref name="uphill"/>, driven towards <paramref name="heading"/>: its
    /// ends where the bank straight's are, of the same types (the same tilt), the car entering
    /// through an end it may (the intended one, if the block has one); null if it tilts the wrong way.
    /// </summary>
    public static Direction? BankDirection(SlopeBank bank, CatalogBlock block, Direction uphill, Direction heading)
    {
        // Worked out once per block, for all 16 (uphill, heading): the generator asks for every bank it draws (decision 201).
        if (!BankDirections.TryGetValue(block, out var known) || !ReferenceEquals(known.Straight, bank.Straight))
        {
            var all = new Direction?[16];
            for (var i = 0; i < all.Length; i++)
                all[i] = BankDirectionOf(bank, block, (Direction)(i / 4), (Direction)(i % 4));
            BankDirections.AddOrUpdate(block, known = new KnownDirections(bank.Straight, all));
        }
        return known.All[(int)uphill * 4 + (int)heading];
    }

    private sealed record KnownDirections(CatalogBlock Straight, Direction?[] All);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CatalogBlock, KnownDirections> BankDirections = [];

    private static Direction? BankDirectionOf(SlopeBank bank, CatalogBlock block, Direction uphill, Direction heading)
    {
        var tilt = bank.Straight.Connectors.ToDictionary(c => Placement.Turn(c.Side, (int)uphill), c => c.Type);
        var back = Placement.Opposite(heading);
        foreach (var d in Enum.GetValues<Direction>())
        {
            var ends = block.Connectors.Select((c, index) => (Index: index, Side: Placement.Turn(c.Side, (int)d), c.Type, c.Flow)).ToList();
            if (ends.All(e => tilt.TryGetValue(e.Side, out var type) && type == e.Type)
                && ends.FindIndex(e => e.Side == back) is var i and >= 0 && ends[i].Flow != ConnectorFlow.Out
                && (block.IntendedEntry is not { } intended || ends[i].Index == intended))
                return d;
        }
        return null;
    }

    /// <summary>
    /// The border ring's cells (task 8.6, decision 95), each at the level of the floor it
    /// touches: every cell touching the floor, sides or corners, except the row behind the entry
    /// and the row beyond the exit (corners included), where the neighbouring pieces join —
    /// those are the <c>ends</c> (at the entry's and the exit's level), closed later where free
    /// (<see cref="AreaBorders.Place"/>) — and the cells beside a slope, which get the slope's
    /// own border pieces. A cell the floor surrounds on three sides or two opposite ones (a
    /// one-cell notch) becomes flat floor itself: <paramref name="levels"/> gets it. A cell in
    /// <paramref name="ringLevels"/> stands at the level given there (a sloped turn's top row end).
    /// </summary>
    private static (List<GridCell> Ring, List<GridCell> EntryEnd, List<GridCell> ExitEnd, string? Error) Ring(Dictionary<(int X, int Z), int> levels, Dictionary<(int X, int Z), int> flatLevel,
        Dictionary<(int X, int Z), PrefabBlock> slopes, Dictionary<(int X, int Z), (PrefabBlock, int)> slopeRing, HashSet<(int X, int Z)> empty,
        Dictionary<(int X, int Z), int> ringLevels, int left, int right, (int X, int Z) exitCell, int exitLevel, int hx, int hz)
    {
        var ends = new List<GridCell>();
        for (var k = -right - 1; k <= left + 1; k++)
            ends.Add(new GridCell(k, 0, -1));
        var entryRow = ends.ToHashSet();
        for (var k = -right - 1; k <= left + 1; k++)
            ends.Add(new GridCell(exitCell.X + hx + k * hz, exitLevel, exitCell.Z + hz - k * hx));
        var open = ends.Select(c => (c.X, c.Z)).ToHashSet(CellComparer.Instance);
        bool IsFloor((int X, int Z) c) => levels.ContainsKey(c) || slopes.ContainsKey(c);
        // Plain loops, not LINQ: this runs for every layout the generator draws (task 11.1).
        var around = new HashSet<(int X, int Z)>(CellComparer.Instance);
        var touching = new List<int>(2);
        while (true)
        {
            around.Clear();
            foreach (var c in levels.Keys.Concat(slopes.Keys))
                foreach (var (dx, dz) in AroundOffsets)
                    if ((c.X + dx, c.Z + dz) is var n && !IsFloor(n) && !open.Contains(n) && !slopeRing.ContainsKey(n) && !empty.Contains(n))
                        around.Add(n);
            var ring = around.ToList();
            ring.Sort(ByRow);
            var notches = ring.FindAll(c => AreaBorders.IsNotch(c, IsFloor));
            if (notches.Count == 0)
            {
                var cells = new List<GridCell>(ring.Count);
                foreach (var c in ring)
                {
                    if (ringLevels.TryGetValue(c, out var given))
                    {
                        cells.Add(new GridCell(c.X, given, c.Z));
                        continue;
                    }
                    touching.Clear();
                    foreach (var (dx, dz) in AroundOffsets)
                        if (flatLevel.TryGetValue((c.X + dx, c.Z + dz), out var y) && !touching.Contains(y))
                            touching.Add(y);
                    if (touching.Count != 1)
                        return ([], [], [], touching.Count == 0
                            ? $"The border cell ({c.X}, {c.Z}) touches only the middle of a slope."
                            : $"The border cell ({c.X}, {c.Z}) touches floor at different levels ({string.Join(", ", touching)}).");
                    cells.Add(new GridCell(c.X, touching[0], c.Z));
                }
                // (a cell in both rows, e.g. of a hairpin, counts for the entry)
                var distinct = ends.DistinctBy(c => (c.X, c.Z)).Where(c => !IsFloor((c.X, c.Z))).ToList();
                return (cells, [.. distinct.Where(entryRow.Contains)], [.. distinct.Where(c => !entryRow.Contains(c))], null);
            }
            foreach (var n in notches)
            {
                var beside = Enum.GetValues<Direction>().Select(d => AreaBorders.Beside(n, d)).Where(IsFloor).ToList();
                if (beside.Any(slopes.ContainsKey) || beside.Select(b => levels[b]).Distinct().Count() != 1)
                    return ([], [], [], $"The band leaves a one-cell notch at ({n.X}, {n.Z}) beside a slope or between two levels.");
                levels[n] = flatLevel[n] = levels[beside[0]];
            }
        }
    }

    /// <summary>Equality of (x, z) cells with a cheap hash (the default tuple hash is costly; the order of a dictionary or set doesn't depend on it).</summary>
    internal sealed class CellComparer : IEqualityComparer<(int X, int Z)>
    {
        public static readonly CellComparer Instance = new();
        public bool Equals((int X, int Z) a, (int X, int Z) b) => a.X == b.X && a.Z == b.Z;
        public int GetHashCode((int X, int Z) c) => unchecked((int)((uint)c.X * 0x9E3779B1u ^ (uint)c.Z * 0x85EBCA6Bu));
    }

    /// <summary>The eight cells around one, in <see cref="Around"/>'s order.</summary>
    private static readonly (int X, int Z)[] AroundOffsets = [.. Around((0, 0))];

    private static IEnumerable<(int X, int Z)> Around((int X, int Z) c) =>
        from dx in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } where dx != 0 || dz != 0 select (c.X + dx, c.Z + dz);

    /// <summary>
    /// Cells (x, z) any layout of <paramref name="path"/> has as floor at its entry level, whatever its width and shift
    /// (task 11.4): the line's own cells along the path's plain steps, up to the first that isn't plain (a slope, bank,
    /// wall, loop or turnaround lays cells of its own), each only where the line runs well inside it (Lay marks the
    /// cell of every point of the line). Cheap to work out: the generator drops a drawn layout whose footprint doesn't
    /// fit before laying it out.
    /// </summary>
    public static List<(int X, int Z)> Footprint(IReadOnlyList<AreaStep> path)
    {
        const double depth = 0.1, spacing = 0.05;
        var cells = new List<(int X, int Z)>();
        void Add(double x, double z)
        {
            var (cx, cz) = ((int)Math.Floor(x), (int)Math.Floor(z));
            if (x - cx >= depth && cx + 1 - x >= depth && z - cz >= depth && cz + 1 - z >= depth && (cells.Count == 0 || cells[^1] != (cx, cz)))
                cells.Add((cx, cz));
        }
        var (px, pz, hx, hz) = (0.5, 0.0, 0, 1);
        foreach (var step in path)
        {
            if (step.Slope is not null || step.Side is not null || step.Bank is not null || step.Loop is not null || step.Turnaround is not null
                || step.Wall is not null || step.UTurn == true)
                break;
            if (step.Turn == AreaTurn.Straight)
            {
                for (var k = 0; k < step.Cells; k++)
                    Add(px + hx * (k + 0.5), pz + hz * (k + 0.5));
                (px, pz) = (px + hx * step.Cells, pz + hz * step.Cells);
                continue;
            }
            // As Lay: a quarter turn of radius size − ½ round a centre on the turn's side.
            var (sx, sz) = step.Turn == AreaTurn.Left ? (hz, -hx) : (-hz, hx);
            var radius = step.Cells - 0.5;
            var (cx, cz) = (px + radius * sx, pz + radius * sz);
            var m = (int)Math.Ceiling(radius * Math.PI / 2 / spacing);
            for (var k = 1; k < m; k++)
            {
                var a = Math.PI / 2 * k / m;
                Add(cx - radius * sx * PortableMath.Cos(a) + radius * hx * PortableMath.Sin(a), cz - radius * sz * PortableMath.Cos(a) + radius * hz * PortableMath.Sin(a));
            }
            (px, pz, hx, hz) = (cx + radius * hx, cz + radius * hz, sx, sz);
        }
        return cells;
    }

    /// <summary>
    /// The shifts an area of this width and path allows: from all extra cells on the right
    /// (the smallest) to all on the left.
    /// </summary>
    public static (int Min, int Max) ShiftRange(int width, IReadOnlyList<AreaStep> path)
    {
        var extra = Math.Max(0, width - 1);
        var firstTurn = path.FirstOrDefault(s => s.Turn != AreaTurn.Straight)?.Turn ?? AreaTurn.Right;
        var (left, right) = firstTurn == AreaTurn.Left ? ((extra + 1) / 2, extra / 2) : (extra / 2, (extra + 1) / 2);
        return (-left, right);
    }

    /// <summary>The layout moved to where <paramref name="piece"/> places it: its variant with the driving line in world cells.</summary>
    public static PrefabVariant Place(AreaLayout layout, SpecPiece piece)
    {
        var toWorld = Placement.TransformPoint(layout.Shape.Cells, piece.X, piece.Z, piece.Direction);
        return layout.Variant with { Line = [.. layout.Variant.Line!.Select(toWorld)] };
    }

    /// <summary>The piece's area laid out and placed, or why it can't be (unknown kind, bad width or path).</summary>
    public static (AreaLayout? Layout, PrefabVariant? Variant, string? Error, string? Field) Resolve(SpecPiece piece, BlockCatalog catalog)
    {
        if (catalog.FindArea(piece.Area!) is not { } area)
            return (null, null, $"area '{piece.Area}' is not in the {catalog.Environment} catalog.", "area");
        var (layout, error) = Lay(area, piece.Width ?? 0, piece.Path ?? [], piece.Shift ?? 0);
        return layout is null
            ? (null, null, error, error!.StartsWith("An area is", StringComparison.Ordinal) ? "width" : error.StartsWith("A shift", StringComparison.Ordinal) ? "shift" : "path")
            : (layout, Place(layout, piece), null, null);
    }

    /// <summary>Left of the line: the direction from the previous point to the next one, turned left (+X is left of +Z).</summary>
    private static (double X, double Z) Normal((double X, double Z, int, int, int) before, (double X, double Z, int, int, int) after, int hx, int hz)
    {
        var (dx, dz) = (after.X - before.X, after.Z - before.Z);
        var d = Math.Sqrt(dx * dx + dz * dz);
        if (d < 1e-12)
            (dx, dz, d) = (hx, hz, 1);
        return (dz / d, -dx / d);
    }

    /// <summary>How many cells a sloped turn's rows start before the line reaches the top row (decision 198).</summary>
    private const int TopRowLeadIn = 3;

    /// <summary>
    /// A sloped turn being laid out (task 8.16), in its frame: from <c>(Ox, Oz)</c> (the middle of
    /// the cell side where it starts going down, where it ends going up) cells run along
    /// <c>(Ax, Az)</c> (a, from 0) and towards the turn's centre <c>(Nx, Nz)</c> (w, the line's own
    /// column 0); the rows are the columns from <see cref="W0"/> on, top row first.
    /// </summary>
    private sealed class SlopedTurn(double ox, double oz, int ax, int az, int nx, int nz, int w0, int rows, int from, int to)
    {
        public double Ox { get; } = ox;
        public double Oz { get; } = oz;
        public int Ax { get; } = ax;
        public int Az { get; } = az;
        public int Nx { get; } = nx;
        public int Nz { get; } = nz;
        public int W0 { get; } = w0;
        public int Rows { get; } = rows;

        /// <summary>The turn's line points (their indices).</summary>
        public int From { get; } = from;
        public int To { get; } = to;

        /// <summary>The rows from the top: block, its side borders, y and the road across it (edge 0 = its upper edge).</summary>
        public List<(CatalogBlock Block, CatalogBlock BorderLeft, CatalogBlock BorderRight, int Y, LineRow Surface)> Row { get; } = [];
        public int Upper { get; set; }
        public int Lower { get; set; }

        /// <summary>Where the rows start at the earliest (a): <see cref="TopRowLeadIn"/> cells before the line reaches the top row.</summary>
        public int Start { get; set; }

        /// <summary>
        /// How far along (a) the turn's band reaches in each line of cells from the one beside the
        /// top row (index 0) to the one beside the bottom row (index Rows + 1); (1, 0) where it doesn't.
        /// </summary>
        public (int Lo, int Hi)[] Need { get; } = [.. Enumerable.Repeat((1, 0), rows + 2)];

        public (int A, int W) Frame((int X, int Z) c) => FrameOf(Ox, Oz, Ax, Az, Nx, Nz, c);

        public (int X, int Z) Cell(int a, int w) => FrameCell(Ox, Oz, Ax, Az, Nx, Nz, a, w);
    }

    /// <summary>
    /// A walled turn being laid out (task 10.5): where it starts (<c>X</c>, <c>Z</c>, the middle of a
    /// cell side), the heading it starts with, its outside (<c>Ox</c>, <c>Oz</c>), its size, the extra
    /// cells of the band on its outside and inside, the wall's height, how far its pipes run on before
    /// and after it, its line points, its floor's level, and whether its row of pipes before or after
    /// it is shared with another walled turn (a U-turn's middle wall, which doesn't taper).
    /// </summary>
    private sealed record WalledTurn(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Size, int Out, int In, int Wall, int RunIn, int RunOut, int From, int To, int Level, bool JoinedIn, bool JoinedOut, int Radius, bool UTurn = false)
    {
        /// <summary>The cell a along the heading (row 0 = the first row) and c across (towards <c>Ox</c>, <c>Oz</c>; the line's column is 0).</summary>
        public (int X, int Z) Cell(int a, int c) => FrameCell(X, Z, Hx, Hz, Ox, Oz, a, c);
    }

    /// <summary>
    /// A turnaround being laid out (task 10.10): where it starts (<c>X</c>, <c>Z</c>, the middle of the entry lane's end), the
    /// heading it starts with, the side it comes back on (<c>Ox</c>, <c>Oz</c>), its row's quarter pipes, its catch's width, its
    /// checkpoint, its floor's level, its line points, and whether it has a ramp and its checkpoint is a ring (issue #25).
    /// </summary>
    private sealed record Turnaround(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Row, int Catch, string? Gate, int Level, int From, int To, bool Ramp, bool Ring)
    {
        /// <summary>The row's column (c, towards the lane back): beside the lane in for a 2-wide catch, beside the lane back for a 1-wide one.</summary>
        public int RowColumn => Catch == 2 ? -1 : 2;

        /// <summary>The cell a along the heading (row 0 = the catch's) and c across (towards the lane back).</summary>
        public (int X, int Z) Cell(int a, int c) => FrameCell(X, Z, Hx, Hz, Ox, Oz, a, c);
    }

    /// <summary>
    /// A banked turn being laid out (decision 110): where the turn ends (<c>X</c>, <c>Z</c>) and the heading it ends with, the way its
    /// outside points (<c>Ox</c>, <c>Oz</c>), how far out the bank reaches (<c>Outside</c>), its rows, the banked turbo or checkpoint on it
    /// (its block ids) and the cells it covers across and along; which way along the heading a banked curve's run off or onto the
    /// bank lies (<c>Run</c>: 1 after the turn, −1 before it, 0 in a hairpin).
    /// </summary>
    private sealed record BankedTurn(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Outside, int Rows, string? Turbo, string? Gate, int Across, int Along, int Run)
    {
        /// <summary>A cell in the turn end's frame: along its heading (a) and outwards (u; the line's own row is 0).</summary>
        public (int A, int U) Frame((int X, int Z) c) => FrameOf(X, Z, Hx, Hz, Ox, Oz, c);

        public (int X, int Z) Cell(int a, int u) => FrameCell(X, Z, Hx, Hz, Ox, Oz, a, u);
    }

    /// <summary>The cell at <paramref name="a"/> along the heading (<paramref name="hx"/>, <paramref name="hz"/>) and <paramref name="c"/> across (<paramref name="ox"/>, <paramref name="oz"/>) of the frame starting at (<paramref name="x"/>, <paramref name="z"/>).</summary>
    private static (int X, int Z) FrameCell(double x, double z, int hx, int hz, int ox, int oz, int a, int c) =>
        ((int)Math.Floor(x + (a + 0.5) * hx + c * ox), (int)Math.Floor(z + (a + 0.5) * hz + c * oz));

    /// <summary>The frame coordinates (along the heading, across) of a cell: <see cref="FrameCell"/> the other way.</summary>
    private static (int A, int C) FrameOf(double x, double z, int hx, int hz, int ox, int oz, (int X, int Z) cell) =>
        ((int)Math.Floor((cell.X + 0.5 - x) * hx + (cell.Z + 0.5 - z) * hz), (int)Math.Round((cell.X + 0.5 - x) * ox + (cell.Z + 0.5 - z) * oz));

    /// <summary>
    /// A gap loop being laid out (task 10.7b, driven down 10.7c): the lower floor (under the pipe on its road), the front pipe's
    /// cell, the cells right before and past the step, the levels before and after, and its line points.
    /// </summary>
    private sealed record GapLoop((int X, int Z) LowFloor, (int X, int Z) FrontPipe, (int X, int Z) Before, (int X, int Z) Landing, int Level, int LevelAfter, int From, int To,
        bool Arrow = false);

    /// <summary>
    /// A lane-swap pipe loop being laid out (task 10.7a): the entry lane's floor and the entry pipe past it, the exit pipe
    /// beside the entry lane's floor and the exit lane's floor past it, the two lanes' levels, its line points, and the side
    /// the car swaps to.
    /// </summary>
    private sealed record PipeLoop((int X, int Z) EntryFloor, (int X, int Z) EntryPipe, (int X, int Z) ExitPipe, (int X, int Z) ExitFloor,
        int Level, int LevelAfter, int From, int To, AreaSide Toward);

    /// <summary>The smallest range holding both (an empty range, Lo > Hi, holds nothing).</summary>
    private static (int Lo, int Hi) Cover((int Lo, int Hi) a, (int Lo, int Hi) b) =>
        a.Lo > a.Hi ? b : b.Lo > b.Hi ? a : (Math.Min(a.Lo, b.Lo), Math.Max(a.Hi, b.Hi));

    /// <summary>Row by row, then by column: the order cells are listed in.</summary>
    private static int ByRow((int X, int Z) a, (int X, int Z) b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X);

    /// <summary>Whether <paramref name="block"/>, standing at (x, z) facing <paramref name="d"/>, covers exactly these columns (x, z).</summary>
    private static bool Fills(CatalogBlock block, int x, int z, Direction d, IEnumerable<(int X, int Z)> columns)
    {
        var toWorld = Placement.Transform(block.Cells, x, 0, z, d);
        return block.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet().SetEquals(columns);
    }

    /// <summary>How many levels a block rises above its lowest cell.</summary>
    private static int Rise(CatalogBlock block) => block.Cells.Max(c => c.Y);

    private static (int X, int Z) Heading(Direction d) => Placement.Step(d);

    private static Direction Side(int hx, int hz) => Placement.Facing(hx, hz);
}
