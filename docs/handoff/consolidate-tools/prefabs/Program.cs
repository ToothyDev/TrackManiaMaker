using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

var root = args[0];
var outPath = args[1];
var catalog = CatalogJson.Load(Path.Combine(root, "data/catalog/Stadium.json"));
var lib = PrefabJson.Load(Path.Combine(root, "data/prefabs/Stadium.json"), catalog);
var lines = new List<string>();

static string F(object? o, int depth = 0)
{
    switch (o)
    {
        case null: return "null";
        case string s: return "\"" + s + "\"";
        case double d: return d.ToString("R", CultureInfo.InvariantCulture);
        case float f: return f.ToString("R", CultureInfo.InvariantCulture);
        case bool or int or long or Enum: return o.ToString()!;
        case ParamValue pv: return pv.ToString();
        case IDictionary dict:
            return "{" + string.Join(",", dict.Keys.Cast<object>().Select(k => F(k) + ":" + F(dict[k])).OrderBy(x => x, StringComparer.Ordinal)) + "}";
        case IEnumerable e: return "[" + string.Join(",", e.Cast<object?>().Select(x => F(x, depth + 1))) + "]";
        case System.Runtime.CompilerServices.ITuple t:
            return "(" + string.Join(",", Enumerable.Range(0, t.Length).Select(i => F(t[i], depth + 1))) + ")";
    }
    var type = o.GetType();
    if (depth > 12) return type.Name + "...";
    var props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract");
    return type.Name + "{" + string.Join(";", props.Select(p => p.Name + "=" + F(p.GetValue(o), depth + 1))) + "}";
}
static string H(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..12];
string Res((PrefabVariant? Variant, string? Error) r) => r.Variant is { } v ? "OK " + H(F(v)) : "ERR " + r.Error;
string Try(Func<(PrefabVariant? Variant, string? Error)> f)
{
    try { return Res(f()); }
    catch (Exception e) { return "EXC " + e.GetType().Name; }
}

// 1. the whole library
foreach (var p in lib.Prefabs)
{
    lines.Add($"PREFAB {p.Id} {H(F(p.Params))} {F(p.Approach)} {F(p.Departure)} w={p.Weight} sources={H(F(p.Sources))} variants={p.Variants.Count}");
    foreach (var v in p.Variants)
        lines.Add($"  V {F(v.When)} {H(F(v))}");
}

// 2. layout builders swept over wider ranges (errors verbatim)
var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "data/prefabs/Stadium.json")));
CatalogBlock B(string id) => catalog.Find(id)!;
var layouts = doc.RootElement.GetProperty("prefabs").EnumerateArray().Where(p => p.TryGetProperty("layout", out _)).Select(p => (Id: p.GetProperty("id").GetString()!, L: p.GetProperty("layout"))).ToList();
CatalogBlock? Opt(JsonElement l, string n) => l.TryGetProperty(n, out var e) ? B(e.GetString()!) : null;
List<CatalogBlock>? Lst(JsonElement l, string n) => l.TryGetProperty(n, out var e) ? e.EnumerateArray().Select(x => B(x.GetString()!)).ToList() : null;

