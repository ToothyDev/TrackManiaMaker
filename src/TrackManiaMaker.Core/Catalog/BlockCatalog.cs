using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Catalog;

/// <summary>
/// The block catalog of one environment (docs/catalog-format.md): the game blocks the tool
/// may use, with their cells and connectors in the block's own North-facing grid.
/// </summary>
public sealed record BlockCatalog
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public required string Environment { get; init; }
    public required CatalogGrid Grid { get; init; }
    public required IReadOnlyList<string> ConnectorTypes { get; init; }

    /// <summary>
    /// Connector types that join each other instead of themselves (decision 84): the game's
    /// banked road ends come as a Left and a Right clip, and a Left end always meets a Right one.
    /// </summary>
    public IReadOnlyList<(string A, string B)> ConnectorPairs { get; init; } = [];
    public required IReadOnlyList<CatalogBlock> Blocks { get; init; }

    /// <summary>
    /// The game's cap on a road end that joins nothing (task L3, decision 189): the editor puts this block in the empty
    /// cell beyond such an end, and the end shows its grate. Null = the builder adds none.
    /// </summary>
    public OpenEndClip? OpenEndClip { get; init; }

    /// <summary>The ground blocks the builder lays under blocks that need them (issue #37, decision 221). Null = none do.</summary>
    public CatalogTerrain? Terrain { get; init; }

    /// <summary>Kinds of open floor a spec can lay as one wide piece (task 8.5, decision 94).</summary>
    public IReadOnlyList<CatalogArea> Areas { get; init; } = [];

    /// <summary>The block with this id, or null.</summary>
    public CatalogBlock? Find(string id) => Blocks.FirstOrDefault(b => b.Id == id);

    /// <summary>The area kind with this id, or null.</summary>
    public CatalogArea? FindArea(string id) => Areas.FirstOrDefault(a => a.Id == id);

    /// <summary>
    /// Whether a road end of type <paramref name="a"/> fits one of type <paramref name="b"/>:
    /// the two types of a pair fit each other; any other type fits only itself.
    /// </summary>
    public bool Fits(string a, string b)
    {
        // (asked for every road end tried: the pairs by either type, the first pair of each; the pairs' list tells a changed copy of the catalog)
        if (partners is not { } known || !ReferenceEquals(known.Of, ConnectorPairs))
        {
            var found = new Dictionary<string, string>();
            foreach (var (x, y) in ConnectorPairs)
            {
                var (hasX, hasY) = (found.ContainsKey(x), found.ContainsKey(y));
                if (!hasX)
                    found[x] = y;
                if (!hasY)
                    found[y] = x;
            }
            partners = known = new Partners(ConnectorPairs, found);
        }
        return known.ByType.TryGetValue(a, out var partner) ? b == partner : a == b;
    }

    private sealed record Partners(IReadOnlyList<(string A, string B)> Of, Dictionary<string, string> ByType);
    private Partners? partners;

    /// <summary>
    /// Whether a road end of this type leads into the air (a ramp's lip, task 9.5): an ordinary block
    /// (not a start) can be left through it, but no block can be entered through a road end it fits.
    /// Only a jump can follow such a road end. So does the opening of a ring hung in the air (task 9.17,
    /// <see cref="IsRing"/>): the car flies through it, never drives onto it.
    /// </summary>
    public bool IntoAir(string type)
    {
        airTypes ??= [.. ConnectorTypes.Where(t =>
            (Blocks.Any(b => b.Role == BlockRole.Normal && b.Connectors.Any(c => c.Type == t && c.Flow == ConnectorFlow.Out))
                && !Blocks.Any(b => b.Connectors.Any(c => c.Flow != ConnectorFlow.Out && Fits(c.Type, t))))
            || RingTypes.Contains(t))];
        return airTypes.Contains(type);
    }

    /// <summary>
    /// Whether a block is a ring the car flies through (task 9.17, decision 132): a checkpoint whose road
    /// ends are all of a type only such checkpoints have. Nothing drives onto it; a jump flies through it
    /// from the piece before it to the piece after it.
    /// </summary>
    public bool IsRing(CatalogBlock block) =>
        block.Role == BlockRole.Checkpoint && block.Connectors.Count > 0 && block.Connectors.All(c => RingTypes.Contains(c.Type));

    private HashSet<string> RingTypes => ringTypes ??= [.. ConnectorTypes.Where(t =>
        Blocks.Any(b => b.Connectors.Any(c => c.Type == t))
        && Blocks.All(b => b.Connectors.All(c => !Fits(c.Type, t))
            || (b.Role == BlockRole.Checkpoint && b.Connectors.All(c => Fits(c.Type, t)))))];

    private HashSet<string>? airTypes;
    private HashSet<string>? ringTypes;
}

