using System.Text.Json;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
// args: plan.json template out.Gbx
var plan = JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
var blocks = new List<MapBlock>();
foreach (var it in plan.EnumerateArray())
{
    var r = ReplayReader.Read(it.GetProperty("file").GetString()!);
    var src = r.Map!.Blocks;
    int dx = it.GetProperty("dx").GetInt32(), dz = it.GetProperty("dz").GetInt32();
    var n = 0;
    foreach (var i in it.GetProperty("idx").EnumerateArray())
    {
        var b = src[i.GetInt32()];
        blocks.Add(b with { X = b.X + dx, Z = b.Z + dz }); n++;
    }
    Console.WriteLine($"{it.GetProperty("kind").GetString()}: {n} blocks, offset {dx},{dz}");
}
// no two blocks in the same spot
var dup = blocks.GroupBy(b => (b.Name, b.X, b.Y, b.Z)).Where(g => g.Count() > 1).Count();
Console.WriteLine($"{blocks.Count} blocks, {dup} duplicates, x {blocks.Min(b => b.X)}..{blocks.Max(b => b.X)} z {blocks.Min(b => b.Z)}..{blocks.Max(b => b.Z)} y {blocks.Min(b => b.Y)}..{blocks.Max(b => b.Y)}");
MapWriter.Write(args[1], args[2], "TMMaker stunt check", blocks, 109);
var back = MapReader.Read(args[2]);
Console.WriteLine($"read back: {back.Blocks.Count} blocks");
