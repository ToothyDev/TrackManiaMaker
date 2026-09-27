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
/// that get border pieces when free (<see cref="AreaBorders"/>).
/// </summary>
public sealed record AreaLayout(CatalogArea Area, int Width, int Shift, IReadOnlyList<AreaStep> Path, CatalogBlock Shape, PrefabVariant Variant,
    IReadOnlyList<GridCell> Floor, IReadOnlyList<GridCell> Ring, IReadOnlyList<GridCell> Ends)
{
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
/// and in reverse order down), with the slope border pieces beside each row.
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
            if (step.Floor is { } stripId && !area.Strips.Any(b => b.Id == stripId))
                return (null, $"Path step {i}: '{stripId}' is not a strip block of area '{area.Id}' " +
                    $"(strips: {(area.Strips.Count == 0 ? "none" : string.Join(", ", area.Strips.Select(b => b.Id)))}).");
            if (step.Checkpoint is { } checkpointId && !area.Checkpoints.Any(b => b.Id == checkpointId))
                return (null, $"Path step {i}: '{checkpointId}' is not a checkpoint block of area '{area.Id}' " +
                    $"(checkpoints: {(area.Checkpoints.Count == 0 ? "none" : string.Join(", ", area.Checkpoints.Select(b => b.Id)))}).");
            if (step.Checkpoint is not null && (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Slope is not null))
                return (null, $"Path step {i}: a checkpoint sits on a straight step without a floor or slope of its own.");
            if (step.Slope is not null && area.Slope is null)
                return (null, $"Path step {i}: area '{area.Id}' has no slope pieces.");
            if (step.Slope is not null && (step.Turn != AreaTurn.Straight || step.Floor is not null || step.Cells < 2))
                return (null, $"Path step {i}: a slope is a straight step of at least 2 cells (slope start and end) without a floor of its own.");
            if (step.Turn != AreaTurn.Straight && inside > step.Cells - 2)
                return (null, $"Path step {i}: a {step.Turn.ToString().ToLowerInvariant()} turn of size {step.Cells} is too tight for " +
                    $"{inside} extra cell(s) on its inside; use size {inside + 2} or more.");
        }

        // The line: dense points with their heading and the level of the floor they mark, entry to exit.
        var points = new List<(double X, double Z, int Hx, int Hz, int Level)>();
        var (px, pz, hx, hz, level) = (0.5, 0.0, 0, 1, 0);
        points.Add((px, pz, hx, hz, level));
        // Strips (decision 97): their cells (every row of the step, the band's full width) and where the line reaches them.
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
        (int X, int Z) Across(int k, int j) => ((int)Math.Floor(px + hx * (k + 0.5) + hz * j), (int)Math.Floor(pz + hz * (k + 0.5) - hx * j));
        foreach (var step in path)
        {
            if (step.Turn == AreaTurn.Straight && step.Floor is { } stripId)
            {
                var strip = area.Strips.First(b => b.Id == stripId);
                for (var k = 0; k < step.Cells; k++)
                    for (var j = -right; j <= left; j++)
                        strips[Across(k, j)] = (strip, Side(hx, hz));
                effects.Add((points.Count - 1, strip.Id));
            }
            if (step.Checkpoint is { } checkpointId)
            {
                gates[Across(0, 0)] = (area.Checkpoints.First(b => b.Id == checkpointId), Side(hx, hz));
                gatePoints.Add((points.Count - 1, points.Count - 1 + perCellPoints, checkpointId));
            }
            var levelAfter = level;
            if (step.Slope is { } way)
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
                    levelAfter = y + exit.Cell.Y;
                    knots.Add((points.Count - 1 + (k + 1) * perCell, levelAfter, exit.Incline == Incline.Flat ? Incline.Flat : up ? Incline.Up : Incline.Down));
                }
            }
            if (step.Turn == AreaTurn.Straight)
            {
                var n = (int)Math.Round(step.Cells / Step);
                for (var k = 1; k <= n; k++)
                    points.Add((px + hx * step.Cells * k / (double)n, pz + hz * step.Cells * k / (double)n, hx, hz, k == n ? levelAfter : level));
                (px, pz, level) = (px + hx * step.Cells, pz + hz * step.Cells, levelAfter);
                continue;
            }
            var (sx, sz) = step.Turn == AreaTurn.Left ? (hz, -hx) : (-hz, hx);
            var radius = step.Cells - 0.5;
            var (cx, cz) = (px + radius * sx, pz + radius * sz);
            var m = (int)Math.Ceiling(radius * Math.PI / 2 / Step);
            for (var k = 1; k < m; k++)
            {
                var a = Math.PI / 2 * k / m;
                points.Add((cx - radius * sx * Math.Cos(a) + radius * hx * Math.Sin(a),
                    cz - radius * sz * Math.Cos(a) + radius * hz * Math.Sin(a), hx, hz, level));
            }
            (px, pz, hx, hz) = (cx + radius * hx, cz + radius * hz, sx, sz);
            points.Add((px, pz, hx, hz, level));
        }

        // The band: offsets across the line (left positive) from each point but the two ends,
        // which lie on cell sides. Each flat cell at the level of the point that marks it; the
        // slope rows are the slope's.
        var levels = new Dictionary<(int X, int Z), int>();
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
        for (var i = 1; i + 1 < points.Count; i++)
        {
            var (x, z, dx, dz, y) = points[i];
            Mark(((int)Math.Floor(x), (int)Math.Floor(z)), y);
            if (i % BandEvery != 0)
                continue;
            var (nx, nz) = Normal(points[i - 1], points[i + 1], dx, dz);
            for (var k = 0; k <= across; k++)
            {
                var o = from + (to - from) * k / across;
                Mark(((int)Math.Floor(x + nx * o), (int)Math.Floor(z + nz * o)), y);
            }
        }
        if (clash is not null)
            return (null, clash);

        var exitCell = ((int)Math.Floor(px - 0.5 * hx), (int)Math.Floor(pz - 0.5 * hz));
        var exitSide = Side(hx, hz);
        bool IsFloor((int X, int Z) c) => levels.ContainsKey(c) || slopes.ContainsKey(c);
        if (IsFloor((0, -1)) || IsFloor(Neighbour(exitCell, hx, hz)))
            return (null, "The path runs back into the area's own entry or exit.");
        if (slopeRing.Keys.Where(IsFloor).ToList() is [var covered, ..])
            return (null, $"The path runs over the border beside its own slope at ({covered.X}, {covered.Z}).");

        // Flat floor for the border pieces: the flat cells and the slopes' flat rows.
        foreach (var (c, y) in levels)
            flatLevel[c] = y;
        var (ring, ends, error) = area.Border is not null ? Ring(levels, flatLevel, slopes, slopeRing, left, right, exitCell, level, hx, hz) : ([], [], null);
        if (error is not null)
            return (null, error);

        if (gates.Keys.Where(slopes.ContainsKey).ToList() is [var sloped, ..])
            return (null, $"The path runs a slope over its own checkpoint at ({sloped.X}, {sloped.Z}).");
        var ordered = levels.Keys.Concat(slopes.Keys).OrderBy(c => c.Z).ThenBy(c => c.X).ToList();
        IEnumerable<GridCell> Column((int X, int Z) c, int from, int to) => Enumerable.Range(from, to - from + 1).Select(y => new GridCell(c.X, y, c.Z));
        var shapeCells = ordered.SelectMany(c => slopes.TryGetValue(c, out var b)
                ? Column(c, b.Y, b.Y + b.Block.Cells.Max(k => k.Y) + area.Clearance)
                : Column(c, levels[c], levels[c] + Math.Max(area.Clearance, gates.TryGetValue(c, out var gate) ? gate.Block.Cells.Max(k => k.Y) : 0)))
            .Concat(ring.SelectMany(c => Column((c.X, c.Z), c.Y, c.Y + area.Clearance)))
            .Concat(slopeRing.OrderBy(r => r.Key.Z).ThenBy(r => r.Key.X).SelectMany(r => Column(r.Key, r.Value.Border.Y, r.Value.Top)))
            .ToList();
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
        var floor = ordered.Select(c => slopes.TryGetValue(c, out var slopeBlock) ? slopeBlock
            : gates.TryGetValue(c, out var gate) ? new PrefabBlock(gate.Block, c.X, levels[c], c.Z, gate.Direction)
            : strips.TryGetValue(c, out var strip) ? new PrefabBlock(strip.Block, c.X, levels[c], c.Z, strip.Direction)
            : new PrefabBlock(area.Floor, c.X, levels[c], c.Z, Direction.North));
        var borders = slopeRing.OrderBy(r => r.Key.Z).ThenBy(r => r.Key.X).Select(r => r.Value.Border);

        // The line keeps every LineEvery-th point, the last one, the slopes' row boundaries and the checkpoints' cell sides.
        var marks = knots.Select(k => k.Point).Concat(gatePoints.SelectMany(g => new[] { g.From, g.To })).ToHashSet();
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
            Blocks = [.. floor, .. borders],
            ConnectorBlocks = [ordered.IndexOf((0, 0)), ordered.IndexOf(exitCell)],
            Shape = shape,
            Line = [.. kept.Select(i => (points[i].X, points[i].Z))],
            LineEffects = effects.Count == 0 ? null : [.. effects.Select(e => (KeptAt(e.Point), e.Block))],
            LineKnots = knots.Count == 0 ? null : [.. knots.Select(k => (KeptAt(k.Point), k.Level, k.Incline))],
            LineGates = gatePoints.Count == 0 ? null : [.. gatePoints.Select(g => (KeptAt(g.From), KeptAt(g.To), g.Block))],
        };
        return (new AreaLayout(area, width, shift, path, shape, variant,
            [.. flatLevel.OrderBy(f => f.Key.Z).ThenBy(f => f.Key.X).Select(f => new GridCell(f.Key.X, f.Value, f.Key.Z))], ring, ends), null);
    }

    /// <summary>
    /// The border ring's cells (task 8.6, decision 95), each at the level of the floor it
    /// touches: every cell touching the floor, sides or corners, except the row behind the entry
    /// and the row beyond the exit (corners included), where the neighbouring pieces join —
    /// those are the <c>ends</c> (at the entry's and the exit's level), closed later where free
    /// (<see cref="AreaBorders.Place"/>) — and the cells beside a slope, which get the slope's
    /// own border pieces. A cell the floor surrounds on three sides or two opposite ones (a
    /// one-cell notch) becomes flat floor itself: <paramref name="levels"/> gets it.
    /// </summary>
    private static (List<GridCell> Ring, List<GridCell> Ends, string? Error) Ring(Dictionary<(int X, int Z), int> levels, Dictionary<(int X, int Z), int> flatLevel,
        Dictionary<(int X, int Z), PrefabBlock> slopes, Dictionary<(int X, int Z), (PrefabBlock, int)> slopeRing,
        int left, int right, (int X, int Z) exitCell, int exitLevel, int hx, int hz)
    {
        var ends = new List<GridCell>();
        for (var k = -right - 1; k <= left + 1; k++)
        {
            ends.Add(new GridCell(k, 0, -1));
            ends.Add(new GridCell(exitCell.X + hx + k * hz, exitLevel, exitCell.Z + hz - k * hx));
        }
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
                    if ((c.X + dx, c.Z + dz) is var n && !IsFloor(n) && !open.Contains(n) && !slopeRing.ContainsKey(n))
                        around.Add(n);
            var ring = around.ToList();
            ring.Sort((a, b) => a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
            var notches = ring.FindAll(c => AreaBorders.IsNotch(c, IsFloor));
            if (notches.Count == 0)
            {
                var cells = new List<GridCell>(ring.Count);
                foreach (var c in ring)
                {
                    touching.Clear();
                    foreach (var (dx, dz) in AroundOffsets)
                        if (flatLevel.TryGetValue((c.X + dx, c.Z + dz), out var y) && !touching.Contains(y))
                            touching.Add(y);
                    if (touching.Count != 1)
                        return ([], [], touching.Count == 0
                            ? $"The border cell ({c.X}, {c.Z}) touches only the middle of a slope."
                            : $"The border cell ({c.X}, {c.Z}) touches floor at different levels ({string.Join(", ", touching)}).");
                    cells.Add(new GridCell(c.X, touching[0], c.Z));
                }
                return (cells, [.. ends.DistinctBy(c => (c.X, c.Z)).Where(c => !IsFloor((c.X, c.Z)))], null);
            }
            foreach (var n in notches)
            {
                var beside = Enum.GetValues<Direction>().Select(d => AreaBorders.Beside(n, d)).Where(IsFloor).ToList();
                if (beside.Any(slopes.ContainsKey) || beside.Select(b => levels[b]).Distinct().Count() != 1)
                    return ([], [], $"The band leaves a one-cell notch at ({n.X}, {n.Z}) beside a slope or between two levels.");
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

    private static (int, int) Neighbour((int X, int Z) c, int hx, int hz) => (c.X + hx, c.Z + hz);

    private static Direction Side(int hx, int hz) => (hx, hz) switch
    {
        (0, 1) => Direction.North,
        (-1, 0) => Direction.East,
        (0, -1) => Direction.South,
        _ => Direction.West,
    };
}
