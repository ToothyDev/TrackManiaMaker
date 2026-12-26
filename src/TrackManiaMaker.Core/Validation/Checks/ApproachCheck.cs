using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// A prefab with an <c>approach</c> rule (decision 81) must be reached the way it needs
/// (<c>track.approach</c>). Going back from it over straight road: enough straight cells is
/// fine; a curve turning the prefab's way (it throws the car the right way, e.g. up a
/// wallride's quarter pipe) is fine; a curve the other way, another prefab or the start
/// before that is not. From the user's in-game test: a right curve straight into a
/// left-turning wallride was "barely" drivable.
/// A <c>departure</c> rule is the same for the road after the prefab, up to the finish
/// (<c>track.departure</c>, decision 82): a wallride's short exit into a curve the other way
/// was "clunky".
/// A rule for tight corners only (decision 235) minds nothing but a flat one-cell corner within
/// its cells: the car leaves that slow and at an angle. Wide and banked curves, prefabs and the
/// start are fine.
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
            Report(context, i, "track.approach", "before", rule, Evaluate(rule, Before(context, i)));
        }
        for (var i = 0; i < context.Variants.Count; i++)
        {
            if (context.Variants[i]?.Departure is not { } rule || i >= links.Count || links[i] is null)
                continue;
            Report(context, i, "track.departure", "after", rule, Evaluate(rule, After(context, i)));
        }
    }

    private static void Report(ValidationContext context, int i, string checkId, string where,
        ApproachRule rule, (bool Ok, int Cells, string? Curve) result)
    {
        var (ok, cells, curve) = result;
        if (ok)
            return;
        var needs = rule.TightCornersOnly
            ? $"{rule.StraightCells} cell(s) of straight road between it and a tight corner"
            : rule.CurveTurn is null
            ? $"{rule.StraightCells} cell(s) of straight road right {where} it"
            : $"{rule.StraightCells} cell(s) of straight road right {where} it, or a {rule.CurveTurn} curve";
        var has = curve is null ? $"{cells} straight cell(s)" : $"{cells} straight cell(s), then a {curve} turn";
        context.Errors.Add(new ValidationIssue(checkId,
            $"Piece {i} ('{context.Spec.Pieces[i].Prefab}') needs {needs}; it has {has}.",
            i, ValidationContext.PiecePath(i),
            Expected: new() { ["straightCells"] = rule.StraightCells, ["curve"] = rule.CurveTurn },
            Actual: new() { ["straightCells"] = cells, ["curve"] = curve }));
    }

    /// <summary>
    /// Judges an approach (departure) from the pieces before (after) the prefab, nearest
    /// first: a plain piece's road ends, or null for the start or a prefab (the road can't
    /// count through those). Running out of pieces is fine: that is the finish, or for the
    /// generator the end of the track so far. Returns whether it is fine, the straight cells
    /// counted, and the curve met (if any).
    /// </summary>
    public static (bool Ok, int Cells, string? Curve) Evaluate(
        ApproachRule rule, IEnumerable<(WorldConnector Entry, WorldConnector Exit)?> before)
    {
        var cells = 0;
        foreach (var piece in before)
        {
            if (piece is not { } p)
                return (rule.TightCornersOnly, cells, null);
            var turn = TrackPath.TurnOf(p.Entry, p.Exit);
            if (turn != "straight")
                return (rule.TightCornersOnly ? !TrackPath.IsTightCorner(p.Entry, p.Exit) : turn == rule.CurveTurn, cells, turn);
            if ((cells += TrackPath.StraightCells(p.Entry, p.Exit)) >= rule.StraightCells)
                return (true, cells, null);
        }
        return (true, cells, null);
    }

    private static IEnumerable<(WorldConnector, WorldConnector)?> Before(ValidationContext context, int index)
    {
        for (var k = index - 1; k >= 1; k--)
            yield return Road(context, k);
        yield return null; // the start
    }

    /// <summary>The pieces after piece <paramref name="index"/>, nearest first, up to (not including) the finish.</summary>
    private static IEnumerable<(WorldConnector, WorldConnector)?> After(ValidationContext context, int index)
    {
        for (var k = index + 1; k < context.Path.Links.Count; k++) // the last piece is the finish
            yield return Road(context, k);
    }

    /// <summary>Piece k's road ends (entry, exit), or null for a prefab or a piece not linked on both sides.</summary>
    private static (WorldConnector, WorldConnector)? Road(ValidationContext context, int k) =>
        context.Variants[k] is null && context.Path.Links[k - 1] is { } before && context.Path.Links[k] is { } after ? (before.Entry, after.Exit) : null;
}
