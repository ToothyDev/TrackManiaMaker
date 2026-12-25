using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.5: no two pieces cover the same cell (<c>geometry.overlap</c>), e.g. a track that
/// runs into itself or a road under a start gate, unless the track crosses itself there (<see cref="Crossings"/>, issue #41).
/// Reported once per pair of pieces, on the later piece. The catalog defines no clearance rules yet, so only the cells count.
/// A crossing on one level without a checkpoint piece between the two visits is a warning (<c>track.crossing-shortcut</c>):
/// the player can turn off there and leave out everything between them.
/// </summary>
public static class OverlapCheck
{
    public static void Run(ValidationContext context)
    {
        var owners = new Dictionary<GridCell, List<int>>();
        var columns = new Dictionary<int, Dictionary<(int X, int Z), Crossings.Column>>();
        for (var i = 0; i < context.Placed.Count; i++)
        {
            if (context.Placed[i] is not { } placed)
                continue;
            var reported = new HashSet<int>();
            var crossed = new SortedSet<int>();
            foreach (var cell in placed.Cells)
            {
                if (!owners.TryGetValue(cell, out var here))
                    owners[cell] = here = [];
                foreach (var other in here)
                    if (MayShare(context, other, i, cell, columns))
                        crossed.Add(other);
                    else if (reported.Add(other))
                        context.Errors.Add(new ValidationIssue("geometry.overlap",
                            $"Piece {i} ('{context.Blocks[i]!.Id}') overlaps piece {other} ('{context.Blocks[other]!.Id}') at cell ({cell.X}, {cell.Y}, {cell.Z}).",
                            i, ValidationContext.PiecePath(i),
                            Expected: new() { ["free"] = true },
                            Actual: new() { ["x"] = cell.X, ["y"] = cell.Y, ["z"] = cell.Z, ["pieceIndex"] = other }));
                here.Add(i);
            }
            foreach (var other in crossed)
                if (!reported.Contains(other) && !Crossings.IsBridge(context.Blocks[other]!, context.Blocks[i]!)
                    && !Enumerable.Range(other + 1, i - other - 1).Any(k => IsCheckpoint(context, k)))
                    context.Warnings.Add(new ValidationIssue("track.crossing-shortcut",
                        $"Piece {i} ('{context.Blocks[i]!.Id}') crosses piece {other} ('{context.Blocks[other]!.Id}') on one level with no checkpoint between them: the player can turn off there and leave out the track between.",
                        i, ValidationContext.PiecePath(i),
                        Expected: new() { ["checkpointBetween"] = true },
                        Actual: new() { ["checkpointBetween"] = false, ["pieceIndex"] = other }));
        }
    }

    private static bool IsCheckpoint(ValidationContext context, int piece) =>
        context.Blocks[piece]?.Role == BlockRole.Checkpoint || context.Variants[piece]?.LineGates is not null;

    /// <summary>Whether pieces <paramref name="i"/> and <paramref name="j"/> cross in <paramref name="cell"/>.</summary>
    private static bool MayShare(ValidationContext context, int i, int j, GridCell cell, Dictionary<int, Dictionary<(int X, int Z), Crossings.Column>> columns)
    {
        if (context.Layouts[i] is { } a && context.Layouts[j] is { } b)
            return a.Area.Id == b.Area.Id && Crossings.Cross(Columns(i, a), Columns(j, b), cell);
        return Crossings.SameBlock(context.Blocks[i]!, context.Spec.Pieces[i], context.Blocks[j]!, context.Spec.Pieces[j]) && Crossings.EndsApart(context.Path, i, j);

        Dictionary<(int X, int Z), Crossings.Column> Columns(int piece, Areas.AreaLayout layout)
        {
            if (!columns.TryGetValue(piece, out var known))
            {
                var (entry, exit) = Areas.AreaBorders.Jumped(piece, context.Path);
                columns[piece] = known = Crossings.Columns(layout, context.Spec.Pieces[piece], entry, exit);
            }
            return known;
        }
    }
}
