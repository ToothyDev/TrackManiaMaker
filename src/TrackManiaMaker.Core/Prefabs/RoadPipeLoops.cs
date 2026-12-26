using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// The parts a road pipe loop is built from (task 10.7d, decision 159), named in the prefab's <c>layout</c>: the
/// road-level quarter pipe, the walls stacked on it (as an area's stunt parts, decision 141), the loop end on top, the
/// flat road-to-platform piece in front of each pipe the car drives into or out of (its road end away from the pipe), and
/// the dead-end road a gap loop driven down has in its gap (unused by lane-swap loops). <see cref="Landing"/>: a gap loop up
/// that lands on a platform floor instead of a road (its road end type is the exit's; the floor itself is the next piece).
/// A lane-swap loop between a platform and a road: <see cref="PlatformSide"/> ("entry" or "exit") is the lane on the
/// platform, with <see cref="PlatformPipe"/> (the platform's own quarter pipe) and <see cref="Landing"/> as its floor cell.
/// A gap loop between a platform and a road (task 10.7h, decision 161): <see cref="PlatformSide"/> "entry" (from a platform:
/// up, <see cref="PlatformPipe"/> and <see cref="Landing"/> as the entry floor; driven down, <see cref="PlatformPipe"/> and
/// the <see cref="Ramp"/> the car takes off from) or "exit" (onto a platform: up as <see cref="Landing"/> alone does; driven
/// down, <see cref="PlatformPipe"/>, <see cref="Landing"/> as the floor it comes out on and <see cref="Road"/>).
/// A pipe into a road loop (issue #24, decision 207): <see cref="Left"/> and <see cref="Right"/>, the loop half of each side.
/// A road loop onto a pipe (issue #26, decision 210): the same halves; <see cref="PlatformSide"/> "exit" for one onto a platform.
/// </summary>
public sealed record RoadPipeLoopParts(CatalogBlock Pipe, IReadOnlyList<CatalogBlock> Walls, CatalogBlock Top, CatalogBlock ToRoad, CatalogBlock? Road,
    CatalogBlock? Landing = null, CatalogBlock? PlatformPipe = null, string? PlatformSide = null, CatalogBlock? Ramp = null,
    IReadOnlyList<CatalogBlock>? Signs = null, CatalogBlock? Left = null, CatalogBlock? Right = null);

/// <summary>
/// Road pipe loops (task 10.7d, decision 159): the platform areas' pipe loops (decisions 156–158) as the user's maps
/// build them from roads, entered and left over the road-to-platform piece in front of a road-level quarter pipe.
/// A lane-swap loop (<see cref="SwapKind"/>) swaps to the lane beside, climbing or dropping <c>climb</c> levels; a gap
/// loop (<see cref="GapKind"/>) goes on in the same lane <c>climb</c> levels up, or driven down (negative) as many down.
/// A pipe into a road loop (<see cref="IntoLoopKind"/>, decision 207) goes up a pipe and comes down a road loop's half.
/// A road loop onto a pipe (<see cref="OntoPipeKind"/>, decision 210) goes up a road loop's half and comes down a pipe.
/// </summary>
public static class RoadPipeLoops
{
    /// <summary>The prefab layout kind of a lane-swap loop (<c>layout.kind</c>).</summary>
    public const string SwapKind = "road-lane-swap-loop";

    /// <summary>The prefab layout kind of a gap loop.</summary>
    public const string GapKind = "road-gap-loop";

    /// <summary>The prefab layout kind of a pipe column whose loop end leads into the top of a road loop half.</summary>
    public const string IntoLoopKind = "road-pipe-into-loop";

    /// <summary>The prefab layout kind of a road loop half whose top leads onto the loop ends of a row of pipe columns.</summary>
    public const string OntoPipeKind = "road-loop-onto-pipe";

    /// <summary>
    /// The levels from a loop half's road up to its open top, where the loop end of a pipe into a road loop (or of a road loop
    /// onto a pipe) ends: the same in all the user's builds (decisions 207, 210).
    /// </summary>
    public const int LoopTop = 11;

