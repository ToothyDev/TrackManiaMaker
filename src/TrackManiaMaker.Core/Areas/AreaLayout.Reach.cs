using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Areas;

/// <summary>
/// How far an area's shape reaches at least, in its own grid, and its exit (decision 201): <see cref="Min"/> and
/// <see cref="Max"/> are the corners of a box each side of which the shape really touches or passes (it may reach further),
/// <see cref="Exit"/> is the cell of its exit and <see cref="ExitSide"/> the side of it the car leaves through.
/// </summary>
public readonly record struct AreaReach(GridCell Min, GridCell Max, GridCell Exit, Direction ExitSide);

public static partial class AreaLayouts
{
    /// <summary>
    /// The <see cref="AreaReach"/> of a layout, worked out from its steps without laying it out: thousands of times
    /// cheaper, and most layouts the generator draws leave the map (decision 201). It follows <see cref="Lay"/>: each
    /// step's floor beside the line and the border ring beside that, only where the step surely lays them (a walled
    /// turn's corner or a loop counts with its line alone). Only for a width, shift and path the generator draws.
    /// </summary>
    public static AreaReach Reach(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift)
    {
        var (min, max) = ShiftRange(width, path);
        var (left, right) = (-min + shift, max - shift);
        var ring = area.Border is not null ? 1 : 0;
        // (the middle of the cell side the line is at, in half cells, so that it stays whole numbers)
        var (px, pz, hx, hz, level) = (1, 0, 0, 1, 0);
        var (minX, maxX, minZ, maxZ, minY, maxY) = (0, 0, 0, 0, 0, 0);

        // The cell k rows on and j cells to the left of the line.
        (int X, int Z) Across(int k, int j) => ((px + hx * (2 * k + 1) + 2 * hz * j) >> 1, (pz + hz * (2 * k + 1) - 2 * hx * j) >> 1);
        void Cover(int k, int j)
        {
            var (x, z) = Across(k, j);
            (minX, maxX, minZ, maxZ) = (Math.Min(minX, x), Math.Max(maxX, x), Math.Min(minZ, z), Math.Max(maxZ, z));
        }
        void Levels(int lowest, int highest) => (minY, maxY) = (Math.Min(minY, lowest), Math.Max(maxY, highest));
        void On(int cells, int toLeft = 0) => (px, pz) = (px + 2 * (hx * cells + hz * toLeft), pz + 2 * (hz * cells - hx * toLeft));

        for (var i = 0; i < path.Count; i++)
        {
            var step = path[i];
            if (step.Loop is { } loop)
            {
                Cover(0, 0);
                level += step.Climb ?? 0;
                On(LoopCells, loop switch { AreaLoop.Left => 1, AreaLoop.Right => -1, _ => 0 });
                Levels(level, level);
                continue;
            }
            if (step.Side is { } side)
            {
                // The band and a shoulder, the slope rows, a shoulder and a band at the new level.
                var sigma = side == AreaSide.Left ? 1 : -1;
                var (rows, near, off) = (step.Rows!.Value, side == AreaSide.Left ? left : right, side == AreaSide.Left ? right : left);
                foreach (var k in new[] { 0, step.Cells - 1 })
                {
                    Cover(k, -sigma * (off + ring));
                    Cover(k, sigma * (near + 2 + rows + left + right + 1 + ring));
                }
                level += step.Slope == AreaSlopeWay.Down ? -SlopeRise(area, rows) : SlopeRise(area, rows);
                On(step.Cells, sigma * (left + right + 3 + rows));
                Levels(level, level);
                continue;
            }
            if (step.Turn == AreaTurn.Straight)
            {
                foreach (var k in new[] { 0, step.Cells - 1 })
                {
                    Cover(k, left + ring);
                    Cover(k, -right - ring);
                }
                if (step.Slope is { } way)
                    level += way == AreaSlopeWay.Down ? -SlopeRise(area, step.Cells) : SlopeRise(area, step.Cells);
                On(step.Cells);
                Levels(level, level);
                continue;
            }
            var toLeft = step.Turn == AreaTurn.Left ? 1 : -1;
            if (step.Turnaround is not null || step.UTurn == true)
            {
                // Back on the lane beside the one it came in on; a ring there stands under the floor (issue #25).
                if (HopRing(area, step))
                    Levels(level - area.Stunt!.Hop!.RingBelow, level);
                On(0, toLeft * (step.Turnaround is not null ? 1 : 2 * (toLeft > 0 ? left : right) + 1));
                (hx, hz) = (-hx, -hz);
                continue;
            }
            // A quarter turn of radius size − ½: its band's outside where it starts and where it ends (a walled turn's floor is its own).
            var outside = -toLeft * ((toLeft > 0 ? right : left) + ring);
            // A banked curve's line moves over onto its bank before the turn, or off it after it (issue #83).
            if (step.Bank is { } climbed && step.RunIn is { } runIn)
                On(runIn, -toLeft * BankClear(climbed));
            if (step.Wall is null)
                Cover(0, outside);
            (px, pz) = (px + (2 * step.Cells - 1) * (hx + toLeft * hz), pz + (2 * step.Cells - 1) * (hz - toLeft * hx));
            (hx, hz) = (toLeft * hz, -toLeft * hx);
            if (step.Wall is null)
                Cover(-1, outside);
            if (step.Slope is { } turnWay)
                level += turnWay == AreaSlopeWay.Down ? -SlopeRise(area, step.Rows!.Value) : SlopeRise(area, step.Rows!.Value);
            // A bank rises outwards: its last row stands on the rows below it.
            Levels(level, level + (step.Bank is { } bank ? SlopeRise(area, bank, withEnd: false) : 0));
            if (step.Bank is { } crossed && step.RunOut is { } runOut)
                On(runOut, toLeft * BankClear(crossed));
        }
        var exit = Across(-1, 0);
        (minX, maxX, minZ, maxZ) = (Math.Min(minX, exit.X), Math.Max(maxX, exit.X), Math.Min(minZ, exit.Z), Math.Max(maxZ, exit.Z));
        return new AreaReach(new GridCell(minX, minY, minZ), new GridCell(maxX, maxY + area.Clearance, maxZ), new GridCell(exit.X, level, exit.Z), Side(hx, hz));
    }

    /// <summary>Levels a slope of this many rows climbs (its start, straights and end), or, without its end, the level its last straight stands on.</summary>
    private static int SlopeRise(CatalogArea area, int rows, bool withEnd = true)
    {
        static int Of(CatalogBlock b)
        {
            var (south, north) = (0, 0);
            foreach (var c in b.Connectors)
                if (c.Side == Direction.South)
                    south = c.Cell.Y;
                else if (c.Side == Direction.North)
                    north = c.Cell.Y;
            return north - south;
        }
        var slope = area.Slope!;
        return rows < 2 ? 0 : Of(slope.Start) + (rows - 2) * Of(slope.Straight) + (withEnd ? Of(slope.End) : 0);
    }
}
