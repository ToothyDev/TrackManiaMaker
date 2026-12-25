using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Catalog;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Task 4.4: every cell of every piece is inside the environment's map, and not below the
/// ground (<c>geometry.out-of-bounds</c>); plus the catalog's per-block rules: ground-only /
/// air-only blocks (<c>geometry.placement</c>, decision 47; for a prefab, each block inside
/// it) and allowed rotations (<c>geometry.direction</c>).
/// </summary>
public static class BoundsCheck
{
    public static void Run(ValidationContext context)
    {
        var grid = context.Catalog.Grid;
        for (var i = 0; i < context.Blocks.Count; i++)
        {
            if (context.Blocks[i] is not { } block || context.Placed[i] is not { } placed)
                continue;
            var piece = context.Spec.Pieces[i];
            var path = ValidationContext.PiecePath(i);

            // Report the cell that is furthest outside, so the delta says how far to move the piece.
            var worst = placed.Cells
                .Select(c => (Cell: c, Delta: Outside(c, grid)))
                .Where(c => c.Delta.Count > 0)
                .OrderByDescending(c => c.Delta.Sum(d => Math.Abs((int)d.Value!)))
                .FirstOrDefault();
            if (worst.Delta is { } delta)
                context.Errors.Add(new ValidationIssue("geometry.out-of-bounds",
                    $"Piece {i} ('{block.Id}') covers cell ({worst.Cell.X}, {worst.Cell.Y}, {worst.Cell.Z}), outside the map " +
                    $"(x and z 0 to {grid.SizeX - 1}/{grid.SizeZ - 1}, y {grid.GroundY} to {grid.SizeY - 1}).",
                    i, path,
                    Expected: new() { ["minX"] = 0, ["maxX"] = grid.SizeX - 1, ["minY"] = grid.GroundY, ["maxY"] = grid.SizeY - 1, ["minZ"] = 0, ["maxZ"] = grid.SizeZ - 1 },
                    Actual: new() { ["x"] = worst.Cell.X, ["y"] = worst.Cell.Y, ["z"] = worst.Cell.Z },
                    Delta: delta));

            var inner = context.Variants[i] is null
                ? [(BlockIndex: (int?)null, Block: block, Y: piece.Y)]
                : context.Expanded.Where(b => b.PieceIndex == i).OrderBy(b => b.BlockIndex).Select(b => (b.BlockIndex, b.Block, b.Y)).ToList();
            foreach (var (blockIndex, innerBlock, y) in inner)
            {
                var what = blockIndex is null ? $"Piece {i} ('{innerBlock.Id}')" : $"Piece {i} ('{block.Id}'), block {blockIndex} ('{innerBlock.Id}'),";
                var onGround = y == grid.GroundY;
                // (a block that stands on terrain works wherever the ground can be: the terrain check)
                if (innerBlock.Placement == BlockPlacement.Ground && !onGround && innerBlock.Terrain is null)
                    context.Errors.Add(new ValidationIssue("geometry.placement",
                        $"{what} only works on the ground (y = {grid.GroundY}).",
                        i, path + "/y", Expected: new() { ["y"] = grid.GroundY }, Actual: new() { ["y"] = y },
                        Delta: new() { ["y"] = y - grid.GroundY }, BlockIndex: blockIndex));
                else if (innerBlock.Placement == BlockPlacement.Air && onGround)
                    context.Errors.Add(new ValidationIssue("geometry.placement",
                        $"{what} can't be placed on the ground (y = {grid.GroundY}); raise it.",
                        i, path + "/y", Expected: new() { ["y"] = $"not {grid.GroundY}" }, Actual: new() { ["y"] = y }, BlockIndex: blockIndex));
            }

            if (!block.Directions.Contains(piece.Direction))
                context.Errors.Add(new ValidationIssue("geometry.direction",
                    $"Piece {i} ('{block.Id}') can't face {piece.Direction}; allowed: {string.Join(", ", block.Directions)}.",
                    i, path + "/direction",
                    Expected: new() { ["direction"] = new JsonArray([.. block.Directions.Select(d => JsonValue.Create(d.ToString()))]) },
                    Actual: new() { ["direction"] = piece.Direction.ToString() }));
        }
    }

    /// <summary>How far a cell is outside the grid, per axis (negative = below the minimum); empty when inside.</summary>
    private static JsonObject Outside(GridCell c, CatalogGrid grid)
    {
        var delta = new JsonObject();
        Add("x", c.X, 0, grid.SizeX - 1);
        Add("y", c.Y, grid.GroundY, grid.SizeY - 1);
        Add("z", c.Z, 0, grid.SizeZ - 1);
        return delta;

        void Add(string axis, int value, int min, int max)
        {
            if (value < min) delta[axis] = value - min;
            else if (value > max) delta[axis] = value - max;
        }
    }
}