/// <summary>
/// A kind of open floor (docs/catalog-format.md, "Areas"; decision 94): a surface made of one
/// block, <see cref="Floor"/>, placed on every cell of an area, that the car crosses in any
/// direction. Its road ends are of type <see cref="ConnectorType"/>; <see cref="Clearance"/> is
/// how many levels above each floor cell must stay empty so the surface can be driven on.
/// <see cref="WidthWeights"/>: how often each width (cells across) is picked by the random
/// generator, from real maps.
/// </summary>
public sealed record CatalogArea
{
    public required string Id { get; init; }
    public required CatalogBlock Floor { get; init; }
    public required string ConnectorType { get; init; }
    public int Clearance { get; init; }

    /// <summary>The border pieces lining the area's sides (task 8.6), or null for open edges.</summary>
    public AreaBorder? Border { get; init; }

    /// <summary>
    /// Blocks an area's straight step may lay as a strip across its whole width (task 8.6,
    /// decision 97), e.g. turbos: one cell, road ends of the area's type on South and North.
    /// </summary>
    public IReadOnlyList<CatalogBlock> Strips { get; init; } = [];

    /// <summary>
    /// Checkpoint blocks an area's straight step may put on the cell the line passes, in place
    /// of the floor (task 8.7, decision 104): one cell across, road ends of the area's type on
    /// South and North.
    /// </summary>
    public IReadOnlyList<CatalogBlock> Checkpoints { get; init; } = [];

    /// <summary>The pieces an area's straight step slopes up or down with (task 8.8, decision 101), or null for none.</summary>
    public AreaSlope? Slope { get; init; }

    /// <summary>The parts an area's stunts are built from (task 10.2, decision 141), or null for none.</summary>
    public AreaStunt? Stunt { get; init; }
    public required IReadOnlyDictionary<int, int> WidthWeights { get; init; }
    public string? Description { get; init; }
    public required IReadOnlyList<CatalogSource> Sources { get; init; }
}

/// <summary>
/// The pieces of an area's border (task 8.6, decision 95), each one cell across, standing in
/// the ring of cells around the floor: <see cref="Straight"/> has the floor on its North side,
/// <see cref="InnerCorner"/> on its North and West sides, <see cref="OuterCorner"/> only
/// diagonally, beyond its North-East corner. Optionally (task 8.10, decision 120) the smoother
/// pieces where the border turns: <see cref="DiagIn"/> and <see cref="DiagOut"/> (the diagonal
/// wall, standing like the inner and outer corner) and <see cref="Curves"/>, larger curved pieces
/// laid wherever the floor around them has their shape.
/// </summary>
public sealed record AreaBorder(CatalogBlock Straight, CatalogBlock InnerCorner, CatalogBlock OuterCorner,
    CatalogBlock? DiagIn = null, CatalogBlock? DiagOut = null, IReadOnlyList<BorderCurve>? Curves = null);

