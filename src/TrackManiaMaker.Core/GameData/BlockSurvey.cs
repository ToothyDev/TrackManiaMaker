using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.GameData;

/// <summary>A neighbour seen next to a road end: which block, which of its ends, how often.</summary>
public sealed record SurveyNeighbour(string Block, GridCell Cell, Direction Side, int Count);

/// <summary>
/// One side of one cell of a block where a car can pass: the game's clip there (null = no
/// clip, a surface the car simply drives across), how often cars drove in and out through it
/// in replays (and how many of those were in the air), and on the ground the median height
/// of the road surface above the cell's floor (m) and its median grade, seen driving out
/// (+ = climbing). <see cref="Joins"/>: the ends facing it in maps; <see cref="Driven"/>: the
/// ends cars came from or went to.
/// </summary>
public sealed record SurveyEnd(
    GridCell Cell, Direction Side, string? Clip, int In, int Out, int Airborne, double? Height, double? Grade,
    IReadOnlyList<SurveyNeighbour> Joins, IReadOnlyList<SurveyNeighbour> Driven);

/// <summary>A way through a block seen in replays: in through one end, out through another.</summary>
public sealed record SurveyPass(GridCell FromCell, Direction FromSide, GridCell ToCell, Direction ToSide, int Count);

/// <summary>For a "smart" road block: a variant and which of its sides joined other road ends (N, E, S, W letters).</summary>
public sealed record SurveyRoadVariant(int Variant, int Count, IReadOnlyList<(string Sides, int Count)> Sides);

/// <summary>
/// What the user's maps and replays say about one block: in how many maps it is and how often,
/// its variants, in how many replays a car drove through it, and its road ends.
/// </summary>
public sealed record SurveyBlock(
    string Name, int Maps, int Placed, IReadOnlyDictionary<int, int> Variants, int Replays, int Samples,
    IReadOnlyList<SurveyRoadVariant> RoadVariants, IReadOnlyList<SurveyEnd> Ends, IReadOnlyList<SurveyPass> Passes);

/// <summary>Two clip kinds that face each other in maps, and how often.</summary>
public sealed record SurveyClipPair(string A, string B, int Count);

public sealed record BlockSurveyResult(
    string Environment, int Maps, int Replays, double CarHeight, double CellWidth, double CellHeight,
    IReadOnlyList<SurveyClipPair> ClipPairs, IReadOnlyList<SurveyBlock> Blocks);

/// <summary>
/// The block survey (task 9.1): reads real maps and replays and measures how blocks are used,
/// so catalog entries come from data, not guesses (decision 14).
/// <list type="bullet">
/// <item><b>Maps</b> (each distinct map once, replays bring their own map): how often each
///   block is placed, which clips face each other, and for "smart" road blocks which of
///   their sides join other road for each variant.</item>
/// <item><b>Replays</b>: the car's cell every sample is matched to the block covering it (or
///   the cell below: the car drives on top of flat blocks). Where the car moves into a
///   neighbouring cell of another block, the crossing is interpolated at the cell boundary:
///   the car's height gives the road surface there, its velocity the grade.</item>
/// </list>
/// </summary>
public static class BlockSurvey
{
    /// <summary>How far the recorded car position is above the road surface (m): 9.36 on flat ground road at 8 m (TMMakerTest replay).</summary>
    public const double CarHeight = 1.36;

    /// <summary>Vertical acceleration (m/s², downward) from which the car counts as airborne at a crossing.</summary>
    public const double AirborneFall = 15;

    /// <summary>Ends without a clip are listed only when cars drove through them at least this often.</summary>
    public const int MinSurfaceCrossings = 3;

    /// <summary>How many neighbours / passes are listed per end / block.</summary>
    public const int TopCount = 6;

