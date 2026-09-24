using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Maps;

/// <summary>A map can't be turned into a spec, e.g. its road uses a block the catalog doesn't have.</summary>
public sealed class ImportException(string message) : Exception(message);

/// <summary>
/// Turns a real map into a track spec: finds the start and follows the road from road end to
/// road end, through catalog blocks only, until a finish (decision 72). Everything that isn't
/// on that road (scenery, pillars, unused road) is left out. Used to check the validator and
/// the physics model against maps that are known to be drivable.
/// </summary>
public static class MapImporter
{
    public static TrackSpec Import(MapInfo map, BlockCatalog catalog)
    {
        if (map.Environment != catalog.Environment)
            throw new ImportException($"The map is for '{map.Environment}' but the catalog is for '{catalog.Environment}'.");

        var known = new List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)>();
        var unknown = new List<MapBlock>();
        foreach (var b in map.Blocks)
        {
            if (Match(catalog, b) is { } block)
                known.Add((b, block, Placement.Place(block, b.X, b.Y, b.Z, Enum.Parse<Direction>(b.Direction))));
            else
                unknown.Add(b);
        }

        var starts = known.Where(k => k.Block.Role == BlockRole.Start).ToList();
        if (starts.Count != 1)
            throw new ImportException(starts.Count == 0
                ? "The map has no start block that is in the catalog."
                : $"The map has {starts.Count} start blocks; only one-start maps can be imported.");

        var pieces = new List<SpecPiece>();
        var visited = new HashSet<MapBlock>();
        var current = starts[0];
        WorldConnector? entered = null;
        while (true)
        {
            pieces.Add(ToPiece(current.Map, current.Block));
            visited.Add(current.Map);
            if (current.Block.Role == BlockRole.Finish)
                break;

            var next = Next(known, current.Placed, entered, visited);
            if (next is null)
            {
                var exits = string.Join(", ", current.Placed.Connectors.Where(c => c.CanExit && c.Index != entered?.Index).Select(c => $"({c.Target.X},{c.Target.Y},{c.Target.Z})"));
                var nearby = unknown.Where(u => current.Placed.Connectors.Any(c => Math.Abs(u.X - c.Target.X) <= 2 && Math.Abs(u.Y - c.Target.Y) <= 2 && Math.Abs(u.Z - c.Target.Z) <= 2))
                    .Select(u => u.Name).Distinct().Order(StringComparer.Ordinal);
                throw new ImportException(
                    $"The road ends after piece {pieces.Count - 1} ({current.Block.Id} at {current.Map.X},{current.Map.Y},{current.Map.Z}): " +
                    $"no catalog block continues it at {exits}. Blocks nearby that the catalog doesn't have: {string.Join(", ", nearby)}.");
            }
            (current, entered) = next.Value;
        }

        return new TrackSpec { Name = map.Name, Environment = map.Environment, Pieces = pieces };
    }

    /// <summary>The catalog block a map block is: same game name and variant.</summary>
    private static CatalogBlock? Match(BlockCatalog catalog, MapBlock b) =>
        catalog.Blocks.FirstOrDefault(c => c.GameName == b.Name && c.Variant == b.Variant);

    private static ((MapBlock Map, CatalogBlock Block, PlacedBlock Placed), WorldConnector)? Next(
        List<(MapBlock Map, CatalogBlock Block, PlacedBlock Placed)> known, PlacedBlock from, WorldConnector? entered, HashSet<MapBlock> visited)
    {
        foreach (var exit in from.Connectors.Where(c => c.CanExit && c.Index != entered?.Index))
            foreach (var k in known)
            {
                if (visited.Contains(k.Map))
                    continue;
                var entry = k.Placed.Connectors.FirstOrDefault(c =>
                    c.CanEnter && c.Cell == exit.Target && c.Side == Placement.Opposite(exit.Side) && c.Type == exit.Type);
                if (entry is not null)
                    return (k, entry);
            }
        return null;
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