    /// <summary>The lanes from the entry to the exit of a pipe into a road loop (the loop half's width less one).</summary>
    internal const int IntoLoopLanes = 2;

    /// <summary>
    /// The lanes from the entry to the exit of a road loop onto a pipe: one past the loop half, where the user's replay runs
    /// typically leave the pipe (decision 210); the row of pipes reaches from behind the half's open top to that lane.
    /// </summary>
    private const int OntoPipeLanes = IntoLoopLanes + 1;

    /// <summary>
    /// How far (cells) the car runs into the pipe's cell, and back past its near edge through the loop half, seen from above:
    /// the user's four replay runs, all alike (decision 207), as those the other way (decision 210).
    /// </summary>
    private const double IntoPipe = 0.96, BackThroughLoop = RoadLoops.Radius;

    /// <summary>The parameters a lane-swap loop (or a pipe into a road loop, or one onto a pipe) prefab must have: the side it comes out on and its climb.</summary>
    public static readonly string[] SwapParams = ["side", "climb"];

    /// <summary>How many steps the line of a pipe into a road loop (or of one onto a pipe) has.</summary>
    private const int IntoLoopPoints = 80;

    /// <summary>The parameters a gap loop prefab must have: its climb (negative: driven down).</summary>
    public static readonly string[] GapParams = ["climb"];

    /// <summary>
    /// A gap loop's gap: two levels of air in the front column (driven up the car comes out of the exit pipe through it,
    /// landing on the road a level below the pipe's foot; driven down it flies in over the dead-end road, the user's maps).
    /// </summary>
    public const int GapHole = 2;

    /// <summary>
    /// A gap loop up landing on a platform (decision 159): the platform areas' build (decision 157), one level of air over
    /// the dead-end road in the gap, the road a level over the floor the car lands on.
    /// </summary>
    public const int PlatformGapHole = 1;

