using System.Text.Json;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.GameData;
var shapes = BlockShapes.Load("/home/user/TrackManiaMaker/data/raw/tmnf-blocks.json");
var dir = args[0]; var outDir = args[1];
object Blocks(MapInfo m) => m.Blocks.Select(b => new { n = b.Name, d = b.Direction, x = b.X, y = b.Y, z = b.Z, g = b.IsGround, v = b.Variant, sv = b.SubVariant, s = b.Skin,
    c = (shapes.Place(b) ?? []).Select(u => new[] { u.World.X, u.World.Y, u.World.Z }).ToList(), k = (shapes.Place(b) ?? []).Select(u => string.Join(",", u.WorldClips.Select(x => x is null ? "" : "R"))).ToList() }).ToList();
int i = 0;
foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
{
    try {
        object o;
        if (f.EndsWith(".Challenge.Gbx", StringComparison.OrdinalIgnoreCase)) {
            var m = MapReader.Read(f); if (m.Environment != "Stadium") continue;
            o = new { file = f, kind = "map", name = m.Name, uid = m.Uid, cost = m.Cost, blocks = Blocks(m) };
        } else if (f.EndsWith(".Replay.gbx", StringComparison.OrdinalIgnoreCase)) {
            var r = ReplayReader.Read(f); if (r.Map is null || r.Map.Environment != "Stadium") continue;
            o = new { file = f, kind = "replay", name = r.Map.Name, uid = r.Map.Uid, cost = r.Map.Cost, race = r.RaceTime?.TotalSeconds, blocks = Blocks(r.Map),
                s = r.Samples.Select(s => new[] { s.Time, s.Position.X, s.Position.Y, s.Position.Z, s.Velocity.X, s.Velocity.Y, s.Velocity.Z, s.Gas, s.Brake, s.Steer }
                    // 10-20: rotation (x, y, z, w), spin (x, y, z), sideways speed, wheels on the ground and sliding (bit masks FL, FR, RR, RL), decision 184
                    .Concat(s.Attitude is { } a ? new[] { a.Rotation.X, a.Rotation.Y, a.Rotation.Z, a.Rotation.W, a.AngularVelocity.X, a.AngularVelocity.Y, a.AngularVelocity.Z, a.SideSpeed,
                        a.Wheels.Select((w, k) => w.OnGround ? 1 << k : 0).Sum(), a.Wheels.Select((w, k) => w.Sliding ? 1 << k : 0).Sum() } : []).ToArray()).ToList() };
        } else continue;
        File.WriteAllText(Path.Combine(outDir, $"{i++:D4}.json"), JsonSerializer.Serialize(o));
    } catch (Exception e) { Console.Error.WriteLine($"{f}: {e.Message}"); }
}
Console.WriteLine(i);
