using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.5: no two pieces cover the same cell (<c>geometry.overlap</c>), e.g. a track that
/// runs into itself or a road under a start gate. Reported once per pair of pieces, on the
/// later piece. The catalog defines no clearance rules yet, so only the cells count.
/// </summary>
public static class OverlapCheck
{
    public static void Run(ValidationContext context)
    {
        var owner = new Dictionary<GridCell, int>();
        for (var i = 0; i < context.Placed.Count; i++)
        {
            if (context.Placed[i] is not { } placed)
                continue;
            var reported = new HashSet<int>();
            foreach (var cell in placed.Cells)
            {
                if (owner.TryGetValue(cell, out var other))
                {
                    if (reported.Add(other))
                        context.Errors.Add(new ValidationIssue("geometry.overlap",
                            $"Piece {i} ('{context.Blocks[i]!.Id}') overlaps piece {other} ('{context.Blocks[other]!.Id}') at cell ({cell.X}, {cell.Y}, {cell.Z}).",
                            i, ValidationContext.PiecePath(i),
                            Expected: new() { ["free"] = true },
                            Actual: new() { ["x"] = cell.X, ["y"] = cell.Y, ["z"] = cell.Z, ["pieceIndex"] = other }));
                }
                else
                {
                    owner[cell] = i;
                }
            }
        }
    }
}
