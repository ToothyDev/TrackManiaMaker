using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// How piece <c>i</c> leads into piece <c>i + 1</c>: the exit and entry connectors that face
/// each other, or null when they don't (or a piece is unresolved).
/// </summary>
public sealed record Link(WorldConnector Exit, WorldConnector Entry);

/// <summary>
/// Follows the track from the start: for each pair of consecutive pieces, find an exit of
/// the first that faces an entry of the second (docs/catalog-format.md, "How two pieces
/// connect"). A piece's exit is any connector it can be left through other than the one it
/// was entered by, so left/right follows from placement (decision 40).
/// </summary>
public sealed class TrackPath
{
    private TrackPath(IReadOnlyList<Link?> links) => Links = links;

    /// <summary><c>Links[i]</c> joins piece <c>i</c> to piece <c>i + 1</c>; null = not connected.</summary>
    public IReadOnlyList<Link?> Links { get; }

    public static TrackPath Follow(IReadOnlyList<PlacedBlock?> placed)
    {
        var links = new Link?[Math.Max(0, placed.Count - 1)];
        WorldConnector? entered = null;
        for (var i = 0; i + 1 < placed.Count; i++)
        {
            links[i] = placed[i] is { } from && placed[i + 1] is { } to ? Find(from, entered, to) : null;
            entered = links[i]?.Entry;
        }
        return new TrackPath(links);
    }

    /// <summary>
    /// Which way a piece entered through <paramref name="entry"/> and left through
    /// <paramref name="exit"/> turns: "straight" (slopes too), "left", "right" or "back".
    /// </summary>
    public static string TurnOf(WorldConnector entry, WorldConnector exit)
    {
        var heading = Placement.Opposite(entry.Side);
        return exit.Side == heading ? "straight"
            : exit.Side == Placement.Turn(heading, 1) ? "right"
            : exit.Side == Placement.Turn(heading, 3) ? "left"
            : "back";
    }

    /// <summary>Cells of road a straight piece covers from <paramref name="entry"/> to <paramref name="exit"/>.</summary>
    public static int StraightCells(WorldConnector entry, WorldConnector exit) =>
        Math.Abs(exit.Cell.X - entry.Cell.X) + Math.Abs(exit.Cell.Z - entry.Cell.Z) + 1;

    /// <summary>Connectors a car can leave <paramref name="piece"/> through, given how it came in.</summary>
    public static IEnumerable<WorldConnector> Exits(PlacedBlock piece, WorldConnector? entered) =>
        piece.Connectors.Where(c => c.CanExit && c.Index != entered?.Index);

    private static Link? Find(PlacedBlock from, WorldConnector? entered, PlacedBlock to)
    {
        foreach (var exit in Exits(from, entered))
        {
            var entry = to.Connectors.FirstOrDefault(c =>
                c.CanEnter && c.Cell == exit.Target && c.Side == Placement.Opposite(exit.Side));
            if (entry is not null)
                return new Link(exit, entry);
        }
        return null;
    }
}
