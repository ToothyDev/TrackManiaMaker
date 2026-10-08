using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Building;

/// <summary>
/// Where a track switches the camera to first person and back (task 10.11, decision 173), as the user's maps do it: a
/// "CamChange" clip (the game camera set to the car's inside view) triggered in the cells before and through every
/// stunt, and an empty "CamReset" clip in the cells right after it, which ends the first clip (back to the player's
/// own camera). A stunt is a prefab piece (a loop, a road wallride or pipe loop) or, in an area, a walled turn, a pipe
/// loop or a turnaround (the line's walls and rides) or any part of the line running beside the area's quarter pipes.
/// The triggers cover the whole stunt, not only the line: every cell of its quarter pipes, walls and loop parts (the
/// whole prefab) and one cell above them, the line's cells and those beside them, so a car off the line still passes them.
/// </summary>
public static class CameraTriggers
{
    /// <summary>How far before a stunt the camera switches to first person, in cells along the line.</summary>
    public const double LeadCells = 2;

    /// <summary>How far after a stunt the cells that switch it back reach, in cells along the line.</summary>
    public const double TailCells = 1.5;

    /// <summary>Stunts closer than this (cells along the line) are one: the camera stays first person between them.</summary>
    public const double JoinCells = 6;

    public const string FirstPersonClip = "CamChange";
    public const string ResetClip = "CamReset";

    /// <param name="expanded">The track's blocks (prefabs expanded, without the areas' border pieces).</param>
    /// <param name="stunts">Per piece, its area's stunt parts (null = not an area or none).</param>
    /// <param name="spaces">Per piece, the cells it takes (its placed shape: a prefab's blocks and the air between them).</param>
    public static IReadOnlyList<CameraClip> Place(TrackSpec spec, DrivingLine line, IReadOnlyList<ExpandedBlock> expanded,
        IReadOnlyList<AreaStunt?> stunts, IReadOnlyList<IReadOnlyList<GridCell>> spaces, PhysicsTable physics, CatalogGrid grid)
    {
        var width = physics.CellWidth.Value;
        var height = physics.CellHeight.Value;
        var isPrefab = spec.Pieces.Select(p => p.Prefab is not null).ToArray();
        var stuntIds = stunts.Select(StuntIds).ToArray();

        // The cells of every stunt part, and whose piece they are: a prefab's whole space, an area's stunt blocks.
        var stuntCells = new Dictionary<GridCell, int>();
        for (var i = 0; i < spaces.Count; i++)
            if (isPrefab[i])
                foreach (var c in spaces[i])
                    stuntCells.TryAdd(c, i);
        foreach (var b in expanded)
            if (isPrefab[b.PieceIndex] || stuntIds[b.PieceIndex]?.Contains(b.Block.Id) == true)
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

        // Stunts in driving order, joined where the gap between them is too short to switch back and forth (JoinCells).
        var lead = LeadCells * width;
        var tail = TailCells * width;
        var spans = new List<(int First, int Last)>();
        for (var i = 0; i < points.Count; i++)
        {
            if (!stunt[i])
                continue;
            var last = i;
            while (last + 1 < points.Count && stunt[last + 1])
                last++;
            if (spans.Count > 0 && points[i].S - points[spans[^1].Last].S <= JoinCells * width)
                spans[^1] = (spans[^1].First, last);
            else
                spans.Add((i, last));
            i = last;
        }
        if (spans.Count == 0)
            return [];

        // Which points the first-person cells are for (lead + stunt) and which the reset cells (the tail).
        var on = new bool[points.Count];
        var off = new bool[points.Count];
        foreach (var (first, last) in spans)
            for (var i = 0; i < points.Count; i++)
            {
                var s = points[i].S;
                if (s >= points[first].S - lead && s <= points[last].S)
                    on[i] = true;
                else if (s > points[last].S && s <= points[last].S + tail)
                    off[i] = true;
            }

        var onCells = new HashSet<GridCell>();
        for (var i = 0; i < points.Count; i++)
            if (on[i])
                foreach (var n in Around(cells[i], vertical: false))
                    AddWithAbove(onCells, n);
        // The stunts' whole parts: those beside the line's stunt points, and every part touching them (a row of quarter
        // pipes, a wall stacked on them, the loop's other parts, the rest of a prefab's space).
        var seen = new HashSet<GridCell>();
        var queue = new Queue<GridCell>();
        for (var i = 0; i < points.Count; i++)
            if (stunt[i])
                foreach (var n in Around(cells[i], vertical: true))
                    if (stuntCells.TryGetValue(n, out var piece) && piece == points[i].Piece && seen.Add(n))
                        queue.Enqueue(n);
        while (queue.TryDequeue(out var c))
        {
            AddWithAbove(onCells, c);
            foreach (var n in Around(c, vertical: true))
                if (stuntCells.TryGetValue(n, out var piece) && piece == stuntCells[c] && seen.Add(n))
                    queue.Enqueue(n);
        }
        // Where the car drives outside the stunts, the camera must not switch.
        for (var i = 0; i < points.Count; i++)
            if (!on[i])
            {
                onCells.Remove(cells[i]);
                onCells.Remove(cells[i] with { Y = cells[i].Y + 1 });
            }

        var offCells = new HashSet<GridCell>();
        for (var i = 0; i < points.Count; i++)
            if (off[i])
                foreach (var n in Around(cells[i], vertical: false))
                    if (!onCells.Contains(n))
                        AddWithAbove(offCells, n, onCells);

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
