using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Areas;

public static partial class AreaLayouts
{
    /// <summary>
    /// The cells of a layout another area may cross (issue #41, decision 225), at their floor's level, and whether the band runs
    /// North–South there: the plain floor and the border ring beside it along the path's plain straight steps. The path is
    /// followed from the entry up to the first step that lays cells of its own, and from the exit back to the last one.
    /// </summary>
    internal static List<(GridCell Cell, bool NorthSouth)> Straights(AreaLayout layout)
    {
        var (min, max) = ShiftRange(layout.Width, layout.Path);
        var (left, right) = (layout.Shift - min, max - layout.Shift);
        var axes = new Dictionary<(int X, int Z), bool?>(CellComparer.Instance);

        void Follow(IEnumerable<AreaStep> path, double px, double pz, int hx, int hz, bool back)
        {
            var (toLeft, toRight) = back ? (right, left) : (left, right);
            foreach (var step in path)
            {
                if (step.Side is not null || step.Loop is not null || step.Turnaround is not null || step.Wall is not null || step.UTurn == true)
                    return;
                if (step.Turn == AreaTurn.Straight)
                {
                    if (step.Slope is null && step.Pipe is null)
                        for (var a = 0; a < step.Cells; a++)
                            for (var c = -toRight - 1; c <= toLeft + 1; c++)
                            {
                                // (left of the heading is (hz, −hx): +X is left of +Z)
                                var cell = FrameCell(px, pz, hx, hz, hz, -hx, a, c);
                                axes[cell] = !axes.TryGetValue(cell, out var known) || known == (hx == 0) ? hx == 0 : null;
                            }
                    (px, pz) = (px + hx * step.Cells, pz + hz * step.Cells);
                    continue;
                }
                var toTheLeft = step.Turn == AreaTurn.Left != back;
                var (sx, sz) = toTheLeft ? (hz, -hx) : (-hz, hx);
                var radius = step.Cells - 0.5;
                (px, pz, hx, hz) = (px + radius * (sx + hx), pz + radius * (sz + hz), sx, sz);
            }
        }
        Follow(layout.Path, 0.5, 0, 0, 1, back: false);
        var exit = layout.Shape.Connectors[1];
        var (ex, ez) = Heading(Placement.Opposite(exit.Side));
        Follow(layout.Path.Reverse(), exit.Cell.X + 0.5 - ex * 0.5, exit.Cell.Z + 0.5 - ez * 0.5, ex, ez, back: true);

        // Only plain floor and the ring's own cells: no strip, checkpoint, slope or slope border.
        var other = layout.Variant.Blocks.Where(b => b.Block.Id != layout.Area.Floor.Id).SelectMany(b => b.Cells).Select(c => (c.X, c.Z)).ToHashSet();
        return [.. layout.Floor.Concat(layout.Ring).Where(c => !other.Contains((c.X, c.Z)) && axes.TryGetValue((c.X, c.Z), out var axis) && axis is not null)
            .Select(c => (c, axes[(c.X, c.Z)]!.Value))];
    }
}
