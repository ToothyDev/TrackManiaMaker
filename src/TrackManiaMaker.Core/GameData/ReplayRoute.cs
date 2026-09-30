using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Replays;

namespace TrackManiaMaker.Core.GameData;

/// <summary>
/// The cells a car drove through in a replay, in order (decision 86): where the importer should
/// follow a real map's road. Between two samples (0.1 s apart, up to ~30 m at top speed) the
/// position is interpolated every <see cref="StepMetres"/>, so no cell is skipped. The car rides
/// on top of flat blocks (platforms), so the cell below the car counts too when a block covers it
/// (then both are listed: first the car's cell, then the one below).
/// </summary>
public static class ReplayRoute
{
    public const double StepMetres = 4;

    public static IReadOnlyList<GridCell> Cells(ReplayInfo replay, BlockShapes shapes, double cellWidth = 32, double cellHeight = 8)
    {
        var map = replay.Map ?? throw new InvalidDataException("The replay has no map.");
        var occupied = new HashSet<GridCell>();
        foreach (var block in map.Blocks)
            foreach (var unit in shapes.Place(block) ?? [])
                occupied.Add(unit.World);

        var end = replay.RaceTime?.TotalSeconds ?? double.MaxValue;
        var samples = replay.Samples.Where(s => s.Time <= end + 0.05).ToList();
        var route = new List<GridCell>();
        void Add(Vec3 p)
        {
            var cell = new GridCell((int)Math.Floor(p.X / cellWidth), (int)Math.Floor(p.Y / cellHeight), (int)Math.Floor(p.Z / cellWidth));
            var below = cell with { Y = cell.Y - 1 };
            if (route.Count >= 2 && route[^2] == cell && route[^1] == below)
                return; // still in the same place
            if (occupied.Contains(cell) || !occupied.Contains(below))
                AddCell(cell);
            if (occupied.Contains(below))
                AddCell(below);
        }
        void AddCell(GridCell cell)
        {
            if (route.Count == 0 || route[^1] != cell)
                route.Add(cell);
        }
        for (var i = 0; i < samples.Count; i++)
        {
            var p = samples[i].Position;
            if (i > 0)
            {
                var q = samples[i - 1].Position;
                var steps = (int)Math.Ceiling(Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y) + (p.Z - q.Z) * (p.Z - q.Z)) / StepMetres);
                for (var k = 1; k < steps; k++)
                {
                    var f = (double)k / steps;
                    Add(new Vec3(q.X + f * (p.X - q.X), q.Y + f * (p.Y - q.Y), q.Z + f * (p.Z - q.Z)));
                }
            }
            Add(p);
        }
        return route;
    }
}
