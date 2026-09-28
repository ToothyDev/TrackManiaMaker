using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Areas;

/// <summary>Which border piece a cell beside the floor gets (decision 95).</summary>
public enum BorderPiece
{
    /// <summary>Floor on one side (the piece's North).</summary>
    Straight,

    /// <summary>Floor on two neighbouring sides (the piece's North and West).</summary>
    InnerCorner,

    /// <summary>Floor only diagonally (beyond the piece's North-East corner).</summary>
    OuterCorner,
}

/// <summary>
/// The border ring around platform areas (task 8.6, decision 95), as in the user's maps: a
/// piece in each cell touching the floor, facing it. Each area reserves the ring beside its
/// sides (<see cref="AreaLayout.Ring"/>); which piece goes where is decided for the whole
/// track at once, from the floor of all areas together, so that where two areas of different
/// widths meet (or an area meets a narrow piece) the rows at their ends are closed too
/// (<see cref="AreaLayout.Ends"/>, wherever those cells are free) and the corners fit.
/// </summary>
public static class AreaBorders
{
    /// <summary>
    /// The piece for a cell beside the floor, turned to face it, or null when it touches no
    /// floor or only in a way no piece fits (then <see cref="IsNotch"/> or several diagonals).
    /// </summary>
    public static (BorderPiece Piece, Direction Direction)? Choose((int X, int Z) cell, Func<(int X, int Z), bool> isFloor)
    {
        var floor = FloorSides(cell, isFloor);
        if (floor.Count == 1)
            return (BorderPiece.Straight, floor[0]);
        if (floor.Count == 2 && floor[1] != Placement.Opposite(floor[0]))
            // The inner corner has the floor North and West: turned so that West lands on the
            // first of the two sides clockwise.
            return (BorderPiece.InnerCorner, Placement.Turn(floor[0], 3) == floor[1] ? floor[0] : floor[1]);
        if (floor.Count > 0)
            return null;
        // Only diagonal floor: the outer corner has it beyond its North-East corner.
        var corners = Enum.GetValues<Direction>().Where(d => isFloor(Beside(Beside(cell, d), Placement.Turn(d, 1)))).ToList();
        return corners.Count == 1 ? (BorderPiece.OuterCorner, corners[0]) : null;
    }

    /// <summary>A cell the floor surrounds on three sides or two opposite ones: no border piece fits, it becomes floor.</summary>
    public static bool IsNotch((int X, int Z) cell, Func<(int X, int Z), bool> isFloor) =>
        FloorSides(cell, isFloor) is var f && (f.Count >= 3 || f.Count == 2 && f[1] == Placement.Opposite(f[0]));