    /// <summary>
    /// The variant for one choice, or why it can't be built. Frame (as a prefab's): entered from the South into
    /// cell (0, 0, 0), driving North; the lane to the left is +X (West), as a road wallride's.
    /// </summary>
    public static (PrefabVariant? Variant, string? Error) Build(string id, string kind, RoadPipeLoopParts parts, IReadOnlyDictionary<string, ParamValue> when)
    {
        if (when["climb"].Number is not { } climb)
            return (null, "A road pipe loop's climb is an integer.");
        var pipe = AreaStunt.Height(parts.Pipe);
        var blocks = new List<PrefabBlock>();
        var air = new HashSet<GridCell>();
        IEnumerable<CatalogBlock>? Walls(int height) => height == 0 ? [] : AreaStunt.Stack(parts.Walls, height);
        int Put(CatalogBlock block, int x, int y, int z, Direction facing, string? skin = null)
        {
            blocks.Add(new PrefabBlock(block, x, y, z, facing, skin));
            return blocks.Count - 1;
        }
        void Column(int x, int y, int z, Direction facing, params IEnumerable<CatalogBlock>[] stacks) =>
            Laid(x, y, z, facing, stacks.SelectMany(st => st).Select(b => (b, (string?)null)));
        void Laid(int x, int y, int z, Direction facing, IEnumerable<(CatalogBlock Block, string? Skin)> column)
        {
            foreach (var (part, skin) in column)
            {
                Put(part, x, y, z, facing, skin);
                y += AreaStunt.Height(part);
            }
        }
        // Walls with a sign at their foot showing that skin (task 10.7f, decision 164), where they are tall enough for one.
        IEnumerable<(CatalogBlock, string?)> Signed(IEnumerable<CatalogBlock> walls, string sign)
        {
            var height = walls.Sum(AreaStunt.Height);
            foreach (var s in (parts.Signs ?? []).OrderByDescending(AreaStunt.Height))
                if (s.Skins.TryGetValue(sign, out var skin) && AreaStunt.Height(s) <= height
                    && (AreaStunt.Height(s) == height ? [] : AreaStunt.Stack(parts.Walls, height - AreaStunt.Height(s))) is { } rest)
                    return [(s, skin), .. rest.Select(w => (w, (string?)null))];
            return walls.Select(w => (w, (string?)null));
        }
        void Air(int x, int z, int from, int to)
        {
            for (var y = from; y <= to; y++)
                air.Add(new GridCell(x, y, z));
        }
        var line = new List<(double X, double Z)>();
        // The line straight on up the lane through that many cells (replacing the one so far); its number of steps.
        int Straight(int cells)
        {
            var steps = (int)Math.Round(cells / RoadLayout.Step);
            line.Clear();
            for (var k = 0; k <= steps; k++)
                line.Add((0.5, (double)cells * k / steps));
            return steps;
        }
        List<(int Point, int Level, Incline Incline)>? knots = null;
        (int From, int To, string Block) wall;
        GridCell entryCell, exitCell;
        int exitBlock;
        string? entryClip = null, exitClip = null;

        if (kind == SwapKind)
        {
            // A lane-swap loop (decision 156) as the user's road builds (41 rides in 29 maps): the road-to-platform piece,
            // then the entry pipe with the loop end stacked on it, facing back down the lane; one cell back, in the next lane,
            // the exit pipe facing on, with its loop end, and the road-to-platform piece past it; a lone loop end over each
            // road-to-platform piece beside the other lane's pipe, facing as that pipe, so the four make one roof 2 × 2 cells.
            // A climb is a wall stacked under the entry pipe's loop end (up) or under the exit pipe's (down).
            var right = when["side"].Text switch
            {
                "right" => true,
                "left" => false,
                _ => (bool?)null,
            };
            if (right is null)
                return (null, "A lane-swap loop's side is \"left\" or \"right\".");
            // Between a platform and a road (the user's maps: 52 rides from a platform onto a road, 30 back), the platform's
            // lane has the platform's own pipe on its floor, which lies a level below a road at the same height: climb is
            // the road surface's levels, and the platform's taller pipe keeps the roof level when it is 0, no walls.
            if (parts.PlatformSide is not (null or "entry" or "exit") || (parts.PlatformSide is not null && (parts.PlatformPipe is null || parts.Landing is null)))
                return (null, "A lane-swap loop's platform side is \"entry\" or \"exit\", with its pipe and floor (layout platformPipe, landing).");
            var (entryPlatform, exitPlatform) = (parts.PlatformSide == "entry", parts.PlatformSide == "exit");
            var (entryPipe, exitPipe) = (entryPlatform ? parts.PlatformPipe! : parts.Pipe, exitPlatform ? parts.PlatformPipe! : parts.Pipe);
            var (entryFloor, exitFloor) = (entryPlatform ? parts.Landing! : parts.ToRoad, exitPlatform ? parts.Landing! : parts.ToRoad);
            var (entryY, exitY) = (entryPlatform ? -1 : 0, climb - (exitPlatform ? 1 : 0));
            var roof = Math.Max(entryY + AreaStunt.Height(entryPipe), exitY + AreaStunt.Height(exitPipe));
            var (up, down) = (roof - entryY - AreaStunt.Height(entryPipe), roof - exitY - AreaStunt.Height(exitPipe));
            if (Walls(up) is not { } upWalls || Walls(down) is not { } downWalls)
                return (null, $"The walls don't stack to {Math.Max(up, down)} levels under a loop end.");
            var x = right.Value ? -1 : 1;
            Put(entryFloor, 0, entryY, 0, Direction.South);
            // The entry column (the one the car drives at) shows an arrow to the side it swaps to (task 10.7f, decision 164).
            Laid(0, entryY, 1, Direction.South, [(entryPipe, null), .. Signed(upWalls, right.Value ? "right" : "left"), (parts.Top, null)]);
            Column(x, exitY, 0, Direction.North, [exitPipe], downWalls, [parts.Top]);
            Put(parts.Top, 0, roof, 0, Direction.North);
            Put(parts.Top, x, roof, 1, Direction.South);
            exitBlock = Put(exitFloor, x, exitY, 1, Direction.North);
            Air(0, 0, entryY + 1, roof - 1);
            Air(x, 1, exitY + 1, roof - 1);
            (entryCell, exitCell) = (new GridCell(0, entryY, 0), new GridCell(x, exitY, 1));
            (entryClip, exitClip) = (entryFloor.Connectors[0].Type, exitFloor.Connectors[0].Type);
            // The line moves over by one cell across the two cells, smoothly (no bend at either end: the road before and
            // after is straight, so the car doesn't brake for one); the car rides the loop there (its loop end's physics, as
            // a platform lane-swap loop's), the climb taken smoothly across.
            var count = (int)Math.Round(2 / RoadLayout.Step);
            for (var k = 0; k <= count; k++)
            {
                var a = 2.0 * k / count;
                line.Add((0.5 + x * RoadLayout.Smooth(a / 2), a));
            }
            wall = (0, count, Areas.AreaLayouts.LoopPhysicsBlock(parts.Top.Id, climb));
        }
        else if (kind == IntoLoopKind)
        {
            // A pipe into a road loop (issue #24, decision 207): the road loop with its climbing half replaced by a pipe column hit
            // head-on, as the user's maps build it (Race to Big Apple, HandOver_v2, RIO DE JANEIRO, Country the Wheels): the
            // floor piece, the pipe facing back at it, walls and the loop end up to the top of the loop half, which stands right
            // in front of the column over the entry, facing back; its road end comes out beside the entry piece, two lanes over.
            var left = when["side"].Text switch
            {
                "left" => true,
                "right" => false,
                _ => (bool?)null,
            };
            if (left is null)
                return (null, "A pipe into a road loop's side is \"left\" or \"right\".");
            if ((left.Value ? parts.Left : parts.Right) is not { } half || half.Connectors.Count != 1)
                return (null, "A pipe into a road loop needs a loop half with one road end for each side (layout left, right).");
            if (parts.PlatformSide is not (null or "entry") || (parts.PlatformSide is not null && (parts.PlatformPipe is null || parts.Landing is null)))
                return (null, "A pipe into a road loop's platform side is \"entry\", with its pipe and floor (layout platformPipe, landing).");
            // A platform floor lies a level below a road at the same height; the climb is the car's.
            var platform = parts.PlatformSide is not null;
            var (entryPipe, entryFloor, bottom) = platform ? (parts.PlatformPipe!, parts.Landing!, -1) : (parts.Pipe, parts.ToRoad, 0);
            var high = climb + LoopTop - AreaStunt.Height(parts.Top) - AreaStunt.Height(entryPipe) - bottom;
            if (high < 0 || Walls(high) is not { } pipeWalls)
                return (null, $"The walls don't stack to {high} levels between the pipe and the loop end for a climb of {climb}.");
            Put(entryFloor, 0, bottom, 0, Direction.South);
            Laid(0, bottom, 1, Direction.South, [(entryPipe, null), .. Signed(pipeWalls, left.Value ? "left" : "right"), (parts.Top, null)]);
            var halfX = left.Value ? 0 : -IntoLoopLanes;
            exitBlock = Put(half, halfX, climb, -1, Direction.South);
            var exit = Placement.Place(half, halfX, climb, -1, Direction.South).Connectors[0];
            // The air over the entry, up to the loop half.
            var over = blocks[exitBlock].Cells.Where(c => (c.X, c.Z) == (0, 0)).Min(c => c.Y);
            Air(0, 0, bottom + 1, over - 1);
            (entryCell, exitCell) = (new GridCell(0, bottom, 0), exit.Cell);
            (entryClip, exitClip) = (entryFloor.Connectors[0].Type, exit.Type);
            // Seen from above: up the pipe, back over the top and through the loop half, out of its road end; the car stays in
            // its lane on the pipe and moves across on the way over and down.
            var lanes = exitCell.X;
            for (var k = 0; k <= IntoLoopPoints; k++)
            {
                var t = (double)k / IntoLoopPoints;
                line.Add((0.5 + lanes * RoadLayout.Smooth((t - 0.35) / 0.65), IntoLoopAhead(t)));
            }
            wall = (0, IntoLoopPoints, half.Id + BlockPhysics.PipeSuffix);
        }
        else if (kind == OntoPipeKind)
        {
            // A road loop onto a pipe (issue #26, decision 210): the build above driven the other way, as the user's maps have it
            // (Deep #1, Otaman rw, SPEEDfun Jones onto a platform, qanturah onto a road): the loop half facing on, right behind
            // its open top a row of two pipe columns facing on, the second one lane past the half, where the car comes down; it
            // drives out under the half's side, over the platform's floor, or the road-to-pipe piece in the exit lane alone.
            var side = when["side"].Text switch
            {
                "left" => 1,
                "right" => -1,
                _ => 0,
            };
            if (side == 0)
                return (null, "A road loop onto a pipe's side is \"left\" or \"right\".");
            if ((side > 0 ? parts.Left : parts.Right) is not { } half || half.Connectors.Count != 1)
                return (null, "A road loop onto a pipe needs a loop half with one road end for each side (layout left, right).");
            if (parts.PlatformSide is not (null or "exit") || (parts.PlatformSide is not null && (parts.PlatformPipe is null || parts.Landing is null)))
                return (null, "A road loop onto a pipe's platform side is \"exit\", with its pipe and floor (layout platformPipe, landing).");
            // A platform floor lies a level below a road at the same height; the climb is the car's.
            var platform = parts.PlatformSide is not null;
            var (exitPipe, exitFloor, bottom) = platform ? (parts.PlatformPipe!, parts.Landing!, climb - 1) : (parts.Pipe, parts.ToRoad, climb);
            var high = LoopTop - AreaStunt.Height(parts.Top) - AreaStunt.Height(exitPipe) - bottom;
            if (high < 0 || Walls(high) is not { } pipeWalls)
                return (null, $"The walls don't stack to {high} levels between the pipe and the loop end for a climb of {climb}.");
            var halfX = side > 0 ? 0 : -IntoLoopLanes;
            Put(half, halfX, 0, 0, Direction.North);
            var entry = Placement.Place(half, halfX, 0, 0, Direction.North).Connectors[0];
            var (inner, outer) = (side * IntoLoopLanes, side * OntoPipeLanes);
            foreach (var x in new[] { inner, outer })
                Column(x, bottom, -1, Direction.North, [exitPipe], pipeWalls, [parts.Top]);
            if (platform)
                Put(exitFloor, inner, bottom, 0, Direction.North);
            exitBlock = Put(exitFloor, outer, bottom, 0, Direction.North);
            // The air the car comes out through: under the loop half, and up to the loop ends beside it.
            var over = blocks[0].Cells.Where(c => (c.X, c.Z) == (inner, 0)).Min(c => c.Y);
            Air(inner, 0, platform ? bottom + 1 : bottom, over - 1);
            Air(outer, 0, bottom + 1, LoopTop - 1);
            (entryCell, exitCell) = (entry.Cell, new GridCell(outer, bottom, 0));
            (entryClip, exitClip) = (entry.Type, exitFloor.Connectors[0].Type);
            // Seen from above: the line of a pipe into a road loop backwards; the car moves across on the way up and over and
            // leaves the pipe in the exit lane.
            for (var k = 0; k <= IntoLoopPoints; k++)
            {
                var t = (double)k / IntoLoopPoints;
                line.Add((0.5 + outer * RoadLayout.Smooth(Math.Min(1, t / 0.75)), 1 - IntoLoopAhead(1 - t)));
            }
            wall = (0, IntoLoopPoints, half.Id + BlockPhysics.OntoPipeSuffix);
        }
        else
        {
            if (climb == 0)
                return (null, "A gap loop climbs or (driven down) drops: its climb is not 0.");
            var count = Straight(3);
            var cellPoints = count / 3;
            if (parts.PlatformSide is not (null or "entry" or "exit"))
                return (null, "A gap loop's platform side is \"entry\" or \"exit\".");
            var fromPlatform = parts.PlatformSide == "entry";
            var toPlatform = parts.PlatformSide == "exit" || (parts.PlatformSide is null && parts.Landing is not null);
            if (fromPlatform && climb > 0)
            {
                // Driven up from a platform onto a road (task 10.7h, decision 161; one replay ride, XS): the road gap loop up
                // with the platform's own pipe on the platform floor (a level below a road at the same height, so the climb is
                // the road's levels over the platform's, as a lane swap's between them): walls up to the gap (two levels of air
                // at the road's level), walls over it and the loop end; the exit pipe, the platform's too, stands on nothing at
                // the road's level over the entry floor, the road-to-pipe piece past the front column, facing on.
                if (parts.PlatformPipe is not { } platformPipe || parts.Landing is not { } floor)
                    return (null, "A gap loop up from a platform needs its pipe and floor (layout platformPipe, landing).");
                var tall = AreaStunt.Height(platformPipe);
                var below = climb - tall + 1;
                if (below < 0 || Walls(below) is not { } belowWalls || Walls(tall - GapHole) is not { } aboveWalls)
                    return (null, $"The walls don't stack under and over a gap loop's gap for a climb of {climb} (at least {tall - 1}).");
                Put(floor, 0, -1, 0, Direction.South);
                Column(0, -1, 1, Direction.South, [platformPipe], belowWalls);
                Column(0, climb + GapHole, 1, Direction.South, aboveWalls, [parts.Top]);
                Column(0, climb, 0, Direction.North, [platformPipe, parts.Top]);
                exitBlock = Put(parts.ToRoad, 0, climb, 2, Direction.North);
                Air(0, 0, 0, climb - 1);
                Air(0, 1, climb, climb + GapHole - 1);
                Air(0, 2, climb + 1, climb + GapHole - 1);
                (entryCell, exitCell) = (new GridCell(0, -1, 0), new GridCell(0, climb, 2));
                (entryClip, exitClip) = (floor.Connectors[0].Type, RoadLayout.RoadEnd(parts.ToRoad));
                // As the road gap loop up: the ride from the cell under the exit pipe to the landing, rising smoothly (the
                // knot a level counted from the platform floor's block: ~1.3 m under the road, which the line climbs after).
                wall = (0, 2 * cellPoints, parts.Pipe.Id);
                knots = [(2 * cellPoints, climb, Incline.Flat)];
            }
            else if (fromPlatform)
            {
                // Driven down from a platform onto a road (task 10.7h, decision 161; FunSpeed, Sun Goes Down): the platform areas'
                // build (decision 158) with the road-level pipe in front: the ramp on the upper floor right before the front
                // column (entered from behind); the front column the road-level pipe at the road's level, walls up to the
                // upper floor (their top flush with it), two levels of air, walls up to the loop end; one cell on, the
                // platform's pipe standing at the upper floor's level facing back, its loop end level with the front one; under
                // it the road-to-pipe piece, facing on. The climb is the road's levels under the platform's (the car's).
                if (parts.PlatformPipe is not { } platformPipe || parts.Ramp is not { } ramp)
                    return (null, "A gap loop driven down from a platform needs its pipe and ramp (layout platformPipe, ramp).");
                var upper = -climb - 1;
                var tall = AreaStunt.Height(platformPipe);
                if (upper < pipe - 1 || Walls(upper - pipe + 1) is not { } belowWalls || Walls(tall - 1 - GapHole) is not { } aboveWalls)
                    return (null, $"The walls don't stack under and over a gap loop's gap for a drop of {-climb} (at least {pipe}).");
                Put(ramp, 0, upper, 0, Direction.South);
                Column(0, 0, 1, Direction.North, [parts.Pipe], belowWalls);
                Column(0, upper + 1 + GapHole, 1, Direction.North, aboveWalls, [parts.Top]);
                Column(0, upper, 2, Direction.South, [platformPipe, parts.Top]);
                exitBlock = Put(parts.ToRoad, 0, 0, 2, Direction.North);
                Air(0, 1, upper + 1, upper + GapHole);
                Air(0, 2, 1, upper - 1);
                (entryCell, exitCell) = (new GridCell(0, upper, 0), new GridCell(0, 0, 2));
                (entryClip, exitClip) = (ramp.Connectors.Single(c => c.Side == Direction.North).Type, RoadLayout.RoadEnd(parts.ToRoad));
                wall = (cellPoints, count, parts.Pipe.Id + BlockPhysics.DownSuffix);
                knots = [(cellPoints, 0, Incline.Flat)];
            }
            else if (climb < 0)
            {
                // Driven down, as the user's road builds (Moon Light, Route, 4our): the road-to-platform piece on the upper
                // level, the front column's dead-end road at its level (walls under it on the front pipe, facing on), two
                // levels of air, walls up to the loop end; one cell on, the pipe standing at the upper level facing back, its
                // loop end level with the front one; under it the road-to-platform piece on the lower level, facing on.
                // Onto a platform (task 10.7h, decision 161; Route) the front pipe is the platform's own, on the platform floor
                // in front, which lies a level below a road at the same height (the climb is the car's, as a lane swap's), and
                // the platform floor is under the pipe instead of the road-to-platform piece.
                var (front, floor, bottom) = (parts.Pipe, (CatalogBlock?)null, 0);
                if (toPlatform)
                {
                    if (parts.PlatformPipe is not { } platformPipe || parts.Landing is not { } landing || parts.Road is null)
                        return (null, "A gap loop driven down onto a platform needs its pipe, floor and dead-end road (layout platformPipe, landing, road).");
                    (front, floor, bottom) = (platformPipe, landing, -1);
                }
                else if (parts.Road is null)
                    return (null, "A gap loop driven down needs its dead-end road (layout road).");
                var drop = -climb;
                var least = AreaStunt.Height(front) + bottom;
                if (drop < least || Walls(drop - least) is not { } belowWalls || Walls(pipe - 1 - GapHole) is not { } aboveWalls)
                    return (null, $"The walls don't stack under and over a gap loop's gap for a drop of {drop} (at least {least}).");
                Put(parts.ToRoad, 0, drop, 0, Direction.South);
                Column(0, bottom, 1, Direction.North, [front], belowWalls, [parts.Road]);
                Column(0, drop + 1 + GapHole, 1, Direction.North, aboveWalls, [parts.Top]);
                Column(0, drop, 2, Direction.South, [parts.Pipe, parts.Top]);
                exitBlock = Put(floor ?? parts.ToRoad, 0, bottom, 2, Direction.North);
                Air(0, 0, drop + 1, drop + GapHole);
                Air(0, 1, drop + 1, drop + GapHole);
                Air(0, 2, bottom + 1, drop - 1);
                (entryCell, exitCell) = (new GridCell(0, drop, 0), new GridCell(0, bottom, 2));
                exitClip = floor?.Connectors[0].Type;
                // The car drives on at the upper level into the front column, then rides the loop from there to the floor
                // past it (the platform gap loop driven down's physics, decision 158), falling smoothly.
                wall = (cellPoints, count, parts.Pipe.Id + BlockPhysics.DownSuffix);
                knots = [(cellPoints, 0, Incline.Flat)];
            }
            else if (toPlatform)
            {
                // Driven up from a road onto a platform, as the user's maps (9 rides in 9 maps: Iron Monkey, Underground Racer,
                // A nice Xmas, …): the platform gap loop (decision 157) with a road-level front pipe and the road-to-pipe piece
                // in front of it: walls up to the dead-end road in the gap a level over the landing floor (climb levels up), a
                // level of air, walls over it and the loop end; the exit pipe on its own dead-end road over the entry, its loop
                // end level with the front one. The floor past the front column is the next piece (the prefab's exit).
                var road = climb + 1;
                if (parts.Road is null)
                    return (null, "A gap loop up onto a platform needs its dead-end road (layout road).");
                if (road - pipe < 1 || Walls(road - pipe) is not { } belowWalls || Walls(pipe - 1 - PlatformGapHole) is not { } aboveWalls)
                    return (null, $"The walls don't stack under and over a gap loop's gap for a climb of {climb} (at least {pipe}).");
                Put(parts.ToRoad, 0, 0, 0, Direction.South);
                Column(0, 0, 1, Direction.South, [parts.Pipe], belowWalls, [parts.Road]);
                Column(0, road + 1 + PlatformGapHole, 1, Direction.South, aboveWalls, [parts.Top]);
                Put(parts.Road, 0, road, 0, Direction.North);
                Column(0, road, 0, Direction.North, [parts.Pipe, parts.Top]);
                exitBlock = blocks.FindIndex(b => b.Z == 1 && b.Cells.Any(c => c.Y == climb));
                Air(0, 0, 1, road - 1);
                Air(0, 1, road + 1, road + PlatformGapHole);
                (entryCell, exitCell) = (new GridCell(0, 0, 0), new GridCell(0, climb, 1));
                // Two cells: the car rides the loop over both (the platform gap loop's physics), rising smoothly to the floor.
                wall = (0, Straight(2), parts.Pipe.Id);
            }
            else
            {
                // Driven up, as the user's all-road builds (Nadeo's E01-Obstacle, ORANGE SPEED, Toast Brot, Cold As ICE): the
                // road-to-platform piece under the exit pipe, the front pipe facing back at it, walls up to the gap (two
                // levels of air), walls over it and the loop end; the exit pipe stands over the entry, its foot a level over
                // the landing (the road-to-platform piece past the front column, climb levels up), its loop end level with the front one.
                var foot = climb + 1;
                var below = foot - 1 - pipe;
                if (below < 0 || Walls(below) is not { } belowWalls || Walls(pipe - 1) is not { } aboveWalls)
                    return (null, $"The walls don't stack under and over a gap loop's gap for a climb of {climb} (at least {pipe}).");
                Put(parts.ToRoad, 0, 0, 0, Direction.South);
                Column(0, 0, 1, Direction.South, [parts.Pipe], belowWalls);
                Column(0, foot + 1, 1, Direction.South, aboveWalls, [parts.Top]);
                Column(0, foot, 0, Direction.North, [parts.Pipe, parts.Top]);
                exitBlock = Put(parts.ToRoad, 0, climb, 2, Direction.North);
                Air(0, 0, 1, foot - 1);
                Air(0, 1, foot - 1, foot);
                Air(0, 2, climb + 1, climb + GapHole - 1);
                (entryCell, exitCell) = (new GridCell(0, 0, 0), new GridCell(0, climb, 2));
                // The car rides the loop from the cell under the exit pipe to the landing (the platform gap loop's physics,
                // decision 157), rising smoothly, then drives on at the landing's level.
                wall = (0, 2 * cellPoints, parts.Pipe.Id);
                knots = [(2 * cellPoints, climb, Incline.Flat)];
            }
        }

        // The shape: the blocks and the air the car drives through. Normalised: the smallest x, y and z 0.
        var cells = blocks.SelectMany(b => b.Cells).Concat(air).ToHashSet();
        var (minX, minY, minZ) = (cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z));
        GridCell Shift(GridCell c) => new(c.X - minX, c.Y - minY, c.Z - minZ);
        var shifted = blocks.Select(b => b with { X = b.X - minX, Y = b.Y - minY, Z = b.Z - minZ }).ToList();
        var clip = RoadLayout.RoadEnd(parts.ToRoad);
        entryClip ??= clip;
        exitClip ??= parts.Landing?.Connectors[0].Type ?? clip;
        var shape = RoadLayout.Shape(id, cells.Select(Shift), (Shift(entryCell), Direction.South, entryClip), (Shift(exitCell), Direction.North, exitClip));
        return (new PrefabVariant
        {
            When = when,
            Blocks = shifted,
            ConnectorBlocks = [0, exitBlock],
            Shape = shape,
            Line = [.. line.Select(p => (p.X - minX, p.Z - minZ))],
            LineKnots = knots,
            LineWalls = [wall],
        }, null);
    }

    /// <summary>How far ahead (cells) of its entry edge the car of a pipe into a road loop is, seen from above, a share <paramref name="t"/> along its line.</summary>
    private static double IntoLoopAhead(double t) =>
        t < 0.35 ? (1 + IntoPipe) * PortableMath.Sin(Math.PI / 2 * t / 0.35)
        : t < 0.8 ? 1 + IntoPipe - (IntoPipe + BackThroughLoop) * (1 - PortableMath.Cos(Math.PI * (t - 0.35) / 0.45)) / 2
        : 1 - BackThroughLoop + BackThroughLoop * (1 - PortableMath.Cos(Math.PI / 2 * (t - 0.8) / 0.2));
}