/// <summary>
/// A curved border piece (task 8.10, decision 120) and where it fits, in its own frame (facing
/// North, cells as in the block): <see cref="Floor"/> cells must be the area's floor at the
/// piece's level, <see cref="Open"/> cells and the piece's own cells must not be. Measured in
/// the user's maps around each piece.
/// </summary>
public sealed record BorderCurve(CatalogBlock Block, IReadOnlyList<(int X, int Z)> Floor, IReadOnlyList<(int X, int Z)> Open);

/// <summary>
/// The pieces of a slope across a whole area (task 8.8, decision 101), in a row driving uphill:
/// <see cref="Start"/> (flat → up), <see cref="Straight"/> (as many as needed), <see cref="End"/>
/// (up → flat); each has its road ends on its South (low) and North (high) side.
/// <see cref="Bank"/> (optional, task 8.15): the blocks a bank's slope straight rows may carry.
/// </summary>
public sealed record AreaSlope(CatalogBlock Start, CatalogBlock Straight, CatalogBlock End, SlopeBorder Border, SlopeBank? Bank = null);

/// <summary>
/// The blocks on a bank (task 8.15): <see cref="Straight"/> is the slope straight driven across
/// (the same game block as the slope's straight, in the same orientation), its two side ends the
/// bank's; <see cref="Turbos"/> and <see cref="Checkpoints"/> are banked blocks with two such ends,
/// each replacing a slope straight when turned so that its ends match the straight's (the same tilt).
/// </summary>
public sealed record SlopeBank(CatalogBlock Straight, IReadOnlyList<CatalogBlock> Turbos, IReadOnlyList<CatalogBlock> Checkpoints);

/// <summary>
/// The parts an area's stunts (wallrides, quarter pipes, …) are built from (task 10.2, decision 141),
/// measured in the user's maps. <see cref="Pipe"/>: the quarter pipe, one column standing on the
/// floor's level beside it, its North side facing the floor (the car climbs towards its South edge).
/// <see cref="Walls"/>: straight walls, one column each, stacked directly on top of a pipe and turned
/// the same way, their riding face on the South edge. <see cref="Top"/> (optional): a piece stacked
/// like a wall that curls forward over the top. <see cref="Corners"/>: curved walls, each the same
/// height in every column it covers, in the wall layer. <see cref="Signs"/> (task 10.5b, decision 144):
/// walls stacked like the others that show a direction arrow, not laid as a plain wall. No two walls,
/// and no two corners of the same <see cref="Radius"/> (task 10.5f), are the same height, so a stack of a
/// given height has one make-up. None has road ends. <see cref="Gap"/> (optional, task 10.7b): a gap loop's own parts.
/// <see cref="Hop"/> (optional, issue #25): the ramps and the ring a turnaround may drop the car onto.
/// </summary>
public sealed record AreaStunt(CatalogBlock Pipe, IReadOnlyList<CatalogBlock> Walls, CatalogBlock? Top, IReadOnlyList<CatalogBlock> Corners, IReadOnlyList<CatalogBlock> Signs,
    StuntGap? Gap = null, StuntHop? Hop = null)
{
    /// <summary>How many levels a stunt part stands tall (its cells' levels, from 0).</summary>
    public static int Height(CatalogBlock block) => block.Cells.Max(c => c.Y) + 1;

    /// <summary>A corner part's radius: the size of the square its curved wall goes round (TMNF: 2 or 3).</summary>
    public static int Radius(CatalogBlock corner) => corner.Cells.Max(c => Math.Max(c.X, c.Z)) + 1;

    /// <summary>The corner parts of one radius (task 10.5f): a corner wall is stacked from these.</summary>
    public IReadOnlyList<CatalogBlock> CornersOf(int radius) =>
        ByRadius.GetOrCreateValue(Corners).GetOrAdd(radius, static (r, corners) => [.. corners.Where(c => Radius(c) == r)], Corners);

    /// <summary>The level above the floor that walls, the top and corners stand at: on top of the pipe.</summary>
    public int WallLevel => Height(Pipe);

    /// <summary>
    /// The parts stacked to <paramref name="height"/> levels, bottom first: the highest that still
    /// fits first (as the user's maps stack them: Wall4 + Wall2, Wall2 + Wall1; decision 144), or
    /// null when they don't add up to it.
    /// </summary>
    public static IReadOnlyList<CatalogBlock>? Stack(IReadOnlyList<CatalogBlock> parts, int height) =>
        Stacks.GetOrCreateValue(parts).GetOrAdd(height, static (h, p) => StackOf(p, h), parts);

    // Each list of parts' stacks by height, and its corner parts by radius: the generator asks for the same few all the time (decision 201).
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<CatalogBlock>, System.Collections.Concurrent.ConcurrentDictionary<int, IReadOnlyList<CatalogBlock>?>> Stacks = [];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<CatalogBlock>, System.Collections.Concurrent.ConcurrentDictionary<int, IReadOnlyList<CatalogBlock>>> ByRadius = [];

    private static List<CatalogBlock>? StackOf(IReadOnlyList<CatalogBlock> parts, int height)
    {
        var stack = new List<CatalogBlock>();
        foreach (var part in parts.OrderByDescending(Height))
            while (Height(part) <= height)
            {
                stack.Add(part);
                height -= Height(part);
            }
        return height == 0 && stack.Count > 0 ? stack : null;
    }

    /// <summary>
    /// The walls stacked to <paramref name="height"/> (none for 0), bottom up, each with its skin: with a <paramref name="sign"/>
    /// (a skin name, task 10.7f, decision 164), the lowest piece is the stunt's sign showing it, the rest stacked above, where the
    /// wall is tall enough for one; else plain walls.
    /// </summary>
    public static IReadOnlyList<(CatalogBlock Wall, string? Skin)> SignedStack(AreaStunt stunt, int height, string? sign)
    {
        if (height == 0)
            return [];
        if (sign is not null)
            foreach (var s in stunt.Signs.OrderByDescending(Height))
                if (s.Skins.TryGetValue(sign, out var skin) && Height(s) <= height
                    && (Height(s) == height ? [] : Stack(stunt.Walls, height - Height(s))) is { } rest)
                    return [(s, skin), .. rest.Select(w => (w, (string?)null))];
        return [.. Stack(stunt.Walls, height)!.Select(w => (w, (string?)null))];
    }
}