    /// <summary>
    /// The border blocks of a track's areas (the flat ones: a slope's own border is part of its
    /// area's blocks). <paramref name="areas"/>: each area piece's index, layout and spec piece; <paramref name="occupied"/>: every cell any piece covers. A cell of an
    /// area's ring always gets its piece (it is the area's own); a cell at an area's end only when
    /// it and the levels above it are free and inside the map. Cells where no piece fits become
    /// floor when free (a notch the seam between two areas makes).
    /// </summary>
    public static IReadOnlyList<ExpandedBlock> Place(IReadOnlyList<(int Index, AreaLayout Layout, SpecPiece Piece)> areas, ISet<GridCell> occupied, CatalogGrid grid)
    {
        // Floor per level (world y), of all areas: a seam is judged from both sides.
        var floor = new Dictionary<int, HashSet<(int, int)>>();
        var candidates = new List<(int Index, CatalogArea Area, int Y, (int X, int Z) Cell, bool Own)>();
        var seen = new HashSet<(int, int, int)>();
        // Every area's own ring before any end: an end cell may be a neighbour's ring cell.
        foreach (var own in new[] { true, false })
            foreach (var (index, layout, piece) in areas)
            {
                var toWorld = Placement.Transform(layout.Shape.Cells, piece.X, piece.Y, piece.Z, piece.Direction);
                if (own)
                    foreach (var c in layout.Floor.Select(toWorld))
                    {
                        if (!floor.TryGetValue(c.Y, out var level))
                            floor[c.Y] = level = [];
                        level.Add((c.X, c.Z));
                    }
                if (layout.Area.Border is null)
                    continue;
                foreach (var c in (own ? layout.Ring : layout.Ends).Select(toWorld))
                    if (seen.Add((c.X, c.Y, c.Z)))
                        candidates.Add((index, layout.Area, c.Y, (c.X, c.Z), own));
            }
        foreach (var c in candidates)
            floor.TryAdd(c.Y, []);

        bool Free((int Index, CatalogArea Area, int Y, (int X, int Z) Cell, bool Own) c) =>
            c.Own || (c.Cell.X >= 0 && c.Cell.X < grid.SizeX && c.Cell.Z >= 0 && c.Cell.Z < grid.SizeZ && c.Y + c.Area.Clearance < grid.SizeY
                && Enumerable.Range(0, c.Area.Clearance + 1).All(dy => !occupied.Contains(new GridCell(c.Cell.X, c.Y + dy, c.Cell.Z))));
        var usable = candidates.Where(Free).ToList();

        // Notches first (they change which pieces fit around them), until none are left.
        var filled = new List<(int Index, CatalogArea Area, int Y, (int X, int Z) Cell, bool Own)>();
        while (usable.Where(c => !floor[c.Y].Contains(c.Cell) && IsNotch(c.Cell, floor[c.Y].Contains)).ToList() is { Count: > 0 } notches)
            foreach (var n in notches)
            {
                floor[n.Y].Add(n.Cell);
                filled.Add(n);
            }

        var blocks = new List<ExpandedBlock>();
        foreach (var f in filled)
            blocks.Add(new ExpandedBlock(f.Index, null, f.Area.Floor, f.Cell.X, f.Y, f.Cell.Z, Direction.North));

        // Curved pieces (task 8.10, decision 120), the largest first, wherever the floor around them
        // has their shape; their cells are the ring's (or free cells behind it) and get nothing else.
        var byCell = usable.ToDictionary(c => (c.Y, c.Cell.X, c.Cell.Z));
        var claimed = new HashSet<(int Y, int X, int Z)>();
        bool FreeCell(CatalogArea area, int y, (int X, int Z) c) =>
            c.X >= 0 && c.X < grid.SizeX && c.Z >= 0 && c.Z < grid.SizeZ && y + area.Clearance < grid.SizeY
            && Enumerable.Range(0, area.Clearance + 1).All(dy => !occupied.Contains(new GridCell(c.X, y + dy, c.Z)));
        bool TryCurve((int Index, CatalogArea Area, int Y, (int X, int Z) Cell, bool Own) c, BorderCurve curve)
        {
            var own = curve.Block.Cells.Select(u => (u.X, u.Z)).Distinct().ToList();
            foreach (var d in Enum.GetValues<Direction>())
                foreach (var anchor in own)
                {
                    // The piece turned to face d, with its cell `anchor` on the candidate cell.
                    var t = Turned(anchor, d);
                    (int X, int Z) World((int X, int Z) local)
                    {
                        var w = Turned(local, d);
                        return (c.Cell.X - t.X + w.X, c.Cell.Z - t.Z + w.Z);
                    }
                    var cells = own.Select(World).ToList();
                    if (!curve.Floor.All(l => floor[c.Y].Contains(World(l))) || curve.Open.Any(l => floor[c.Y].Contains(World(l)))
                        || cells.Any(w => floor[c.Y].Contains(w) || claimed.Contains((c.Y, w.X, w.Z))
                            || !byCell.ContainsKey((c.Y, w.X, w.Z)) && !FreeCell(c.Area, c.Y, w)))
                        continue;
                    foreach (var w in cells)
                        claimed.Add((c.Y, w.X, w.Z));
                    blocks.Add(new ExpandedBlock(c.Index, null, curve.Block, cells.Min(w => w.X), c.Y, cells.Min(w => w.Z), d));
                    return true;
                }
            return false;
        }
        var mostCurves = usable.Select(c => c.Area.Border!.Curves?.Count ?? 0).DefaultIfEmpty().Max();
        for (var k = 0; k < mostCurves; k++)
            foreach (var c in usable.OrderBy(c => c.Y).ThenBy(c => c.Cell.Z).ThenBy(c => c.Cell.X))
                if (c.Area.Border!.Curves is { } curves && k < curves.Count && !claimed.Contains((c.Y, c.Cell.X, c.Cell.Z)) && !floor[c.Y].Contains(c.Cell))
                    TryCurve(c, curves[k]);

        // The rest cell by cell; along a 45° stair step the diagonal pieces (decision 120): an inner
        // corner whose wall turns again right beside it (floor not beyond either arm), and an outer
        // corner beside such a diagonal inner piece.
        var chosen = new Dictionary<(int Y, int X, int Z), (BorderPiece Piece, Direction Direction, bool Diagonal)>();
        foreach (var c in usable)
        {
            if (claimed.Contains((c.Y, c.Cell.X, c.Cell.Z)) || floor[c.Y].Contains(c.Cell) || Choose(c.Cell, floor[c.Y].Contains) is not { } choice)
                continue;
            var diagonal = choice.Piece == BorderPiece.InnerCorner && c.Area.Border!.DiagIn is not null
                && (!floor[c.Y].Contains(Beside(Beside(c.Cell, choice.Direction), Placement.Turn(choice.Direction, 1)))
                    || !floor[c.Y].Contains(Beside(Beside(c.Cell, Placement.Opposite(choice.Direction)), Placement.Turn(choice.Direction, 3))));
            chosen[(c.Y, c.Cell.X, c.Cell.Z)] = (choice.Piece, choice.Direction, diagonal);
        }
        foreach (var c in usable)
        {
            if (!chosen.TryGetValue((c.Y, c.Cell.X, c.Cell.Z), out var choice))
                continue;
            var border = c.Area.Border!;
            bool DiagonalBeside(Direction side) => chosen.TryGetValue((c.Y, Beside(c.Cell, side).X, Beside(c.Cell, side).Z), out var n) && n.Diagonal;
            var block = choice.Piece switch
            {
                BorderPiece.Straight => border.Straight,
                BorderPiece.InnerCorner => choice.Diagonal ? border.DiagIn! : border.InnerCorner,
                _ => border.DiagOut is { } diagOut && (DiagonalBeside(choice.Direction) || DiagonalBeside(Placement.Turn(choice.Direction, 1))) ? diagOut : border.OuterCorner,
            };
            blocks.Add(new ExpandedBlock(c.Index, null, block, c.Cell.X, c.Y, c.Cell.Z, choice.Direction));
        }
        return blocks;
    }

