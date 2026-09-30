using TrackManiaMaker.Core.Areas;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 8.11: no area floor runs into the side wall of a slope (<c>geometry.open-edge</c>),
/// e.g. a 2-wide area joining a 3-wide slope one cell off to the side: its outer floor cell
/// meets the end of the slope's border wall, and the car can drive off behind it (the user's
/// in-game test). The flat border ring is decoration and closes itself around the floor
/// (decision 96); a slope's walls are part of its area and can't. Reported once per pair of
/// pieces, on the later piece.
/// </summary>
public static class AreaEdgeCheck
{
    public static void Run(ValidationContext context)
    {
        if (context.Catalog.Areas.Count == 0 || context.Spec.Pieces.All(p => p.Area is null))
            return;
        var reported = new HashSet<(int, int)>();
        foreach (var (floor, wall) in AreaBorders.FloorBesideSlopeWalls(context.Expanded, context.Catalog.Areas))
        {
            var (a, b) = (Math.Min(floor.PieceIndex, wall.PieceIndex), Math.Max(floor.PieceIndex, wall.PieceIndex));
            if (!reported.Add((a, b)))
                continue;
            context.Errors.Add(new ValidationIssue("geometry.open-edge",
                $"Piece {floor.PieceIndex}'s floor at ({floor.X}, {floor.Y}, {floor.Z}) runs into the side wall of piece {wall.PieceIndex}'s slope " +
                $"at ({wall.X}, {wall.Y}, {wall.Z}): the car could drive off behind the wall. Line the area up with the slope (shift) or make it as wide.",
                b, ValidationContext.PiecePath(b),
                Expected: new() { ["free"] = true },
                Actual: new() { ["x"] = wall.X, ["y"] = wall.Y, ["z"] = wall.Z, ["floorPiece"] = floor.PieceIndex, ["wallPiece"] = wall.PieceIndex }));
        }
    }
}
