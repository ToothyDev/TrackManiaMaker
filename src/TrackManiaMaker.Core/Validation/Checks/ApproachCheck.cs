using TrackManiaMaker.Core.Geometry;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// A prefab with an <c>approach</c> rule (decision 81) must be reached the way it needs
/// (<c>track.approach</c>). Going back from it over straight road: enough straight cells is
/// fine; a curve turning the prefab's way (it throws the car the right way, e.g. up a
/// wallride's quarter pipe) is fine; a curve the other way, another prefab or the start
/// before that is not. From the user's in-game test: a right curve straight into a
/// left-turning wallride was "barely" drivable.
/// </summary>
public static class ApproachCheck
{
    public static void Run(ValidationContext context)
    {
        var links = context.Path.Links;
        for (var i = 1; i < context.Variants.Count; i++)
        {
            if (context.Variants[i]?.Approach is not { } rule || links[i - 1] is null)
                continue;
            var (ok, cells, curve) = Evaluate(rule, Before(context, i));
            if (ok)
                continue;
            var needs = rule.CurveTurn is null
                ? $"{rule.StraightCells} cell(s) of straight road right before it"
                : $"{rule.StraightCells} cell(s) of straight road right before it, or a {rule.CurveTurn} curve";
            var has = curve is null ? $"{cells} straight cell(s)" : $"{cells} straight cell(s) after a {curve} turn";
            context.Errors.Add(new ValidationIssue("track.approach",
                $"Piece {i} ('{context.Spec.Pieces[i].Prefab}') needs {needs}; it has {has}.",
                i, ValidationContext.PiecePath(i),
                Expected: new() { ["straightCells"] = rule.StraightCells, ["curve"] = rule.CurveTurn },
                Actual: new() { ["straightCells"] = cells, ["curve"] = curve }));
        }
    }

    /// <summary>
    /// Judges the approach from the pieces before the prefab, nearest first: a plain piece's
    /// road ends, or null for the start or a prefab (the approach can't go through those).
    /// Returns whether it is fine, the straight cells counted, and the curve met (if any).
    /// </summary>
    public static (bool Ok, int Cells, string? Curve) Evaluate(
        (int StraightCells, string? CurveTurn) rule, IEnumerable<(WorldConnector Entry, WorldConnector Exit)?> before)
    {
        var cells = 0;
        foreach (var piece in before)
        {
            if (piece is not { } p)
                break;
            var turn = TrackPath.TurnOf(p.Entry, p.Exit);
            if (turn != "straight")
                return (turn == rule.CurveTurn, cells, turn);
            if ((cells += TrackPath.StraightCells(p.Entry, p.Exit)) >= rule.StraightCells)
                return (true, cells, null);
        }
        return (false, cells, null);
    }

    private static IEnumerable<(WorldConnector, WorldConnector)?> Before(ValidationContext context, int index)
    {
        var links = context.Path.Links;
        for (var k = index - 1; k >= 1; k--)
        {
            if (context.Variants[k] is not null || links[k - 1] is not { } before || links[k] is not { } after)
                yield return null;
            else
                yield return (before.Entry, after.Exit);
        }
        yield return null; // the start
    }
}