    /// <summary>A cell of a piece's own frame (facing North) turned to face <paramref name="d"/>, around (0, 0).</summary>
    private static (int X, int Z) Turned((int X, int Z) c, Direction d)
    {
        var (x, z) = c;
        for (var i = 0; i < (int)d; i++)
            (x, z) = (-z, x);
        return (x, z);
    }

    /// <summary>
    /// Area floor right beside a slope's border wall (task 8.11): each pair of a flat floor or
    /// strip or checkpoint block of any area and a slope border block with that floor on one of its four
    /// sides, at a level the wall covers. A slope's border wall lines only its own slope row;
    /// flat floor beside it (e.g. a narrower area joining a wider slope off-centre, so that its
    /// floor runs into the wall's end) has an open edge there: the car can drive off behind the
    /// wall. Inside one area this can't happen (the rows before and after a slope are as wide as
    /// it), so it is a seam between two pieces. Blocks: a track's placed blocks, any order.
    /// </summary>
    public static IEnumerable<(ExpandedBlock Floor, ExpandedBlock Wall)> FloorBesideSlopeWalls(IEnumerable<ExpandedBlock> blocks, IReadOnlyList<CatalogArea> areas)
    {
        var (floor, walls) = FloorAndSlopeWalls(blocks, areas);
        var at = floor.ToLookup(b => (b.X, b.Z));
        foreach (var wall in walls.OrderBy(b => b.PieceIndex).ThenBy(b => b.Z).ThenBy(b => b.X).ThenBy(b => b.Y))
            foreach (var d in Enum.GetValues<Direction>())
                foreach (var f in at[Beside((wall.X, wall.Z), d)].Where(f => Covers(wall, f.Y)))
                    yield return (f, wall);
    }

    /// <summary>The blocks among <paramref name="blocks"/> that are area floor (flat floor, strips or checkpoints) and slope border walls.</summary>
    public static (List<ExpandedBlock> Floor, List<ExpandedBlock> Walls) FloorAndSlopeWalls(IEnumerable<ExpandedBlock> blocks, IReadOnlyList<CatalogArea> areas)
    {
        var floorIds = areas.SelectMany(a => a.Strips.Concat(a.Checkpoints).Prepend(a.Floor)).Select(b => b.Id).ToHashSet();
        var wallIds = areas.Select(a => a.Slope?.Border).OfType<SlopeBorder>()
            .SelectMany(w => new[] { w.StartLeft, w.StartRight, w.StraightLeft, w.StraightRight, w.EndLeft, w.EndRight })
            .Select(b => b.Id).ToHashSet();
        var (floor, walls) = (new List<ExpandedBlock>(), new List<ExpandedBlock>());
        foreach (var b in blocks)
            if (floorIds.Contains(b.Block.Id))
                floor.Add(b);
            else if (wallIds.Contains(b.Block.Id))
                walls.Add(b);
        return (floor, walls);
    }

    /// <summary>Whether a slope border wall covers level <paramref name="y"/> (floor there, beside it, runs into it).</summary>
    public static bool Covers(ExpandedBlock wall, int y) => y >= wall.Y && y <= wall.Y + wall.Block.Cells.Max(c => c.Y);

    private static List<Direction> FloorSides((int X, int Z) cell, Func<(int X, int Z), bool> isFloor) =>
        [.. Enum.GetValues<Direction>().Where(d => isFloor(Beside(cell, d)))];

    internal static (int X, int Z) Beside((int X, int Z) c, Direction d)
    {
        var n = Placement.Neighbour(new GridCell(c.X, 0, c.Z), d);
        return (n.X, n.Z);
    }
}