/// <summary>
/// A gap loop's own parts (task 10.7b, decision 157), as the user's maps build it: <see cref="Pipe"/>, the exit pipe (a
/// quarter pipe one column across, no road ends) standing on <see cref="Road"/>, a one-cell road with one road end on its
/// North side (a dead end), facing the way the pipe does; a second such road, facing back, runs through the gap in the
/// front column, where the car comes out. <see cref="Ramp"/> (optional, task 10.7c, decision 158): a gap loop driven down
/// has no roads: the car takes off from this ramp (entered on its North side), laid on the upper floor right before the
/// front column, over the wall's top through the gap.
/// </summary>
public sealed record StuntGap(CatalogBlock Pipe, CatalogBlock Road, CatalogBlock? Ramp = null);

/// <summary>
/// What a turnaround's lane back may have right after the catch (issue #25, decision 208), as the user's maps build it:
/// <see cref="Ramp"/>, a small ramp (entered on its North side) standing in the checkpoint's own cell, or
/// <see cref="RingRamp"/>, the ramp in front of <see cref="Ring"/>, a ring checkpoint that stands in the lane in place of the
/// floor, so the car hops over the hole through it.
/// </summary>
public sealed record StuntHop(CatalogBlock Ramp, CatalogBlock Ring, CatalogBlock RingRamp)
{
    /// <summary>How many levels under the lane's floor the ring stands: the car on the lane is in the cell above the floor's, the ring's opening.</summary>
    public int RingBelow => Ring.Connectors[0].Cell.Y - 1;
}

