using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.6: the player must pass every checkpoint to finish (decision 21), so each one has to
/// lie on the driven line: every joint from the start to it, and from it to the finish,
/// connects (<c>track.checkpoint-unreachable</c>). No spacing rules. A spec is one chain, so
/// this points at the first break before or after each cut-off checkpoint.
/// </summary>
public static class CheckpointCheck
{
    public static void Run(ValidationContext context)
    {
        var links = context.Path.Links;
        for (var i = 0; i < context.Blocks.Count; i++)
        {
            // A checkpoint piece, or an area with a checkpoint on its line (decision 104).
            if (context.Blocks[i] is not { } block || block.Role != BlockRole.Checkpoint && context.Variants[i]?.LineGates is null)
                continue;

            // links[k] joins piece k and k + 1; the break before piece i is the last one below i.
            var before = LastBreak(links, 0, i);
            var after = FirstBreak(links, i, links.Count);
            if (before is null && after is null)
                continue;

            var reason = before is { } b
                ? $"the road breaks between pieces {b} and {b + 1}, before it"
                : $"the road breaks between pieces {after} and {after + 1}, after it";
            context.Errors.Add(new ValidationIssue("track.checkpoint-unreachable",
                $"Checkpoint piece {i} ('{block.Id}') is not on the driven line from start to finish: {reason}.",
                i, ValidationContext.PiecePath(i),
                Expected: new() { ["connected"] = true },
                Actual: new() { ["breakAfterPiece"] = before ?? after }));
        }
    }

    private static int? LastBreak(IReadOnlyList<Link?> links, int from, int to)
    {
        for (var k = to - 1; k >= from; k--)
            if (links[k] is null)
                return k;
        return null;
    }

    private static int? FirstBreak(IReadOnlyList<Link?> links, int from, int to)
    {
        for (var k = from; k < to; k++)
            if (links[k] is null)
                return k;
        return null;
    }
}
