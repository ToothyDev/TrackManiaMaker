using System.Text.Json;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.GameData;
var shapes = BlockShapes.Load("/home/user/TrackManiaMaker/data/raw/tmnf-blocks.json");
var dir = args[0]; var outDir = args[1];
object Blocks(MapInfo m) => m.Blocks.Select(b => new { n = b.Name, d = b.Direction, x = b.X, y = b.Y, z = b.Z, g = b.IsGround, v = b.Variant,
    c = (shapes.Place(b) ?? []).Select(u => new[] { u.World.X, u.World.Y, u.World.Z }).ToList(), k = (shapes.Place(b) ?? []).Select(u => string.Join(",", u.WorldClips.Select(x => x is null ? "" : "R"))).ToList() }).ToList();
int i = 0;
foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
{
    try {
        object o;
        if (f.EndsWith(".Challenge.Gbx", StringComparison.OrdinalIgnoreCase)) {
            var m = MapReader.Read(f); if (m.Environment != "Stadium") continue;
            o = new { file = f, kind = "map", name = m.Name, blocks = Blocks(m) };
        } else if (f.EndsWith(".Replay.gbx", StringComparison.OrdinalIgnoreCase)) {
            var r = ReplayReader.Read(f); if (r.Map is null || r.Map.Environment != "Stadium") continue;
            o = new { file = f, kind = "replay", name = r.Map.Name, race = r.RaceTime?.TotalSeconds, blocks = Blocks(r.Map),
                s = r.Samples.Select(s => new[] { s.Time, s.Position.X, s.Position.Y, s.Position.Z, s.Velocity.X, s.Velocity.Y, s.Velocity.Z, s.Gas, s.Brake, s.Steer }).ToList() };
        } else continue;
        File.WriteAllText(Path.Combine(outDir, $"{i++:D4}.json"), JsonSerializer.Serialize(o));
    } catch (Exception e) { Console.Error.WriteLine($"{f}: {e.Message}"); }
}
Console.WriteLine(i);