    public static BlockSurveyResult Run(
        BlockShapes shapes, string environment, IEnumerable<MapInfo> maps, IEnumerable<ReplayInfo> replays,
        double cellWidth = 32, double cellHeight = 8)
    {
        var stats = new Dictionary<string, Stats>(StringComparer.Ordinal);
        Stats Of(string name) => stats.TryGetValue(name, out var s) ? s : stats[name] = new Stats();
        var clipPairs = new Dictionary<(string, string), int>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var replayList = replays.Where(r => r.Map?.Environment == environment).ToList();
        var mapCount = 0;

        foreach (var map in maps.Where(m => m.Environment == environment).Concat(replayList.Select(r => r.Map!)))
        {
            if (!seen.Add(MapKey(map)))
                continue;
            mapCount++;
            SurveyMap(shapes, map, Of, clipPairs);
        }

        var replayIndex = 0;
        foreach (var replay in replayList)
            SurveyReplay(shapes, replay, replayIndex++, Of, cellWidth, cellHeight);

        var blocks = new List<SurveyBlock>();
        foreach (var (name, s) in stats.OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            if (shapes.Find(name) is not { } shape)
                continue;
            var ends = new SortedDictionary<(int, int, int, int), SurveyEnd>();
            var units = shape.Units(ground: true);
            foreach (var u in units)
                for (var side = 0; side < 4; side++)
                    if (u.Clips[side] is { } clip)
                        ends[(u.Cell.X, u.Cell.Y, u.Cell.Z, side)] = End(s, u.Cell, (Direction)side, clip);
            foreach (var (cell, side) in s.Ends.Keys)
            {
                var key = (cell.X, cell.Y, cell.Z, (int)side);
                if (!ends.ContainsKey(key) && s.Ends[(cell, side)].In + s.Ends[(cell, side)].Out >= MinSurfaceCrossings)
                    ends[key] = End(s, cell, side, null);
            }
            blocks.Add(new SurveyBlock(name, s.Maps, s.Placed,
                new SortedDictionary<int, int>(s.Variants), s.ReplaySet.Count, s.Samples,
                [.. s.RoadVariants.OrderBy(v => v.Key).Select(v => new SurveyRoadVariant(v.Key, v.Value.Values.Sum(), Top(v.Value)))],
                [.. ends.Values],
                [.. s.Passes.OrderByDescending(p => p.Value).ThenBy(p => p.Key.ToString(), StringComparer.Ordinal).Take(TopCount * 2)
                    .Select(p => new SurveyPass(p.Key.From.Cell, p.Key.From.Side, p.Key.To.Cell, p.Key.To.Side, p.Value))]));
        }
        return new BlockSurveyResult(environment, mapCount, replayList.Count, CarHeight, cellWidth, cellHeight,
            [.. clipPairs.OrderByDescending(p => p.Value).ThenBy(p => p.Key.Item1, StringComparer.Ordinal).ThenBy(p => p.Key.Item2, StringComparer.Ordinal)
                .Select(p => new SurveyClipPair(p.Key.Item1, p.Key.Item2, p.Value))],
            blocks);
    }

    private static SurveyEnd End(Stats s, GridCell cell, Direction side, string? clip)
    {
        var e = s.Ends.GetValueOrDefault((cell, side)) ?? new EndStats();
        return new SurveyEnd(cell, side, clip, e.In, e.Out, e.Airborne,
            Median(e.Heights) is { } h ? Math.Round(h, 2) : null,
            Median(e.Grades) is { } g ? Math.Round(g, 3) : null,
            TopNeighbours(e.Joins), TopNeighbours(e.Driven));
    }

