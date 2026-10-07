using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>
/// The classic road loop (task 10.3, decision 165): two loop halves that touch at the top, the second turned around,
/// as the user's loop map builds them (decision 64). Entered from the South into the first half's road end, the car goes up
/// and over the top and comes out of the second half's road end facing North again, 4 cells to the <c>side</c> and one
/// cell back. Its line is the loop seen from above, as the user's replays drive it (61 runs): the car drifts steadily
/// across to the exit lane while it goes up, over and back down, so it first runs a radius ahead and then a radius behind
/// its road ends. The whole line is the loop's ride (a wall run on the loop half), whose physics gives its entry speed,
/// the speed it keeps and its path.
/// </summary>
public static class RoadLoops
{
    /// <summary>The prefab layout kind (<c>layout.kind</c>).</summary>
    public const string Kind = "road-loop";

    /// <summary>The parameters a road loop prefab must have: the side it comes out on.</summary>
    public static readonly string[] Params = ["side"];

    /// <summary>
    /// How far (cells) the car runs ahead of and behind its road ends seen from above: the loop's radius, from the user's
    /// replays (decision 165: 0.83 cells ahead of the entry cell's middle, 1.83 behind it, about its road end at −0.5).
    /// </summary>
    public const double Radius = 1.33;

    /// <summary>How many points the line has.</summary>
    private const int Points = 80;

    /// <summary>
    /// The variant for one side, or why it can't be built. Frame (as a prefab's): entered from the South, driving North;
    /// the side to the left is +X. <paramref name="left"/> and <paramref name="right"/>: the loop halves of each side.
    /// </summary>
    public static (PrefabVariant? Variant, string? Error) Build(string id, CatalogBlock left, CatalogBlock right, IReadOnlyDictionary<string, ParamValue> when)
    {
        var toLeft = when["side"].Text switch
        {
            "left" => true,
            "right" => false,
            _ => (bool?)null,
        };
        if (toLeft is null)
            return (null, "A road loop's side is \"left\" or \"right\".");
        var half = toLeft.Value ? left : right;
        if (half.Connectors.Count != 1)
            return (null, $"A loop half has one road end; '{half.Id}' has {half.Connectors.Count}.");
        // The halves as the user's loop map lays them (decision 64): the entry half facing on, the exit half facing back,
        // two cells to the side and two back; the left loop's entry lane is x 0, the right loop's x 4.
        var (entryX, exitX) = toLeft.Value ? (0, 2) : (2, 0);
        List<PrefabBlock> blocks = [new(half, entryX, 0, 2, Direction.North), new(half, exitX, 0, 0, Direction.South)];
        var entry = Placement.Place(half, entryX, 0, 2, Direction.North).Connectors[0];
        var exit = Placement.Place(half, exitX, 0, 0, Direction.South).Connectors[0];
        var shape = new CatalogBlock
        {
            Id = id,
            GameName = id,
            Role = BlockRole.Normal,
            Directions = Enum.GetValues<Direction>(),
            Cells = [.. blocks.SelectMany(b => b.Cells).Distinct().OrderBy(c => c.Y).ThenBy(c => c.Z).ThenBy(c => c.X)],
            Connectors =
            [
                new CatalogConnector(entry.Cell, entry.Side, entry.Type, ConnectorFlow.In),
                new CatalogConnector(exit.Cell, exit.Side, exit.Type, ConnectorFlow.Out),
            ],
            Sources = [],
        };
        // From the middle of the entry's road end to the middle of the exit's: across at a smoothstep (the road before and
        // after runs straight on), ahead and back as the loop's circle seen from above.
        var (x0, x1) = (entry.Cell.X + 0.5, exit.Cell.X + 0.5);
        var z0 = entry.Cell.Z;
        var line = new List<(double X, double Z)>();
        for (var k = 0; k < Points; k++)
        {
            var t = (double)k / (Points - 1);
            line.Add((x0 + (x1 - x0) * t * t * (3 - 2 * t), z0 + Radius * Math.Sin(2 * Math.PI * t)));
        }
        return (new PrefabVariant
        {
            When = when,
            Blocks = blocks,
            ConnectorBlocks = [0, 1],
            Shape = shape,
            Line = line,
            LineWalls = [(0, Points - 1, half.Id)],
        }, null);
    }
}
