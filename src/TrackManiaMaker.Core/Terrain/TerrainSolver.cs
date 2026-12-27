using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Terrain;

public enum TerrainProblemKind
{
    /// <summary>The ground a piece needs would reach beyond the map.</summary>
    MapEdge,
    /// <summary>A piece needs ground at a height the terrain can't have there: not a whole step, or other pieces need it higher.</summary>
    Height,
    /// <summary>The ground is at the height a piece needs, but has another shape.</summary>
    Shape,
    /// <summary>The ground another piece needs reaches up into a piece.</summary>
    Overlap,
}

/// <summary>Where the ground doesn't work out; <see cref="NeededY"/> and <see cref="ActualY"/> are ground blocks' heights (null: bare ground).</summary>
public sealed record TerrainProblem(TerrainProblemKind Kind, int PieceIndex, int X, int Z, int? NeededY = null, int? ActualY = null);

/// <summary>
/// The ground under a track (issue #37, decision 221): the lowest that gives every piece what it needs. Neighbouring cells, diagonal ones
/// too, differ by at most one step, so a hill falls off to the bare ground around it; a piece at ground level that would stand on a
/// patch's border gets flat ground instead (the patch grows).
/// </summary>
public sealed class TerrainSolver
{
    private readonly CatalogGrid grid;
    private readonly int step;
    // Steps above the bare ground (0) per cell, with a ring of cells round the map.
    private readonly int[] level;
    private readonly int stride;
    private readonly List<(int Piece, TerrainFootprint.Need Need, int Level)> needs = [];

    public IReadOnlyList<TerrainProblem> Problems => problems;
    private readonly List<TerrainProblem> problems = [];

    /// <param name="pieces">Each piece's footprint, in order.</param>
    /// <param name="firstOnly">Stop at the first problem (the generator only asks whether there is one).</param>
    public TerrainSolver(CatalogGrid grid, CatalogTerrain terrain, IReadOnlyList<TerrainFootprint> pieces, bool firstOnly = false)
    {
        (this.grid, step, stride) = (grid, terrain.Step, grid.SizeX + 2);
        level = new int[stride * (grid.SizeZ + 2)];
        for (var i = 0; i < pieces.Count; i++)
            foreach (var need in pieces[i].Needs)
            {
                var up = need.Y - (grid.GroundY - 1);
                if (up < 0 || up % step != 0)
                    problems.Add(new TerrainProblem(TerrainProblemKind.Height, i, need.X, need.Z, need.Y));
                else if (need.X >= 0 && need.X < grid.SizeX && need.Z >= 0 && need.Z < grid.SizeZ)
                    needs.Add((i, need, up / step + 1));
            }
        if (needs.Count == 0 || firstOnly && problems.Count > 0)
            return;

        // Each needed cell and those of its neighbours that must not lie lower; then the slopes down from them.
        foreach (var (_, need, l) in needs)
        {
            Raise(At(need.X, need.Z), l);
            for (var i = 0; i < 8; i++)
                if ((need.Low & 1 << i) == 0 && !BesideLow(need.Low, i))
                    Raise(At(need.X + TerrainShape.Offsets[i].X, need.Z + TerrainShape.Offsets[i].Z), l);
        }
        Slope();
        GrowUnder(pieces);

        for (var x = -1; x <= grid.SizeX; x++)
            for (var z = -1; z <= grid.SizeZ; z += x < 0 || x == grid.SizeX ? 1 : grid.SizeZ + 1)
                if (level[At(x, z)] > 0)
                {
                    problems.Add(new TerrainProblem(TerrainProblemKind.MapEdge, OwnerOf(x, z), x, z));
                    if (firstOnly)
                        return;
                }
        foreach (var (piece, need, l) in needs)
        {
            var actual = level[At(need.X, need.Z)];
            var kind = actual != l ? TerrainProblemKind.Height
                : LowAt(need.X, need.Z) != need.Low || need.Low != 0 && need.Surface == TerrainSurface.Border != (l == 1) ? TerrainProblemKind.Shape
                : (TerrainProblemKind?)null;
            if (kind is not { } k)
                continue;
            problems.Add(new TerrainProblem(k, piece, need.X, need.Z, need.Y, HeightAt(need.X, need.Z)));
            if (firstOnly)
                return;
        }
        for (var i = 0; i < pieces.Count; i++)
            foreach (var (x, z, y) in pieces[i].Above)
                if (x >= 0 && x < grid.SizeX && z >= 0 && z < grid.SizeZ && TopAt(x, z) is { } top && y <= top)
                {
                    problems.Add(new TerrainProblem(TerrainProblemKind.Overlap, i, x, z, ActualY: HeightAt(x, z)));
                    if (firstOnly)
                        return;
                }
    }

    /// <summary>The height (y) of the ground block of a cell, or null on bare ground.</summary>
    public int? HeightAt(int x, int z) => level[At(x, z)] is > 0 and var l ? grid.GroundY - 1 + (l - 1) * step : null;

    /// <summary>The neighbours of a cell that lie lower (<see cref="TerrainShape"/>).</summary>
    public int LowAt(int x, int z)
    {
        var at = At(x, z);
        var low = 0;
        for (var i = 0; i < 8; i++)
            if (level[At(x + TerrainShape.Offsets[i].X, z + TerrainShape.Offsets[i].Z)] < level[at])
                low |= 1 << i;
        return TerrainShape.Reduce(low);
    }

