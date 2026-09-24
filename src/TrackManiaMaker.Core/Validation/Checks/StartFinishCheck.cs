using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.2: the first piece is the only start and the last piece is a finish
/// (docs/spec-format.md). A finish anywhere else would end the race early, so it is an
/// error too (decision 57).
/// </summary>
public static class StartFinishCheck
{
    public static void Run(ValidationContext context)
    {
        var blocks = context.Blocks;
        if (blocks.Count == 0)
        {
            context.Errors.Add(new ValidationIssue("track.start-first", "The track has no pieces; it needs at least a start and a finish.", Path: "/pieces"));
            return;
        }

        var last = blocks.Count - 1;
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i] is not { } block)
                continue; // already reported as unknown
            if (i == 0 && block.Role != BlockRole.Start)
                context.Errors.Add(Issue("track.start-first", $"The first piece must be a start, but '{block.Id}' is not.", i, "start", block));
            else if (i > 0 && block.Role == BlockRole.Start)
                context.Errors.Add(Issue("track.extra-start", $"Only the first piece may be a start; piece {i} ('{block.Id}') is one too.", i, "not a start", block));

            if (i == last && block.Role != BlockRole.Finish)
                context.Errors.Add(Issue("track.finish-last", $"The last piece must be a finish, but '{block.Id}' is not.", i, "finish", block));
            else if (i < last && block.Role == BlockRole.Finish)
                context.Errors.Add(Issue("track.finish-early", $"Piece {i} ('{block.Id}') is a finish, which would end the race before the last piece.", i, "not a finish", block));
        }
    }

    private static ValidationIssue Issue(string checkId, string message, int index, string expected, CatalogBlock block) =>
        new(checkId, message, index, ValidationContext.PiecePath(index) + "/block",
            Expected: new() { ["role"] = expected },
            Actual: new() { ["role"] = block.Role.ToString().ToLowerInvariant(), ["block"] = block.Id });
}
