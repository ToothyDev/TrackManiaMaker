using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.3: every piece starts where the previous one ends. Errors: the road ends don't
/// meet (<c>geometry.connector</c>, with expected/actual/delta position) or meet with
/// different connector types (<c>geometry.connector-type</c>), or the road's slope changes
/// abruptly at the joint (<c>geometry.incline</c>, decision 100). Warning: a block with an
/// intended orientation (checkpoints) is driven through backwards (<c>track.orientation</c>, decision 60).
/// </summary>
public static class ConnectorCheck
{
    public static void Run(ValidationContext context)
    {
        var placed = context.Placed;
        var links = context.Path.Links;
        for (var i = 0; i < links.Count; i++)
        {
            if (placed[i] is not { } from || placed[i + 1] is not { } to)
                continue; // unresolved piece, already reported
            var next = i + 1;
            var path = ValidationContext.PiecePath(next);

            if (links[i] is not { } link)
            {
                context.Errors.Add(Disconnected(i, from, i == 0 ? null : links[i - 1]?.Entry, to, path));
                continue;
            }

            if (link.Jump)
            {
                // A jump (task 9.5): the physics judges whether the car gets there and lands well.
                if (context.Blocks[next] is { IntendedEntry: { } jumpIntended } jumpBlock && link.Entry.Index != jumpIntended)
                    context.Warnings.Add(Backwards(next, jumpBlock, jumpIntended, link.Entry.Index, path));
                continue;
            }

            if (!context.Catalog.Fits(link.Exit.Type, link.Entry.Type))
                context.Errors.Add(new ValidationIssue("geometry.connector-type",
                    $"Piece {next} meets piece {i}, but their road ends don't fit: '{link.Exit.Type}' vs '{link.Entry.Type}'.",
                    next, path, Expected: new() { ["type"] = link.Exit.Type }, Actual: new() { ["type"] = link.Entry.Type }));

            if (context.Blocks[next] is { IntendedEntry: { } intended } block && link.Entry.Index != intended)
                context.Warnings.Add(Backwards(next, block, intended, link.Entry.Index, path));

            // Both seen in driving direction: the exit's incline as is, the entry's reversed.
            var drivingIn = Placement.Reverse(link.Entry.Incline);
            if (link.Exit.Incline != drivingIn)
                context.Errors.Add(new ValidationIssue("geometry.incline",
                    $"The road is {Describe(link.Exit.Incline)} at the end of piece {i} but {Describe(drivingIn)} at the start of piece {next}: a rough joint; put a transition piece between.",
                    next, path, Expected: new() { ["incline"] = Name(link.Exit.Incline) }, Actual: new() { ["incline"] = Name(drivingIn) }));
        }
    }

    private static ValidationIssue Backwards(int next, CatalogBlock block, int intended, int entry, string path) =>
        new("track.orientation",
            $"Piece {next} ('{block.Id}') is driven through the wrong way round: it works, but looks backwards. Turn it around (rotate by 180°).",
            next, path + "/direction",
            Expected: new() { ["entryConnector"] = intended }, Actual: new() { ["entryConnector"] = entry });

    private static ValidationIssue Disconnected(int i, PlacedBlock from, WorldConnector? entered, PlacedBlock to, string path)
    {
        var next = i + 1;
        var exits = TrackPath.Exits(from, entered).ToList();
        if (exits.Count == 0)
            return new ValidationIssue("geometry.connector", $"Piece {i} has no road end to leave it by, so piece {next} can't follow it.", next, path);
        var entries = to.Connectors.Where(c => c.CanEnter).ToList();
        if (entries.Count == 0)
            return new ValidationIssue("geometry.connector", $"Piece {next} can't be driven into (e.g. a start).", next, path);

        // Report the closest miss: where one of piece i's road ends leads, and the road end
        // of piece i+1 nearest to it (ties: same facing first, then catalog order).
        var (exit, nearest) = exits
            .SelectMany(e => entries.Select(c => (Exit: e, Entry: c)))
            .OrderBy(p => Distance(p.Entry.Cell, p.Exit.Target))
            .ThenBy(p => p.Entry.Side == Placement.Opposite(p.Exit.Side) ? 0 : 1)
            .First();
        var target = exit.Target;
        var side = Placement.Opposite(exit.Side);

        var delta = new JsonObject();
        if (nearest.Cell.X != target.X) delta["x"] = nearest.Cell.X - target.X;
        if (nearest.Cell.Y != target.Y) delta["y"] = nearest.Cell.Y - target.Y;
        if (nearest.Cell.Z != target.Z) delta["z"] = nearest.Cell.Z - target.Z;

        var where = delta.Count > 0 ? "doesn't start where" : "starts where, but faces a different way than,";
        return new ValidationIssue("geometry.connector",
            $"Piece {next} {where} piece {i} ends: piece {i}'s road leads into cell ({target.X}, {target.Y}, {target.Z}) from the {side} side.",
            next, path, Expected: End(target, side), Actual: End(nearest.Cell, nearest.Side), Delta: delta.Count > 0 ? delta : null);
    }

    private static int Distance(GridCell a, GridCell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z);

    private static JsonObject End(GridCell cell, Specs.Direction side) =>
        new() { ["x"] = cell.X, ["y"] = cell.Y, ["z"] = cell.Z, ["side"] = side.ToString() };

    private static string Name(Incline incline) => incline.ToString().ToLowerInvariant();

    private static string Describe(Incline incline) => incline switch
    {
        Incline.Up => "climbing",
        Incline.Down => "descending",
        _ => "flat",
    };
}
