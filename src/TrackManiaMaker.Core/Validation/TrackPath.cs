using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// How piece <c>i</c> leads into piece <c>i + 1</c>: the exit and entry connectors that face
/// each other, or null when they don't (or a piece is unresolved). <see cref="Jump"/>: the car
/// flies from the exit to the entry (task 9.5): the entry lies straight ahead of the exit, but
/// not right against it, or the exit leads into the air (a ramp's lip).
/// </summary>
public sealed record Link(WorldConnector Exit, WorldConnector Entry, bool Jump = false);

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

    /// <summary>The most cells a jump may cross between its takeoff and its landing (the map is 32 wide).</summary>
    public const int MaxJumpCells = 32;

    /// <param name="intoAir">Which connector types lead into the air (<see cref="Catalog.BlockCatalog.IntoAir"/>); null = none.</param>
    /// <param name="jumps">Whether pieces may be joined by a jump (task 9.5); false = only by touching road ends.</param>
    public static TrackPath Follow(IReadOnlyList<PlacedBlock?> placed, Func<string, bool>? intoAir = null, bool jumps = false)
    {
        var links = new Link?[Math.Max(0, placed.Count - 1)];
        WorldConnector? entered = null;
        for (var i = 0; i + 1 < placed.Count; i++)
        {
            links[i] = placed[i] is { } from && placed[i + 1] is { } to ? Find(from, entered, to, jumps ? intoAir : null, jumps) : null;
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

    /// <summary>
    /// Whether a piece is a flat 90° corner inside one cell. (A banked corner's two ends differ in
    /// type: banked to the left and to the right, or banked and flat.)
    /// </summary>
    public static bool IsTightCorner(WorldConnector entry, WorldConnector exit) =>
        TurnOf(entry, exit) is "left" or "right" && entry.Cell == exit.Cell && entry.Type == exit.Type;

    /// <summary>Cells of road a straight piece covers from <paramref name="entry"/> to <paramref name="exit"/>.</summary>
    public static int StraightCells(WorldConnector entry, WorldConnector exit) =>
        GridCell.FlatDistance(exit.Cell, entry.Cell) + 1;

    /// <summary>Connectors a car can leave <paramref name="piece"/> through, given how it came in.</summary>
    public static IEnumerable<WorldConnector> Exits(PlacedBlock piece, WorldConnector? entered) =>
        piece.Connectors.Where(c => c.CanExit && c.Index != entered?.Index);

    /// <summary>
    /// The joint <see cref="Follow"/> (with jumps) takes from <paramref name="from"/>, entered through
    /// <paramref name="entered"/>, into <paramref name="to"/>: its first exit that touches a road end of
    /// <paramref name="to"/>, even where the two touch through several (decision 129), or null.
    /// </summary>
    public static Link? Joint(PlacedBlock from, WorldConnector? entered, PlacedBlock to, Func<string, bool>? intoAir) =>
        Find(from, entered, to, intoAir, jumps: true);

    private static Link? Find(PlacedBlock from, WorldConnector? entered, PlacedBlock to, Func<string, bool>? intoAir, bool jumps)
    {
        foreach (var exit in Exits(from, entered))
        {
            if (intoAir?.Invoke(exit.Type) == true)
                continue;
            var entry = to.Connectors.FirstOrDefault(c =>
                c.CanEnter && c.Cell == exit.Target && c.Side == Placement.Opposite(exit.Side));
            if (entry is not null)
                return new Link(exit, entry);
        }
        if (!jumps)
            return null;
        foreach (var exit in Exits(from, entered))
        {
            var air = intoAir?.Invoke(exit.Type) == true;
            var entry = to.Connectors.FirstOrDefault(c => c.CanEnter && JumpsTo(exit, c, air));
            if (entry is not null)
                return new Link(exit, entry, Jump: true);
        }
        return null;
    }

    /// <summary>
    /// Whether a car leaving through <paramref name="exit"/> can fly into <paramref name="entry"/>
    /// (task 9.5): the entry faces the exit and lies straight ahead of it, on any level, at most
    /// <see cref="MaxJumpCells"/> cells on from the exit's target cell, and not right against the exit
    /// (that is an ordinary joint), unless the exit leads into the air (<paramref name="air"/>: a
    /// ramp's lip, which the car always leaves flying).
    /// </summary>
    public static bool JumpsTo(WorldConnector exit, WorldConnector entry, bool air)
    {
        if (entry.Side != Placement.Opposite(exit.Side))
            return false;
        var target = exit.Target;
        var (dx, dz) = (entry.Cell.X - target.X, entry.Cell.Z - target.Z);
        var ahead = exit.Side switch
        {
            Specs.Direction.North => dx == 0 ? dz : -1,
            Specs.Direction.South => dx == 0 ? -dz : -1,
            Specs.Direction.East => dz == 0 ? -dx : -1,
            _ => dz == 0 ? dx : -1,
        };
        return ahead >= 0 && ahead <= MaxJumpCells && (air || ahead > 0 || entry.Cell.Y != target.Y);
    }
}
