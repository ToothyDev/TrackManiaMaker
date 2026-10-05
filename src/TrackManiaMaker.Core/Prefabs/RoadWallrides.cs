using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// The parts a road wallride is built from (task 10.5c, decision 151), named in the prefab's
/// <c>layout</c>: the road-level quarter pipe, the straight walls and curved corner walls stacked on
/// it (as an area's stunt parts, decision 141), and the flat road-to-platform transition piece, turned sideways, the road
/// runs into beside the pipes, with the pipes on its left looking from its road end
/// (<see cref="ToRoad"/>) or on its right (<see cref="ToRoadMirror"/>). The corners' size is the turn's radius (2 or 3 in
/// TMNF); <see cref="UTurn"/>: a smooth 180°, two corner walls side by side, instead of a 90° corner.
/// </summary>
public sealed record RoadWallrideParts(CatalogBlock Pipe, IReadOnlyList<CatalogBlock> Walls, IReadOnlyList<CatalogBlock> Corners, CatalogBlock ToRoad, CatalogBlock ToRoadMirror,
    bool UTurn = false);

/// <summary>
/// A road wallride (task 10.5c, decision 151), as the user's maps build them beside roads: the road
/// runs straight into the flat road-to-platform piece in front of the first two quarter pipes of a row; past it there is
/// no floor, the car rides the pipes and the walls on them to the curved corner wall standing on the
/// pipes' top, round it onto the second row, and back onto the road over the exit road-to-platform piece in front of that
/// row's last two pipes. The walls step down one level per pipe away from the corner (decision 146) and
/// the car's line on the wall is the platform wallride's (decision 149).
/// </summary>
public static class RoadWallrides
{
    /// <summary>The prefab layout kind (<c>layout.kind</c>).</summary>
    public const string Kind = "road-wallride";

    /// <summary>The parameters a road wallride prefab must have: which way it turns, the wall's height, the pipes before and after the corner.</summary>
    public static readonly string[] Params = ["turn", "wall", "run-in", "run-out"];

    /// <summary>The road-to-platform piece is two cells long, in front of a row's two far pipes.</summary>
    private const int ToRoadCells = 2;

    /// <summary>The line's points along the wall's face (cells apart; 4 m on a 32 m grid, as an area's line).</summary>
    private const double Step = 0.125;

    /// <summary>How far off the wall's face the car drives on the road-to-platform pieces and the road: the middle of the cell beside the pipes.</summary>
    private const double Lane = 1.5;