/// <summary>
/// The border pieces beside a slope (decision 101): the one on the left or right of each slope
/// piece, looking uphill, at the slope piece's own y and facing the same way. <see cref="Top"/>
/// (optional; banks need it, task 8.9, decision 110): the wall along the high edge of a row of
/// slope straights driven across, in the cell beyond it, facing the same way, standing on the
/// slope straight's high side (its y = the slope straight's y + the straight's rise).
/// <see cref="TopLeft"/> and <see cref="TopRight"/> (optional, task 8.17, decision 114): the corner
/// pieces closing the top wall's left and right ends (looking uphill), in the cell beside the
/// wall's end, at the wall's y and facing the same way.
/// <see cref="Steps"/> (optional, task 8.19, decision 115): the pieces closing the steps between
/// slope rows of different lengths.
/// </summary>
public sealed record SlopeBorder(CatalogBlock StartLeft, CatalogBlock StartRight, CatalogBlock StraightLeft, CatalogBlock StraightRight, CatalogBlock EndLeft, CatalogBlock EndRight,
    CatalogBlock? Top = null, CatalogBlock? TopLeft = null, CatalogBlock? TopRight = null, SlopeSteps? Steps = null, SlopeCurves? Curves = null);

/// <summary>The kinds of piece at a step between slope rows (task 8.19, decision 115).</summary>
public enum SlopeStepKind
{
    /// <summary>In the shorter straight row's end cell when the other row is one cell longer.</summary>
    DiagIn,
    /// <summary>Beside the longer row's end cell, over (or under) the shorter row, when it is one cell longer.</summary>
    DiagOut,
    /// <summary>In the shorter straight row's end cell when the other row is two or more cells longer.</summary>
    CornerIn,
    /// <summary>Beside the longer row's end cell when it is two or more cells longer.</summary>
    CornerOut,
}

/// <summary>
/// The pieces closing a step between two slope rows of different lengths (task 8.19, decision 115),
/// measured in the user's maps. All face uphill like the slope; Left/Right = the step's end looking
/// uphill; Top = the longer row is below the shorter one (its high edge is open), Bottom = above.
/// <see cref="Bottom"/> is the wall under a slope straight row's low edge where no row lies below,
/// 1 level below the row. Inner pieces (<see cref="SlopeStepKind.DiagIn"/>, <see cref="SlopeStepKind.CornerIn"/>)
/// stand at the shorter row's y; outer pieces at the y of the longer row's wall (Bottom: 1 below the
/// row; Top: the row's high side, as the top wall).
/// </summary>
public sealed record SlopeSteps(CatalogBlock Bottom, IReadOnlyDictionary<(SlopeStepKind Kind, bool Left, bool Top), CatalogBlock> Pieces)
{
    public CatalogBlock Piece(SlopeStepKind kind, bool left, bool top) => Pieces[(kind, left, top)];
}

/// <summary>
/// The curved step pieces (task 8.20, decision 117), each covering three cells of a 2 × 2 square,
/// facing uphill like the slope; Left/Right and Top/Bottom as for <see cref="SlopeSteps"/>. An inner
/// piece rounds the step where a slope straight row is two or more cells shorter than the straight
/// beside it and ends flush with the straight on its other side (task 9.16, decision 131): it covers
/// the row's end cell, the next cell of the longer row's wall and the flush row's end cell, at the
/// lower of the shorter and flush rows' y (Bottom: the longer row above, Top: below). An outer piece
/// rounds a 1-cell step between two straights next to a walled step (2+ cells) on the shorter row's
/// other side, in place of the diagonal pair and the wall's corner (Top at the shorter row's y,
/// Bottom 1 below it).
/// </summary>
public sealed record SlopeCurves(IReadOnlyDictionary<(bool Inner, bool Left, bool Top), CatalogBlock> Pieces)
{
    public CatalogBlock Piece(bool inner, bool left, bool top) => Pieces[(inner, left, top)];
}

