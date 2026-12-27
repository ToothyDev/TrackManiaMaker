using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Prefabs;

/// <summary>What the layout kinds that build road stunts (<see cref="RoadLoops"/>, <see cref="RoadPipeLoops"/>, <see cref="RoadWallrides"/>) share.</summary>
internal static class RoadLayout
{
    /// <summary>The line's points (cells apart; 4 m on a 32 m grid, as an area's line).</summary>
    public const double Step = 0.125;

    /// <summary>0 before <paramref name="t"/> = 0, 1 after 1, a smooth rise between (flat at both ends).</summary>
    public static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * t * (t * (6 * t - 15) + 10);

    /// <summary>The road end type of a road-to-platform piece (its one road end).</summary>
    public static string RoadEnd(CatalogBlock toRoad) => toRoad.Connectors.Single().Type;

    /// <summary>
    /// The variant's shape, named <paramref name="id"/>: <paramref name="cells"/> (sorted), the road end the car drives in
    /// through and the one it leaves by, each as cell, side and type.
    /// </summary>
    public static CatalogBlock Shape(string id, IEnumerable<GridCell> cells, (GridCell Cell, Direction Side, string Type) entry, (GridCell Cell, Direction Side, string Type) exit)
    {
        var sorted = cells.ToArray();
        Array.Sort(sorted, static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X));
        return new()
        {
            Id = id,
            GameName = id,
            Role = BlockRole.Normal,
            Directions = Enum.GetValues<Direction>(),
            Cells = sorted,
            Connectors =
            [
                new CatalogConnector(entry.Cell, entry.Side, entry.Type, ConnectorFlow.In),
                new CatalogConnector(exit.Cell, exit.Side, exit.Type, ConnectorFlow.Out),
            ],
            Sources = [],
        };
    }
}