    /// <summary>
    /// The variant for one choice, or why it can't be built. Frame (as a prefab's): entered from the South into
    /// cell (0, 0, 0), driving North; a right turn's pipes stand on the left (West, +X), a left turn's on the right.
    /// </summary>
    public static (PrefabVariant? Variant, string? Error) Build(string id, RoadWallrideParts parts, IReadOnlyDictionary<string, ParamValue> when)
    {
        var right = when["turn"].Text switch
        {
            "right" => true,
            "left" => false,
            _ => (bool?)null,
        };
        if (right is null || when["wall"].Number is not { } wall || when["run-in"].Number is not { } runIn || when["run-out"].Number is not { } runOut)
            return (null, "A road wallride's turn is \"left\" or \"right\" and its wall, run-in and run-out are integers.");
        if (wall < AreaLayouts.MinWallHeight)
            return (null, $"A road wallride's wall is at least {AreaLayouts.MinWallHeight} high (a 1-high wall is too thin to ride), not {wall}.");
        if (AreaStunt.Stack(parts.Walls, wall) is null || AreaStunt.Stack(parts.Corners, wall) is null)
            return (null, $"The walls and corner walls don't stack to {wall} levels.");
        // A row steps down to a bare pipe at its far end (decision 146), and its road-to-platform piece stands in front of its two far pipes.
        if (Math.Min(runIn, runOut) < Math.Max(wall + 1, ToRoadCells))
            return (null, $"A road wallride's rows need at least {Math.Max(wall + 1, ToRoadCells)} quarter pipes for a wall {wall} high, not {Math.Min(runIn, runOut)}.");

        // The corner wall's radius: its footprint's size (the same for every corner part; radius-3 and radius-2 corners
        // stand on the pipes alike, the rows ending beside the curved wall's two ends, decision 152).
        var sizes = parts.Corners.Select(c => c.Cells.Max(k => Math.Max(k.X, k.Z)) + 1).Distinct().ToList();
        if (sizes.Count != 1)
            return (null, "A road wallride's corner parts must all be the same size.");
        var size = sizes[0];

        // Laid out for a right turn: row A's pipes at x = 1 beside the lane x = 0 (z = 0 … runIn − 1); the corner wall's
        // square is x 2 − size … 1, z runIn … runIn + size − 1; row B's pipes at z = runIn + size − 1 beside the lane
        // z = runIn + size − 2, from x = 1 − size down. A smooth 180° (decision 152) has a second corner wall beside the
        // first (its mirror image across x = 1.5 − size) and row B's pipes at x = 2 − 2 size beside the lane x = 3 − 2 size,
        // from z = runIn − 1 down, the car leaving South. A left turn is the mirror image of a right one.
        var (a, b) = (runIn, runOut);
        var flip = right.Value ? 1 : -1;
        (int X, int Z) Cell(int x, int z) => (flip * x, z);
        var blocks = new List<PrefabBlock>();
        var level = AreaStunt.Height(parts.Pipe);
        void Column((int X, int Z) pipe, (int X, int Z) lane, int height)
        {
            var (p, l) = (Cell(pipe.X, pipe.Z), Cell(lane.X, lane.Z));
            var facing = Side(l.X - p.X, l.Z - p.Z);
            blocks.Add(new PrefabBlock(parts.Pipe, p.X, 0, p.Z, facing));
            var y = level;
            foreach (var w in height == 0 ? [] : AreaStunt.Stack(parts.Walls, height)!)
            {
                blocks.Add(new PrefabBlock(w, p.X, y, p.Z, facing));
                y += AreaStunt.Height(w);
            }
        }

        // The entry road-to-platform piece, driven from its road end; the pipes on the turn's outside.
        blocks.Add(new PrefabBlock(right.Value ? parts.ToRoad : parts.ToRoadMirror, 0, 0, 0, Direction.North));
        for (var z = 0; z < a; z++)
            Column((1, z), (0, z), Math.Min(wall, z));
        var first = Enumerable.Range(0, size).Select(k => (X: 1, Z: a + k)).Concat(Enumerable.Range(1, size - 1).Select(k => (X: 1 - k, Z: a + size - 1))).ToList();
        var corners = parts.UTurn ? new[] { first, [.. first.Select(c => (3 - 2 * size - c.X, c.Z))] } : [first];
        foreach (var cornerCells in corners.Select(c => c.Select(k => Cell(k.X, k.Z)).ToHashSet()))
        {
            var (cx, cz) = (cornerCells.Min(c => c.X), cornerCells.Min(c => c.Z));
            var cornerY = level;
            foreach (var corner in AreaStunt.Stack(parts.Corners, wall)!)
            {
                var fits = Enum.GetValues<Direction>().Where(d => Placement.Transform(corner.Cells, cx, 0, cz, d) is var toWorld
                    && corner.Cells.Select(c => toWorld(c)).Select(c => (c.X, c.Z)).ToHashSet().SetEquals(cornerCells)).ToList();
                if (fits.Count != 1)
                    return (null, $"The corner wall '{corner.Id}' doesn't fit a road wallride's corner.");
                blocks.Add(new PrefabBlock(corner, cx, cornerY, cz, fits[0]));
                cornerY += AreaStunt.Height(corner);
            }
        }
        // Row B, and the exit road-to-platform piece in front of its last two pipes, its road end at the row's far end:
        // driven out of, so the pipes are on the other side looking from it.
        (int X, int Z) exitCell;
        Direction exitSide;
        var exitPiece = right.Value ? parts.ToRoadMirror : parts.ToRoad;
        if (parts.UTurn)
        {
            for (var k = 1; k <= b; k++)
                Column((2 - 2 * size, a - k), (3 - 2 * size, a - k), Math.Min(wall, b - k));
            exitCell = Cell(3 - 2 * size, a - b);
            exitSide = Direction.South;
            blocks.Add(new PrefabBlock(exitPiece, exitCell.X, 0, exitCell.Z, Direction.North));
        }
        else
        {
            for (var k = 1; k <= b; k++)
                Column((2 - size - k, a + size - 1), (2 - size - k, a + size - 2), Math.Min(wall, b - k));
            exitCell = Cell(2 - size - b, a + size - 2);
            exitSide = right.Value ? Direction.East : Direction.West;
            blocks.Add(new PrefabBlock(exitPiece, Math.Min(exitCell.X, Cell(3 - size - b, a + size - 2).X), 0, a + size - 2, Placement.Turn(Direction.North, ((int)exitSide + 2) % 4)));
        }

        // The car's line (decision 149): WallHug off the face from WallOn before the curved wall to WallOff after it, round
        // it at its radius about the corner square's inner corner, and a smooth step from and back to the lane (squeezed
        // where a row is shorter than the move: the road-to-platform pieces and the straight road before and after give the car its room).
        // (the car rides radius-2 corners 0.04 cells off the wall as well: 1.96 cells about the centre in the replays)
        // (a smooth 180°: both corner walls, one half circle about the middle of the U's end)
        var span = parts.UTurn ? Math.PI : Math.PI / 2;
        var quarter = size * span;
        var squeezeIn = Math.Min(1, a / (AreaLayouts.WallOn + AreaLayouts.WallBlend));
        var squeezeOut = Math.Min(1, b / (AreaLayouts.WallOff + AreaLayouts.WallBlend));
        static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * t * (t * (6 * t - 15) + 10);
        double Off(double s) => AreaLayouts.WallHug + (Lane - AreaLayouts.WallHug) * (s < -AreaLayouts.WallOn * squeezeIn
            ? Smooth((-AreaLayouts.WallOn * squeezeIn - s) / (AreaLayouts.WallBlend * squeezeIn))
            : s > quarter + AreaLayouts.WallOff * squeezeOut ? Smooth((s - quarter - AreaLayouts.WallOff * squeezeOut) / (AreaLayouts.WallBlend * squeezeOut)) : 0);
        // The face: row A's outer side x = 2 (z from 0 to a), the curved wall about (2 − size, a), then row B's outer side
        // (a corner: z = a + size, heading −X; a smooth 180°: x = 2 − 2 size, heading −Z).
        (double X, double Z) Point(double s)
        {
            var d = Off(s);
            if (s <= 0)
                return (2 - d, a + s);
            var angle = Math.Min(s, quarter) / size;
            var r = size - d;
            var (x, z) = (2 - size + r * Math.Cos(angle), a + r * Math.Sin(angle));
            var on = Math.Max(0, s - quarter);
            return (x - on * Math.Sin(span), z + on * Math.Cos(span));
        }
        var (from, to) = (-(double)a, quarter + b);
        var count = (int)Math.Ceiling((to - from) / Step);
        var line = new List<(double X, double Z)>(count + 1);
        var (wallFrom, wallTo, rideFrom, rideTo) = (int.MaxValue, -1, int.MaxValue, -1);
        for (var i = 0; i <= count; i++)
        {
            var s = from + (to - from) * i / count;
            var (x, z) = Point(s);
            line.Add((right.Value ? x : 1 - x, z)); // (the mirror of cell c is cell −c, so of a point x it is 1 − x)
            var o = Off(s);
            if (o < Lane - 1e-6)
                (rideFrom, rideTo) = (Math.Min(rideFrom, i), Math.Max(rideTo, i));
            if (o < 1)
                (wallFrom, wallTo) = (Math.Min(wallFrom, i), Math.Max(wallTo, i));
        }

        // The shape: the blocks, and the air the car drives through (every cell under its line, up to the wall's top).
        var top = level + wall - 1;
        var cells = blocks.SelectMany(k => k.Cells).ToHashSet();
        foreach (var (x, z) in line.SkipLast(1)) // (the last point is on the exit's cell side)
            for (var y = 0; y <= top; y++)
                cells.Add(new GridCell((int)Math.Floor(x), y, (int)Math.Floor(z)));
        var exitRoad = new GridCell(exitCell.X, 0, exitCell.Z);
        // Normalised: the smallest x and z 0.
        var (minX, minZ) = (cells.Min(c => c.X), cells.Min(c => c.Z));
        var shifted = blocks.Select(k => k with { X = k.X - minX, Z = k.Z - minZ }).ToList();
        var shapeCells = cells.Select(c => c with { X = c.X - minX, Z = c.Z - minZ }).OrderBy(c => c.Y).ThenBy(c => c.Z).ThenBy(c => c.X).ToList();
        var shape = new CatalogBlock
        {
            Id = id,
            GameName = id,
            Role = BlockRole.Normal,
            Directions = Enum.GetValues<Direction>(),
            Cells = shapeCells,
            Connectors =
            [
                new CatalogConnector(new GridCell(-minX, 0, -minZ), Direction.South, RoadClip(parts.ToRoad), ConnectorFlow.In),
                new CatalogConnector(exitRoad with { X = exitRoad.X - minX, Z = exitRoad.Z - minZ }, exitSide, RoadClip(parts.ToRoad), ConnectorFlow.Out),
            ],
            Sources = [],
        };
        // Room after the wall (decision 150): straight road after the exit piece makes up what the row lacks.
        var room = (int)Math.Ceiling(AreaLayouts.WallOff + AreaLayouts.WallBlend - b - 1e-9);
        return (new PrefabVariant
        {
            When = when,
            Blocks = shifted,
            ConnectorBlocks = [0, shifted.Count - 1],
            Shape = shape,
            Line = [.. line.Select(p => (p.X - minX, p.Z - minZ))],
            // The wall's physics are its corner's (the lowest corner part): radius 2 and 3 are taken at different speeds.
            LineWalls = wallTo >= wallFrom ? [(wallFrom, wallTo, parts.Corners.MinBy(AreaStunt.Height)!.Id)] : null,
            LineRides = rideTo >= rideFrom ? [(Math.Max(0, rideFrom - 1), Math.Min(line.Count - 1, rideTo + 1))] : null,
            Departure = room > 0 ? (room, null) : null,
        }, null);
    }

    /// <summary>The road end type of the road-to-platform piece (its one road end).</summary>
    private static string RoadClip(CatalogBlock toRoad) => toRoad.Connectors.Single().Type;

    private static Direction Side(int dx, int dz) => (dx, dz) switch
    {
        (0, 1) => Direction.North,
        (-1, 0) => Direction.East,
        (0, -1) => Direction.South,
        _ => Direction.West,
    };
}