    private static List<SurveyNeighbour> TopNeighbours(Dictionary<(string, GridCell, Direction), int> counts) =>
        [.. counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key.Item1, StringComparer.Ordinal).ThenBy(c => c.Key.ToString(), StringComparer.Ordinal)
            .Take(TopCount).Select(c => new SurveyNeighbour(c.Key.Item1, c.Key.Item2, c.Key.Item3, c.Value))];

    private static List<(string, int)> Top(Dictionary<string, int> counts) =>
        [.. counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).Take(TopCount).Select(c => (c.Key, c.Value))];

    private static double? Median(List<double> values)
    {
        if (values.Count == 0)
            return null;
        var sorted = values.Order().ToList();
        var n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
    }

    /// <summary>Maps count once even when several replays (or the maps folder) bring them.</summary>
    private static string MapKey(MapInfo map)
    {
        long sum = 0;
        foreach (var b in map.Blocks)
            sum = unchecked(sum * 31 + b.X * 1_000_000 + b.Y * 1000 + b.Z + b.Name.Length);
        return $"{map.Name}|{map.Blocks.Count}|{sum}";
    }

    private static void SurveyMap(BlockShapes shapes, MapInfo map, Func<string, Stats> of, Dictionary<(string, string), int> clipPairs)
    {
        var placed = map.Blocks.Select(shapes.Place).ToList();
        foreach (var name in map.Blocks.Select(b => b.Name).Distinct())
            of(name).Maps++;

        var clips = new Dictionary<(GridCell, Direction), (int Block, string Clip, GridCell Local, Direction LocalSide)>();
        for (var i = 0; i < map.Blocks.Count; i++)
        {
            var b = map.Blocks[i];
            var s = of(b.Name);
            s.Placed++;
            s.Variants[b.Variant] = s.Variants.GetValueOrDefault(b.Variant) + 1;
            if (placed[i] is not { } units)
                continue;
            var turns = (int)Enum.Parse<Direction>(b.Direction);
            foreach (var u in units)
                for (var side = 0; side < 4; side++)
                    if (u.WorldClips[side] is { } clip)
                        clips.TryAdd((u.World, (Direction)side), (i, clip, u.Unit.Cell, (Direction)((side - turns + 4) % 4)));
        }

        var joined = new Dictionary<int, HashSet<Direction>>();
        foreach (var ((cell, side), a) in clips)
        {
            if (!clips.TryGetValue((Placement.Neighbour(cell, side), Placement.Opposite(side)), out var o) || o.Block == a.Block)
                continue;
            var ends = of(map.Blocks[a.Block].Name).EndAt(a.Local, a.LocalSide).Joins;
            var key = (map.Blocks[o.Block].Name, o.Local, o.LocalSide);
            ends[key] = ends.GetValueOrDefault(key) + 1;
            if (a.Block < o.Block)
            {
                var pair = string.CompareOrdinal(a.Clip, o.Clip) <= 0 ? (a.Clip, o.Clip) : (o.Clip, a.Clip);
                clipPairs[pair] = clipPairs.GetValueOrDefault(pair) + 1;
            }
            (joined.TryGetValue(a.Block, out var set) ? set : joined[a.Block] = []).Add(a.LocalSide);
        }

        for (var i = 0; i < map.Blocks.Count; i++)
        {
            var b = map.Blocks[i];
            if (shapes.Find(b.Name) is not { IsSmartRoad: true })
                continue;
            var sides = string.Concat(Enum.GetValues<Direction>().Where(d => joined.GetValueOrDefault(i)?.Contains(d) == true).Select(d => d.ToString()[0]));
            var variants = of(b.Name).RoadVariants;
            var counts = variants.TryGetValue(b.Variant, out var c) ? c : variants[b.Variant] = new Dictionary<string, int>(StringComparer.Ordinal);
            counts[sides] = counts.GetValueOrDefault(sides) + 1;
        }
    }

    private static void SurveyReplay(BlockShapes shapes, ReplayInfo replay, int index, Func<string, Stats> of, double cellWidth, double cellHeight)
    {
        var map = replay.Map!;
        var placed = map.Blocks.Select(shapes.Place).ToList();
        var owner = new Dictionary<GridCell, int>();
        for (var i = 0; i < placed.Count; i++)
            foreach (var u in placed[i] ?? [])
                owner.TryAdd(u.World, i);

        var end = replay.RaceTime?.TotalSeconds ?? double.MaxValue;
        var samples = replay.Samples.Where(s => s.Time <= end + 0.05).ToList();
        var at = new (GridCell Cell, int Block)?[samples.Count];
        for (var i = 0; i < samples.Count; i++)
        {
            var p = samples[i].Position;
            var cell = new GridCell((int)Math.Floor(p.X / cellWidth), (int)Math.Floor(p.Y / cellHeight), (int)Math.Floor(p.Z / cellWidth));
            var below = cell with { Y = cell.Y - 1 };
            at[i] = owner.TryGetValue(cell, out var b) ? (cell, b) : owner.TryGetValue(below, out b) ? (below, b) : null;
            if (at[i] is { } hit)
            {
                var s = of(map.Blocks[hit.Block].Name);
                s.Samples++;
                s.ReplaySet.Add(index);
            }
        }

        (int Block, GridCell Cell, Direction Side)? entered = null;
        for (var i = 1; i < samples.Count; i++)
        {
            if (at[i - 1] is not { } a || at[i] is not { } b || a.Block == b.Block)
                continue;
            var (dx, dz) = (b.Cell.X - a.Cell.X, b.Cell.Z - a.Cell.Z);
            if (Math.Abs(dx) + Math.Abs(dz) != 1)
                continue;
            var side = (dx, dz) switch { (0, 1) => Direction.North, (-1, 0) => Direction.East, (0, -1) => Direction.South, _ => Direction.West };
            if (Local(map.Blocks[a.Block], placed[a.Block]!, a.Cell, side) is not { } exit
                || Local(map.Blocks[b.Block], placed[b.Block]!, b.Cell, Placement.Opposite(side)) is not { } entry)
                continue;

            var (s0, s1) = (samples[i - 1], samples[i]);
            var boundary = side is Direction.North or Direction.South ? Math.Max(a.Cell.Z, b.Cell.Z) * cellWidth : Math.Max(a.Cell.X, b.Cell.X) * cellWidth;
            var (p0, p1) = side is Direction.North or Direction.South ? (s0.Position.Z, s1.Position.Z) : (s0.Position.X, s1.Position.X);
            var f = p1 != p0 ? Math.Clamp((boundary - p0) / (p1 - p0), 0, 1) : 0.5;
            var y = s0.Position.Y + f * (s1.Position.Y - s0.Position.Y);
            var (vx, vy, vz) = (Lerp(s0.Velocity.X, s1.Velocity.X, f), Lerp(s0.Velocity.Y, s1.Velocity.Y, f), Lerp(s0.Velocity.Z, s1.Velocity.Z, f));
            var horizontal = Math.Sqrt(vx * vx + vz * vz);
            double? grade = horizontal > 1 ? vy / horizontal : null;
            var airborne = i >= 2 && i + 1 < samples.Count
                && (samples[i + 1].Velocity.Y - samples[i - 2].Velocity.Y) / (samples[i + 1].Time - samples[i - 2].Time) < -AirborneFall;

            var nameA = map.Blocks[a.Block].Name;
            var nameB = map.Blocks[b.Block].Name;
            var endA = of(nameA).EndAt(exit.Cell, exit.Side);
            var endB = of(nameB).EndAt(entry.Cell, entry.Side);
            endA.Out++;
            endB.In++;
            Record(endA, airborne, y - CarHeight - a.Cell.Y * cellHeight, grade);
            Record(endB, airborne, y - CarHeight - b.Cell.Y * cellHeight, -grade);
            var keyB = (nameB, entry.Cell, entry.Side);
            endA.Driven[keyB] = endA.Driven.GetValueOrDefault(keyB) + 1;
            var keyA = (nameA, exit.Cell, exit.Side);
            endB.Driven[keyA] = endB.Driven.GetValueOrDefault(keyA) + 1;

            if (entered is { } e && e.Block == a.Block)
            {
                var pass = ((e.Cell, e.Side), (exit.Cell, exit.Side));
                var passes = of(nameA).Passes;
                passes[pass] = passes.GetValueOrDefault(pass) + 1;
            }
            entered = (b.Block, entry.Cell, entry.Side);
        }
    }

    private static void Record(EndStats end, bool airborne, double height, double? grade)
    {
        if (airborne)
        {
            end.Airborne++;
            return;
        }
        end.Heights.Add(height);
        if (grade is { } g)
            end.Grades.Add(g);
    }

    private static double Lerp(double a, double b, double f) => a + f * (b - a);

    /// <summary>A world cell and side of a placed block → the unit's local cell and side.</summary>
    private static (GridCell Cell, Direction Side)? Local(MapBlock block, IReadOnlyList<PlacedUnit> units, GridCell world, Direction worldSide)
    {
        var turns = (int)Enum.Parse<Direction>(block.Direction);
        foreach (var u in units)
            if (u.World == world)
                return (u.Unit.Cell, (Direction)(((int)worldSide - turns + 4) % 4));
        return null;
    }

    private sealed class Stats
    {
        public int Maps;
        public int Placed;
        public int Samples;
        public readonly Dictionary<int, int> Variants = [];
        public readonly HashSet<int> ReplaySet = [];
        public readonly Dictionary<int, Dictionary<string, int>> RoadVariants = [];
        public readonly Dictionary<(GridCell, Direction), EndStats> Ends = [];
        public readonly Dictionary<((GridCell Cell, Direction Side) From, (GridCell Cell, Direction Side) To), int> Passes = [];

        public EndStats EndAt(GridCell cell, Direction side) =>
            Ends.TryGetValue((cell, side), out var e) ? e : Ends[(cell, side)] = new EndStats();
    }

    private sealed class EndStats
    {
        public int In;
        public int Out;
        public int Airborne;
        public readonly List<double> Heights = [];
        public readonly List<double> Grades = [];
        public readonly Dictionary<(string, GridCell, Direction), int> Joins = [];
        public readonly Dictionary<(string, GridCell, Direction), int> Driven = [];
    }
}
