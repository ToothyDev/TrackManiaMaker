using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Maps;

/// <summary>A map can't be turned into a spec, e.g. its road uses a block the catalog doesn't have.</summary>
public sealed class ImportException(string message) : Exception(message);

/// <summary>
/// Turns a real map into a track spec: finds the start and follows the road from road end to
/// road end, through catalog blocks only, to a finish (decision 72). Everything that isn't
/// on that road (scenery, pillars, unused road) is left out. Used to check the validator and
/// the physics model against maps that are known to be drivable.
/// The road is found by a breadth-first search, so the result is the route with the fewest
/// pieces (decision 86): platform cells can be left in several directions, and a block the
/// catalog knows in several ways (e.g. a platform cell as straight or as corner) is tried in
/// each of them. The fewest pieces can be a shortcut the map's author never meant (through a
/// crossing or across a platform straight to the finish), so when a replay of the map is at
/// hand its <c>route</c> (the cells the car drove through, in order) guides the search: each
/// next piece must be entered where the car went next.
/// </summary>
public static class MapImporter
{
    /// <summary>How many cells of the car's route may lie between two pieces (the car cuts corners over cells that aren't road).</summary>
    public const int RouteSlack = 12;

    public static TrackSpec Import(MapInfo map, BlockCatalog catalog, IReadOnlyList<GridCell>? route = null)
    {
        if (map.Environment != catalog.Environment)
            throw new ImportException($"The map is for '{map.Environment}' but the catalog is for '{catalog.Environment}'.");

        var known = new List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)>();
        var unknown = new List<MapBlock>();
        foreach (var b in map.Blocks)
        {
            var matches = catalog.Blocks.Where(c => c.GameName == b.Name && c.Variant == b.Variant).ToList();
            if (matches.Count == 0)
                unknown.Add(b);
            foreach (var block in matches)
                known.Add((b, block, Placement.Place(block, b.X, b.Y, b.Z, Enum.Parse<Direction>(b.Direction))));
        }

        var starts = known.Where(k => k.Block.Role == BlockRole.Start).ToList();
        if (starts.Select(s => s.Map).Distinct().Count() != 1)
            throw new ImportException(starts.Count == 0
                ? "The map has no start block that is in the catalog."
                : $"The map has {starts.Select(s => s.Map).Distinct().Count()} start blocks; only one-start maps can be imported.");

        // Entries by the cell and side a car arrives through.
        var entries = new Dictionary<(GridCell, Direction), List<(int Known, WorldConnector Entry)>>();
        for (var k = 0; k < known.Count; k++)
            foreach (var c in known[k].Placed.Connectors.Where(c => c.CanEnter))
                (entries.TryGetValue((c.Cell, c.Side), out var list) ? list : entries[(c.Cell, c.Side)] = []).Add((k, c));