foreach (var (id, l) in layouts)
{
    var kind = l.GetProperty("kind").GetString();
    if (kind == RoadWallrides.Kind)
    {
        var pipe = B(l.GetProperty("pipe").GetString()!);
        var walls = Lst(l, "walls")!;
        var corners = Lst(l, "corners")!;
        var wallSets = new[] { walls, walls.Take(1).ToList(), walls.Skip(1).ToList() };
        var cornerSets = new[] { corners, corners.Take(1).ToList(), corners.Skip(1).ToList(), [.. corners, B("platform-wall-curve2-h1")] };
        var (toRoad, mirror) = (B(l.GetProperty("toRoad").GetString()!), B(l.GetProperty("toRoadMirror").GetString()!));
        foreach (var uturn in new[] { false, true })
        foreach (var (wi, ws) in wallSets.Select((x, i) => (i, x)))
        foreach (var (ci, cs) in cornerSets.Select((x, i) => (i, x)))
        foreach (var turn in new[] { "left", "right", "up" })
        foreach (var wall in new[] { 0, 1, 2, 3, 4, 5, 6 })
        foreach (var a in new[] { 1, 2, 3, 4, 5, 6, 7, 9 })
        foreach (var b in new[] { 1, 2, 3, 5, 6, 9 })
        {
            if (ci > 0 && (a + b) % 3 != 0) continue;
            if (wi > 0 && (a + b) % 2 != 0) continue;
            var parts = new RoadWallrideParts(pipe, ws, cs, toRoad, mirror, uturn);
            var when = new Dictionary<string, ParamValue> { ["turn"] = turn, ["wall"] = wall, ["run-in"] = a, ["run-out"] = b };
            lines.Add($"W {id} u={uturn} w{wi} c{ci} {turn} {wall} {a} {b} {Try(() => RoadWallrides.Build(id, parts, when))}");
        }
        lines.Add($"W {id} notnumber {Try(() => RoadWallrides.Build(id, new RoadWallrideParts(pipe, walls, corners, toRoad, mirror, false), new Dictionary<string, ParamValue> { ["turn"] = "left", ["wall"] = "x", ["run-in"] = 5, ["run-out"] = 5 }))}");
    }
    else if (kind == RoadLoops.Kind)
    {
        var (left, right) = (B(l.GetProperty("left").GetString()!), B(l.GetProperty("right").GetString()!));
        foreach (var side in new[] { "left", "right", "x" })
            lines.Add($"L {id} {side} {Try(() => RoadLoops.Build(id, left, right, new Dictionary<string, ParamValue> { ["side"] = side }))}");
        lines.Add($"L {id} twoends {Try(() => RoadLoops.Build(id, B("road-to-pipe"), right, new Dictionary<string, ParamValue> { ["side"] = "left" }))}");
        lines.Add($"L {id} twoends2 {Try(() => RoadLoops.Build(id, left, B("platform-to-road2"), new Dictionary<string, ParamValue> { ["side"] = "right" }))}");
    }
}
// pipe loops: union of all parts over all pipe-loop layouts
var pl = layouts.Where(x => x.L.GetProperty("kind").GetString() is "road-lane-swap-loop" or "road-gap-loop").ToList();
var first = pl[0].L;
var pipeB = B(first.GetProperty("pipe").GetString()!);
var allWalls = Lst(first, "walls")!;
var topB = B(first.GetProperty("top").GetString()!);
var toRoadB = B(first.GetProperty("toRoad").GetString()!);
CatalogBlock? road = pl.Select(x => Opt(x.L, "road")).FirstOrDefault(x => x is not null);
CatalogBlock? landing = pl.Select(x => Opt(x.L, "landing")).FirstOrDefault(x => x is not null);
CatalogBlock? ppipe = pl.Select(x => Opt(x.L, "platformPipe")).FirstOrDefault(x => x is not null);
CatalogBlock? ramp = pl.Select(x => Opt(x.L, "ramp")).FirstOrDefault(x => x is not null);
var signs = pl.Select(x => Lst(x.L, "signs")).FirstOrDefault(x => x is not null);
var wallSetsP = new[] { allWalls, allWalls.Take(1).ToList(), allWalls.Skip(1).ToList() };
foreach (var kind in new[] { RoadPipeLoops.SwapKind, RoadPipeLoops.GapKind })
foreach (var (wi, ws) in wallSetsP.Select((x, i) => (i, x)))
foreach (var hasRoad in new[] { false, true })
foreach (var hasLanding in new[] { false, true })
foreach (var hasPP in new[] { false, true })
foreach (var hasRamp in new[] { false, true })
foreach (var hasSigns in new[] { false, true })
foreach (var ps in new string?[] { null, "entry", "exit", "bogus" })
{
    if (kind == RoadPipeLoops.GapKind && hasSigns) continue;
    var parts = new RoadPipeLoopParts(pipeB, ws, topB, toRoadB, hasRoad ? road : null, hasLanding ? landing : null, hasPP ? ppipe : null, ps, hasRamp ? ramp : null, hasSigns ? signs : null);
    var sides = kind == RoadPipeLoops.SwapKind ? new[] { "left", "right", "bad" } : new[] { "left" };
    foreach (var side in sides)
    foreach (var climb in Enumerable.Range(-12, 25))
    {
        var when = new Dictionary<string, ParamValue> { ["climb"] = climb };
        if (kind == RoadPipeLoops.SwapKind) when["side"] = side;
        lines.Add($"P {kind} w{wi} r{(hasRoad ? 1 : 0)}l{(hasLanding ? 1 : 0)}p{(hasPP ? 1 : 0)}m{(hasRamp ? 1 : 0)}s{(hasSigns ? 1 : 0)} {ps} {side} {climb} {Try(() => RoadPipeLoops.Build("x", kind, parts, when))}");
    }
    var bad = new Dictionary<string, ParamValue> { ["climb"] = "high", ["side"] = "left" };
    lines.Add($"P {kind} w{wi} {hasRoad}{hasLanding}{hasPP}{hasRamp}{hasSigns} {ps} climbtext {Try(() => RoadPipeLoops.Build("x", kind, parts, bad))}");
}
File.WriteAllLines(outPath, lines);
Console.WriteLine($"{lines.Count} lines, {lines.Count(x => x.Contains(" OK "))} ok");