/// <summary>
/// The block the editor puts in the empty cell beyond an open road end (<see cref="Block"/>, a game name) and the
/// connector types whose open ends get one (decision 189).
/// </summary>
public sealed record OpenEndClip(string Block, IReadOnlyList<string> ConnectorTypes);

/// <summary>Map size in cells and the <c>y</c> of blocks standing on the ground.</summary>
public sealed record CatalogGrid(int SizeX, int SizeY, int SizeZ, int GroundY);

public sealed record CatalogBlock
{
    public required string Id { get; init; }
    public required string GameName { get; init; }
    public required BlockRole Role { get; init; }
    public int Variant { get; init; }

    /// <summary>
    /// How many looks (sub-variants 0, 1, …) the game has of the block standing on the ground; the editor picks one at random, the
    /// builder by cell (decision 224). Off the ground there is only look 0.
    /// </summary>
    public int GroundLooks { get; init; } = 1;

    public required IReadOnlyList<Direction> Directions { get; init; }
    public BlockPlacement Placement { get; init; } = BlockPlacement.Any;

    /// <summary>
    /// What the block stands on (issue #37, decision 221); null = whatever is there. A block with one works on every height the ground can
    /// have, whatever its <see cref="Placement"/>.
    /// </summary>
    public BlockTerrain? Terrain { get; init; }

    /// <summary>Index into <see cref="Connectors"/> of the connector meant as the entry, if the block has an intended orientation.</summary>
    public int? IntendedEntry { get; init; }

    public required IReadOnlyList<GridCell> Cells { get; init; }
    public required IReadOnlyList<CatalogConnector> Connectors { get; init; }
    public int? Cost { get; init; }

    /// <summary>How often the random generator picks this block, relative to the others (0 = never; decision 85).</summary>
    public int Weight { get; init; } = 1;

    public string? Description { get; init; }
    public required IReadOnlyList<CatalogSource> Sources { get; init; }

    /// <summary>
    /// The pictures (skins) this block can show, by name, as the game file stored with the block (task 10.7f, decision 164:
    /// the stunt sign's <c>left</c> and <c>right</c> arrows). Empty for blocks without.
    /// </summary>
    public IReadOnlyDictionary<string, string> Skins { get; init; } = new Dictionary<string, string>();

    /// <summary>Names of fields whose values are inferred, not confirmed (information only, decision 46).</summary>
    public IReadOnlyList<string> Unconfirmed { get; init; } = [];
}

/// <summary>A grid position in cells.</summary>
public readonly record struct GridCell(int X, int Y, int Z)
{
    /// <summary>The cell holding the world position (x, y, z) in metres, for cells <paramref name="width"/> wide and <paramref name="height"/> high.</summary>
    public static GridCell At(double x, double y, double z, double width, double height) =>
        new((int)Math.Floor(x / width), (int)Math.Floor(y / height), (int)Math.Floor(z / width));

    /// <summary>Cells between a and b along the grid (Manhattan distance).</summary>
    public static int Distance(GridCell a, GridCell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z);

    /// <summary>Cells between a and b along the grid on the ground plan (heights ignored).</summary>
    public static int FlatDistance(GridCell a, GridCell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);
}

/// <summary>
/// Where a car can drive in or out: a cell, the side of it the road passes, the connector
/// type, the allowed direction and how the road is tilted there (seen driving out).
/// </summary>
public sealed record CatalogConnector(GridCell Cell, Direction Side, string Type, ConnectorFlow Flow, Incline Incline = Incline.Flat);

public sealed record CatalogSource(string Type, string Ref, string? Note);

public enum BlockRole
{
    Start,
    Finish,
    Checkpoint,
    Normal,
}

public enum BlockPlacement
{
    Any,
    Ground,
    Air,
}

public enum ConnectorFlow
{
    In,
    Out,
    Both,
}

/// <summary>Road tilt at a connector, seen when driving out through it (decision 52).</summary>
public enum Incline
{
    Flat,
    Up,
    Down,
}