        var start = known.IndexOf(starts[0]);
        var found = route is null ? Shortest(known, entries, catalog, start) : Guided(known, entries, catalog, start, route);
        if (found.Route is null)
        {
            var (k, entered) = found.Deepest;
            var current = known[k];
            var exits = string.Join(", ", current.Placed.Connectors.Where(c => c.CanExit && c.Index != entered).Select(c => $"({c.Target.X},{c.Target.Y},{c.Target.Z})"));
            var nearby = unknown.Where(u => current.Placed.Connectors.Any(c => Math.Abs(u.X - c.Target.X) <= 2 && Math.Abs(u.Y - c.Target.Y) <= 2 && Math.Abs(u.Z - c.Target.Z) <= 2))
                .Select(u => u.Name).Distinct().Order(StringComparer.Ordinal);
            throw new ImportException(
                $"The road ends after piece {found.Depth} ({current.Block.Id} at {current.Map.X},{current.Map.Y},{current.Map.Z}): " +
                $"no catalog block continues it at {exits}. Blocks nearby that the catalog doesn't have: {string.Join(", ", nearby)}.");
        }
        return new TrackSpec { Name = map.Name, Environment = map.Environment, Pieces = [.. found.Route.Select(k => ToPiece(known[k].Map, known[k].Block))] };
    }

    private sealed record Search(List<int>? Route, (int Known, int Entry) Deepest, int Depth);

    /// <summary>Breadth-first over (piece, road end it was entered by); the first finish reached ends the search.</summary>
    private static Search Shortest(List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)> known,
        Dictionary<(GridCell, Direction), List<(int Known, WorldConnector Entry)>> entries, BlockCatalog catalog, int start)
    {
        var parent = new Dictionary<(int, int), (int, int)?> { [(start, -1)] = null };
        var queue = new Queue<(int Known, int Entry)>();
        queue.Enqueue((start, -1));
        (int, int)? finish = null;
        var deepest = (start, -1);
        var depth = new Dictionary<(int, int), int> { [(start, -1)] = 0 };
        while (queue.Count > 0 && finish is null)
        {
            var state = queue.Dequeue();
            var (k, entered) = state;
            if (depth[state] > depth[deepest])
                deepest = state;
            foreach (var (next, entry, _) in Next(known, entries, catalog, k, entered))
            {
                var nextState = (next, entry.Index);
                if (parent.ContainsKey(nextState) || OnPath(parent, state, known, known[next].Map))
                    continue;
                parent[nextState] = state;
                depth[nextState] = depth[state] + 1;
                if (known[next].Block.Role == BlockRole.Finish)
                {
                    finish = nextState;
                    break;
                }
                queue.Enqueue(nextState);
            }
        }
        if (finish is null)
            return new Search(null, deepest, depth[deepest]);
        var route = new List<int>();
        for (var s = finish; s is { } st; s = parent[st])
            route.Add(st.Item1);
        route.Reverse();
        return new Search(route, deepest, route.Count - 1);
    }

    /// <summary>
    /// Depth-first along the car's route: from each piece, the next is one whose entry cell the
    /// car reached next (within <see cref="RouteSlack"/> cells of the route), nearest first.
    /// </summary>
    private static Search Guided(List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)> known,
        Dictionary<(GridCell, Direction), List<(int Known, WorldConnector Entry)>> entries, BlockCatalog catalog, int start, IReadOnlyList<GridCell> route)
    {
        var path = new List<int> { start };
        var used = new HashSet<MapBlock> { known[start].Map };
        var tried = new HashSet<(int, int, int)>();
        var best = (Known: start, Entry: -1, Depth: 0);
        var budget = 200_000;

        bool Walk(int k, int entered, int at)
        {
            if (known[k].Block.Role == BlockRole.Finish)
                return true;
            if (--budget < 0 || !tried.Add((k, entered, at)))
                return false;
            if (path.Count - 1 > best.Depth)
                best = (k, entered, path.Count - 1);
            var options = new List<(int Next, WorldConnector Entry, int At)>();
            foreach (var (next, entry, _) in Next(known, entries, catalog, k, entered))
            {
                if (used.Contains(known[next].Map))
                    continue;
                for (var j = at + 1; j < route.Count && j <= at + RouteSlack + 1; j++)
                    if (route[j] == entry.Cell)
                    {
                        options.Add((next, entry, j));
                        break;
                    }
            }
            foreach (var (next, entry, j) in options.OrderBy(o => o.At))
            {
                path.Add(next);
                used.Add(known[next].Map);
                if (Walk(next, entry.Index, j))
                    return true;
                used.Remove(known[next].Map);
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        var first = Enumerable.Range(0, route.Count).FirstOrDefault(i => known[start].Placed.Cells.Contains(route[i]));
        return Walk(start, -1, first) ? new Search(path, (start, -1), path.Count - 1) : new Search(null, (best.Known, best.Entry), best.Depth);
    }

    /// <summary>The pieces a car can drive into from piece <paramref name="k"/> (entered by <paramref name="entered"/>).</summary>
    private static IEnumerable<(int Next, WorldConnector Entry, WorldConnector Exit)> Next(
        List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)> known,
        Dictionary<(GridCell, Direction), List<(int Known, WorldConnector Entry)>> entries, BlockCatalog catalog, int k, int entered)
    {
        foreach (var exit in known[k].Placed.Connectors.Where(c => c.CanExit && c.Index != entered))
        {
            if (!entries.TryGetValue((exit.Target, Placement.Opposite(exit.Side)), out var candidates))
                continue;
            foreach (var (next, entry) in candidates)
                if (known[next].Map != known[k].Map && catalog.Fits(exit.Type, entry.Type))
                    yield return (next, entry, exit);
        }
    }

    /// <summary>Whether the route that led to <paramref name="state"/> already went through this map block (a road is driven once).</summary>
    private static bool OnPath(Dictionary<(int, int), (int, int)?> parent, (int, int) state,
        List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)> known, MapBlock block)
    {
        for ((int, int)? s = state; s is { } st; s = parent[st])
            if (known[st.Item1].Map == block)
                return true;
        return false;
    }

    private static SpecPiece ToPiece(MapBlock b, CatalogBlock block) => new()
    {
        Block = block.Id,
        X = b.X,
        Y = b.Y,
        Z = b.Z,
        Direction = Enum.Parse<Direction>(b.Direction),
    };
}
