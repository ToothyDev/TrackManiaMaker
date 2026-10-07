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
    IReadOnlyList<GridCell> Floor, IReadOnlyList<GridCell> Ring, IReadOnlyList<GridCell> EntryEnd, IReadOnlyList<GridCell> ExitEnd)
{
    /// <summary>Both end rows.</summary>
    public IEnumerable<GridCell> Ends => EntryEnd.Concat(ExitEnd);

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
public static class AreaLayouts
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

    /// <summary>The lowest wall of a walled turn, in levels (user, decisions 66 and 143: a 1-high corner is "much too precise").</summary>
    public const int MinWallHeight = 2;

    /// <summary>
    /// A smooth 180° wallride (task 10.5d): the size of its two corner walls (radius 3, side by side at
    /// its far end; 70 of the 104 real U pairs touch); a radius-2 one (task 10.5g) is size 2. The floor's line reaches
    /// size − ½ cells beyond the lanes' end round it (it only carries the layout over the turn, the car's line rides the
    /// walls, decision 149).
    /// </summary>
    public const int UTurnSize = 3;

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
    /// The straight cells after a walled turn that always give the car room to drift back into its lane (task 10.5d
    /// step 4): the straight line needed after the curved wall, WallOff + WallBlend, which ends at or before the turn's end.
    /// </summary>
    public static readonly int WalledRoom = (int)Math.Ceiling(WallOff + WallBlend);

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
    /// The layout of an area of <paramref name="area"/>'s kind, or a message saying why the
    /// width or path can't be laid out.
    /// </summary>
    public static (AreaLayout? Layout, string? Error) Lay(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift = 0)
    {
        if (width < 1 || width > CatalogJson.MaxAreaWidth)
            return (null, $"An area is 1 to {CatalogJson.MaxAreaWidth} cells wide, not {width}.");
        if (path.Count == 0)
            return (null, "An area's path needs at least one step.");
        var (min, max) = ShiftRange(width, path);
        if (shift < min || shift > max)
            return (null, $"A shift of {shift} moves the band off the line; for this width and path it is {min} to {max}.");
        var (left, right) = (-min + shift, max - shift);
        for (var i = 0; i < path.Count; i++)
        {
            var step = path[i];
            if (step.Cells < 1)
                return (null, $"Path step {i}: {step.Cells} cells; a step is at least 1 cell.");
            var inside = step.Turn == AreaTurn.Left ? left : step.Turn == AreaTurn.Right ? right : 0;
            if (step.Bank is null && step.Floor is { } stripId && !area.Strips.Any(b => b.Id == stripId))
                return (null, $"Path step {i}: '{stripId}' is not a strip block of area '{area.Id}' " +
                    $"(strips: {(area.Strips.Count == 0 ? "none" : string.Join(", ", area.Strips.Select(b => b.Id)))}).");
            if (step.Bank is null && step.Across is { } stripAcross && (step.Floor is null || stripAcross < 1 || stripAcross > left + right + 1))
                return (null, $"Path step {i}: a straight step's floor is 1 to {left + right + 1} cells across (the band's width), not {stripAcross}.");
            if (step.Bank is null && step.Checkpoint is { } checkpointId && !area.Checkpoints.Any(b => b.Id == checkpointId))
                return (null, $"Path step {i}: '{checkpointId}' is not a checkpoint block of area '{area.Id}' " +
                    $"(checkpoints: {(area.Checkpoints.Count == 0 ? "none" : string.Join(", ", area.Checkpoints.Select(b => b.Id)))}).");
            if (step.Bank is null && step.Turnaround is null && step.Checkpoint is not null && (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Slope is not null))
                return (null, $"Path step {i}: a checkpoint sits on a straight step without a floor or slope of its own.");
            if (step.Slope is not null && area.Slope is null)
                return (null, $"Path step {i}: area '{area.Id}' has no slope pieces.");
            if (step.Slope is not null && step.Turn != AreaTurn.Straight)
            {
                // A sloped turn (task 8.16): its rows lie right beside the band's inside.
                if (step.Side is not null || step.Bank is not null || step.Floor is not null || step.Checkpoint is not null)
                    return (null, $"Path step {i}: a sloped turn has rows and no side, bank, floor or checkpoint of its own.");
                if (step.Rows is not { } turnRows || turnRows < 2 || turnRows > MaxSideRows)
                    return (null, $"Path step {i}: a sloped turn has 2 to {MaxSideRows} rows.");
                if (inside + 1 + turnRows > step.Cells)
                    return (null, $"Path step {i}: a {step.Turn.ToString().ToLowerInvariant()} turn of size {step.Cells} is too tight for {turnRows} slope rows " +
                        $"beside {inside} extra cell(s) on its inside; use size {inside + 1 + turnRows} or more.");
            }
            else if (step.Slope is not null && (step.Floor is not null || step.Cells < 2))
                return (null, $"Path step {i}: a slope is a straight step of at least 2 cells (slope start and end) without a floor of its own.");
            if (step.Side is not null)
            {
                if (area.Slope is null)
                    return (null, $"Path step {i}: area '{area.Id}' has no slope pieces.");
                if (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Checkpoint is not null || step.Slope is null)
                    return (null, $"Path step {i}: a sideways slope is a straight step with a slope (up or down) and no floor or checkpoint of its own.");
                if (step.Rows is not { } rows || rows < 2 || rows > MaxSideRows)
                    return (null, $"Path step {i}: a sideways slope has 2 to {MaxSideRows} rows.");
            }
            else if (step.Rows is not null && (step.Slope is null || step.Turn == AreaTurn.Straight))
                return (null, $"Path step {i}: rows go with a sideways slope (side) or a sloped turn.");
            if (step.Bank is { } bankRows)
            {
                if (area.Slope?.Border.Top is null)
                    return (null, $"Path step {i}: area '{area.Id}' has no slope pieces with a top wall for banks.");
                if (step.Turn == AreaTurn.Straight)
                    return (null, $"Path step {i}: only a turn is banked.");
                if (bankRows < 2 || bankRows > MaxSideRows)
                    return (null, $"Path step {i}: a bank has 2 to {MaxSideRows} rows.");
                if (step.Floor is not null && step.Checkpoint is not null)
                    return (null, $"Path step {i}: a bank carries a turbo (floor) or a checkpoint, not both.");
                var bankBlocks = area.Slope.Bank;
                string Listed(IReadOnlyList<CatalogBlock>? blocks) => blocks is null || blocks.Count == 0 ? "none" : string.Join(", ", blocks.Select(b => b.Id));
                if (step.Floor is { } turboId && bankBlocks?.Turbos.Any(b => b.Id == turboId) != true)
                    return (null, $"Path step {i}: '{turboId}' is not a bank turbo of area '{area.Id}' (bank turbos: {Listed(bankBlocks?.Turbos)}).");
                if (step.Checkpoint is { } gateId && bankBlocks?.Checkpoints.Any(b => b.Id == gateId) != true)
                    return (null, $"Path step {i}: '{gateId}' is not a bank checkpoint of area '{area.Id}' (bank checkpoints: {Listed(bankBlocks?.Checkpoints)}).");
                if ((step.Across is not null || step.Along is not null) && step.Floor is null)
                    return (null, $"Path step {i}: across and along go with a banked turbo (floor); a bank checkpoint is one cell.");
                if (step.Across is { } rowsAcross && (rowsAcross < 1 || rowsAcross > bankRows - 1))
                    return (null, $"Path step {i}: a banked turbo is 1 to {bankRows - 1} rows across (the bank's slope straights), not {rowsAcross}.");
                if (step.Along is { } cellsAlong && (cellsAlong < 1 || cellsAlong > MaxBankAlong))
                    return (null, $"Path step {i}: a banked turbo is 1 to {MaxBankAlong} cells along its row, not {cellsAlong}.");
            }
            if (step.Loop == AreaLoop.Gap)
            {
                // A gap loop (task 10.7b, decision 157).
                if (area.Stunt is not { Top: not null, Gap: { } gapParts } gapStunt)
                    return (null, $"Path step {i}: area '{area.Id}' has no gap loop parts (stunt top and gap).");
                if (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Slope is not null || step.Checkpoint is not null || step.Side is not null
                    || step.Pipe is not null || step.Wall is not null || step.RunIn is not null || step.RunOut is not null || step.UTurn is not null || step.Radius is not null)
                    return (null, $"Path step {i}: a gap loop (loop) is a plain straight step: no floor, slope, checkpoint, pipe or wall of its own.");
                if (step.Cells != LoopCells)
                    return (null, $"Path step {i}: a gap loop is {LoopCells} cells long (its front column and the pipe on a road over the lower floor), not {step.Cells}.");
                if (left + right + 1 != 1)
                    return (null, $"Path step {i}: a gap loop's lane is 1 cell wide, not {left + right + 1}.");
                if (step.Climb is not { } gapClimb || gapClimb == 0)
                    return (null, $"Path step {i}: a gap loop climbs or drops (climb, levels up or, driven down, negative).");
                string Walls() => string.Join(", ", gapStunt.Walls.Select(b => $"{b.Id} {AreaStunt.Height(b)}"));
                if (gapClimb < 0)
                {
                    // Driven down (task 10.7c, decision 158).
                    if (gapParts.Ramp is null)
                        return (null, $"Path step {i}: area '{area.Id}' has no ramp (stunt gap ramp) for a gap loop driven down.");
                    if (GapDownWallBelow(gapStunt, -gapClimb) is var downBelow && (downBelow < 0 || (downBelow > 0 && AreaStunt.Stack(gapStunt.Walls, downBelow) is null)))
                        return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {downBelow} high on its front pipe up to the upper floor for a drop of {-gapClimb} " +
                            $"(at least {gapStunt.WallLevel - 1} levels; walls: {Walls()}).");
                    if (GapDownWallAbove(gapStunt) is var downAbove && downAbove > 0 && AreaStunt.Stack(gapStunt.Walls, downAbove) is null)
                        return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {downAbove} high over its gap (walls: {Walls()}).");
                }
                else
                {
                    if (GapWallBelow(gapStunt, gapClimb) is var below && (below < 1 || AreaStunt.Stack(gapStunt.Walls, below) is null))
                        return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {below} high on its front pipe up to the gap for a climb of {gapClimb} " +
                            $"(at least {gapStunt.WallLevel - GapRoadAbove + 1} levels; walls: {Walls()}).");
                    if (GapWallAbove(gapStunt) is var above && above > 0 && AreaStunt.Stack(gapStunt.Walls, above) is null)
                        return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {above} high over its gap (walls: {Walls()}).");
                }
            }
            else if (step.Loop is not null)
            {
                // A lane-swap pipe loop (task 10.7a, decision 156).
                if (area.Stunt is not { Top: not null } loopParts)
                    return (null, $"Path step {i}: area '{area.Id}' has no loop end (stunt top) for a pipe loop.");
                if (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Slope is not null || step.Checkpoint is not null || step.Side is not null
                    || step.Pipe is not null || step.Wall is not null || step.RunIn is not null || step.RunOut is not null || step.UTurn is not null || step.Radius is not null)
                    return (null, $"Path step {i}: a lane-swap loop (loop) is a plain straight step: no floor, slope, checkpoint, pipe or wall of its own.");
                if (step.Cells != LoopCells)
                    return (null, $"Path step {i}: a lane-swap loop is {LoopCells} cells long (its entry pipe one cell past its exit pipe), not {step.Cells}.");
                if (left + right + 1 != 1)
                    return (null, $"Path step {i}: a lane-swap loop's lanes are 1 cell wide (the user's maps), not {left + right + 1}.");
                if (step.Climb is { } climb && climb != 0 && AreaStunt.Stack(loopParts.Walls, Math.Abs(climb)) is null)
                    return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {Math.Abs(climb)} high under a loop end for a climb of {climb} " +
                        $"(walls: {string.Join(", ", loopParts.Walls.Select(b => $"{b.Id} {AreaStunt.Height(b)}"))}).");
            }
            else if (step.Climb is not null)
                return (null, $"Path step {i}: climb goes with a pipe loop (loop).");
            if (step.Pipe is not null)
            {
                // A row of quarter pipes beside a straight (task 10.6, decision 155).
                if (area.Stunt is not { } pipeParts)
                    return (null, $"Path step {i}: area '{area.Id}' has no stunt parts for a row of quarter pipes.");
                if (step.Turn != AreaTurn.Straight || step.Slope is not null || step.Side is not null)
                    return (null, $"Path step {i}: only a flat straight step has a row of quarter pipes beside it (pipe).");
                if (step.RunIn is not null || step.RunOut is not null || step.UTurn is not null || step.Radius is not null)
                    return (null, $"Path step {i}: runIn, runOut, uturn and radius go with a walled turn, not a row of quarter pipes (pipe).");
                if (step.Wall is { } pipeWall && (pipeWall < 1 || AreaStunt.Stack(pipeParts.Walls, pipeWall) is null))
                    return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {pipeWall} high on its quarter pipes " +
                        $"(walls: {string.Join(", ", pipeParts.Walls.Select(b => $"{b.Id} {AreaStunt.Height(b)}"))}).");
            }
            else if (step.Wall is { } wallHeight)
            {
                if (area.Stunt is not { } stunt)
                    return (null, $"Path step {i}: area '{area.Id}' has no stunt parts for a walled turn.");
                if (step.Turn == AreaTurn.Straight || step.Bank is not null || step.Slope is not null || step.Floor is not null || step.Checkpoint is not null || step.Side is not null)
                    return (null, $"Path step {i}: only a plain turn can be walled.");
                // A radius-2 smooth 180° (task 10.5g): two 1-cell lanes side by side between its corner walls, as the user's maps.
                var lanes = step.UTurn == true && (step.Radius ?? DefaultWallRadius) == 2 ? 1 : WalledWidth;
                if (left + right + 1 != lanes)
                    return (null, $"Path step {i}: a {(lanes == 1 ? "radius-2 U-turn's" : "walled turn's")} lanes are {lanes} cell{(lanes == 1 ? "" : "s")} wide (the user's maps: 1–2), not {left + right + 1}.");
                if (wallHeight < MinWallHeight)
                    return (null, $"Path step {i}: a walled turn's wall is at least {MinWallHeight} levels high (1 high is too thin to ride), not {wallHeight}.");
                // The rows step down to a bare pipe (task 10.5d), so every height up to the wall's must stack.
                if (Enumerable.Range(1, wallHeight).FirstOrDefault(h => AreaStunt.Stack(stunt.Walls, h) is null) is var missing and > 0)
                    return (null, $"Path step {i}: area '{area.Id}' can't stack a wall {missing} high, which a wall {wallHeight} high steps down through (walls: {string.Join(", ", stunt.Walls.Select(b => $"{b.Id} {AreaStunt.Height(b)}"))}).");
                var wallRadius = step.Radius ?? DefaultWallRadius;
                if (stunt.CornersOf(wallRadius).Count == 0)
                    return (null, $"Path step {i}: area '{area.Id}' has no corner walls of radius {wallRadius} (radii: {string.Join(", ", stunt.Corners.Select(AreaStunt.Radius).Distinct().Order())}).");
                if (AreaStunt.Stack(stunt.CornersOf(wallRadius), wallHeight) is null)
                    return (null, $"Path step {i}: area '{area.Id}' can't stack a radius-{wallRadius} corner {wallHeight} high (corners: {string.Join(", ", stunt.CornersOf(wallRadius).Select(b => $"{b.Id} {AreaStunt.Height(b)}"))}).");
                foreach (var (run, name, j) in new[] { (step.RunIn ?? 0, "runIn", i - 1), (step.RunOut ?? 0, "runOut", i + 1) })
                {
                    if (run < 0)
                        return (null, $"Path step {i}: {name} is 0 or more cells, not {run}.");
                    if (run > 0 && (j < 0 || j >= path.Count || path[j] is not { Turn: AreaTurn.Straight, Slope: null, Side: null } plain || plain.Cells < run))
                        return (null, $"Path step {i}: {name} {run} needs a flat straight step of at least {run} cells {(name == "runIn" ? "before" : "after")} the walled turn.");
                }
            }
            else if (step.RunIn is not null || step.RunOut is not null)
                return (null, $"Path step {i}: runIn and runOut go with a walled turn (wall).");
            if (step.UTurn == true && step.Wall is null)
                return (null, $"Path step {i}: a U-turn (uturn) is a walled turn (wall).");
            if (step.UTurn == true && step.Cells != (step.Radius ?? DefaultWallRadius))
                return (null, $"Path step {i}: a U-turn's size is its corner walls' size, {step.Radius ?? DefaultWallRadius}, not {step.Cells}.");
            if (step.Turnaround is { } rowPipes)
            {
                // A turnaround (task 10.10, decision 169).
                if (area.Stunt is not { Top: not null })
                    return (null, $"Path step {i}: area '{area.Id}' has no loop end (stunt top) for a turnaround.");
                if (step.Turn == AreaTurn.Straight || step.Floor is not null || step.Slope is not null || step.Bank is not null
                    || step.Side is not null || step.Pipe is not null || step.Wall is not null || step.Loop is not null || step.UTurn is not null || step.Radius is not null)
                    return (null, $"Path step {i}: a turnaround is a plain turn (the side the car comes back on): no floor, slope, bank, pipe, wall or loop of its own.");
                var catchWidth = step.Catch ?? 2;
                if (catchWidth is not (1 or 2))
                    return (null, $"Path step {i}: a turnaround's catch is 1 or 2 lanes wide, not {catchWidth}.");
                if (step.Cells != TurnaroundSize)
                    return (null, $"Path step {i}: a turnaround's size is {TurnaroundSize} (its two lanes side by side), not {step.Cells}.");
                if (left + right + 1 != 1)
                    return (null, $"Path step {i}: a turnaround's lanes are 1 cell wide, not {left + right + 1}.");
                if (rowPipes < MinTurnaroundRow)
                    return (null, $"Path step {i}: a turnaround's row has at least {MinTurnaroundRow} quarter pipes (the car rides up it from ~6 cells before the catch), not {rowPipes}.");
                // A 2-wide catch's row stands beside the lane in, a 1-wide's beside the lane back; a 2-wide catch's checkpoint lies
                // TurnaroundGate cells back in the lane back.
                var (needIn, needOut) = catchWidth == 2 ? (rowPipes, step.Checkpoint is null ? 1 : TurnaroundGate) : (1, rowPipes);
                if (i == 0 || path[i - 1] is not { Turn: AreaTurn.Straight, Slope: null, Side: null, Loop: null } before || before.Cells < needIn)
                    return (null, $"Path step {i}: a turnaround needs a flat straight step of at least {needIn} cell(s) before it{(catchWidth == 2 ? " (its row of quarter pipes)" : "")}.");
                if (i + 1 >= path.Count || path[i + 1] is not { Turn: AreaTurn.Straight, Slope: null, Side: null, Loop: null } after || after.Cells < needOut)
                    return (null, $"Path step {i}: a turnaround needs a flat straight step of at least {needOut} cell(s) after it (the lane the car comes back on" +
                        $"{(catchWidth == 1 ? ", its row of quarter pipes beside it" : step.Checkpoint is null ? "" : ", its checkpoint")}).");
            }
            else if (step.Turn != AreaTurn.Straight && inside > step.Cells - 2)
                return (null, $"Path step {i}: a {step.Turn.ToString().ToLowerInvariant()} turn of size {step.Cells} is too tight for " +
                    $"{inside} extra cell(s) on its inside; use size {inside + 2} or more.");
        }

        // The line: dense points with their heading and the level of the floor they mark, entry to exit.
        // (sized up front: a wide turn has thousands, and growing the list is most of the cost, task 11.3)
        var pointCount = 1;
        foreach (var step in path)
            pointCount += step.Turn == AreaTurn.Straight || step.Side is not null ? (int)Math.Round(step.Cells / Step) : (int)Math.Ceiling((step.Cells - 0.5) * Math.PI / 2 / Step);
        var points = new List<(double X, double Z, int Hx, int Hz, int Level)>(pointCount);
        var (px, pz, hx, hz, level) = (0.5, 0.0, 0, 1, 0);
        points.Add((px, pz, hx, hz, level));
        // Strips (decision 97): their cells (every row of the step, the band's full width or the
        // line's cell and those next to it, decision 122) and where the line reaches each row.
        var strips = new Dictionary<(int X, int Z), (CatalogBlock Block, Direction Direction)>();
        var effects = new List<(int Point, string Block)>();
        // Checkpoints (decision 104): the one cell of a step's first row the line passes, and the line's points through it.
        var gates = new Dictionary<(int X, int Z), (CatalogBlock Block, Direction Direction)>();
        var gatePoints = new List<(int From, int To, string Block)>();
        var perCellPoints = (int)Math.Round(1 / Step);
        // Slopes (decision 101): their rows' blocks, the borders beside them and the line's levels at the row boundaries.
        var slopes = new Dictionary<(int X, int Z), PrefabBlock>();
        var slopeRing = new Dictionary<(int X, int Z), (PrefabBlock Border, int Top)>();
        var flatLevel = new Dictionary<(int X, int Z), int>();
        var knots = new List<(int Point, int Level, Incline Incline)>();
        // Banks and sideways slopes (decision 110): the road under every line point, the points
        // whose band isn't marked (their step lays its cells itself), the corners left empty.
        var surfaces = new List<LineRow>(pointCount) { LineRow.Flat(0) };
        var unbanded = new HashSet<int>();
        var levels = new Dictionary<(int X, int Z), int>((int)(pointCount * Step + 2) * (left + right + 3));
        var empty = new HashSet<(int X, int Z)>();
        var sideways = false;
        (int X, int Z) Across(int k, int j) => ((int)Math.Floor(px + hx * (k + 0.5) + hz * j), (int)Math.Floor(pz + hz * (k + 0.5) - hx * j));
        // Banked turns (decision 110): where each banked turn ends, which way it heads and where its outside is.
        var banked = new List<(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Outside, int Rows, string? Turbo, string? Gate, int Across, int Along)>();
        // Sloped turns (task 8.16): their frames, rows and line points.
        var slopedTurns = new List<SlopedTurn>();
        // Walled turns (task 10.5): where each starts, its frame and wall; their stunt blocks and cells.
        var walled = new List<WalledTurn>();
        // Turnarounds (task 10.10): where each starts, its frame, row and line points.
        var turnarounds = new List<Turnaround>();
        var stuntBlocks = new List<PrefabBlock>();
        var stuntColumns = new Dictionary<(int X, int Z), (int Lo, int Hi)>();
        var cornerColumns = new HashSet<(int X, int Z)>();
        var wallPoints = new List<(int From, int To, string Wall)>();
        // Rows of quarter pipes beside straights (task 10.6): each pipe's cell and the band's cell it faces, its level and wall.
        var pipeRows = new List<(List<((int X, int Z) Cell, (int X, int Z) Floor)> Cells, int Level, int Wall)>();
        var ridePoints = new List<(int From, int To)>();
        // Lane-swap pipe loops (task 10.7a): their cells, levels and line points; the air their lone loop ends hold over the lanes.
        var pipeLoops = new List<PipeLoop>();
        var airColumns = new List<((int X, int Z) Cell, int Lo, int Hi)>();
        // Gap loops (task 10.7b): their cells, levels and line points.
        var gapLoops = new List<GapLoop>();
        // Two walled turns the same way with a straight between that one's runOut fills share one row of
        // pipes (a walled U-turn): that row doesn't taper (task 10.5d).
        bool Joined(int i) => i >= 0 && i + 2 < path.Count && path[i] is { Wall: not null, Pipe: null } first && path[i + 1] is { Turn: AreaTurn.Straight } between
            && (first.RunOut ?? 0) == between.Cells && path[i + 2] is { Wall: not null, Pipe: null } second && second.Turn == first.Turn && (second.RunIn ?? 0) == 0;
        var stepIndex = -1;
        foreach (var step in path)
        {
            stepIndex++;
            if (step.Side is not null)
            {
                sideways = true;
                SidewaysStep(step);
                continue;
            }
            if (step.Loop == AreaLoop.Gap)
            {
                GapStep(step);
                continue;
            }
            if (step.Loop is { } loopSide)
            {
                LoopStep(step, loopSide == AreaLoop.Left ? AreaSide.Left : AreaSide.Right);
                continue;
            }
            if (step.Turn == AreaTurn.Straight && step.Floor is { } stripId)
            {
                var strip = area.Strips.First(b => b.Id == stripId);
                var (toLeft, toRight) = step.Across is { } cellsAcross ? Spread(cellsAcross - 1, left, right) : (left, right);
                for (var k = 0; k < step.Cells; k++)
                {
                    for (var j = -toRight; j <= toLeft; j++)
                        strips[Across(k, j)] = (strip, Side(hx, hz));
                    // Every row the line enters starts the turbo again, like a turbo piece after another.
                    effects.Add((points.Count - 1 + k * perCellPoints, strip.Id));
                }
            }
            if (step.Pipe is { } pipeSide)
            {
                var (floorJ, pipeJ) = pipeSide == AreaSide.Left ? (left, left + 1) : (-right, -right - 1);
                pipeRows.Add(([.. Enumerable.Range(0, step.Cells).Select(k => (Across(k, pipeJ), Across(k, floorJ)))], level, step.Wall ?? 0));
            }
            if (step.Turn == AreaTurn.Straight && step.Checkpoint is { } checkpointId)
            {
                gates[Across(0, 0)] = (area.Checkpoints.First(b => b.Id == checkpointId), Side(hx, hz));
                gatePoints.Add((points.Count - 1, points.Count - 1 + perCellPoints, checkpointId));
            }
            var levelAfter = level;
            var rowSurfaces = new List<LineRow>();
            if (step.Slope is { } way && step.Turn == AreaTurn.Straight)
            {
                var up = way == AreaSlopeWay.Up;
                var slope = area.Slope!;
                var perCell = (int)Math.Round(1 / Step);
                if (knots.Count == 0 || knots[^1].Point != points.Count - 1)
                    knots.Add((points.Count - 1, level, Incline.Flat));
                for (var k = 0; k < step.Cells; k++)
                {
                    // Uphill the rows are start, straights, end; downhill end, straights, start, turned round.
                    var row = up ? k : step.Cells - 1 - k;
                    var (block, borderLeft, borderRight) = row == 0 ? (slope.Start, slope.Border.StartLeft, slope.Border.StartRight)
                        : row == step.Cells - 1 ? (slope.End, slope.Border.EndLeft, slope.Border.EndRight)
                        : (slope.Straight, slope.Border.StraightLeft, slope.Border.StraightRight);
                    var south = block.Connectors.Single(c => c.Side == Direction.South);
                    var north = block.Connectors.Single(c => c.Side == Direction.North);
                    var (entry, exit) = up ? (south, north) : (north, south);
                    var y = levelAfter - entry.Cell.Y;
                    var direction = Side(up ? hx : -hx, up ? hz : -hz);
                    var top = y + block.Cells.Max(c => c.Y) + area.Clearance;
                    for (var j = -right; j <= left; j++)
                    {
                        var cell = Across(k, j);
                        slopes[cell] = new PrefabBlock(block, cell.X, y, cell.Z, direction);
                        if (entry.Incline == Incline.Flat)
                            flatLevel[cell] = y + entry.Cell.Y;
                        else if (exit.Incline == Incline.Flat)
                            flatLevel[cell] = y + exit.Cell.Y;
                    }
                    // Looking uphill the left border stands on the driving left going up, on the right going down.
                    var (onLeft, onRight) = up ? (borderLeft, borderRight) : (borderRight, borderLeft);
                    var leftCell = Across(k, left + 1);
                    var rightCell = Across(k, -right - 1);
                    slopeRing[leftCell] = (new PrefabBlock(onLeft, leftCell.X, y, leftCell.Z, direction), Math.Max(top, y + onLeft.Cells.Max(c => c.Y)));
                    slopeRing[rightCell] = (new PrefabBlock(onRight, rightCell.X, y, rightCell.Z, direction), Math.Max(top, y + onRight.Cells.Max(c => c.Y)));
                    int Sign(Incline incline) => incline == Incline.Flat ? 0 : up ? 1 : -1;
                    rowSurfaces.Add(new LineRow(levelAfter, Sign(entry.Incline), y + exit.Cell.Y, Sign(exit.Incline), 0, 1));
                    levelAfter = y + exit.Cell.Y;
                    knots.Add((points.Count - 1 + (k + 1) * perCell, levelAfter, exit.Incline == Incline.Flat ? Incline.Flat : up ? Incline.Up : Incline.Down));
                }
            }
            if (step.Turn == AreaTurn.Straight)
            {
                var n = (int)Math.Round(step.Cells / Step);
                for (var k = 1; k <= n; k++)
                {
                    points.Add((px + hx * step.Cells * k / (double)n, pz + hz * step.Cells * k / (double)n, hx, hz, k == n ? levelAfter : level));
                    var along = step.Cells * k / (double)n;
                    var row = Math.Min((int)Math.Floor(along), step.Cells - 1);
                    surfaces.Add(rowSurfaces.Count == 0 ? LineRow.Flat(k == n ? levelAfter : level) : rowSurfaces[row] with { T = along - row });
                }
                (px, pz, level) = (px + hx * step.Cells, pz + hz * step.Cells, levelAfter);
                continue;
            }
            var (sx, sz) = step.Turn == AreaTurn.Left ? (hz, -hx) : (-hz, hx);
            if (step.Turnaround is { } rowPipes)
            {
                // A turnaround (task 10.10, decision 169): the line comes back on the lane right beside the one it came in on,
                // round a half circle into the catch's row (it only carries the layout over the turn: the car's line rides the
                // row and the catch, RideLine). Its ends lie on the lanes' end: banded, they would mark the catch's row.
                turnarounds.Add(new Turnaround(px, pz, hx, hz, sx, sz, rowPipes, step.Catch ?? 2, step.Checkpoint, level, points.Count - 1, 0));
                var (mx, mz) = (px + sx * 0.5, pz + sz * 0.5);
                var n = (int)Math.Ceiling(Math.PI * 0.5 / Step);
                unbanded.Add(points.Count - 1);
                unbanded.Add(points.Count - 1 + n);
                for (var k = 1; k < n; k++)
                {
                    var t = Math.PI * k / n;
                    unbanded.Add(points.Count);
                    points.Add((mx + hx * 0.5 * Math.Sin(t) - sx * 0.5 * Math.Cos(t), mz + hz * 0.5 * Math.Sin(t) - sz * 0.5 * Math.Cos(t), hx, hz, level));
                    surfaces.Add(LineRow.Flat(level));
                }
                (px, pz, hx, hz) = (px + sx, pz + sz, -hx, -hz);
                points.Add((px, pz, hx, hz, level));
                surfaces.Add(LineRow.Flat(level));
                turnarounds[^1] = turnarounds[^1] with { To = points.Count - 1 };
                continue;
            }
            if (step.UTurn == true)
            {
                // A smooth 180° (task 10.5d): the line comes back on the lane right beside the one it came in
                // on (the band's cells on the turn's side, one more, then as many as on its other side), round
                // a half ellipse reaching size − ½ cells beyond the lanes' end (the car's line rides the corner walls, RideLine).
                var (uOut, uIn) = step.Turn == AreaTurn.Left ? (right, left) : (left, right);
                var d = 2 * uIn + 1;
                walled.Add(new WalledTurn(px, pz, hx, hz, sx, sz, step.Cells, uOut, uIn, step.Wall!.Value, step.RunIn ?? 0, step.RunOut ?? 0,
                    points.Count - 1, 0, level, false, false, step.Radius ?? DefaultWallRadius, true));
                var (mx, mz) = (px + sx * d / 2.0, pz + sz * d / 2.0);
                var (ra, rb) = (step.Cells - 0.5, d / 2.0);
                var arc = Math.PI * (3 * (ra + rb) - Math.Sqrt((3 * ra + rb) * (ra + 3 * rb))) / 2;
                var n = (int)Math.Ceiling(arc / Step);
                // Its ends lie on the lanes' end: banded, they would mark the row past it.
                unbanded.Add(points.Count - 1);
                unbanded.Add(points.Count - 1 + n);
                for (var k = 1; k < n; k++)
                {
                    var t = Math.PI * k / n;
                    unbanded.Add(points.Count);
                    points.Add((mx + hx * ra * Math.Sin(t) - sx * rb * Math.Cos(t), mz + hz * ra * Math.Sin(t) - sz * rb * Math.Cos(t), hx, hz, level));
                    surfaces.Add(LineRow.Flat(level));
                }
                (px, pz, hx, hz) = (px + sx * d, pz + sz * d, -hx, -hz);
                points.Add((px, pz, hx, hz, level));
                surfaces.Add(LineRow.Flat(level));
                walled[^1] = walled[^1] with { To = points.Count - 1 };
                continue;
            }
            var radius = step.Cells - 0.5;
            var (cx, cz) = (px + radius * sx, pz + radius * sz);
            var m = (int)Math.Ceiling(radius * Math.PI / 2 / Step);
            if (step.Wall is { } wallHeight)
            {
                walled.Add(new WalledTurn(px, pz, hx, hz, -sx, -sz, step.Cells, step.Turn == AreaTurn.Left ? right : left, step.Turn == AreaTurn.Left ? left : right,
                    wallHeight, step.RunIn ?? 0, step.RunOut ?? 0, points.Count - 1, points.Count - 1 + m, level, Joined(stepIndex - 2), Joined(stepIndex),
                    step.Radius ?? DefaultWallRadius));
                // No band round the corner, nor at its ends (their band would slant into the turn's inside): the walled turn
                // lays its own floor (decision 144). The car's line rides the wall (RideLine, decision 149).
                for (var k = 0; k <= m; k++)
                    unbanded.Add(points.Count - 1 + k);
            }
            if (step.Slope is { } tilt)
            {
                // A sloped turn (task 8.16): going down, its rows run along the heading it starts
                // with, from where it starts; going up, along the heading it ends with, back from
                // its end (the same turn driven the other way). Frame: a along the rows, w towards
                // the turn's centre (the line's own column is 0).
                var inside = step.Turn == AreaTurn.Left ? left : right;
                var down = tilt == AreaSlopeWay.Down;
                var (ex, ez) = (cx + radius * hx, cz + radius * hz);
                var slopedTurn = new SlopedTurn(down ? px : ex, down ? pz : ez, down ? hx : -sx, down ? hz : -sz, down ? sx : -hx, down ? sz : -hz,
                    inside + 1, step.Rows!.Value, points.Count, points.Count + m - 1);
                var edge = level;
                for (var i = 0; i < slopedTurn.Rows; i++)
                {
                    // From the top edge down: slope end, straights, slope start, each falling away from the band before.
                    var (block, bl, br) = i == slopedTurn.Rows - 1 ? (area.Slope!.Start, area.Slope.Border.StartLeft, area.Slope.Border.StartRight)
                        : i == 0 ? (area.Slope!.End, area.Slope.Border.EndLeft, area.Slope.Border.EndRight)
                        : (area.Slope!.Straight, area.Slope.Border.StraightLeft, area.Slope.Border.StraightRight);
                    var (y, surface) = RowAcross(block, edge, true);
                    slopedTurn.Row.Add((block, bl, br, y, surface));
                    edge = surface.Level1;
                }
                // Going up the turn starts at the lower level: the rows move up by the drop.
                var drop = level - edge;
                if (!down)
                    for (var i = 0; i < slopedTurn.Rows; i++)
                        slopedTurn.Row[i] = slopedTurn.Row[i] with
                        {
                            Y = slopedTurn.Row[i].Y + drop,
                            Surface = slopedTurn.Row[i].Surface with { Level0 = slopedTurn.Row[i].Surface.Level0 + drop, Level1 = slopedTurn.Row[i].Surface.Level1 + drop },
                        };
                (slopedTurn.Upper, slopedTurn.Lower) = down ? (level, edge) : (level + drop, level);
                slopedTurns.Add(slopedTurn);
                sideways = true;
            }
            for (var k = 1; k < m; k++)
            {
                var a = Math.PI / 2 * k / m;
                points.Add((cx - radius * sx * Math.Cos(a) + radius * hx * Math.Sin(a),
                    cz - radius * sz * Math.Cos(a) + radius * hz * Math.Sin(a), hx, hz, level));
                surfaces.Add(LineRow.Flat(level));
            }
            var (ox, oz) = (hx, hz);
            if (step.Slope is { } turnWay)
                level = turnWay == AreaSlopeWay.Down ? slopedTurns[^1].Lower : slopedTurns[^1].Upper;
            (px, pz, hx, hz) = (cx + radius * hx, cz + radius * hz, sx, sz);
            points.Add((px, pz, hx, hz, level));
            surfaces.Add(LineRow.Flat(level));
            // At the turn's end its outside points the way it started: away from its centre.
            if (step.Bank is { } bankRows)
                banked.Add((px, pz, hx, hz, ox, oz, step.Turn == AreaTurn.Left ? right : left, bankRows, step.Floor, step.Checkpoint, step.Across ?? 1, step.Along ?? 1));
        }

        // A sideways slope (decision 110): in the step's rows, the band (and a shoulder of one more
        // flat cell on the slope's side), then the slope rows, rising away from the band (up) or
        // falling away (down), then a shoulder and a band as wide as this one at the new level. The
        // rows' ends get the slope's side borders; the line changes lanes over them.
        void SidewaysStep(AreaStep step)
        {
            var slope = area.Slope!;
            var sigma = step.Side == AreaSide.Left ? 1 : -1;
            var (rows, n) = (step.Rows!.Value, step.Cells);
            var down = step.Slope == AreaSlopeWay.Down;
            var near = sigma > 0 ? left : right;
            var j0 = sigma * (near + 2);
            var (lx, lz) = (hz, -hx);
            var (ux, uz) = down ? (-sigma * lx, -sigma * lz) : (sigma * lx, sigma * lz);
            var uphill = Side(ux, uz);

            // The rows from the band outwards: block, borders, y, the road across them (edge 0 = the band's side).
            var row = new List<(CatalogBlock Block, CatalogBlock BorderLeft, CatalogBlock BorderRight, int Y, LineRow Surface)>();
            var current = level;
            for (var i = 0; i < rows; i++)
            {
                var (block, bl, br) = (down ? i == rows - 1 : i == 0) ? (slope.Start, slope.Border.StartLeft, slope.Border.StartRight)
                    : (down ? i == 0 : i == rows - 1) ? (slope.End, slope.Border.EndLeft, slope.Border.EndRight)
                    : (slope.Straight, slope.Border.StraightLeft, slope.Border.StraightRight);
                var (y, surface) = RowAcross(block, current, down);
                row.Add((block, bl, br, y, surface));
                current = surface.Level1;
            }
            var levelAfter = current;

            for (var c = 0; c < n; c++)
            {
                for (var j = -right - (sigma < 0 ? 1 : 0); j <= left + (sigma > 0 ? 1 : 0); j++)
                    levels[Across(c, j)] = level;
                for (var i = 0; i < rows; i++)
                    PutSlope(Across(c, j0 + sigma * i), row[i].Block, row[i].Y, uphill, row[i].Surface);
                for (var j = 0; j <= left + right + 1; j++)
                    levels[Across(c, j0 + sigma * (rows + j))] = levelAfter;
            }
            for (var i = 0; i < rows; i++)
            {
                PutSideBorder(Across(-1, j0 + sigma * i), row[i].Block, row[i].BorderLeft, row[i].BorderRight, row[i].Y, uphill, (-hx, -hz));
                PutSideBorder(Across(n, j0 + sigma * i), row[i].Block, row[i].BorderLeft, row[i].BorderRight, row[i].Y, uphill, (hx, hz));
            }

            // The line moves over to the far band's middle as a half cosine over the whole step (no kink).
            var edge = near + 1.5;
            var reach = left + right + 3.0 + rows;
            var count = (int)Math.Round(n / Step);
            for (var k = 1; k <= count; k++)
            {
                var a = n * k / (double)count;
                var o = reach * (1 - Math.Cos(Math.PI * a / n)) / 2;
                var d = reach * Math.PI * Math.Sin(Math.PI * a / n) / (2 * n);
                points.Add((px + hx * a + sigma * lx * o, pz + hz * a + sigma * lz * o, hx, hz, k == count ? levelAfter : level));
                unbanded.Add(points.Count - 1);
                var i = (int)Math.Floor(o - edge);
                surfaces.Add(i < 0 ? LineRow.Flat(level) : i >= rows ? LineRow.Flat(levelAfter)
                    : row[i].Surface with { T = Math.Clamp(o - edge - i, 0, 1), Rate = d / Math.Sqrt(1 + d * d) });
            }
            (px, pz, level) = (px + hx * n + sigma * lx * reach, pz + hz * n + sigma * lz * reach, levelAfter);
        }

        // A lane-swap pipe loop (task 10.7a, decision 156): the car goes up the entry pipe at the step's second row, over the top
        // and down the exit pipe beside the first row, and drives on in the next lane on the side it swaps to, so the line
        // moves over by one cell as a half cosine across the step (no kink). The car rides the loop there (its loop end's
        // physics, as a walled turn's wall): the line only carries it to the exit lane. A climb (up or down) is the exit
        // lane's level against the entry lane's, taken smoothly across the step (the car is on the loop).
        void LoopStep(AreaStep step, AreaSide toward)
        {
            var sigma = toward == AreaSide.Left ? 1 : -1;
            var climb = step.Climb ?? 0;
            var levelAfter = level + climb;
            var (lx, lz) = (hz, -hx);
            var from = points.Count - 1;
            var count = (int)Math.Round(LoopCells / Step);
            for (var k = 1; k <= count; k++)
            {
                var a = LoopCells * k / (double)count;
                var o = (1 - Math.Cos(Math.PI * a / LoopCells)) / 2;
                points.Add((px + hx * a + sigma * lx * o, pz + hz * a + sigma * lz * o, hx, hz, k == count ? levelAfter : level));
                if (k < count)
                    unbanded.Add(points.Count - 1);
                surfaces.Add(climb == 0 ? LineRow.Flat(level) : new LineRow(level, 0, levelAfter, 0, a / LoopCells, 1.0 / LoopCells));
            }
            pipeLoops.Add(new PipeLoop(Across(0, 0), Across(1, 0), Across(0, sigma), Across(1, sigma), level, levelAfter, from, points.Count - 1, toward));
            if (climb != 0)
                sideways = true;
            (px, pz, level) = (px + hx * LoopCells + sigma * lx, pz + hz * LoopCells + sigma * lz, levelAfter);
        }

        // A gap loop (task 10.7b, decision 157): the car goes up the front pipe at the step's second row, over the top and down
        // the exit pipe standing over the first row, and drives on along the gap road through the front column, landing on the
        // floor past it climb levels higher. Driven down (task 10.7c, decision 158) the same build stands the other way round:
        // the car drives along the gap road through the front column in the first row, up the pipe on its road in the second,
        // over the top and down the front pipe, coming out under that road climb levels lower. The line runs straight on across
        // the step, rising or falling smoothly (the car is on the loop: its physics, as a walled turn's wall).
        void GapStep(AreaStep step)
        {
            var climb = step.Climb!.Value;
            var levelAfter = level + climb;
            var from = points.Count - 1;
            // Driven down the step starts with the front column: the point before it (on the cell line) lays no floor there.
            if (climb < 0)
                unbanded.Add(from);
            var count = (int)Math.Round(LoopCells / Step);
            for (var k = 1; k <= count; k++)
            {
                var a = LoopCells * k / (double)count;
                points.Add((px + hx * a, pz + hz * a, hx, hz, k == count ? levelAfter : level));
                if (k < count)
                    unbanded.Add(points.Count - 1);
                surfaces.Add(new LineRow(level, 0, levelAfter, 0, a / LoopCells, 1.0 / LoopCells));
            }
            gapLoops.Add(climb > 0
                ? new GapLoop(Across(0, 0), Across(1, 0), Across(-1, 0), Across(2, 0), level, levelAfter, from, points.Count - 1)
                : new GapLoop(Across(1, 0), Across(0, 0), Across(-1, 0), Across(2, 0), level, levelAfter, from, points.Count - 1));
            sideways = true;
            (px, pz, level) = (px + hx * LoopCells, pz + hz * LoopCells, levelAfter);
        }

        // A slope row crossed from its edge 0 (at level <paramref name="from"/>): its block's y and
        // the road across it; rising away from edge 0, or falling (the block turned round).
        (int Y, LineRow Surface) RowAcross(CatalogBlock block, int from, bool falling)
        {
            var south = block.Connectors.Single(c => c.Side == Direction.South);
            var north = block.Connectors.Single(c => c.Side == Direction.North);
            int Sloped(Incline incline) => incline == Incline.Flat ? 0 : 1;
            return falling
                ? (from - north.Cell.Y, new LineRow(from, -Sloped(north.Incline), from - north.Cell.Y + south.Cell.Y, -Sloped(south.Incline), 0, 0))
                : (from - south.Cell.Y, new LineRow(from, Sloped(south.Incline), from - south.Cell.Y + north.Cell.Y, Sloped(north.Incline), 0, 0));
        }

        // A slope block of a bank or sideways slope; a start or end row counts as flat floor at its flat side's level.
        void PutSlope((int X, int Z) cell, CatalogBlock block, int y, Direction uphill, LineRow surface)
        {
            slopes[cell] = new PrefabBlock(block, cell.X, y, cell.Z, uphill);
            if (surface.Grade0 == 0 || surface.Grade1 == 0)
                flatLevel[cell] = surface.Grade0 == 0 ? surface.Level0 : surface.Level1;
        }

        // A slope row's side border at its end towards (dx, dz): the Left piece where uphill's left points that way.
        void PutSideBorder((int X, int Z) cell, CatalogBlock block, CatalogBlock borderLeft, CatalogBlock borderRight, int y, Direction uphill, (int X, int Z) towards)
        {
            var (ux, uz) = Heading(uphill);
            var border = (uz, -ux) == towards ? borderLeft : borderRight;
            slopeRing[cell] = (new PrefabBlock(border, cell.X, y, cell.Z, uphill), Math.Max(y + block.Cells.Max(k => k.Y) + area.Clearance, y + border.Cells.Max(k => k.Y)));
        }

        // The band: offsets across the line (left positive) from each point but the two ends,
        // which lie on cell sides. Each flat cell at the level of the point that marks it; the
        // slope rows are the slope's.
        var from = -(right + 0.5) + 1e-6;
        var to = left + 0.5 - 1e-6;
        var across = (int)Math.Ceiling((to - from) / AcrossStep);
        string? clash = null;
        // Neighbouring samples mostly fall in the cell just marked: marking it again changes nothing.
        var (lastCell, lastY) = ((int.MinValue, int.MinValue), 0);
        void Mark((int X, int Z) cell, int y)
        {
            if (cell == lastCell && y == lastY)
                return;
            (lastCell, lastY) = (cell, y);
            if (slopes.ContainsKey(cell))
                return;
            if (levels.TryGetValue(cell, out var had) && had != y)
                clash ??= $"The path passes cell ({cell.X}, {cell.Z}) at two levels ({had} and {y}).";
            levels[cell] = y;
        }
        // A sloped turn's cells (task 8.16) lie at the level of their side of the rows, or on them.
        var slopedOf = new SlopedTurn?[points.Count];
        foreach (var t in slopedTurns)
            for (var i = t.From; i <= t.To; i++)
                slopedOf[i] = t;
        void MarkOn(SlopedTurn? t, (int X, int Z) cell, int y)
        {
            if (t is null)
            {
                Mark(cell, y);
                return;
            }
            var (a, w) = t.Frame(cell);
            if (w >= t.W0 - 1 && w <= t.W0 + t.Rows)
                t.Need[w - t.W0 + 1] = t.Need[w - t.W0 + 1] is var (lo, hi) && lo <= hi ? (Math.Min(lo, a), Math.Max(hi, a)) : (a, a);
            if (w < t.W0)
                Mark(cell, t.Upper);
            else if (w >= t.W0 + t.Rows)
                Mark(cell, t.Lower);
        }
        for (var i = 1; i + 1 < points.Count; i++)
        {
            if (unbanded.Contains(i))
                continue;
            var (x, z, dx, dz, y) = points[i];
            MarkOn(slopedOf[i], ((int)Math.Floor(x), (int)Math.Floor(z)), y);
            if (i % BandEvery != 0)
                continue;
            var (nx, nz) = Normal(points[i - 1], points[i + 1], dx, dz);
            // Every sample across (k = 0 … across) marks the cell it falls in. Along the sweep both
            // coordinates only grow or only shrink, so the samples in one cell follow each other and
            // marking it again changes nothing: only the first sample in each cell is marked, the
            // next cell's found by working out where the sweep crosses a cell side and checking the
            // samples there (task 11.3: ~10 samples per cell, and this ran for every layout drawn).
            (int X, int Z) CellAt(int k)
            {
                var o = from + (to - from) * k / across;
                return ((int)Math.Floor(x + nx * o), (int)Math.Floor(z + nz * o));
            }
            // The sample index (not rounded) where coordinate p + n·o leaves cell c.
            double Leaves(double p, double n, int c) =>
                n > 0 ? ((c + 1 - p) / n - from) * across / (to - from)
                : n < 0 ? ((c - p) / n - from) * across / (to - from)
                : double.PositiveInfinity;
            for (var k = 0; k <= across;)
            {
                var cell = CellAt(k);
                MarkOn(slopedOf[i], cell, y);
                var guess = Math.Min(Leaves(x, nx, cell.X), Leaves(z, nz, cell.Z));
                // A little before the crossing, if the samples up to there are still in this cell; else the next sample.
                var next = guess >= across + 1 ? across + 1 : Math.Max(k + 1, (int)Math.Floor(guess) - 1);
                if (next > k + 1 && CellAt(next - 1) != cell)
                    next = k + 1;
                while (next <= across && CellAt(next) == cell)
                    next++;
                k = next;
            }
        }
        if (clash is not null)
            return (null, clash);
        var bankCells = new HashSet<(int X, int Z)>();
        // Border ring cells whose level is given (a sloped turn's top row end), not taken from the floor they touch.
        var ringLevels = new Dictionary<(int X, int Z), int>();
        foreach (var t in slopedTurns)
            if (Sloped(t) is { } slopedError)
                return (null, slopedError);

        // A sloped turn (task 8.16): each row as far along as the band reaches in it (task 8.19,
        // decision 115), the rows lower down starting and ending later, as the band crosses them. The
        // top row also reaches as far as the floor beside it, the bottom row as far as the floor below
        // it, so no floor runs into their ends; the top row at least as far on as the row below it and
        // back beside the floor before the turn as far as that floor goes (task 8.19, decision 116).
        // The row ends get the slope's side borders, or at a step between two rows the step pieces
        // the user's maps close it with (decisions 115, 116); the line's heights from the row it is on.
        string? Sloped(SlopedTurn t)
        {
            var uphill = Side(-t.Nx, -t.Nz);
            var steps = area.Slope!.Border.Steps;
            var borders = new List<(int X, int Z)>();
            var lo = new int[t.Rows];
            var hi = new int[t.Rows];
            for (var i = 0; i < t.Rows; i++)
                (lo[i], hi[i]) = t.Need[i + 1];
            (lo[0], hi[0]) = Cover(t.Need[0] with { Lo = Math.Max(0, t.Need[0].Lo) }, (lo[0], hi[0]));
            (lo[^1], hi[^1]) = Cover(t.Need[^1], (lo[^1], hi[^1]));
            // Every row reaches at least as far back as the one below it and as far on as the one above it.
            for (var i = t.Rows - 2; i >= 0; i--)
                lo[i] = Math.Min(lo[i], lo[i + 1]);
            for (var i = 1; i < t.Rows; i++)
                hi[i] = Math.Max(hi[i], hi[i - 1]);
            // The top row is never shorter than the row below it (the user's walled top rows with floor beside
            // their end: 0 of 56; of all walled top rows 32 of 170, mostly differently shaped fields).
            hi[0] = Math.Max(hi[0], hi[1]);
            if (Enumerable.Range(0, t.Rows).Any(i => lo[i] > hi[i]))
                return "A sloped turn's band misses one of its rows.";
            // Where the turn starts, the top row runs back beside the floor before it as far as that
            // floor goes, so the floor ends where the row ends and the row's own side border closes
            // it (the user's walled maps: 162 top row ends so, 62 with the floor running on). If
            // something is in the way, it starts with the turn and a flat border closes it (decision 113).
            bool Free((int X, int Z) c) => !slopes.ContainsKey(c) && !slopeRing.ContainsKey(c) && !levels.ContainsKey(c) && !empty.Contains(c);
            bool Below((int X, int Z) c) => Free(c) || levels.TryGetValue(c, out var y) && y == t.Lower;
            var back = lo[0];
            while (levels.TryGetValue(t.Cell(back - 1, t.W0 - 1), out var beside) && beside == t.Upper
                && Free(t.Cell(back - 1, t.W0)) && Free(t.Cell(back - 1, t.W0 + 1)) && Free(t.Cell(back - 2, t.W0)) && Free(t.Cell(back - 2, t.W0 + 1))
                && (t.Rows > 2 || Below(t.Cell(back - 1, t.W0 + 2))))
                back--;
            var floorEnds = !levels.ContainsKey(t.Cell(back - 1, t.W0 - 1));
            if (floorEnds)
                lo[0] = back;
            // Where the turn starts, a slope straight row 2+ cells shorter than the straight above it gets
            // the curved inner Bottom piece (decision 117), which needs the straight below it flush
            // (decision 119: never over a slope start). That row reaches back so far when the cells are
            // free (task 9.16, decision 131: the user's maps use the curved piece there 77 times against
            // 32 for the square pieces; without this no layout has the step).
            var straight = area.Slope.Straight;
            var curves = steps is null ? null : area.Slope.Border.Curves;
            if (curves is not null)
                for (var u = 0; u + 2 < t.Rows - 1; u++)
                    if (lo[u + 1] - lo[u] >= 2 && t.Row[u].Block == straight && t.Row[u + 1].Block == straight && t.Row[u + 2].Block == straight && lo[u + 2] > lo[u + 1]
                        && Enumerable.Range(lo[u + 1], lo[u + 2] - lo[u + 1]).All(a => Free(t.Cell(a, t.W0 + u + 2))))
                        lo[u + 2] = lo[u + 1];
            // The same where the turn ends (the curved inner Top piece, the user's maps: 13 times against
            // 21 square pieces): the straight above a straight 2+ cells shorter than the straight below
            // it runs on as far, and the top row with it (it is never shorter than the row below it).
            if (curves is not null)
                for (var u = t.Rows - 2; u >= 2; u--)
                {
                    var runOn = u == 2 ? new[] { 0, 1 } : [u - 1];
                    if (hi[u + 1] - hi[u] >= 2 && t.Row[u - 1].Block == straight && t.Row[u].Block == straight && t.Row[u + 1].Block == straight && hi[u - 1] < hi[u]
                        && runOn.All(r => Enumerable.Range(hi[r] + 1, Math.Max(0, hi[u] - hi[r])).All(a => Free(t.Cell(a, t.W0 + r)))))
                        foreach (var r in runOn)
                            hi[r] = Math.Max(hi[r], hi[u]);
                }
            // Where the turn starts, the bottom row (a slope start) reaches as far back as the row above
            // it and ends in its own side border, the floor below it running as far (task 8.22). Shorter,
            // the start's side faces the upper row's bottom wall with nothing closing it (the user's
            // in-game test: the game has no piece for that corner); the user's walled maps have the
            // bottom row flush with the row above 192 times, shorter 59.
            lo[^1] = Math.Min(lo[^1], lo[^2]);
            for (var a = lo[^1]; a <= hi[^1] && t.Cell(a, t.W0 + t.Rows) is var cell && !(levels.TryGetValue(cell, out var y) && y == t.Lower); a++)
            {
                if (!Free(cell))
                    return $"The floor below a sloped turn's bottom row runs into the area at ({cell.X}, {cell.Z}).";
                levels[cell] = t.Lower;
            }
            for (var i = 0; i < t.Rows; i++)
            {
                var (block, _, _, y, surface) = t.Row[i];
                for (var a = lo[i]; a <= hi[i]; a++)
                {
                    var cell = t.Cell(a, t.W0 + i);
                    if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell))
                        return $"A sloped turn runs into another slope at ({cell.X}, {cell.Z}).";
                    if (levels.ContainsKey(cell))
                        return $"The path passes cell ({cell.X}, {cell.Z}) beside a sloped turn's rows and on them.";
                    bankCells.Add(cell);
                    PutSlope(cell, block, y, uphill, surface);
                }
            }

            // The step between row u and the row below it at one end (towards = (dx, dz)): the
            // shorter row's end cell, the longer row's open edge over (or under) the gap, and the
            // cell beside the longer row's end cell. Where the turn starts the upper rows are longer
            // (Bottom pieces), where it ends the lower ones (Top pieces).
            // The curved inner pieces (decisions 117, 131) close two steps at once, where a straight row is
            // 2+ cells shorter than the longer row and flush with the straight row on its other side: where
            // the turn starts (Bottom, the rows below u) and where it ends (Top, the rows above u + 1).
            // All three rows are straights, as in the user's maps (never a slope start or end row beside it;
            // decision 119: over a slope start it clashes with the start's rise).
            var curvedStart = Enumerable.Range(0, t.Rows).Select(u => curves is not null && u + 2 < t.Rows && lo[u + 1] - lo[u] >= 2
                && lo[u + 2] == lo[u + 1] && t.Row[u].Block == straight && t.Row[u + 1].Block == straight && t.Row[u + 2].Block == straight).ToArray();
            var curvedEnd = Enumerable.Range(0, t.Rows).Select(u => curves is not null && u >= 1 && u + 1 < t.Rows && hi[u + 1] - hi[u] >= 2
                && hi[u - 1] == hi[u] && t.Row[u - 1].Block == straight && t.Row[u].Block == straight && t.Row[u + 1].Block == straight).ToArray();
            // The curved outer pieces: a 1-cell step between two straights next to a walled step (2+ cells)
            // on the shorter row's other side; one piece in place of the diagonal pair and the wall's corner.
            var outEnd = Enumerable.Range(0, t.Rows).Select(u => curves is not null && u >= 1 && u + 1 < t.Rows && hi[u + 1] - hi[u] == 1
                && hi[u] - hi[u - 1] >= 2 && t.Row[u].Block == straight && t.Row[u + 1].Block == straight).ToArray();
            var outStart = Enumerable.Range(0, t.Rows).Select(u => curves is not null && u + 2 < t.Rows && lo[u + 1] - lo[u] == 1
                && lo[u + 2] - lo[u + 1] >= 2 && t.Row[u].Block == straight && t.Row[u + 1].Block == straight).ToArray();
            string? Step(int u, bool far)
            {
                // The flush row's end cell is the curved piece's.
                if (!far && u > 0 && curvedStart[u - 1] || far && u + 1 < t.Rows && curvedEnd[u + 1])
                    return null;

                var (dx, dz) = far ? (t.Ax, t.Az) : (-t.Ax, -t.Az);
                var sign = far ? 1 : -1;
                var (longer, shorter) = far ? (u + 1, u) : (u, u + 1);
                int End(int row) => far ? hi[row] : lo[row];
                var d = (End(longer) - End(shorter)) * sign;
                var (ux, uz) = Heading(uphill);
                var left = (uz, -ux) == (dx, dz);
                var (sb, sbl, sbr, sy, _) = t.Row[shorter];
                var (lb, _, _, ly, _) = t.Row[longer];
                // Bottom pieces: 1 below the longer row above; Top pieces: on the longer row's high side.
                var wallY = far ? ly + lb.Connectors.Single(k => k.Side == Direction.North).Cell.Y : ly - 1;
                var inner = t.Cell(End(shorter) + sign, t.W0 + shorter);
                SlopeStepKind? innerKind = steps is not null && d >= 1 && sb == straight ? d == 1 ? SlopeStepKind.DiagIn : SlopeStepKind.CornerIn : null;
                var curved = far ? curvedEnd[u] : curvedStart[u];
                if (far ? outEnd[u] : outStart[u])
                {
                    var piece = curves!.Piece(false, left, far);
                    var cells = new[] { inner, t.Cell(End(longer) + sign, t.W0 + shorter), t.Cell(End(shorter) + sign, t.W0 + (far ? u - 1 : u + 2)) };
                    var (cx, cz) = (cells.Min(c => c.X), cells.Min(c => c.Z));
                    var curve = new PrefabBlock(piece, cx, far ? sy : sy - 1, cz, uphill);
                    if (Placement.Transform(piece.Cells, cx, 0, cz, uphill) is var toWorld && !piece.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet().SetEquals(cells))
                        return $"The curved step piece '{piece.Id}' doesn't fit the step at ({inner.X}, {inner.Z}).";
                    foreach (var cell in cells)
                    {
                        if (Taken(cell) is { } taken)
                            return taken;
                        slopeRing[cell] = (curve, Math.Max(sy + sb.Cells.Max(k => k.Y) + area.Clearance, curve.Y + piece.Cells.Max(k => k.Y)));
                        borders.Add(cell);
                    }
                    return null;
                }
                if (curved)
                {
                    // The shorter row's end cell, the next cell of the longer row's wall and the flush row's
                    // end cell, at the lower row's y (the user's maps: 53 of 53 Bottom, 9 of 9 Top).
                    var piece = curves!.Piece(true, left, far);
                    var flush = far ? u - 1 : u + 2;
                    var cells = new[] { inner, t.Cell(End(shorter) + sign * 2, t.W0 + shorter), t.Cell(End(shorter) + sign, t.W0 + flush) };
                    var (cx, cz) = (cells.Min(c => c.X), cells.Min(c => c.Z));
                    var curve = new PrefabBlock(piece, cx, Math.Min(sy, t.Row[flush].Y), cz, uphill);
                    if (Placement.Transform(piece.Cells, cx, 0, cz, uphill) is var toWorld && !piece.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet().SetEquals(cells))
                        return $"The curved step piece '{piece.Id}' doesn't fit the step at ({inner.X}, {inner.Z}).";
                    foreach (var cell in cells)
                    {
                        if (Taken(cell) is { } taken)
                            return taken;
                        slopeRing[cell] = (curve, Math.Max(Math.Max(sy, t.Row[flush].Y) + sb.Cells.Max(k => k.Y) + area.Clearance, curve.Y + piece.Cells.Max(k => k.Y)));
                        borders.Add(cell);
                    }
                }
                else if (innerKind is { } kind)
                {
                    var piece = steps!.Piece(kind, left, far);
                    if (Taken(inner) is { } taken)
                        return taken;
                    slopeRing[inner] = (new PrefabBlock(piece, inner.X, sy, inner.Z, uphill), Math.Max(sy + sb.Cells.Max(k => k.Y) + area.Clearance, sy + piece.Cells.Max(k => k.Y)));
                    borders.Add(inner);
                }
                else
                {
                    if (Taken(inner) is { } taken)
                        return taken;
                    borders.Add(inner);
                    PutSideBorder(inner, sb, sbl, sbr, sy, uphill, (dx, dz));
                }
                if (d < 1)
                    return null;
                // The longer row's open edge always gets its wall, whatever the row (the user's walled maps: under a slope end row too).
                var walls = steps is not null;
                for (var k = curved ? 3 : 2; k <= d; k++)
                {
                    var cell = t.Cell(End(shorter) + sign * k, t.W0 + shorter);
                    if (Taken(cell) is { } taken)
                        return taken;
                    if (walls)
                    {
                        var wall = far ? area.Slope.Border.Top! : steps!.Bottom;
                        slopeRing[cell] = (new PrefabBlock(wall, cell.X, wallY, cell.Z, uphill), wallY + wall.Cells.Max(c => c.Y));
                        borders.Add(cell);
                    }
                    else
                        empty.Add(cell);
                }
                var outer = t.Cell(End(longer) + sign, t.W0 + shorter);
                if (far ? u + 1 < t.Rows && outEnd[u + 1] : u > 0 && outStart[u - 1])
                    return null; // the curved outer piece of the next step covers it
                if (Taken(outer) is { } outerTaken)
                    return outerTaken;
                // The outer piece closes a wall along the longer row, or pairs with a diagonal inner piece.
                if (walls || innerKind == SlopeStepKind.DiagIn)
                {
                    var piece = steps!.Piece(innerKind == SlopeStepKind.DiagIn ? SlopeStepKind.DiagOut : SlopeStepKind.CornerOut, left, far);
                    slopeRing[outer] = (new PrefabBlock(piece, outer.X, wallY, outer.Z, uphill), wallY + piece.Cells.Max(c => c.Y));
                    borders.Add(outer);
                }
                else
                    empty.Add(outer);
                return null;
            }
            string? Taken((int X, int Z) cell) => slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell) || levels.ContainsKey(cell) || empty.Contains(cell)
                ? $"A sloped turn's border runs into the area at ({cell.X}, {cell.Z})." : null;
            for (var u = 0; u + 1 < t.Rows; u++)
                if ((Step(u, false) ?? Step(u, true)) is { } stepError)
                    return stepError;
            // The bottom row's far end: no row below it.
            var bottom = t.Cell(hi[^1] + 1, t.W0 + t.Rows - 1);
            if (Taken(bottom) is { } bottomTaken)
                return bottomTaken;
            borders.Add(bottom);
            PutSideBorder(bottom, t.Row[^1].Block, t.Row[^1].BorderLeft, t.Row[^1].BorderRight, t.Row[^1].Y, uphill, (t.Ax, t.Az));
            var topEnd = t.Cell(lo[0] - 1, t.W0);
            if (floorEnds)
            {
                if (Taken(topEnd) is { } topTaken)
                    return topTaken;
                borders.Add(topEnd);
                PutSideBorder(topEnd, t.Row[0].Block, t.Row[0].BorderLeft, t.Row[0].BorderRight, t.Row[0].Y, uphill, (-t.Ax, -t.Az));
            }
            else
                // The band before runs on beside it: a flat border at the upper level (decision 113).
                ringLevels[topEnd] = t.Upper;
            foreach (var border in borders)
                foreach (var d in Enum.GetValues<Direction>())
                    if (AreaBorders.Beside(border, d) is var f && levels.ContainsKey(f))
                        return $"The floor at ({f.X}, {f.Z}) runs into a sloped turn's side border.";

            for (var i = t.From; i <= t.To; i++)
            {
                var (x, z) = (points[i].X, points[i].Z);
                // Across the rows from their top edge, for a car that starts the turn next to it (decision 121).
                var e = (x - t.Ox) * t.Nx + (z - t.Oz) * t.Nz - SlopedTurnEdgeGap;
                var row = (int)Math.Floor(e);
                var (before, after) = (points[i - 1], points[Math.Min(points.Count - 1, i + 1)]);
                var (dx, dz) = (after.X - before.X, after.Z - before.Z);
                var rate = (dx * t.Nx + dz * t.Nz) / Math.Max(1e-9, Math.Sqrt(dx * dx + dz * dz));
                surfaces[i] = row < 0 ? LineRow.Flat(t.Upper) : row >= t.Rows ? LineRow.Flat(t.Lower)
                    : t.Row[row].Surface with { T = Math.Clamp(e - row, 0, 1), Rate = rate };
            }
            return null;
        }
        foreach (var bank in banked)
            if (Bank(bank) is { } bankError)
                return (null, bankError);

        // A banked turn (decision 110): at the turn's end the band's outer edge and the rows inside
        // it become a bank — a slope start and slope straights rising outwards, as wide as the flat
        // floor next to them reaches (so no floor runs into the rows' side borders), the top wall
        // beyond; the line crosses the rows as it turns, its heights from the rows it is on.
        string? Bank((double X, double Z, int Hx, int Hz, int Ox, int Oz, int Outside, int Rows, string? Turbo, string? Gate, int Across, int Along) b)
        {
            sideways = true;
            var slope = area.Slope!;
            // Cells in the turn end's frame: along its heading (a) and outwards (u; the line's own row is 0).
            (int A, int U) Frame((int X, int Z) c) => ((int)Math.Floor((c.X + 0.5 - b.X) * b.Hx + (c.Z + 0.5 - b.Z) * b.Hz),
                (int)Math.Round((c.X + 0.5 - b.X) * b.Ox + (c.Z + 0.5 - b.Z) * b.Oz));
            (int X, int Z) Cell(int a, int u) => ((int)Math.Floor(b.X + (a + 0.5) * b.Hx + u * b.Ox), (int)Math.Floor(b.Z + (a + 0.5) * b.Hz + u * b.Oz));
            var (top, first) = (b.Outside, b.Outside - b.Rows + 1);

            // The flat floor around the turn's end in the rows and the row below them.
            var start = Cell(-1, 0);
            if (!levels.ContainsKey(start))
                return "A banked turn's end isn't on the area's floor.";
            var near = new HashSet<(int X, int Z)> { start };
            var todo = new Stack<(int X, int Z)>();
            todo.Push(start);
            while (todo.TryPop(out var c))
                foreach (var d in Enum.GetValues<Direction>())
                {
                    var n = AreaBorders.Beside(c, d);
                    if (near.Contains(n) || !levels.ContainsKey(n) || Frame(n).U < Math.Min(0, first - 1) || Frame(n).U > top)
                        continue;
                    near.Add(n);
                    todo.Push(n);
                }
            var under = near.Where(c => Frame(c).U >= first - 1).ToList();
            if (under.Count == 0 || under.Select(c => levels[c]).Distinct().Count() != 1)
                return "A bank's floor must lie at one level.";
            if (under.Any(c => strips.ContainsKey(c) || gates.ContainsKey(c)))
                return "A bank covers a strip or checkpoint.";
            var (aMin, aMax) = (under.Min(c => Frame(c).A), under.Max(c => Frame(c).A));
            var uphill = Side(b.Ox, b.Oz);

            // The rows: a slope start, then slope straights, as wide as the floor reaches; their side borders; the top wall.
            var rowSurface = new LineRow[b.Rows];
            var current = levels[under[0]];
            var y = 0;
            var borders = new List<(int X, int Z)>();
            for (var i = 0; i < b.Rows; i++)
            {
                var (block, bl, br) = i == 0 ? (slope.Start, slope.Border.StartLeft, slope.Border.StartRight) : (slope.Straight, slope.Border.StraightLeft, slope.Border.StraightRight);
                (y, rowSurface[i]) = RowAcross(block, current, false);
                for (var a = aMin; a <= aMax; a++)
                {
                    var cell = Cell(a, first + i);
                    if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell))
                        return $"A bank runs into another slope at ({cell.X}, {cell.Z}).";
                    levels.Remove(cell);
                    bankCells.Add(cell);
                    PutSlope(cell, block, y, uphill, rowSurface[i]);
                }
                borders.Add(Cell(aMin - 1, first + i));
                borders.Add(Cell(aMax + 1, first + i));
                PutSideBorder(borders[^2], block, bl, br, y, uphill, (-b.Hx, -b.Hz));
                PutSideBorder(borders[^1], block, bl, br, y, uphill, (b.Hx, b.Hz));
                current = rowSurface[i].Level1;
            }
            var wall = slope.Border.Top!;
            var wallY = y + slope.Straight.Connectors.Single(k => k.Side == Direction.North).Cell.Y;
            for (var a = aMin; a <= aMax; a++)
            {
                var cell = Cell(a, top + 1);
                if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell))
                    return $"A bank's top wall runs into another slope at ({cell.X}, {cell.Z}).";
                slopeRing[cell] = (new PrefabBlock(wall, cell.X, wallY, cell.Z, uphill), wallY + wall.Cells.Max(k => k.Y));
            }
            // The wall's two ends: closed by the corner pieces (task 8.17, decision 114), else left empty.
            foreach (var (cell, towards) in new[] { (Cell(aMin - 1, top + 1), (-b.Hx, -b.Hz)), (Cell(aMax + 1, top + 1), (b.Hx, b.Hz)) })
            {
                var corner = (b.Oz, -b.Ox) == towards ? slope.Border.TopLeft : slope.Border.TopRight;
                if (corner is null)
                    empty.Add(cell);
                else if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell))
                    return $"A bank's top wall corner runs into another slope at ({cell.X}, {cell.Z}).";
                else
                    slopeRing[cell] = (new PrefabBlock(corner, cell.X, wallY, cell.Z, uphill), wallY + corner.Cells.Max(k => k.Y));
            }
            foreach (var border in borders)
                foreach (var d in Enum.GetValues<Direction>())
                    if (AreaBorders.Beside(border, d) is var f && levels.ContainsKey(f))
                        return $"The floor at ({f.X}, {f.Z}) runs into a bank's side border.";

            // The road under the line where it crosses the rows: across the row it is on, as fast as it moves outwards.
            for (var i = 1; i + 1 < points.Count; i++)
            {
                var (a, u) = Frame(((int)Math.Floor(points[i].X), (int)Math.Floor(points[i].Z)));
                if (u < first || u > top || a < aMin || a > aMax)
                    continue;
                var outwards = (points[i].X - b.X) * b.Ox + (points[i].Z - b.Z) * b.Oz;
                var (dx, dz) = (points[i + 1].X - points[i - 1].X, points[i + 1].Z - points[i - 1].Z);
                var rate = (dx * b.Ox + dz * b.Oz) / Math.Max(1e-9, Math.Sqrt(dx * dx + dz * dz));
                surfaces[i] = rowSurface[u - first] with { T = Math.Clamp(outwards - (u - 0.5), 0, 1), Rate = rate };
            }
            if (b.Turbo is null && b.Gate is null)
                return null;
            // Several cells (task 8.24, decision 123): along the line's row, centred on the turn's
            // end (the odd one after it), and rows across the
            // bank spread evenly around the line's row, the odd one on the side with more straights.
            var (up, down) = Spread(b.Across - 1, top, -first - 1);
            var cells = new List<((int X, int Z) Cell, bool InRow)>();
            for (var u = -down; u <= up; u++)
                for (var a = -(b.Along - 1) / 2; a <= b.Along / 2; a++)
                    cells.Add((Cell(a, u), u == 0));
            return OnBank(b.Turbo ?? b.Gate!, b.Gate is not null, Cell(0, 0), cells, -first, uphill, Side(b.Hx, b.Hz));
        }

        // A banked turbo or checkpoint (task 8.15, decision 111): it replaces the slope straight
        // the line runs along just after the turn's end (the line's own row, driven along the
        // bank), turned so that its ends match the bank straight's there (the same tilt) and the
        // line enters it through an end it may be entered by, the intended one for a checkpoint.
        // A turbo may cover more cells (decision 123): each a slope straight of the bank; those in
        // the line's row must lie on the line; every cell the line enters starts the turbo again.
        string? OnBank(string id, bool isGate, (int X, int Z) lineCell, IReadOnlyList<((int X, int Z) Cell, bool InRow)> cells, int row, Direction uphill, Direction heading)
        {
            var bank = area.Slope!.Bank!;
            if (!slopes.TryGetValue(lineCell, out var straight) || straight.Block != area.Slope.Straight || row < 1)
                return "A bank's turbo or checkpoint goes on a slope straight row the line runs along at the turn's end; that row is a slope start or not on the bank (more rows reach further in).";
            var block = (isGate ? bank.Checkpoints : bank.Turbos).First(k => k.Id == id);
            if (BankDirection(bank, block, uphill, heading) is not { } d)
            {
                var other = (isGate ? bank.Checkpoints : bank.Turbos).FirstOrDefault(k => BankDirection(bank, k, uphill, heading) is not null);
                return $"'{id}' tilts the wrong way for this bank{(other is null ? "" : $"; use '{other.Id}'")}.";
            }
            List<int> Through((int X, int Z) cell) => [.. Enumerable.Range(0, points.Count).Where(i => ((int)Math.Floor(points[i].X), (int)Math.Floor(points[i].Z)) == cell)];
            var placed = new List<(int Point, (int X, int Z) Cell, PrefabBlock Block)>();
            foreach (var (cell, inRow) in cells)
            {
                if (!slopes.TryGetValue(cell, out var under) || under.Block != area.Slope.Straight)
                    return $"A banked turbo's cell ({cell.X}, {cell.Z}) is not a slope straight of the bank; use fewer cells along or across.";
                var through = Through(cell);
                if (inRow && through.Count == 0)
                    return $"The line leaves the bank's row before the banked turbo's cell ({cell.X}, {cell.Z}); use fewer cells along.";
                placed.Add((through.Count > 0 ? through[0] : -1, cell, new PrefabBlock(block, cell.X, under.Y, cell.Z, d)));
            }
            foreach (var (point, cell, placedBlock) in placed)
            {
                slopes[cell] = placedBlock;
                if (point < 0)
                    continue;
                if (isGate)
                    gatePoints.Add((point, Through(cell)[^1], id));
                else
                    effects.Add((point, id));
            }
            return null;
        }

        foreach (var w in walled)
            if ((w.UTurn ? UWall(w) : Wall(w)) is { } wallError)
                return (null, wallError);
        foreach (var t in turnarounds)
            if (Turn(t) is { } turnError)
                return (null, turnError);
        // A straight's row of quarter pipes (task 10.6, decision 155): the area's pipes facing the band's edge cells, as in the
        // user's maps (free rows beside the floor, mostly bare, some with a wall on them), standing in the border's place.
        foreach (var (rowCells, rowLevel, rowWall) in pipeRows)
            foreach (var (cell, floor) in rowCells)
                if (Pipe(rowLevel, cell, floor, rowWall, owner: "A straight's") is { } pipeError)
                    return (null, pipeError);
        foreach (var pipeLoop in pipeLoops)
            if (Loop(pipeLoop) is { } loopError)
                return (null, loopError);
        foreach (var gapLoop in gapLoops)
            if (Gap(gapLoop) is { } gapError)
                return (null, gapError);

        // A gap loop (task 10.7b, decision 157), as the user's maps build it: the entry floor, then the front column: the area's
        // pipe facing back at it with walls stacked on it up to the gap, the gap road (a dead end facing back) in the gap's
        // lowest level, a level of air over it, then walls up to the loop end on top. One cell back, over the entry floor, the
        // exit pipe stands on another gap road (both facing on), its loop end level with the front one; the floor past the front
        // column lies a level below the gap road (the road stands a level above the platform floor), climb levels up.
        // Driven down (task 10.7c, decision 158) the user's maps build it differently from a platform floor (no roads): the
        // stunt gap ramp on the upper floor right before the front column (the car takes off over the wall's top); the front
        // column: the area's pipe at the lower floor's level facing on, walls up to the upper floor's level, two levels of air,
        // walls up to the loop end; one cell on, over the lower floor, the area's pipe standing at the upper floor's level
        // facing back, with its loop end, level with the front one. The lower floor goes on from under it.
        string? Gap(GapLoop g)
        {
            var stunt = area.Stunt!;
            var parts = stunt.Gap!;
            var down = g.LevelAfter < g.Level;
            var (low, high) = down ? (g.LevelAfter, g.Level) : (g.Level, g.LevelAfter);
            if (slopes.ContainsKey(g.LowFloor) || slopeRing.ContainsKey(g.LowFloor) || empty.Contains(g.LowFloor) || stuntColumns.ContainsKey(g.LowFloor))
                return $"A gap loop's lower floor runs into the area at ({g.LowFloor.X}, {g.LowFloor.Z}).";
            if (levels.TryGetValue(g.LowFloor, out var at) && at != low)
                return $"A gap loop's lower floor at ({g.LowFloor.X}, {g.LowFloor.Z}) lies at level {low}, but the path passes it at {at}.";
            levels[g.LowFloor] = low;
            if (!levels.TryGetValue(g.Landing, out var landing) || landing != g.LevelAfter)
                return $"A gap loop needs the floor right past it at ({g.Landing.X}, {g.Landing.Z}) at level {g.LevelAfter} (a straight step after it).";
            if (down && (!levels.TryGetValue(g.Before, out var before) || before != g.Level || strips.ContainsKey(g.Before) || gates.ContainsKey(g.Before)
                || slopes.ContainsKey(g.Before)))
                return $"A gap loop driven down needs plain floor right before its front column at ({g.Before.X}, {g.Before.Z}) at level {g.Level} (for its ramp: a straight step before it).";
            var road = high + GapRoadAbove;
            var top = down ? high + AreaStunt.Height(stunt.Pipe) : road + AreaStunt.Height(parts.Pipe);
            var topEnd = top + AreaStunt.Height(stunt.Top!) - 1;
            if (Take(low, g.FrontPipe, topEnd, owner: "A gap loop's") is { } taken)
                return taken;
            var toLow = Side(g.LowFloor.X - g.FrontPipe.X, g.LowFloor.Z - g.FrontPipe.Z);
            var toFront = Side(g.FrontPipe.X - g.LowFloor.X, g.FrontPipe.Z - g.LowFloor.Z);
            void Stack(IEnumerable<CatalogBlock> stack, (int X, int Z) cell, int y, Direction facing)
            {
                foreach (var part in stack)
                {
                    stuntBlocks.Add(new PrefabBlock(part, cell.X, y, cell.Z, facing));
                    y += AreaStunt.Height(part);
                }
            }
            IEnumerable<CatalogBlock> Walls(int height) => height > 0 ? AreaStunt.Stack(stunt.Walls, height)! : [];
            stuntBlocks.Add(new PrefabBlock(stunt.Pipe, g.FrontPipe.X, low, g.FrontPipe.Z, toLow));
            if (down)
            {
                Stack(Walls(high + 1 - low - stunt.WallLevel), g.FrontPipe, low + stunt.WallLevel, toLow);
                Stack(Walls(GapDownWallAbove(stunt)), g.FrontPipe, high + 1 + GapDownHole, toLow);
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, g.FrontPipe.X, top, g.FrontPipe.Z, toLow));
                stuntBlocks.Add(new PrefabBlock(stunt.Pipe, g.LowFloor.X, high, g.LowFloor.Z, toFront));
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, g.LowFloor.X, top, g.LowFloor.Z, toFront));
                airColumns.Add((g.LowFloor, high, topEnd));
                // The ramp is entered on its North side: turned so that side faces back along the path.
                strips[g.Before] = (parts.Ramp!, Side(g.Before.X - g.FrontPipe.X, g.Before.Z - g.FrontPipe.Z));
            }
            else
            {
                Stack(Walls(road - low - stunt.WallLevel), g.FrontPipe, low + stunt.WallLevel, toLow);
                stuntBlocks.Add(new PrefabBlock(parts.Road, g.FrontPipe.X, road, g.FrontPipe.Z, toLow));
                Stack(Walls(GapWallAbove(stunt)), g.FrontPipe, road + 1 + GapHole, toLow);
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, g.FrontPipe.X, top, g.FrontPipe.Z, toLow));
                stuntBlocks.Add(new PrefabBlock(parts.Road, g.LowFloor.X, road, g.LowFloor.Z, toFront));
                stuntBlocks.Add(new PrefabBlock(parts.Pipe, g.LowFloor.X, road, g.LowFloor.Z, toFront));
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, g.LowFloor.X, top, g.LowFloor.Z, toFront));
                airColumns.Add((g.LowFloor, road, topEnd));
            }
            // The border beside the front pipe runs on at the lower floor's level (it also touches the upper floor's corner).
            var (ax, az) = (g.FrontPipe.Z - g.LowFloor.Z, g.LowFloor.X - g.FrontPipe.X);
            foreach (var sign in new[] { 1, -1 })
                ringLevels[(g.FrontPipe.X + sign * ax, g.FrontPipe.Z + sign * az)] = low;
            wallPoints.Add((g.From, g.To, GapPhysicsBlock(stunt, down)));
            return null;
        }

        // A lane-swap pipe loop (task 10.7a, decision 156), as the user's maps build it (255 of 256): the entry lane's floor,
        // then the entry pipe with the loop end stacked on it (facing back down the lane); one cell back, in the next lane,
        // the exit pipe facing on, with its loop end, the exit lane's floor past it; and a lone loop end over each lane's floor
        // beside the other lane's pipe, facing as that pipe, so the four loop ends make one roof 2 × 2 cells at one height. A
        // climb is a wall stacked under the entry pipe's loop end (up: the exit pipe stands that much higher) or under the exit
        // pipe's (down), the roof level (the user's maps: same level 67, up 1 / 2 / 4 22 / 67 / 31, down 2 24).
        string? Loop(PipeLoop l)
        {
            var stunt = area.Stunt!;
            foreach (var (cell, y) in new[] { (l.EntryFloor, l.Level), (l.ExitFloor, l.LevelAfter) })
            {
                if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell) || empty.Contains(cell) || stuntColumns.ContainsKey(cell))
                    return $"A lane-swap loop's lane runs into the area at ({cell.X}, {cell.Z}).";
                if (levels.TryGetValue(cell, out var at) && at != y)
                    return $"A lane-swap loop's lane at ({cell.X}, {cell.Z}) lies at level {y}, but the path passes it at {at}.";
                levels[cell] = y;
            }
            var (up, down) = (Math.Max(0, l.LevelAfter - l.Level), Math.Max(0, l.Level - l.LevelAfter));
            // The entry column (the one the car drives at) shows an arrow to the side it swaps to (task 10.7f, decision 164).
            var arrow = l.Toward == AreaSide.Left ? "left" : "right";
            if (Pipe(l.Level, l.EntryPipe, l.EntryFloor, up, owner: "A lane-swap loop's", top: true, sign: arrow) is { } entryError)
                return entryError;
            if (Pipe(l.LevelAfter, l.ExitPipe, l.ExitFloor, down, owner: "A lane-swap loop's", top: true) is { } exitError)
                return exitError;
            var roof = l.Level + up + stunt.WallLevel;
            foreach (var (cell, y, pipe, floor) in new[] { (l.EntryFloor, l.Level, l.ExitPipe, l.ExitFloor), (l.ExitFloor, l.LevelAfter, l.EntryPipe, l.EntryFloor) })
            {
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, cell.X, roof, cell.Z, Side(floor.X - pipe.X, floor.Z - pipe.Z)));
                airColumns.Add((cell, y + area.Clearance + 1, roof + AreaStunt.Height(stunt.Top!) - 1));
            }
            wallPoints.Add((l.From, l.To, LoopPhysicsBlock(stunt.Top!.Id, l.LevelAfter - l.Level)));
            return null;
        }

        // A turnaround (task 10.10, decisions 169 and 170), as the user's maps build it (37 driven in 29 maps): a row of the area's
        // quarter pipes facing a lane with the loop end stacked right on each (the far one bare, as in about half the maps); past
        // the lanes' end the catch, the same columns facing back; in the corner between the row and the catch a lone loop end at
        // the loop ends' height, facing as the catch (20 maps; 12 as the row). A 2-wide catch (13 of the 37) stands across both
        // lanes, its row beside the lane in (the car comes back further out); a 1-wide one (17) across the lane back only, its
        // row beside that lane (the car comes in from further out and back beside the row). Frame: a along the heading going in
        // (row 0 = the catch's), c towards the lane back (the lane in's column 0, the lane back's 1).
        // The checkpoint (decision 170): a 1-wide catch's at its foot in the lane back (the user's maps: at the foot or 1–2 cells
        // back, 14 of 17); a 2-wide catch's TurnaroundGate cells back in the lane back, the area's sign twice back to back on the
        // lane in beside it and one cell nearer the catch (facing away from each other), so the lane in is shut there.
        string? Turn(Turnaround t)
        {
            var stunt = area.Stunt!;
            (int X, int Z) Cell(int a, int c) => ((int)Math.Floor(t.X + (a + 0.5) * t.Hx + c * t.Ox), (int)Math.Floor(t.Z + (a + 0.5) * t.Hz + c * t.Oz));
            var rowLane = t.Catch == 2 ? 0 : 1;
            for (var a = -t.Row; a <= -1; a++)
                if (Pipe(t.Level, Cell(a, t.RowColumn), Cell(a, rowLane), 0, owner: "A turnaround's", top: a > -t.Row) is { } rowError)
                    return rowError;
            for (var c = 2 - t.Catch; c <= 1; c++)
                if (Pipe(t.Level, Cell(0, c), Cell(-1, c), 0, owner: "A turnaround's", top: true) is { } catchError)
                    return catchError;
            var corner = Cell(0, t.RowColumn);
            var roof = t.Level + stunt.WallLevel;
            if (Take(t.Level, corner, roof + AreaStunt.Height(stunt.Top!) - 1, owner: "A turnaround's") is { } taken)
                return taken;
            var (back, on) = (Side(-t.Hx, -t.Hz), Side(t.Hx, t.Hz));
            stuntBlocks.Add(new PrefabBlock(stunt.Top!, corner.X, roof, corner.Z, back));
            // Where the lane back ends before the lane in, the cells beside the lane in on its side stay open (no border; decision
            // 172): the track goes on from there beside the lane in, else it would have to turn on its first cell.
            var end = -1;
            while (levels.ContainsKey(Cell(end - 1, 1)))
                end--;
            for (var a = end - 1; levels.ContainsKey(Cell(a, 0)); a--)
                if (!levels.ContainsKey(Cell(a, 1)) && !stuntColumns.ContainsKey(Cell(a, 1)))
                    empty.Add(Cell(a, 1));
            if (t.Gate is not { } gateId)
                return null;
            var gateA = t.Catch == 2 ? -TurnaroundGate : -1;
            var gate = Cell(gateA, 1);
            if (!levels.TryGetValue(gate, out var gateLevel) || gateLevel != t.Level || strips.ContainsKey(gate) || gates.ContainsKey(gate))
                return $"A turnaround's checkpoint at ({gate.X}, {gate.Z}) needs plain floor in the lane back.";
            gates[gate] = (area.Checkpoints.First(b => b.Id == gateId), back);
            var through = Enumerable.Range(t.To, points.Count - t.To).Where(i => ((int)Math.Floor(points[i].X), (int)Math.Floor(points[i].Z)) == gate).ToList();
            gatePoints.Add((through[0], through[^1], gateId));
            if (t.Catch == 1)
                return null;
            // Both signs point the way the row stands from the lane in (the user, session 58): the car going in sees the arrow
            // towards the row, the car coming back towards the checkpoint (on the same side for it).
            var arrow = (t.Ox, t.Oz) == (t.Hz, -t.Hx) ? "right" : "left";
            if (stunt.Signs.Where(b => b.Skins.ContainsKey(arrow)).MinBy(AreaStunt.Height) is not { } sign)
                return $"Area '{area.Id}' has no sign (stunt signs) with a '{arrow}' skin to shut a turnaround's lane in beside its checkpoint.";
            foreach (var (a, facing) in new[] { (gateA, back), (gateA + 1, on) })
            {
                var cell = Cell(a, 0);
                if (!levels.TryGetValue(cell, out var y) || y != t.Level || strips.ContainsKey(cell) || gates.ContainsKey(cell))
                    return $"A turnaround's sign at ({cell.X}, {cell.Z}) needs plain floor in the lane in.";
                stuntBlocks.Add(new PrefabBlock(sign, cell.X, y + 1, cell.Z, facing, sign.Skins[arrow]));
                if (y + AreaStunt.Height(sign) > y + area.Clearance)
                    airColumns.Add((cell, y + area.Clearance + 1, y + AreaStunt.Height(sign)));
            }
            return null;
        }

        // A walled turn's (or a straight's row of pipes') column: nothing else in it, held from its floor level to its top.
        string? Take(int y, (int X, int Z) cell, int top, string owner = "A walled turn's")
        {
            if (levels.ContainsKey(cell) || slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell) || empty.Contains(cell) || stuntColumns.ContainsKey(cell))
                return $"{owner} quarter pipes or wall run into the area at ({cell.X}, {cell.Z}).";
            stuntColumns[cell] = (y, top);
            return null;
        }
        // A quarter pipe with its wall (height levels) stacked on top, facing the floor cell beside it (which must be the floor at the
        // turn's level), or facing an empty cell (air) where a lane stops short of a corner.
        // A loop's pipe (top) carries the loop end on its wall. A sign (a skin name): the wall's lowest piece is the area's stunt
        // sign showing it, where the wall is tall enough (task 10.7f, decision 164: real maps' sign stands at the foot).
        string? Pipe(int y, (int X, int Z) cell, (int X, int Z) floor, int height, bool air = false, string owner = "A walled turn's", bool top = false,
            string? sign = null)
        {
            var stunt = area.Stunt!;
            if (air ? !empty.Contains(floor) : !levels.TryGetValue(floor, out var at) || at != y)
                return owner == "A walled turn's"
                    ? $"A walled turn's quarter pipe at ({cell.X}, {cell.Z}) has no floor at its level beside it (the straight before or after is too short or not flat)."
                    : $"{owner} quarter pipe at ({cell.X}, {cell.Z}) has no floor at its level beside it.";
            if (Take(y, cell, y + stunt.WallLevel + height + (top ? AreaStunt.Height(stunt.Top!) : 0) - 1, owner) is { } taken)
                return taken;
            var facing = Side(floor.X - cell.X, floor.Z - cell.Z);
            stuntBlocks.Add(new PrefabBlock(stunt.Pipe, cell.X, y, cell.Z, facing));
            var wallY = y + stunt.WallLevel;
            foreach (var (wall, skin) in AreaStunt.SignedStack(stunt, height, sign))
            {
                stuntBlocks.Add(new PrefabBlock(wall, cell.X, wallY, cell.Z, facing, skin));
                wallY += AreaStunt.Height(wall);
            }
            if (top)
                stuntBlocks.Add(new PrefabBlock(stunt.Top!, cell.X, wallY, cell.Z, facing));
            return null;
        }
        // The corner wall stacked to the turn's height on the pipes' height over its cells (an L round a square of its radius).
        string? Corner(WalledTurn w, (int X, int Z)[] cornerCells)
        {
            var stunt = area.Stunt!;
            var (cx, cz) = (cornerCells.Min(c => c.X), cornerCells.Min(c => c.Z));
            foreach (var cell in cornerCells)
            {
                if (Take(w.Level, cell, w.Level + stunt.WallLevel + w.Wall - 1) is { } taken)
                    return taken;
                cornerColumns.Add(cell);
            }
            var cornerY = w.Level + stunt.WallLevel;
            foreach (var corner in AreaStunt.Stack(stunt.CornersOf(w.Radius), w.Wall)!)
            {
                var fits = Enum.GetValues<Direction>().Where(d => Placement.Transform(corner.Cells, cx, 0, cz, d) is var toWorld
                    && corner.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet().SetEquals(cornerCells)).ToList();
                if (fits.Count != 1)
                    return $"The corner wall '{corner.Id}' doesn't fit the walled turn's corner at ({cx}, {cz}).";
                stuntBlocks.Add(new PrefabBlock(corner, cx, cornerY, cz, fits[0]));
                cornerY += AreaStunt.Height(corner);
            }
            return null;
        }
        // A free row of pipes steps down one level per pipe to a bare pipe at its far end (task 10.5d), so it needs wall + 1 pipes.
        string? RowLength(WalledTurn w, int pipes, bool joined, string name) => joined || pipes >= w.Wall + 1 ? null
            : $"A walled turn's row of quarter pipes {name} the corner steps down to a bare pipe, so it needs {w.Wall + 1} pipes for a wall {w.Wall} high, not {pipes} (a longer {(name == "before" ? "runIn" : "runOut")}).";

        // A smooth 180° wallride (task 10.5d; the user: "a smooth 180° wallride, with no walls connecting the
        // 90° walls"; 70 of the 104 real pairs of corner walls forming a U touch). Frame: a along the heading
        // it starts with (row 0 = the first row past the lanes), c towards the side it turns to (the line's
        // column is 0). The two lanes run side by side, the entry lane's outside lined with quarter pipes from
        // runIn cells back, the exit lane's from runOut cells back, both stepping down away from the U; past
        // the lanes' end two corner walls side by side close it (rows 0–2), the 2 × 4 cells inside them empty:
        // no floor, no border (as the lanes stop early at a corner, decision 145, provisional).
        string? UWall(WalledTurn w)
        {
            (int X, int Z) Cell(int a, int c) => ((int)Math.Floor(w.X + (a + 0.5) * w.Hx + c * w.Ox), (int)Math.Floor(w.Z + (a + 0.5) * w.Hz + c * w.Oz));
            var width = w.Out + w.In + 1;
            var (inner, outer) = (-w.Out, -w.Out + 2 * width - 1);
            for (var a = 0; a < w.Radius - 1; a++)
                for (var c = inner; c <= outer; c++)
                {
                    var cell = Cell(a, c);
                    if (levels.ContainsKey(cell) || slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell))
                        return $"A U-turn's inside must stay empty, but the area lies at ({cell.X}, {cell.Z}).";
                    empty.Add(cell);
                }
            if ((RowLength(w, w.RunIn, false, "before") ?? RowLength(w, w.RunOut, false, "after")) is { } short_)
                return short_;
            // The lanes are split by two border walls back to back for as long as they run side by side (task 10.5d;
            // the user: no floor may join the entry and the exit; their maps: floor, border, border, floor between the
            // pipes, the commonest of 17 smooth 180°s, decision 148). So each lane's floor is the cell beside its pipes, which the line must
            // run on: the band's extra cell lies on the turn's side.
            // A radius-2 one (task 10.5g) has no room for them: its two 1-cell lanes touch, as in the user's maps (CCP#21; the
            // user: rare, and riding the walls round is much faster than turning on the floor anyway).
            if (w.Radius == 2)
                return UPipes(w, inner, outer);
            if (w.In != 1)
                return $"A U-turn's band has its second cell on the side it turns to (the lanes' inner cells become the border walls between them), not on the other.";
            // Where one lane ends, the other's inner cell one row on is a border too, so no border touches both floors.
            for (var a = -1; ; a--)
            {
                var (entryInner, exitInner) = (Cell(a, w.In), Cell(a, w.In + 1));
                var (both, longer) = (levels.ContainsKey(entryInner) && levels.ContainsKey(exitInner), levels.ContainsKey(entryInner) ? entryInner : exitInner);
                foreach (var cell in both ? [entryInner, exitInner] : levels.ContainsKey(longer) ? new[] { longer } : [])
                {
                    if (strips.ContainsKey(cell) || gates.ContainsKey(cell))
                        return $"A U-turn's lanes are split by border walls, but a turbo or checkpoint lies between them at ({cell.X}, {cell.Z}).";
                    levels.Remove(cell);
                }
                if (!both)
                    break;
            }
            return UPipes(w, inner, outer);
        }
        // A smooth 180°'s two rows of pipes beside its lanes and its two corner walls side by side past their end.
        string? UPipes(WalledTurn w, int inner, int outer)
        {
            (int X, int Z) Cell(int a, int c) => ((int)Math.Floor(w.X + (a + 0.5) * w.Hx + c * w.Ox), (int)Math.Floor(w.Z + (a + 0.5) * w.Hz + c * w.Oz));
            for (var a = -w.RunIn; a <= -1; a++)
                if (Pipe(w.Level, Cell(a, inner - 1), Cell(a, inner), Math.Min(w.Wall, a + w.RunIn)) is { } error)
                    return error;
            for (var a = -w.RunOut; a <= -1; a++)
                if (Pipe(w.Level, Cell(a, outer + 1), Cell(a, outer), Math.Min(w.Wall, a + w.RunOut)) is { } error)
                    return error;
            var last = w.Radius - 1;
            if (Corner(w, [.. Enumerable.Range(0, w.Radius).Select(a => Cell(a, inner - 1)), .. Enumerable.Range(1, w.Radius - 1).Select(c => Cell(last, inner - 1 + c))]) is { } first)
                return first;
            if (Corner(w, [.. Enumerable.Range(0, w.Radius).Select(a => Cell(a, outer + 1)), .. Enumerable.Range(1, w.Radius - 1).Select(c => Cell(last, outer + 1 - c))]) is { } second)
                return second;
            return null;
        }


        // A walled turn (task 10.5, decisions 142 and 144), as the user's maps build it: the ring
        // along the outer sides of the turn's square holds the area's quarter pipes (facing the floor,
        // at its level) with the wall stacked on them, on from runIn cells beside the straight before
        // to runOut cells beside the one after; at the corner the curved wall, stacked as high, stands
        // on the pipes' height over the last (radius − 1) ring cells of each side and the diagonal cell between
        // them, with nothing below it (342 corners measured; radius 2 alike, task 10.5f). The floor is a lane along each row of
        // pipes, as wide as the band: the straight before runs on to the corner, the straight after
        // starts back from it, and where the two lanes cross (a square as wide as the band) the
        // diagonal from the turn's inside to the corner is left empty, so the lanes only touch at
        // cell corners; the turn's inside is empty too. So the car can't turn on the floor: it rides
        // the wall (the user's in-game test; in the 82 corners with pipes on both sides the floor
        // runs 1-2 cells wide beside the pipes and the corner's inside and its diagonal are mostly empty).
        // Frame: a along the heading the turn starts with (row 0 = its first row), b outwards (the
        // line's column is 0).
        string? Wall(WalledTurn w)
        {
            var stunt = area.Stunt!;
            (int X, int Z) Cell(int a, int b) => ((int)Math.Floor(w.X + (a + 0.5) * w.Hx + b * w.Ox), (int)Math.Floor(w.Z + (a + 0.5) * w.Hz + b * w.Oz));
            var side = w.Size + w.Out;
            var y = w.Level;
            // u, v: across the crossing square, from the turn's inside (u along a, v along b).
            var (u0, v0) = (w.Size - 1 - w.In, -w.In);
            // The lanes (user, session 43, decision 145): lane A beside side A's pipes ends at its last pipe,
            // lane B beside side B's pipes starts after the corner; the rest of the square (the lanes'
            // crossing and the cells beside the corner wall) is empty: no floor and no border, the floor
            // runs into the air, so the car can only get across on the wall. Provisional: the user shapes the
            // corner floor step by step (decision 145); don't treat it as final.
            for (var a = 0; a < side; a++)
                for (var b = -(w.Size - 1); b <= w.Out; b++)
                {
                    var (u, v) = (a - u0, b - v0);
                    // The turn's inside stays open, but for the cell between the lanes' ends (below).
                    if (u < 0 && v < 0 && (u, v) != (-1, -1))
                        continue;
                    var cell = Cell(a, b);
                    if (slopes.ContainsKey(cell) || slopeRing.ContainsKey(cell) || empty.Contains(cell))
                        return $"A walled turn's floor runs into a slope or border at ({cell.X}, {cell.Z}).";
                    // Each lane stops a cell short of the other's (task 10.5d; the user: "there shouldn't be any
                    // platform area connecting the exit and entry platforms"), and the cell between their ends stays
                    // empty: so neither the floors nor a border piece (which the car rides up, decision 95) join them.
                    // (The same lanes round a radius-2 corner, task 10.5f: one cell longer they would touch at a cell corner.)
                    var lane = (v >= 0 && a <= side - 4) || (u >= 0 && b <= w.Out - 3);
                    if (!lane)
                    {
                        if (levels.ContainsKey(cell))
                            return $"A walled turn's corner must stay empty, but the path's floor lies at ({cell.X}, {cell.Z}).";
                        empty.Add(cell);
                        continue;
                    }
                    if (levels.TryGetValue(cell, out var at) && at != y)
                        return $"A walled turn's floor must lie at one level; ({cell.X}, {cell.Z}) is at {at}, not {y}.";
                    levels[cell] = y;
                }
            // Side A beside the straight before and the turn's first rows; side B beside the turn's last rows and the straight after.
            // Each row steps down one level per pipe away from the corner to a bare pipe at its far end (task 10.5d;
            // the user's maps: `4 4 4 4 3 2 1 0`): the pipe j cells from the far end carries min(wall, j). So a row
            // needs wall + 1 pipes, for the pipe beside the corner to be as high as the corner. A row shared with
            // another walled turn (a U-turn's middle wall) stays full height.
            var (firstA, lastB) = (-w.RunIn, -(w.Size - 1) - w.RunOut);
            var (lastA, firstB) = (side - w.Radius, w.Out + 1 - w.Radius);
            if ((RowLength(w, lastA + 1 - firstA, w.JoinedIn, "before") ?? RowLength(w, firstB + 1 - lastB, w.JoinedOut, "after")) is { } rowError)
                return rowError;
            int Taper(int j, bool joined) => joined ? w.Wall : Math.Min(w.Wall, j);
            // The pipes next to the corner face the empty cells where their lane stopped short (one, two at radius 2).
            for (var a = firstA; a <= lastA; a++)
                if (Pipe(w.Level, Cell(a, w.Out + 1), Cell(a, w.Out), Taper(a - firstA, w.JoinedIn), a > side - 4) is { } error)
                    return error;
            for (var b = firstB; b >= lastB; b--)
                if (Pipe(w.Level, Cell(side, b), Cell(side - 1, b), Taper(b - lastB, w.JoinedOut), b > w.Out - 3) is { } error)
                    return error;
            var cornerCells = Enumerable.Range(lastA + 1, w.Radius).Select(a => Cell(a, w.Out + 1))
                .Concat(Enumerable.Range(firstB + 1, w.Radius - 1).Select(b => Cell(side, b))).ToArray();
            if (Corner(w, cornerCells) is { } cornerError)
                return cornerError;
            return null;
        }

        var exitCell = ((int)Math.Floor(px - 0.5 * hx), (int)Math.Floor(pz - 0.5 * hz));
        var exitSide = Side(hx, hz);
        if (bankCells.Contains((0, 0)) || bankCells.Contains(exitCell))
            return (null, "The area's entry and exit must not lie on a bank or a sloped turn's rows.");
        bool IsFloor((int X, int Z) c) => levels.ContainsKey(c) || slopes.ContainsKey(c);
        if (IsFloor((0, -1)) || IsFloor(Neighbour(exitCell, hx, hz)))
            return (null, "The path runs back into the area's own entry or exit.");
        if (slopeRing.Keys.Where(IsFloor).ToList() is [var covered, ..])
            return (null, $"The path runs over the border beside its own slope at ({covered.X}, {covered.Z}).");

        // Flat floor for the border pieces: the flat cells and the slopes' flat rows.
        flatLevel.EnsureCapacity(flatLevel.Count + levels.Count);
        foreach (var (c, y) in levels)
            flatLevel[c] = y;
        // The stunt cells take no border piece (they stand in the ring themselves).
        foreach (var cell in stuntColumns.Keys)
            empty.Add(cell);
        var (ring, entryEnd, exitEnd, error) = area.Border is not null ? Ring(levels, flatLevel, slopes, slopeRing, empty, ringLevels, left, right, exitCell, level, hx, hz) : ([], [], [], null);
        if (error is not null)
            return (null, error);
        if (walled.Count > 0 && DrivenRound() is { } roundError)
            return (null, roundError);

        // A wallride can't be driven round (task 10.5d; the user: "there shouldn't be any platform area connecting
        // the exit and entry platforms", "wall pieces also offer (very slim) drivable area"): the floor before a walled
        // turn and the floor after it must not join through the area's floor, its border pieces (ridden 5–8 m up,
        // decision 95) or its quarter pipes, touching side by side or only at a corner. Two border pieces back to
        // back are two walls, not a way across (the user's smooth 180°s split their lanes so).
        string? DrivenRound()
        {
            var kinds = new Dictionary<(int X, int Z), int>(levels.Count + slopes.Count + ring.Count + slopeRing.Count + stuntColumns.Count);
            foreach (var c in stuntColumns.Keys)
                if (!cornerColumns.Contains(c))
                    kinds[c] = 2;
            foreach (var c in ring)
                kinds[(c.X, c.Z)] = 1;
            foreach (var c in slopeRing.Keys)
                kinds[c] = 1;
            foreach (var c in levels.Keys)
                kinds[c] = 0;
            foreach (var c in slopes.Keys)
                kinds[c] = 0;
            (int X, int Z)? FloorNear(int from, int by)
            {
                for (var i = from; i >= 0 && i < points.Count; i += by)
                    if (((int)Math.Floor(points[i].X), (int)Math.Floor(points[i].Z)) is var c && kinds.TryGetValue(c, out var kind) && kind == 0)
                        return c;
                return null;
            }
            // A radius-2 smooth 180°'s lanes touch (task 10.5g, the user's choice): not checked.
            foreach (var w in walled.Where(w => !(w.UTurn && w.Radius == 2)))
            {
                if (FloorNear(w.From, -1) is not { } start || FloorNear(w.To, 1) is not { } goal)
                    continue;
                var from = new Dictionary<(int X, int Z), (int X, int Z)> { [start] = start };
                var queue = new Queue<(int X, int Z)>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    if (c == goal)
                    {
                        var way = new List<(int X, int Z)>();
                        for (var k = goal; k != start; k = from[k])
                            way.Add(k);
                        way.Reverse();
                        var join = way.FirstOrDefault(k => kinds[k] != 0, way[0]);
                        return $"A walled turn can be driven round: the floor before it at ({start.X}, {start.Z}) reaches the floor after it at ({goal.X}, {goal.Z}) " +
                            $"in {way.Count} cells, through ({join.X}, {join.Z}) (only the wall may join them).";
                    }
                    for (var dx = -1; dx <= 1; dx++)
                        for (var dz = -1; dz <= 1; dz++)
                            if ((c.X + dx, c.Z + dz) is var n && n != c && !from.ContainsKey(n) && kinds.TryGetValue(n, out var kind) && !(kind == 1 && kinds[c] == 1))
                            {
                                from[n] = c;
                                queue.Enqueue(n);
                            }
                }
            }
            return null;
        }

        // The line the car drives round each walled turn (task 10.5d, decision 149): the floor's line is what the
        // band and floor are laid from; the car leaves it for the wall. Measured in 31 replay runs round radius-3
        // corner walls: the car comes over to the pipes, is on the wall (WallHug off its face) from WallOn
        // before the curved wall to WallOff after it, round the curve at its radius, and back in its lane after
        // it, each move a smooth step over WallBlend cells (no slope or curvature at its ends). Its points over the pipes
        // or the wall are the walled turn's (no grip limit, the speed kept by wallExit, the measured entry speed); the
        // whole move from the lane and back is its ride (no grip limit: the car drifts across). Where two walled turns'
        // moves overlap (a U-turn of two corners joined by a wall), the car keeps to the wall: one wallride.
        // A walled turn's exit needs room (task 10.5d step 4): the car leaves the wall heading into the turn's inside
        // (~16° in the user's run of the smooth 180°, steering neutral) and needs WallOff + WallBlend cells of straight
        // line after the curved wall to drift back into its lane, as in the replays (~9 cells). The line used to be
        // squeezed into what was left of the area; now it must have the room (a U-turn of two corners joined by a
        // wall keeps to the wall between them).
        ((double X, double Z)[] Line, string? Error) RideLine()
        {
            var ridden = new (double X, double Z)[points.Count];
            var off = new double[points.Count];
            for (var i = 0; i < points.Count; i++)
                (ridden[i], off[i]) = ((points[i].X, points[i].Z), double.MaxValue);
            foreach (var w in walled)
            {
                // Frame: h the heading going in, n0 the turn's inside; the wall face runs at lane cells out from the
                // line's lane, the curved walls' centres their radius in from the face.
                var (hx, hz) = ((double)w.Hx, (double)w.Hz);
                var (n0x, n0z) = w.UTurn ? ((double)w.Ox, (double)w.Oz) : (-w.Ox, -(double)w.Oz);
                var sign = hx * n0z - hz * n0x;
                var lane = w.Out + 1.5;
                var along = w.UTurn ? 0 : w.Size + w.Out + 1 - w.Radius;
                var (f0x, f0z) = (w.X + along * hx - lane * n0x, w.Z + along * hz - lane * n0z);
                var quarter = w.Radius * Math.PI / 2;
                var between = w.UTurn ? 2 * w.Out : 0;
                var end = w.UTurn ? 2 * quarter + between : quarter;
                // The face at s (cells along it, 0 where the curved wall starts), its heading, and the inside.
                ((double X, double Z) At, (double X, double Z) Heading, (double X, double Z) Inside) Face(double s)
                {
                    var (x, z, dx, dz) = (f0x, f0z, hx, hz);
                    if (s <= 0)
                        return ((x + s * dx, z + s * dz), (dx, dz), (-dz * sign, dx * sign));
                    var pieces = w.UTurn ? new[] { quarter, between, quarter } : [quarter];
                    for (var k = 0; k < pieces.Length; k++)
                    {
                        var length = k == pieces.Length - 1 ? s : Math.Min(pieces[k], s);
                        if (k % 2 == 0)
                        {
                            // A quarter of the curved wall: turning towards the inside about its centre.
                            var (nx, nz) = (-dz * sign, dx * sign);
                            var (cx, cz) = (x + w.Radius * nx, z + w.Radius * nz);
                            var a = Math.Min(length, quarter) / w.Radius;
                            (dx, dz, nx, nz) = (Math.Cos(a) * dx + Math.Sin(a) * nx, Math.Cos(a) * dz + Math.Sin(a) * nz,
                                Math.Cos(a) * nx - Math.Sin(a) * dx, Math.Cos(a) * nz - Math.Sin(a) * dz);
                            (x, z) = (cx - w.Radius * nx, cz - w.Radius * nz);
                            if (length > quarter)
                                (x, z) = (x + (length - quarter) * dx, z + (length - quarter) * dz);
                        }
                        else
                            (x, z) = (x + length * dx, z + length * dz);
                        s -= length;
                        if (s <= 0)
                            break;
                    }
                    return ((x, z), (dx, dz), (-dz * sign, dx * sign));
                }
                (double X, double Z) P(int i) => (points[i].X, points[i].Z);
                double Dot((double X, double Z) a, (double X, double Z) b) => a.X * b.X + a.Z * b.Z;
                double Length(int a, int b) => Math.Sqrt(Math.Pow(points[b].X - points[a].X, 2) + Math.Pow(points[b].Z - points[a].Z, 2));
                var sFrom = Dot((P(w.From).X - f0x, P(w.From).Z - f0z), (hx, hz));
                var (endAt, endHeading, endInside) = Face(end);
                var sTo = end + Dot((P(w.To).X - endAt.X, P(w.To).Z - endAt.Z), endHeading);
                // The car is back in its lane where the area ends: closer to its ends, it comes over and goes back sooner.
                var (head, tail) = (-sFrom, sTo - end);
                for (var i = w.From; i > 0 && head < WallOn + WallBlend; i--)
                    head += Length(i - 1, i);
                for (var i = w.To; i + 1 < points.Count && tail < WallOff + WallBlend; i++)
                    tail += Length(i, i + 1);
                var straight = sTo - end;
                for (var i = w.To; i + 1 < points.Count && Dot((points[i + 1].X - points[i].X, points[i + 1].Z - points[i].Z), endHeading) > (1 - 1e-6) * Length(i, i + 1); i++)
                    straight += Length(i, i + 1);
                if (!w.JoinedOut && straight < WallOff + WallBlend - 1e-6)
                    return ([], $"A walled turn needs {WallOff + WallBlend:0.#} cells of straight line after its curved wall for the car to drift back into its lane " +
                        $"(it leaves the wall heading into the turn's inside, the user's replays), not {straight:0.#} (a longer straight after it).");
                var squeezeIn = Math.Clamp(head / (WallOn + WallBlend), 1e-3, 1);
                var squeezeOut = Math.Clamp(tail / (WallOff + WallBlend), 1e-3, 1);
                double Off(double s)
                {
                    static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * t * (t * (6 * t - 15) + 10);
                    var g = s < -WallOn * squeezeIn ? Smooth((-WallOn * squeezeIn - s) / (WallBlend * squeezeIn))
                        : s > end + WallOff * squeezeOut ? Smooth((s - end - WallOff * squeezeOut) / (WallBlend * squeezeOut)) : 0;
                    return WallHug + (lane - WallHug) * g;
                }
                var (first, last, rideFirst, rideLast) = (int.MaxValue, -1, int.MaxValue, -1);
                void Ride(int i, double s, (double X, double Z) at)
                {
                    var o = Off(s);
                    if (o < lane - 1e-6)
                        (rideFirst, rideLast) = (Math.Min(rideFirst, i), Math.Max(rideLast, i));
                    if (o < 1)
                        (first, last) = (Math.Min(first, i), Math.Max(last, i));
                    if (o < off[i])
                        (ridden[i], off[i]) = (at, o);
                }
                for (var i = w.From; i <= w.To; i++)
                {
                    var s = sFrom + (sTo - sFrom) * (i - w.From) / Math.Max(1, w.To - w.From);
                    var (at, _, inside) = Face(s);
                    var o = Off(s);
                    Ride(i, s, (at.X + o * inside.X, at.Z + o * inside.Z));
                }
                // Before and after it, the car moves out from its lane towards the face.
                for (var (i, s) = (w.From - 1, sFrom); i >= 0 && s >= -WallOn - WallBlend; i--)
                {
                    s -= Length(i, i + 1);
                    var shift = lane - Off(s);
                    Ride(i, s, (points[i].X - shift * n0x, points[i].Z - shift * n0z));
                }
                for (var (i, s) = (w.To + 1, sTo); i < points.Count && s <= end + WallOff + WallBlend; i++)
                {
                    s += Length(i - 1, i);
                    var shift = lane - Off(s);
                    Ride(i, s, (points[i].X - shift * endInside.X, points[i].Z - shift * endInside.Z));
                }
                if (last >= first)
                    wallPoints.Add((first, last, WallPhysicsBlock(area.Stunt!, w.Radius)));
                if (rideLast >= rideFirst)
                    ridePoints.Add((Math.Max(0, rideFirst - 1), Math.Min(points.Count - 1, rideLast + 1)));
            }
            // A turnaround (task 10.10, decision 169): the car leaves the entry lane's middle TurnaroundOff cells before the lanes'
            // end, is over the row TurnaroundBlend cells later (a smooth step), rides it to the end, swings round a half ellipse
            // reaching TurnaroundReach into the catch and comes down onto the exit lane's middle (the user's replays). The
            // physics span is the measured one (TurnaroundSpan cells before the end in and out): the area's quarter pipe's
            // turnaround values; the whole move off the lane and back is its ride (no grip limit).
            foreach (var t in turnarounds)
            {
                (double A, double C) Frame(int i) => ((points[i].X - t.X) * t.Hx + (points[i].Z - t.Z) * t.Hz, (points[i].X - t.X) * t.Ox + (points[i].Z - t.Z) * t.Oz);
                (double X, double Z) At(double a, double c) => (t.X + a * t.Hx + c * t.Ox, t.Z + a * t.Hz + c * t.Oz);
                static double Smooth(double v) => v <= 0 ? 0 : v >= 1 ? 1 : v * v * v * (v * (6 * v - 15) + 10);
                // Over the row: past its middle, away from the lanes. A 1-wide catch's car comes in from the lane further out.
                var onRow = t.RowColumn + Math.Sign(t.RowColumn) * TurnaroundOnRow;
                var (leave, blend) = t.Catch == 2 ? (TurnaroundOff, TurnaroundBlend) : (TurnaroundOffFar, TurnaroundBlendFar);
                var (rideFirst, wallFirst) = (t.From, t.From);
                for (var i = t.From; i >= 0 && Frame(i).A >= -leave; i--)
                {
                    var a = Frame(i).A;
                    ridden[i] = At(a, onRow * Smooth((a + leave) / blend));
                    rideFirst = i;
                    if (a >= -TurnaroundSpan)
                        wallFirst = i;
                }
                for (var i = t.From + 1; i < t.To; i++)
                {
                    var u = Math.PI * (i - t.From) / (t.To - t.From);
                    ridden[i] = At(TurnaroundReach * Math.Sin(u), onRow + (1 - onRow) * (1 - Math.Cos(u)) / 2);
                }
                var (rideLast, wallLast) = (t.To, t.To);
                for (var i = t.To; i < points.Count && Frame(i).A >= -leave; i++)
                {
                    rideLast = i;
                    if (Frame(i).A >= -TurnaroundSpan)
                        wallLast = i;
                }
                wallPoints.Add((wallFirst, wallLast, area.Stunt!.Pipe.Id + Physics.BlockPhysics.TurnaroundSuffix));
                ridePoints.Add((Math.Max(0, rideFirst - 1), Math.Min(points.Count - 1, rideLast + 1)));
            }
            // Overlapping walled turns ride one wall.
            wallPoints.Sort((a, b) => a.From.CompareTo(b.From));
            for (var k = wallPoints.Count - 1; k > 0; k--)
                if (wallPoints[k].From <= wallPoints[k - 1].To + 1)
                {
                    wallPoints[k - 1] = (wallPoints[k - 1].From, Math.Max(wallPoints[k - 1].To, wallPoints[k].To), wallPoints[k - 1].Wall);
                    wallPoints.RemoveAt(k);
                }
            return (ridden, null);
        }

        if (gates.Keys.Where(slopes.ContainsKey).ToList() is [var sloped, ..])
            return (null, $"The path runs a slope over its own checkpoint at ({sloped.X}, {sloped.Z}).");
        // Plain loops into lists of the final size, not LINQ: this runs for every layout the generator draws (task 11.3).
        static int ByRow((int X, int Z) a, (int X, int Z) b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X);
        var ordered = new List<(int X, int Z)>(levels.Count + slopes.Count);
        ordered.AddRange(levels.Keys);
        ordered.AddRange(slopes.Keys);
        ordered.Sort(ByRow);
        var slopeBorders = new List<KeyValuePair<(int X, int Z), (PrefabBlock Border, int Top)>>(slopeRing);
        slopeBorders.Sort((a, b) => ByRow(a.Key, b.Key));
        // Each floor cell's column (its block and the clearance above it), then the border ring's and the slope borders'.
        var columns = new List<((int X, int Z) Cell, int From, int To)>(ordered.Count + ring.Count + slopeBorders.Count + stuntColumns.Count + airColumns.Count);
        foreach (var c in ordered)
            columns.Add(slopes.TryGetValue(c, out var b)
                ? (c, b.Y, b.Y + b.Block.Cells.Max(k => k.Y) + area.Clearance)
                : (c, levels[c], levels[c] + Math.Max(area.Clearance, gates.TryGetValue(c, out var gate) ? gate.Block.Cells.Max(k => k.Y) : 0)));
        foreach (var c in ring)
            columns.Add(((c.X, c.Z), c.Y, c.Y + area.Clearance));
        foreach (var r in slopeBorders)
            columns.Add((r.Key, r.Value.Border.Y, r.Value.Top));
        foreach (var (c, (lo, hi)) in stuntColumns.OrderBy(k => k.Key.Z).ThenBy(k => k.Key.X))
            columns.Add((c, lo, hi));
        columns.AddRange(airColumns);
        var cellCount = 0;
        foreach (var (_, lo, hi) in columns)
            cellCount += Math.Max(0, hi - lo + 1);
        var shapeCells = new List<GridCell>(cellCount);
        foreach (var (c, lo, hi) in columns)
            for (var y = lo; y <= hi; y++)
                shapeCells.Add(new GridCell(c.X, y, c.Z));
        var shape = new CatalogBlock
        {
            Id = area.Id,
            GameName = area.Floor.GameName,
            Role = BlockRole.Normal,
            Directions = Enum.GetValues<Direction>(),
            Cells = shapeCells,
            Connectors =
            [
                new CatalogConnector(new GridCell(0, 0, 0), Direction.South, area.ConnectorType, ConnectorFlow.In),
                new CatalogConnector(new GridCell(exitCell.Item1, level, exitCell.Item2), exitSide, area.ConnectorType, ConnectorFlow.Out),
            ],
            Sources = area.Sources,
            Description = area.Description,
        };
        var blocks = new List<PrefabBlock>(ordered.Count + slopeBorders.Count + stuntBlocks.Count);
        foreach (var c in ordered)
            blocks.Add(slopes.TryGetValue(c, out var slopeBlock) ? slopeBlock
                : gates.TryGetValue(c, out var gate) ? new PrefabBlock(gate.Block, c.X, levels[c], c.Z, gate.Direction)
                : strips.TryGetValue(c, out var strip) ? new PrefabBlock(strip.Block, c.X, levels[c], c.Z, strip.Direction)
                : new PrefabBlock(area.Floor, c.X, levels[c], c.Z, Direction.North));
        blocks.AddRange(slopeBorders.Select(r => r.Value.Border).Distinct()); // a curved step piece stands in three cells
        blocks.AddRange(stuntBlocks);

        var (line, rideError) = RideLine();
        if (rideError is not null)
            return (null, rideError);

        // The line keeps every LineEvery-th point, the last one, the slopes' row boundaries and the checkpoints' cell sides.
        var marks = knots.Select(k => k.Point).Concat(gatePoints.SelectMany(g => new[] { g.From, g.To })).Concat(wallPoints.SelectMany(g => new[] { g.From, g.To }))
            .Concat(ridePoints.SelectMany(g => new[] { g.From, g.To })).ToHashSet();
        var kept = Enumerable.Range(0, points.Count)
            .Where(i => i % LineEvery == 0 || i == points.Count - 1 || marks.Contains(i)).ToList();
        // The first kept point at or after a raw one.
        int KeptAt(int raw)
        {
            var i = kept.BinarySearch(raw);
            return Math.Min(kept.Count - 1, i >= 0 ? i : ~i);
        }
        var variant = new PrefabVariant
        {
            When = new Dictionary<string, ParamValue>(),
            Blocks = blocks,
            ConnectorBlocks = [ordered.IndexOf((0, 0)), ordered.IndexOf(exitCell)],
            Shape = shape,
            Line = [.. kept.Select(i => line[i])],
            LineEffects = effects.Count == 0 ? null : [.. effects.OrderBy(e => e.Point).Select(e => (KeptAt(e.Point), e.Block))],
            LineKnots = sideways || knots.Count == 0 ? null : [.. knots.Select(k => (KeptAt(k.Point), k.Level, k.Incline))],
            LineRows = sideways ? [.. kept.Select(i => surfaces[i])] : null,
            LineGates = gatePoints.Count == 0 ? null : [.. gatePoints.OrderBy(g => g.From).Select(g => (KeptAt(g.From), KeptAt(g.To), g.Block))],
            LineWalls = wallPoints.Count == 0 ? null : [.. wallPoints.OrderBy(g => g.From).Select(g => (KeptAt(g.From), KeptAt(g.To), g.Wall))],
            LineRides = ridePoints.Count == 0 ? null : [.. ridePoints.OrderBy(g => g.From).Select(g => (KeptAt(g.From), KeptAt(g.To)))],
        };
        return (new AreaLayout(area, width, shift, path, shape, variant,
            [.. flatLevel.OrderBy(f => f.Key.Z).ThenBy(f => f.Key.X).Select(f => new GridCell(f.Key.X, f.Value, f.Key.Z))], ring, entryEnd, exitEnd), null);
    }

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
        var open = ends.Select(c => (c.X, c.Z)).ToHashSet();
        bool IsFloor((int X, int Z) c) => levels.ContainsKey(c) || slopes.ContainsKey(c);
        // Plain loops, not LINQ: this runs for every layout the generator draws (task 11.1).
        var around = new HashSet<(int X, int Z)>();
        var touching = new List<int>(2);
        while (true)
        {
            around.Clear();
            foreach (var c in levels.Keys.Concat(slopes.Keys))
                foreach (var (dx, dz) in AroundOffsets)
                    if ((c.X + dx, c.Z + dz) is var n && !IsFloor(n) && !open.Contains(n) && !slopeRing.ContainsKey(n) && !empty.Contains(n))
                        around.Add(n);
            var ring = around.ToList();
            ring.Sort((a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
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

    /// <summary>The eight cells around one, in <see cref="Around"/>'s order.</summary>
    private static readonly (int X, int Z)[] AroundOffsets = [.. Around((0, 0))];

    private static IEnumerable<(int X, int Z)> Around((int X, int Z) c) =>
        from dx in new[] { -1, 0, 1 } from dz in new[] { -1, 0, 1 } where dx != 0 || dz != 0 select (c.X + dx, c.Z + dz);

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

        /// <summary>
        /// How far along (a) the turn's band reaches in each line of cells from the one beside the
        /// top row (index 0) to the one beside the bottom row (index Rows + 1); (1, 0) where it doesn't.
        /// </summary>
        public (int Lo, int Hi)[] Need { get; } = [.. Enumerable.Repeat((1, 0), rows + 2)];

        public (int A, int W) Frame((int X, int Z) c) => ((int)Math.Floor((c.X + 0.5 - Ox) * Ax + (c.Z + 0.5 - Oz) * Az),
            (int)Math.Round((c.X + 0.5 - Ox) * Nx + (c.Z + 0.5 - Oz) * Nz));

        public (int X, int Z) Cell(int a, int w) => ((int)Math.Floor(Ox + (a + 0.5) * Ax + w * Nx), (int)Math.Floor(Oz + (a + 0.5) * Az + w * Nz));
    }

    /// <summary>
    /// A walled turn being laid out (task 10.5): where it starts (<c>X</c>, <c>Z</c>, the middle of a
    /// cell side), the heading it starts with, its outside (<c>Ox</c>, <c>Oz</c>), its size, the extra
    /// cells of the band on its outside and inside, the wall's height, how far its pipes run on before
    /// and after it, its line points, its floor's level, and whether its row of pipes before or after
    /// it is shared with another walled turn (a U-turn's middle wall, which doesn't taper).
    /// </summary>
    private sealed record WalledTurn(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Size, int Out, int In, int Wall, int RunIn, int RunOut, int From, int To, int Level, bool JoinedIn, bool JoinedOut, int Radius, bool UTurn = false);

    /// <summary>
    /// A turnaround being laid out (task 10.10): where it starts (<c>X</c>, <c>Z</c>, the middle of the entry lane's end), the
    /// heading it starts with, the side it comes back on (<c>Ox</c>, <c>Oz</c>), its row's quarter pipes, its catch's width, its
    /// checkpoint, its floor's level and its line points.
    /// </summary>
    private sealed record Turnaround(double X, double Z, int Hx, int Hz, int Ox, int Oz, int Row, int Catch, string? Gate, int Level, int From, int To)
    {
        /// <summary>The row's column (c, towards the lane back): beside the lane in for a 2-wide catch, beside the lane back for a 1-wide one.</summary>
        public int RowColumn => Catch == 2 ? -1 : 2;
    }

    /// <summary>
    /// A gap loop being laid out (task 10.7b, driven down 10.7c): the lower floor (under the pipe on its road), the front pipe's
    /// cell, the cells right before and past the step, the levels before and after, and its line points.
    /// </summary>
    private sealed record GapLoop((int X, int Z) LowFloor, (int X, int Z) FrontPipe, (int X, int Z) Before, (int X, int Z) Landing, int Level, int LevelAfter, int From, int To);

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

    private static (int, int) Neighbour((int X, int Z) c, int hx, int hz) => (c.X + hx, c.Z + hz);

    private static (int X, int Z) Heading(Direction d) => d switch
    {
        Direction.North => (0, 1),
        Direction.East => (-1, 0),
        Direction.South => (0, -1),
        _ => (1, 0),
    };

    private static Direction Side(int hx, int hz) => (hx, hz) switch
    {
        (0, 1) => Direction.North,
        (-1, 0) => Direction.East,
        (0, -1) => Direction.South,
        _ => Direction.West,
    };
}
