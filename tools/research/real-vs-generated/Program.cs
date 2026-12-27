// Generated specs as the JSON of tools/research/dump: the map's blocks, and a "ride" sampled at 10 Hz along the simulated driving line.
// Usage: gdump <spec folder> <out folder>
using System.Text.Json;
using TrackManiaMaker.Core.Building; using TrackManiaMaker.Core.Catalog; using TrackManiaMaker.Core.GameData; using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics; using TrackManiaMaker.Core.Prefabs; using TrackManiaMaker.Core.Specs; using TrackManiaMaker.Core.Validation;
var data = "/home/user/TrackManiaMaker/data";
var shapes = BlockShapes.Load(data + "/raw/tmnf-blocks.json");
var dir = args[0]; var outDir = args[1];
var env = DataFolder.FromFolder(data).Load("Stadium")!; var (catalog, prefabs, physics) = (env.Catalog, env.Prefabs, env.Physics!);
Parallel.ForEach(Directory.EnumerateFiles(dir, "*.json").OrderBy(x => x, StringComparer.Ordinal), new ParallelOptions { MaxDegreeOfParallelism = 4 }, f =>
{
    var spec = SpecJson.Read(File.ReadAllBytes(f));
    var blocks = TrackBuilder.ToBlocks(spec, catalog, prefabs);
    var line = TrackBuilder.Line(spec, catalog, prefabs, physics);
    var profile = SpecValidation(spec);
    var by = profile.Pieces.ToDictionary(p => p.PieceIndex);
    var pts = line.Points; var s = new List<double[]>(); double t = 0, next = 0;
    for (var i = 0; i < pts.Count; i++)
    {
        var p = pts[i]; if (!by.TryGetValue(p.Piece, out var q)) continue;
        var a = line.FirstPoint[p.Piece]; var b = p.Piece + 1 < line.FirstPoint.Count ? line.FirstPoint[p.Piece + 1] : pts.Count - 1;
        var (s0, s1) = (pts[a].S, pts[b].S); var u = s1 > s0 ? Math.Clamp((p.S - s0) / (s1 - s0), 0, 1) : 0;
        var v = q.EntryKmh + (q.ExitKmh - q.EntryKmh) * u;
        // the piece's own time, spread over its points
        if (i > 0) t += pts[i].Piece == pts[i - 1].Piece ? q.Seconds / Math.Max(1, b - a) : by.TryGetValue(pts[i - 1].Piece, out var r) ? r.Seconds / Math.Max(1, a - line.FirstPoint[pts[i - 1].Piece]) : 0;
        if (t < next) continue; next = t + 0.0999;
        var j = Math.Min(i + 1, pts.Count - 1); var k = Math.Max(i - 1, 0);
        var (dx, dy, dz) = (pts[j].X - pts[k].X, pts[j].Height - pts[k].Height, pts[j].Z - pts[k].Z); var l = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy + dz * dz));
        s.Add([Math.Round(t, 2), p.X, p.Height + 0.5, p.Z, v / 3.6 * dx / l, v / 3.6 * dy / l, v / 3.6 * dz / l, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, p.Gap ? 0 : 15, 0, p.Wall is null ? 0 : 1, p.Piece, p.TurnRadius]);
    }
    var o = new { file = f, kind = "replay", name = Path.GetFileNameWithoutExtension(f), uid = f, race = profile.Pieces.Sum(p => p.Seconds),
        flights = profile.Flights.Select(x => new { x.Metres, x.Height, x.Jump, x.Gap, x.SpeedKmh }),
        pieces = spec.Pieces.Select(p => new { b = p.Block ?? p.Prefab ?? p.Area }),
        blocks = blocks.Select(b => new { n = b.Name, d = b.Direction, x = b.X, y = b.Y, z = b.Z, g = b.IsGround, v = b.Variant, sv = b.SubVariant, s = b.Skin, c = (shapes.Place(b) ?? []).Select(u => new[] { u.World.X, u.World.Y, u.World.Z }) }), s };
    File.WriteAllText(Path.Combine(outDir, Path.GetFileName(f)), JsonSerializer.Serialize(o));
});
SpeedProfile SpecValidation(TrackSpec spec) => TrackValidator.Validate(spec, catalog, prefabs, physics).Profile!;
