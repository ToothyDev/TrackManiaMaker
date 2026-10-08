using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Building;

/// <summary>
/// Where a track switches the camera to first person and back (task 10.11, decisions 173 and 174), as the user's maps do
/// it: a "CamChange" clip (the game camera set to the car's inside view, kept playing) triggered on a strip at every
/// stunt's entrance, and an empty "CamReset" clip in the cells right after it, which ends the first clip (back to the
/// player's own camera). A stunt is a prefab piece (a loop, a road wallride or pipe loop) or, in an area, a walled turn, a
/// pipe loop or a turnaround (the line's walls and rides) or any part of the line running beside the area's quarter pipes.
/// The first-person cells lie on top of the row of quarter pipes the car meets first (the whole row), as in the user's maps; a stunt without any (a road loop) gets a short strip of the line's cells at its entrance instead.
/// </summary>
public static class CameraTriggers
{
    /// <summary>How far before a stunt its run-up strip starts, in cells along the line.</summary>
    public const double LeadCells = 2;

    /// <summary>How far after a stunt the cells that switch it back reach, in cells along the line.</summary>
    public const double TailCells = 1.5;

    /// <summary>How far after a stunt the reset cells may move on when its space covers the nearer ones (cells).</summary>
    public const double MaxTailCells = 6;

    /// <summary>How far beside the line (cells) a quarter pipe counts as met (a walled turn's lane runs 2 cells from its row).</summary>
    public const int PipeReach = 2;

    /// <summary>Stunts closer than this (cells along the line) are one: the camera stays first person between them.</summary>
    public const double JoinCells = 6;

    public const string FirstPersonClip = "CamChange";
    public const string ResetClip = "CamReset";

    /// <param name="expanded">The track's blocks (prefabs expanded, without the areas' border pieces).</param>
    /// <param name="stunts">Per piece, its area's stunt parts (null = not an area or none).</param>
    /// <param name="spaces">Per piece, the cells it takes (its placed shape: a prefab's blocks and the air between them).</param>
    /// <param name="pipes">The quarter pipes' block ids (the catalog's area stunts' pipes, which the road prefabs use too).</param>
    public static IReadOnlyList<CameraClip> Place(TrackSpec spec, DrivingLine line, IReadOnlyList<ExpandedBlock> expanded,
        IReadOnlyList<AreaStunt?> stunts, IReadOnlyList<IReadOnlyList<GridCell>> spaces, IReadOnlySet<string> pipes, PhysicsTable physics, CatalogGrid grid)
    {
        var width = physics.CellWidth.Value;
        var height = physics.CellHeight.Value;
        var isPrefab = spec.Pieces.Select(p => p.Prefab is not null).ToArray();
        var stuntIds = stunts.Select(StuntIds).ToArray();

        // The cells of the areas' stunt parts, and whose piece they are.
        var stuntCells = new Dictionary<GridCell, int>();
        foreach (var b in expanded)
            if (stuntIds[b.PieceIndex]?.Contains(b.Block.Id) == true)
                foreach (var c in Placement.Place(b.Block, b.X, b.Y, b.Z, b.Direction).Cells)
                    stuntCells.TryAdd(c, b.PieceIndex);

        var points = line.Points;
        var cells = points.Select(p => new GridCell((int)Math.Floor(p.X / width), (int)Math.Floor(p.Height / height), (int)Math.Floor(p.Z / width))).ToArray();
        bool NearStunt(int i)
        {
            foreach (var n in Around(cells[i], vertical: true))
                if (stuntCells.TryGetValue(n, out var piece) && piece == points[i].Piece)
                    return true;
            return false;
        }
        var stunt = points.Select((p, i) => isPrefab[p.Piece] || p.Wall is not null || p.Ride || NearStunt(i)).ToArray();

        // Stunts in driving order, each one's run of points, and those joined where the gap between them is too short to
        // switch back and forth (JoinCells): a reset only after a joined stretch.
        var lead = LeadCells * width;
        var tail = TailCells * width;
        var runs = new List<(int First, int Last)>();
        var spans = new List<(int First, int Last)>();
        for (var i = 0; i < points.Count; i++)
        {
            if (!stunt[i])
                continue;
            var last = i;
            while (last + 1 < points.Count && stunt[last + 1])
                last++;
            runs.Add((i, last));
            if (spans.Count > 0 && points[i].S - points[spans[^1].Last].S <= JoinCells * width)
                spans[^1] = (spans[^1].First, last);
            else
                spans.Add((i, last));
            i = last;
        }
        if (spans.Count == 0)
            return [];

        // Where each stunt switches to first person (decision 174), as the user's maps do: a line of cells on top of the row
        // of quarter pipes the car meets first (the line passing within PipeReach cells), the whole row; where it meets none
        // (a road loop), the line's cells from a cell before the stunt to a cell into it, and those beside them. The clip
        // keeps playing, so that is enough; every stunt gets its own, in case the car comes back from a checkpoint between
        // two of a joined stretch.
        var pipeCells = new Dictionary<GridCell, int>();
        foreach (var b in expanded)
            if (pipes.Contains(b.Block.Id))
                foreach (var c in Placement.Place(b.Block, b.X, b.Y, b.Z, b.Direction).Cells)
                    if (c.Y == b.Y)
                        pipeCells.TryAdd(c, b.PieceIndex);
        var onCells = new HashSet<GridCell>();
        foreach (var (first, last) in runs)
        {
            GridCell? met = null;
            for (var i = first; i <= last && met is null; i++)
                for (var dz = -PipeReach; dz <= PipeReach && met is null; dz++)
                    for (var dx = -PipeReach; dx <= PipeReach && met is null; dx++)
                        for (var dy = -1; dy <= 1 && met is null; dy++)
                        {
                            var c = new GridCell(cells[i].X + dx, cells[i].Y + dy, cells[i].Z + dz);
                            if (pipeCells.TryGetValue(c, out var piece) && piece == points[i].Piece)
                                met = c;
                        }
            if (met is { } start)
            {
                // The whole row: the pipes joined to it side by side at its level.
                var row = new HashSet<GridCell> { start };
                var queue = new Queue<GridCell>([start]);
                while (queue.TryDequeue(out var c))
                    foreach (var n in new[] { c with { X = c.X + 1 }, c with { X = c.X - 1 }, c with { Z = c.Z + 1 }, c with { Z = c.Z - 1 } })
                        if (pipeCells.TryGetValue(n, out var piece) && piece == pipeCells[start] && row.Add(n))
                            queue.Enqueue(n);
                foreach (var c in row)
                    onCells.Add(c with { Y = c.Y + 1 });
            }
            // The run-up (decision 175: the user found the pipes alone a little late; the maps lay 1–2 cells of it): the line's
            // cells from LeadCells before the stunt to its start (a cell into it where it has no quarter pipes) and one level up.
            var into = met is null ? width : 0;
            for (var i = 0; i < points.Count; i++)
                if (points[i].S >= points[first].S - lead && points[i].S <= points[first].S + into)
                    AddWithAbove(onCells, cells[i]);
        }

        // The stretches the camera is first person on (lead + stunts).
        var covered = new bool[points.Count];
        foreach (var (first, last) in spans)
            for (var i = 0; i < points.Count; i++)
                if (points[i].S >= points[first].S - lead && points[i].S <= points[last].S)
                    covered[i] = true;

        // Where the car drives outside the stunts, the camera must not switch.
        for (var i = 0; i < points.Count; i++)
            if (!covered[i])
            {
                onCells.Remove(cells[i]);
                onCells.Remove(cells[i] with { Y = cells[i].Y + 1 });
            }

        // The reset cells, as the maps lay them (on the exit pipe or a cell past it, at the car's level): the line's cells
        // after each stretch and one level up, but never in a stunt's space (decision 175: a loop reaches over the line
        // after it, and the car flew through the reset mid-loop): not in a column of a stunt part or prefab from a level
        // below it to a level above it, and a cell away from any first-person cell (the next stunt's run-up may lie right
        // after one). Where that leaves none, further on.
        var blocked = onCells.SelectMany(c => Around(c, vertical: true)).ToHashSet();
        foreach (var column in stuntCells.Keys.Concat(Enumerable.Range(0, spaces.Count).Where(i => isPrefab[i]).SelectMany(i => spaces[i]))
            .GroupBy(c => (c.X, c.Z)))
            for (var y = column.Min(c => c.Y) - 1; y <= column.Max(c => c.Y) + 1; y++)
                blocked.Add(new GridCell(column.Key.X, y, column.Key.Z));
        var offCells = new HashSet<GridCell>();
        foreach (var (_, last) in spans)
            for (var reach = tail; reach <= MaxTailCells * width; reach += width)
            {
                var found = new HashSet<GridCell>();
                for (var i = last + 1; i < points.Count && points[i].S <= points[last].S + reach; i++)
                    AddWithAbove(found, cells[i], blocked);
                if (found.Count == 0)
                    continue;
                offCells.UnionWith(found);
                break;
            }

        return
        [
            new CameraClip(FirstPersonClip, FirstPerson: true, Sorted(onCells, grid)),
            new CameraClip(ResetClip, FirstPerson: false, Sorted(offCells, grid)),
        ];
    }

