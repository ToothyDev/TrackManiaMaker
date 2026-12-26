using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// The parts a row of quarter pipes into a road loop is built from, named in the prefab's <c>layout</c>: the quarter pipe, the
/// loop end on it, the loop half of each side, and the floor beside the row: the 2-long road-to-platform pieces with the pipes on
/// their left or right (<see cref="ToRoad"/>, <see cref="ToRoadMirror"/>), or a platform's floor cell (<see cref="Landing"/>).
/// </summary>
public sealed record RoadPipeRowParts(CatalogBlock Pipe, CatalogBlock Top, CatalogBlock Left, CatalogBlock Right,
    CatalogBlock? ToRoad, CatalogBlock? ToRoadMirror, CatalogBlock? Landing);

/// <summary>
/// A row of quarter pipes into a road loop (issue #68, decision 227): the car rides diagonally up a row beside its lane, as in a
/// turnaround (decision 169), and at the row's end comes over into the open top of a road loop half standing across it, down which
/// it goes; it comes out 3 levels lower, heading back, two lanes to the <c>side</c>.
/// </summary>
public static class RoadPipeRows
{
    /// <summary>The prefab layout kind (<c>layout.kind</c>).</summary>
    public const string Kind = "road-pipe-row-into-loop";

    /// <summary>The parameters the prefab must have: the side the car comes back on.</summary>
    public static readonly string[] Params = ["side"];

    /// <summary>
    /// The row, from the half back: loop ends on nothing, then the pipes, the last ones without a loop end. From a road as
    /// Standortfaktor builds it, from a platform as нσяızση; both ridden.
    /// </summary>
    private const int Pipes = 7;
    private static readonly (int Ends, int Bare) FromRoad = (1, 2), FromPlatform = (2, 1);

    /// <summary>How many floor cells a platform has beside the row (нσяızση): the car is on the pipes well before their end.</summary>
    private const int Floor = 4;

    /// <summary>
    /// The car's line, seen from above, as the two replay runs have it (cells): the measured ride begins <see cref="Ride"/> cells
    /// before the loop half; the car is <see cref="OnRow"/> cells out of its lane's middle, on the pipes, <see cref="High"/> cells
    /// before the half, then moves steadily back over its lane and across to the exit's.
    /// </summary>
    private const double Ride = 8, OnRow = 1.45, High = 3.8;

    /// <summary>How many steps the measured ride's line has.</summary>
    private const int Points = 160;

    /// <summary>
    /// The variant for one side, or why it can't be built. Frame (as a prefab's): entered from the South, driving North; the lane
    /// to the left is +X. The row stands on the other side than the car comes back on.
    /// </summary>
    public static (PrefabVariant? Variant, string? Error) Build(string id, RoadPipeRowParts parts, IReadOnlyDictionary<string, ParamValue> when)
    {
        var side = when["side"].Text switch
        {
            "left" => 1,
            "right" => -1,
            _ => 0,
        };
        if (side == 0)
            return (null, "A pipe row into a road loop's side is \"left\" or \"right\".");
        // Coming back on the left, the car comes down the right half: its open top is on the right of its road end.
        var half = side > 0 ? parts.Right : parts.Left;
        if (half.Connectors.Count != 1)
            return (null, $"A loop half has one road end; '{half.Id}' has {half.Connectors.Count}.");
        var platform = parts.Landing is not null;
        // The loop ends' top lies level with the half's open top (decision 207), straight on the pipes: no build has a wall.
        var ends = RoadPipeLoops.LoopTop - AreaStunt.Height(parts.Top);
        var bottom = ends - AreaStunt.Height(parts.Pipe);
        if (bottom < 0)
            return (null, $"The pipe and the loop end are more than {RoadPipeLoops.LoopTop} levels high.");
        var (alone, bare) = platform ? FromPlatform : FromRoad;
        var row = Pipes + alone;

        var blocks = new List<PrefabBlock>();
        if (platform)
            for (var z = 0; z < Floor; z++)
                blocks.Add(new PrefabBlock(parts.Landing!, 0, bottom, z, Direction.North));
        else
            blocks.Add(new PrefabBlock(side > 0 ? parts.ToRoadMirror! : parts.ToRoad!, 0, bottom, 0, Direction.North));
        var facing = Placement.Facing(side, 0);
        for (var z = 0; z < row; z++)
        {
            if (z < Pipes)
                blocks.Add(new PrefabBlock(parts.Pipe, -side, bottom, z, facing));
            if (z >= bare)
                blocks.Add(new PrefabBlock(parts.Top, -side, ends, z, facing));
        }
        // The half faces on, its open top over the entry lane, its road end two lanes to the side.
        var halfX = side > 0 ? 0 : -RoadPipeLoops.IntoLoopLanes;
        blocks.Add(new PrefabBlock(half, halfX, 0, row, Direction.North));
        var exit = Placement.Place(half, halfX, 0, row, Direction.North).Connectors[0];

        // The air the car rides through beside the row, up to the loop ends' top.
        var cells = blocks.SelectMany(b => b.Cells).ToHashSet();
        for (var z = 0; z < row; z++)
            for (var y = bottom; y < RoadPipeLoops.LoopTop; y++)
                cells.Add(new GridCell(0, y, z));

        // The line: straight up the lane to where the measured ride begins, out onto the row, then over the top and down the half,
        // which reaches a radius past its edge.
        var line = new List<(double X, double Z)>();
        var lead = (int)Math.Round((row - Ride) / RoadLayout.Step);
        for (var k = 0; k < lead; k++)
            line.Add((0.5, k * RoadLayout.Step));
        const double arc = RoadLoops.Radius * Math.PI;
        const double highAt = (Ride - High) / (Ride + arc);
        for (var k = 0; k <= Points; k++)
        {
            var t = (double)k / Points;
            var s = t * (Ride + arc);
            var z = s <= Ride ? row - Ride + s : row + RoadLoops.Radius * PortableMath.Sin((s - Ride) / RoadLoops.Radius);
            var u = (t - highAt) / (1 - highAt);
            var across = t <= highAt ? -OnRow * Ease(t / highAt) : -OnRow + (OnRow + RoadPipeLoops.IntoLoopLanes) * Ease(u);
            line.Add((0.5 + side * across, k == Points ? row : z));
        }

        // Normalised: the smallest x 0 (y and z are).
        var minX = cells.Min(c => c.X);
        GridCell Shift(GridCell c) => c with { X = c.X - minX };
        var entryType = platform ? parts.Landing!.Connectors[0].Type : RoadLayout.RoadEnd(parts.ToRoad!);
        return (new PrefabVariant
        {
            When = when,
            Blocks = [.. blocks.Select(b => b with { X = b.X - minX })],
            ConnectorBlocks = [0, blocks.Count - 1],
            Shape = RoadLayout.Shape(id, cells.Select(Shift), (Shift(new GridCell(0, bottom, 0)), Direction.South, entryType), (Shift(exit.Cell), exit.Side, exit.Type)),
            Line = [.. line.Select(p => (p.X - minX, p.Z))],
            LineWalls = [(lead, line.Count - 1, half.Id + BlockPhysics.PipeRowSuffix)],
        }, null);
    }

    /// <summary>A smooth step from 0 to 1.</summary>
    private static double Ease(double t) => t * t * (3 - 2 * t);
}
