using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

public static partial class RandomGenerator
{
    /// <summary>Cells ahead an area needs at the least: its smallest turn (a 2 × 2 quarter turn).</summary>
    private const int AreaRoomCells = 2;

    /// <summary>
    /// How many cells straight ahead of a road end (its type and incline) the track needs at the least before it can
    /// turn or end (task 11.6, decision 188): the shortest way through <paramref name="parts"/>, where a part that goes
    /// on straight ahead (a slope, a straight, a jump) adds its length and leads on through its own road end, and one
    /// that turns or finishes ends the way with the cells it reaches ahead. An area ends it with <see cref="AreaRoomCells"/>. Height and the cells beside are not looked at: the room is never
    /// overestimated by them. Null: no part can be entered by the road end (nothing is assumed).
    /// </summary>
    private static Func<(string Type, Incline Incline), int?> RoomAhead(BlockCatalog catalog, IEnumerable<Part> parts)
    {
        // Every way through a part: the road end it is entered by, the cells it reaches ahead of that road end, and
        // the road end it leaves straight ahead through (null: it turns or ends).
        var ways = new List<(string Type, Incline Incline, int Ahead, (string Type, Incline Incline)? On)>();
        foreach (var part in parts)
        {
            if (part.Area is { } area)
            {
                ways.Add((area.ConnectorType, Incline.Flat, AreaRoomCells, null));
                continue;
            }
            foreach (var (block, _) in part.Shapes)
            {
                var placed = Placement.Place(block, 0, 0, 0, block.Directions[0]);
                foreach (var entry in placed.Connectors)
                {
                    if (!Enterable(block, entry))
                        continue;
                    var forward = Placement.Opposite(entry.Side);
                    int Ahead(GridCell cell) => Forward(cell, forward) - Forward(entry.Cell, forward) + 1;
                    // A part that turns or ends needs all its cells ahead (a U-turn's exit lies behind its entry).
                    var reach = placed.Cells.Max(Ahead);
                    var exits = TrackPath.Exits(placed, entry).ToList();
                    if (exits.Count == 0)
                        ways.Add((entry.Type, entry.Incline, reach, null));
                    // Into the air straight ahead the car lands on plain road and goes on straight (a flight ends on a straight, decision 77):
                    // as if it went on through a flat road end like the one it came in by (the flight's own length is left out).
                    foreach (var exit in exits)
                        ways.Add(exit.Side != forward
                            ? (entry.Type, entry.Incline, reach, null)
                            : (entry.Type, entry.Incline, Ahead(exit.Cell), catalog.IntoAir(exit.Type) ? (entry.Type, Incline.Flat) : (exit.Type, exit.Incline)));
                }
            }
        }
        // A road end (type, incline) enters a way whose road end fits its type, sloped the same way seen from it.
        bool Enters((string Type, Incline Incline) end, (string Type, Incline Incline, int, (string, Incline)?) way) =>
            catalog.Fits(end.Type, way.Type) && Placement.Reverse(way.Incline) == end.Incline;
        var ends = ways.Where(w => w.On is not null).Select(w => w.On!.Value).Distinct().ToList();
        var room = new Dictionary<(string Type, Incline Incline), int>();
        // Shortest ways by relaxation; road ends ordered for a run that doesn't depend on hashing.
        ends = [.. ends.OrderBy(e => e.Type, StringComparer.Ordinal).ThenBy(e => e.Incline)];
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var end in ends)
            {
                if (Needed(end) is { } best && (!room.TryGetValue(end, out var known) || best < known))
                {
                    room[end] = best;
                    changed = true;
                }
            }
        }
        int? Needed((string Type, Incline Incline) end)
        {
            var best = int.MaxValue;
            foreach (var way in ways)
                if (Enters(end, way))
                    best = Math.Min(best, way.On is { } on ? room.TryGetValue(on, out var more) ? way.Ahead + more : int.MaxValue : way.Ahead);
            return best == int.MaxValue ? null : best;
        }
        // (all start spots ask the same one: what it works out doesn't depend on which asks first)
        var needed = new System.Collections.Concurrent.ConcurrentDictionary<(string Type, Incline Incline), int?>();
        return end => needed.TryGetValue(end, out var cells) ? cells : needed[end] = Needed(end);
    }

    /// <summary>A cell's coordinate along <paramref name="direction"/> (North = +Z, East = −X).</summary>
    private static int Forward(GridCell cell, Direction direction) => direction switch
    {
        Direction.North => cell.Z,
        Direction.East => -cell.X,
        Direction.South => -cell.Z,
        _ => cell.X,
    };
}