    /// <summary>The height of a cell's ground if a piece can stand on it: flat.</summary>
    public int? FlatAt(int x, int z) => HeightAt(x, z) is { } y && LowAt(x, z) == 0 ? y : null;

    /// <summary>Whether a piece that asks for no ground stands on some all the same (a road laid across a dirt patch).</summary>
    public bool Carries(TerrainFootprint piece) => piece.Above.Any(c =>
        c.X >= 0 && c.X < grid.SizeX && c.Z >= 0 && c.Z < grid.SizeZ && FlatAt(c.X, c.Z) == c.Y - 1);

    /// <summary>The highest cell a column's ground fills: a hill flank is a step high.</summary>
    private int? TopAt(int x, int z) => HeightAt(x, z) is { } y ? y >= grid.GroundY && LowAt(x, z) != 0 ? y + step - 1 : y : null;

    /// <summary>
    /// The cells above ground level the hills fill, for flights (task 9.5), each with a piece the hill is there for. The upper part of a flank
    /// is left out: the ground slopes through it.
    /// </summary>
    public IEnumerable<(GridCell Cell, int Piece)> Solid()
    {
        for (var z = 0; z < grid.SizeZ; z++)
            for (var x = 0; x < grid.SizeX; x++)
                for (var y = grid.GroundY; y <= HeightAt(x, z); y++)
                    yield return (new GridCell(x, y, z), OwnerOf(x, z));
    }

    private int At(int x, int z) => (z + 1) * stride + x + 1;

    private void Raise(int at, int to) => level[at] = Math.Max(level[at], to);

    /// <summary>A diagonal next to a low side: its height doesn't matter for the shape.</summary>
    private static bool BesideLow(int low, int i) => i % 2 == 1 && (low & (1 << (i - 1) | 1 << (i + 1) % 8)) != 0;

    /// <summary>
    /// Raises every cell to one step below its highest neighbour: one pass forwards and one back reach every cell. Only as far round the needed cells
    /// as their slopes reach: beyond is bare ground.
    /// </summary>
    private void Slope()
    {
        var highest = 0;
        var (minX, maxX, minZ, maxZ) = (int.MaxValue, int.MinValue, int.MaxValue, int.MinValue);
        foreach (var (_, need, l) in needs)
        {
            highest = Math.Max(highest, l);
            (minX, maxX, minZ, maxZ) = (Math.Min(minX, need.X), Math.Max(maxX, need.X), Math.Min(minZ, need.Z), Math.Max(maxZ, need.Z));
        }
        // (in the array's cells, whose first row and column lie outside the map; the needed cells' neighbours are as high as they are)
        var (fromX, toX) = (Math.Max(0, minX + 1 - highest), Math.Min(stride - 1, maxX + 1 + highest));
        var (fromZ, toZ) = (Math.Max(0, minZ + 1 - highest), Math.Min(grid.SizeZ + 1, maxZ + 1 + highest));
        for (var z = fromZ; z <= toZ; z++)
        {
            var left = 0;
            for (var x = fromX; x <= toX; x++)
            {
                var at = z * stride + x;
                var next = Math.Max(level[at], Math.Max(left, z == 0 ? 0 : HighestOfThree(at - stride, x)) - 1);
                level[at] = left = next;
            }
        }
        for (var z = toZ; z >= fromZ; z--)
        {
            var right = 0;
            for (var x = toX; x >= fromX; x--)
            {
                var at = z * stride + x;
                var next = Math.Max(level[at], Math.Max(right, z == grid.SizeZ + 1 ? 0 : HighestOfThree(at + stride, x)) - 1);
                level[at] = right = next;
            }
        }
    }

    /// <summary>The highest of a cell and its neighbours in its row, <paramref name="x"/> its place in the array's row.</summary>
    private int HighestOfThree(int at, int x)
    {
        var highest = level[at];
        if (x > 0)
            highest = Math.Max(highest, level[at - 1]);
        if (x < stride - 1)
            highest = Math.Max(highest, level[at + 1]);
        return highest;
    }

    /// <summary>Flat ground under what stands at ground level and would stand on a patch's border, until nothing does.</summary>
    private void GrowUnder(IReadOnlyList<TerrainFootprint> pieces)
    {
        for (var grown = true; grown;)
        {
            grown = false;
            foreach (var piece in pieces)
                foreach (var (x, z) in piece.Free)
                {
                    if (x < 0 || x >= grid.SizeX || z < 0 || z >= grid.SizeZ || level[At(x, z)] != 1 || LowAt(x, z) == 0)
                        continue;
                    foreach (var (dx, dz) in TerrainShape.Offsets)
                        Raise(At(x + dx, z + dz), 1);
                    grown = true;
                }
        }
    }

    /// <summary>The piece whose need lifts a cell the most (the first of several).</summary>
    private int OwnerOf(int x, int z)
    {
        var (owner, best) = (needs[0].Piece, int.MinValue);
        foreach (var (piece, need, l) in needs)
            if (l - Math.Max(Math.Abs(need.X - x), Math.Abs(need.Z - z)) is var lift && lift > best)
                (owner, best) = (piece, lift);
        return owner;
    }
}
