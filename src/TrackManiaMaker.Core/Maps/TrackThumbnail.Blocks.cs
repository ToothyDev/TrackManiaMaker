using SkiaSharp;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Maps;

/// <summary>A block of the map with its cells and clips in the world (<see cref="BlockShapes.Place"/>), for the thumbnail.</summary>
public sealed record ThumbnailBlock(string Name, IReadOnlyList<PlacedUnit> Units);

/// <summary>
/// Every block of the map from above (task 14.3, decision 195), its cells coloured by its family (road, platform, quarter
/// pipe, border, turbo, dirt; told by the game name, for the picture only), road blocks as a curve between the road ends
/// that join, higher cells lighter and casting a shadow. The general shape, not every detail: a road with a hole is road.
/// </summary>
internal static class Blocks
{
    private enum Family { Ground, Road, Dirt, Platform, Wall, Border, Turbo, Other }

    private static readonly Dictionary<Family, SKColor> Colors = new()
    {
        [Family.Road] = SKColor.Parse("5B6067"),
        [Family.Ground] = SKColor.Parse("6B5236"),
        [Family.Dirt] = SKColor.Parse("9A7448"),
        [Family.Platform] = SKColor.Parse("AEB8C2"),
        [Family.Wall] = SKColor.Parse("6FA0D8"),
        [Family.Border] = SKColor.Parse("B86A62"),
        [Family.Turbo] = SKColor.Parse("F2A23A"),
        [Family.Other] = SKColor.Parse("8E959C"),
    };

    /// <summary>A block's family by its game name without the environment's prefix (e.g. "Stadium"); null = not drawn (pylons, clip caps).</summary>
    private static Family? Of(string name, string environment)
    {
        if (name.StartsWith("Pylon") || name.EndsWith("Clip"))
            return null;
        var n = name.StartsWith(environment, StringComparison.Ordinal) ? name[environment.Length..] : name;
        return n is "Dirt" or "DirtBorder" or "DirtHill" ? Family.Ground
            : n.Contains("Dirt") ? Family.Dirt
            : n.StartsWith("Road") || n.StartsWith("Hole") ? Family.Road
            : n.Contains("Border") ? Family.Border
            : n.Contains("Turbo") ? Family.Turbo
            : n.Contains("Wall") || n.Contains("Loop") || n.Contains("Pipe") ? Family.Wall
            : n.StartsWith("Circuit") || n.StartsWith("Platform") ? Family.Platform
            : Family.Other;
    }

