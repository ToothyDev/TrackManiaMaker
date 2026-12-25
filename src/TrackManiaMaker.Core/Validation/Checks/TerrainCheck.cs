using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Terrain;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Issue #37 (decision 221): the ground can have the shape the blocks need. Reported on the piece that asks for it:
/// <c>terrain.map-edge</c> (a patch or hill would reach over the map's edge), <c>terrain.height</c> (no ground can be at that height
/// there: not a whole step up, or other pieces need it higher), <c>terrain.shape</c> (it is flat, a border or a hill the other way)
/// and <c>terrain.overlap</c> (the ground other pieces need reaches up into the piece).
/// </summary>
public static class TerrainCheck
{
    public static void Run(ValidationContext context)
    {
        if (context.Terrain is not { } ground)
            return;
        foreach (var p in ground.Problems.GroupBy(p => (p.PieceIndex, p.Kind)).Select(g => g.First()))
        {
            var id = context.Blocks[p.PieceIndex]!.Id;
            var (check, what) = p.Kind switch
            {
                TerrainProblemKind.MapEdge => ("terrain.map-edge", $"needs ground that reaches over the map's edge at ({p.X}, {p.Z}): a patch needs a cell of border all round, a hill its flanks too"),
                TerrainProblemKind.Height => ("terrain.height", $"needs ground at height {p.NeededY} at ({p.X}, {p.Z}), where it "
                    + (p.ActualY is { } y ? $"is at {y} because of other pieces" : $"can't be (heights go up in steps of {context.Catalog.Terrain!.Step} from {context.Catalog.Grid.GroundY - 1})")),
                TerrainProblemKind.Shape => ("terrain.shape", $"needs ground of another shape at ({p.X}, {p.Z}): other pieces raise the cells around it"),
                _ => ("terrain.overlap", $"is in the way of the ground other pieces need at ({p.X}, {p.Z})"),
            };
            context.Errors.Add(new ValidationIssue(check, $"Piece {p.PieceIndex} ('{id}') {what}.", p.PieceIndex, ValidationContext.PiecePath(p.PieceIndex),
                Expected: p.NeededY is { } needed ? new() { ["groundY"] = needed } : null,
                Actual: new() { ["x"] = p.X, ["z"] = p.Z, ["groundY"] = p.ActualY is { } actual ? JsonValue.Create(actual) : null },
                Delta: p.Kind == TerrainProblemKind.Height && p.ActualY is { } a ? new() { ["groundY"] = a - p.NeededY } : null));
        }
    }
}
