using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Areas;

/// <summary>
/// An area piece laid out in its own grid (decision 94): entered from the South into cell
/// (0, 0, 0), driving North (+Z); West (+X) is on the left. <see cref="Shape"/> is how it looks
/// from outside (its floor cells, the empty cells above them, an entry and an exit road end),
/// placed and connected like a prefab; <see cref="Variant"/> holds the floor blocks inside it.
/// </summary>
public sealed record AreaLayout(CatalogArea Area, int Width, int Shift, IReadOnlyList<AreaStep> Path, CatalogBlock Shape, PrefabVariant Variant)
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
/// the map along its edge.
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
            if (step.Turn != AreaTurn.Straight && inside > step.Cells - 2)
                return (null, $"Path step {i}: a {step.Turn.ToString().ToLowerInvariant()} turn of size {step.Cells} is too tight for " +
                    $"{inside} extra cell(s) on its inside; use size {inside + 2} or more.");
        }

        // The line: dense points with their heading, entry to exit.
        var points = new List<(double X, double Z, int Hx, int Hz)>();
        var (px, pz, hx, hz) = (0.5, 0.0, 0, 1);
        points.Add((px, pz, hx, hz));
        foreach (var step in path)
        {
            if (step.Turn == AreaTurn.Straight)
            {
                var n = (int)Math.Round(step.Cells / Step);
                for (var k = 1; k <= n; k++)
                    points.Add((px + hx * step.Cells * k / (double)n, pz + hz * step.Cells * k / (double)n, hx, hz));
                (px, pz) = (px + hx * step.Cells, pz + hz * step.Cells);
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
                    cz - radius * sz * Math.Cos(a) + radius * hz * Math.Sin(a), hx, hz));
            }
            (px, pz, hx, hz) = (cx + radius * hx, cz + radius * hz, sx, sz);
            points.Add((px, pz, hx, hz));
        }

        // The band: offsets across the line (left positive) from each point but the two ends,
        // which lie on cell sides.
        var cells = new HashSet<(int X, int Z)>();
        var from = -(right + 0.5) + 1e-6;
        var to = left + 0.5 - 1e-6;
        var across = (int)Math.Ceiling((to - from) / AcrossStep);
        for (var i = 1; i + 1 < points.Count; i++)
        {
            var (x, z, dx, dz) = points[i];
            cells.Add(((int)Math.Floor(x), (int)Math.Floor(z)));
            if (i % BandEvery != 0)
                continue;
            var (nx, nz) = Normal(points[i - 1], points[i + 1], dx, dz);
            for (var k = 0; k <= across; k++)
            {
                var o = from + (to - from) * k / across;
                cells.Add(((int)Math.Floor(x + nx * o), (int)Math.Floor(z + nz * o)));
            }
        }

        var exitCell = ((int)Math.Floor(px - 0.5 * hx), (int)Math.Floor(pz - 0.5 * hz));
        var exitSide = Side(hx, hz);
        if (cells.Contains((0, -1)) || cells.Contains(Neighbour(exitCell, hx, hz)))
            return (null, "The path runs back into the area's own entry or exit.");

        var ordered = cells.OrderBy(c => c.Z).ThenBy(c => c.X).ToList();
        var shapeCells = ordered.Select(c => new GridCell(c.X, 0, c.Z))
            .Concat(Enumerable.Range(1, area.Clearance).SelectMany(y => ordered.Select(c => new GridCell(c.X, y, c.Z))))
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
                new CatalogConnector(new GridCell(exitCell.Item1, 0, exitCell.Item2), exitSide, area.ConnectorType, ConnectorFlow.Out),
            ],
            Sources = area.Sources,
            Description = area.Description,
        };
        var variant = new PrefabVariant
        {
            When = new Dictionary<string, ParamValue>(),
            Blocks = [.. ordered.Select(c => new PrefabBlock(area.Floor, c.X, 0, c.Z, Direction.North))],
            ConnectorBlocks = [ordered.IndexOf((0, 0)), ordered.IndexOf(exitCell)],
            Shape = shape,
            Line = [.. points.Where((_, i) => i % LineEvery == 0 || i == points.Count - 1).Select(p => (p.X, p.Z))],
        };
        return (new AreaLayout(area, width, shift, path, shape, variant), null);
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
    private static (double X, double Z) Normal((double X, double Z, int, int) before, (double X, double Z, int, int) after, int hx, int hz)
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