    public static void Draw(SKCanvas canvas, IReadOnlyList<ThumbnailBlock> blocks, string environment,
        Func<double, double, SKPoint> at, double cell, double cellHeight, double ground)
    {
        var cellPx = at(0, 0).X - at(cell, 0).X;
        var drawn = blocks.Select(b => (b.Name, b.Units, Family: Of(b.Name, environment))).Where(b => b.Family is not null)
            .OrderBy(b => b.Family == Family.Ground ? 0 : 1).ThenBy(b => b.Units.Min(u => u.World.Y)).ThenBy(b => b.Family == Family.Road ? 1 : 0).ToList();
        float Lift(int y) => (float)Math.Clamp((y * cellHeight - ground) * TrackThumbnail.ShadowPerMetre, 0, TrackThumbnail.MaxShadow);
        var roadPx = cellPx * 0.62f;
        var shadowColor = SKColors.Black.WithAlpha(70);

        // Which cell sides have a clip, to tell which ends of a smart road (clips on all sides) really join a neighbour.
        var clips = new HashSet<(GridCell, int)>();
        foreach (var b in blocks)
            foreach (var u in b.Units)
                for (var s = 0; s < 4; s++)
                    if (u.WorldClips[s] is not null)
                        clips.Add((u.World, s));
        bool Joined(GridCell c, int side) => clips.Contains((Placement.Neighbour(c, (Direction)side), (side + 2) % 4));

        // Road blocks: the road's path between the ends that join (a smart road has clips on all sides).
        var roads = new Dictionary<int, SKPath>();
        for (var k = 0; k < drawn.Count; k++)
        {
            var b = drawn[k];
            var ends = b.Units.SelectMany(u => Enumerable.Range(0, 4).Where(s => u.WorldClips[s] is not null).Select(s => (u.World, Side: s))).ToList();
            if (ends.Count > 2)
                ends = [.. ends.Where(e => Joined(e.World, e.Side))];
            if (b.Family is Family.Road or Family.Dirt && ends.Count is 1 or 2)
                roads[k] = RoadPath(b.Units, ends, at, cell);
            // A crossing or a bridge: the two roads straight across it, as one shape.
            else if (b.Family is Family.Road or Family.Dirt && ends.Count == 4)
            {
                var across = ends.Where(e => e.Side < 2).Select(e => ends.Where(o => o.Side == e.Side + 2 && o.World.Y == e.World.Y
                    && (e.Side == 0 ? o.World.X == e.World.X : o.World.Z == e.World.Z)).Prepend(e).ToList()).ToList();
                if (across.Count == 2 && across.All(a => a.Count == 2))
                {
                    using var both = new SKPathBuilder();
                    foreach (var a in across)
                    {
                        using var one = RoadPath(b.Units, a, at, cell);
                        both.AddPath(one);
                    }
                    roads[k] = both.Detach();
                }
            }
        }

        // Shadows first, under everything.
        using (var shadow = TrackThumbnail.Fill(shadowColor))
        using (var roadShadow = TrackThumbnail.Stroke(shadowColor, roadPx + 2))
            for (var k = 0; k < drawn.Count; k++)
            {
                var d = Lift(drawn[k].Units.Min(u => u.World.Y));
                if (d <= 0.5f)
                    continue;
                if (roads.TryGetValue(k, out var path))
                {
                    canvas.Save();
                    canvas.Translate(d, d);
                    canvas.DrawPath(path, roadShadow);
                    canvas.Restore();
                }
                else
                    foreach (var u in drawn[k].Units)
                        canvas.DrawRect(Rect(u, at, cell, Lift(u.World.Y)), shadow);
            }

        using var fill = TrackThumbnail.Fill(SKColors.Gray);
        using var edge = TrackThumbnail.Stroke(SKColors.Black.WithAlpha(28), 0.5f);
        edge.StrokeCap = SKStrokeCap.Butt;
        using var outline = TrackThumbnail.Stroke(TrackThumbnail.Outline, roadPx + 2);
        using var asphalt = TrackThumbnail.Stroke(SKColors.Gray, roadPx);
        (outline.StrokeCap, asphalt.StrokeCap) = (SKStrokeCap.Butt, SKStrokeCap.Butt);
        for (var k = 0; k < drawn.Count; k++)
        {
            var b = drawn[k];
            var color = Lighter(Colors[b.Family!.Value], b.Units.Min(u => u.World.Y) * cellHeight - ground);
            if (roads.TryGetValue(k, out var path))
            {
                asphalt.Color = color;
                canvas.DrawPath(path, outline);
                canvas.DrawPath(path, asphalt);
                continue;
            }
            fill.Color = color;
            foreach (var u in b.Units)
            {
                var r = Rect(u, at, cell, 0);
                canvas.DrawRect(r, fill);
                canvas.DrawRect(r, edge);
            }
        }
    }

    /// <summary>The road of a road block: from one road end to the other (a cubic curve leaving each end straight in).</summary>
    private static SKPath RoadPath(IReadOnlyList<PlacedUnit> units, List<(GridCell World, int Side)> ends, Func<double, double, SKPoint> at, double cell)
    {
        (double X, double Z) Dir(int side) => Placement.Step((Direction)side);
        (double X, double Z) Mid(GridCell c, int side)
        {
            var (dx, dz) = Dir(side);
            return ((c.X + 0.5 + dx / 2) * cell, (c.Z + 0.5 + dz / 2) * cell);
        }
        var (a, sa) = (Mid(ends[0].World, ends[0].Side), Dir(ends[0].Side));
        (double X, double Z) b;
        (double X, double Z) sb;
        if (ends.Count == 2)
            (b, sb) = (Mid(ends[1].World, ends[1].Side), Dir(ends[1].Side));
        else
        {
            // One road end (start, finish): straight across the block.
            var far = units.OrderByDescending(u => Math.Abs((u.World.X + 0.5) * cell - a.X) + Math.Abs((u.World.Z + 0.5) * cell - a.Z)).First().World;
            var opposite = (ends[0].Side + 2) % 4;
            (b, sb) = (Mid(far, opposite), Dir(opposite));
        }
        var length = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) * 0.5;
        using var builder = new SKPathBuilder();
        builder.MoveTo(at(a.X, a.Z));
        builder.CubicTo(at(a.X - sa.X * length, a.Z - sa.Z * length), at(b.X - sb.X * length, b.Z - sb.Z * length), at(b.X, b.Z));
        return builder.Detach();
    }

    private static SKRect Rect(PlacedUnit u, Func<double, double, SKPoint> at, double cell, float offset)
    {
        var p = at(u.World.X * cell, u.World.Z * cell);
        var q = at((u.World.X + 1) * cell, (u.World.Z + 1) * cell);
        return new SKRect(Math.Min(p.X, q.X) + offset, Math.Min(p.Y, q.Y) + offset, Math.Max(p.X, q.X) + offset, Math.Max(p.Y, q.Y) + offset);
    }

    private static SKColor Lighter(SKColor c, double height)
    {
        var f = Math.Clamp(height / 120, 0, 0.35);
        byte Up(byte v) => (byte)Math.Round(v + (255 - v) * f);
        return new SKColor(Up(c.Red), Up(c.Green), Up(c.Blue));
    }
}