    private static HashSet<string>? StuntIds(AreaStunt? stunt)
    {
        if (stunt is null)
            return null;
        HashSet<string> ids = [stunt.Pipe.Id, .. stunt.Walls.Select(b => b.Id), .. stunt.Corners.Select(b => b.Id), .. stunt.Signs.Select(b => b.Id)];
        if (stunt.Top is { } top)
            ids.Add(top.Id);
        if (stunt.Gap is { } gap)
        {
            ids.Add(gap.Pipe.Id);
            ids.Add(gap.Road.Id);
            if (gap.Ramp is { } ramp)
                ids.Add(ramp.Id);
        }
        return ids;
    }

    /// <summary>The cell and those beside it (and, <paramref name="vertical"/>, above and below), in a fixed order.</summary>
    private static IEnumerable<GridCell> Around(GridCell c, bool vertical)
    {
        var levels = vertical ? 1 : 0;
        for (var dy = -levels; dy <= levels; dy++)
            for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                    yield return new GridCell(c.X + dx, c.Y + dy, c.Z + dz);
    }

    /// <summary>The cell and the one above it (the car rides on a block's top, in the cell above it).</summary>
    private static void AddWithAbove(HashSet<GridCell> cells, GridCell c, HashSet<GridCell>? except = null)
    {
        foreach (var cell in new[] { c, c with { Y = c.Y + 1 } })
            if (except?.Contains(cell) != true)
                cells.Add(cell);
    }

    private static IReadOnlyList<GridCell> Sorted(HashSet<GridCell> cells, CatalogGrid grid) =>
        [.. cells.Where(c => c.X >= 0 && c.X < grid.SizeX && c.Y >= 0 && c.Y < grid.SizeY && c.Z >= 0 && c.Z < grid.SizeZ)
            .OrderBy(c => c.Y).ThenBy(c => c.Z).ThenBy(c => c.X)];
}
