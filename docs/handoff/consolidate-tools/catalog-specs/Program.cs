using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

var dllDir = args[0];
var repo = args[1];
var outFile = args[2];
var asm = Assembly.LoadFrom(Path.Combine(dllDir, "TrackManiaMaker.Core.dll"));
var catalogRead = asm.GetType("TrackManiaMaker.Core.Catalog.CatalogJson")!.GetMethod("Read", new[] { typeof(string) })!;
var specType = asm.GetType("TrackManiaMaker.Core.Specs.SpecJson")!;
var specRead = specType.GetMethod("Read", new[] { typeof(string) })!;
var specWriteString = specType.GetMethod("WriteString")!;

var lines = new List<string>();
void Record(string id, string text) => lines.Add(id + " => " + text);

string Dump(object o, bool top = true)
{
    if (o is null) return "null";
    var t = o.GetType();
    if (o is string s) return "\"" + s + "\"";
    if (t.IsPrimitive || t.IsEnum || o is decimal) return o.ToString();
    if (!top && t.Name == "CatalogBlock") return "block:" + t.GetProperty("Id")!.GetValue(o);
    if (o is IDictionary d)
    {
        var items = new List<string>();
        foreach (DictionaryEntry e in d) items.Add(Dump(e.Key, false) + ":" + Dump(e.Value, false));
        items.Sort(StringComparer.Ordinal);
        return "{" + string.Join(",", items) + "}";
    }
    if (o is IEnumerable en)
        return "[" + string.Join(",", en.Cast<object>().Select(x => Dump(x, false))) + "]";
    if (t.Name.StartsWith("ValueTuple"))
        return "(" + string.Join(",", t.GetFields().Select(f => Dump(f.GetValue(o), false))) + ")";
    var parts = t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.GetIndexParameters().Length == 0)
        .Select(p => p.Name + "=" + Dump(p.GetValue(o), false));
    return t.Name + "{" + string.Join(";", parts) + "}";
}

string Outcome(Func<string> f)
{
    try { return "OK " + Hash(f()); }
    catch (TargetInvocationException e) { return Err(e.InnerException!); }
    catch (Exception e) { return Err(e); }
}
string Hash(string s) => Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(s)))[..12];
string Err(Exception e)
{
    var t = e.GetType();
    string P(string n) => t.GetProperty(n)?.GetValue(e)?.ToString() ?? "-";
    if (t.Name is "CatalogFormatException") return $"ERR {t.Name} {P("CheckId")} | {P("Path")} | {P("BlockId")} | {e.Message}";
    if (t.Name is "SpecFormatException") return $"ERR {t.Name} {P("CheckId")} | {P("Path")} | {P("PieceIndex")} | {e.Message}";
    return $"EXC {t.Name} {e.Message}";
}

string ReadCatalog(string json) => Outcome(() => Dump(catalogRead.Invoke(null, new object[] { json })!));
string ReadSpec(string json) => Outcome(() =>
{
    var spec = specRead.Invoke(null, new object[] { json })!;
    return (string)specWriteString.Invoke(null, new[] { spec })! + Dump(spec);
});

// ---------- mutation machinery
static IEnumerable<(string Path, List<object> Keys)> Walk(JsonNode node, List<object> keys, Func<List<object>, bool> keep)
{
    if (!keep(keys)) yield break;
    yield return (Ptr(keys), new List<object>(keys));
    if (node is JsonObject o)
        foreach (var kv in o.ToList())
        {
            keys.Add(kv.Key);
            foreach (var r in Walk(kv.Value, keys, keep)) yield return r;
            keys.RemoveAt(keys.Count - 1);
        }
    else if (node is JsonArray a)
        for (var i = 0; i < a.Count; i++)
        {
            keys.Add(i);
            foreach (var r in Walk(a[i], keys, keep)) yield return r;
            keys.RemoveAt(keys.Count - 1);
        }
}
static string Ptr(List<object> keys) => "/" + string.Join("/", keys);
static JsonNode Nav(JsonNode root, List<object> keys, int count)
{
    var n = root;
    for (var i = 0; i < count; i++) n = keys[i] is int idx ? n[idx] : n[(string)keys[i]];
    return n;
}
static void SetAt(JsonNode root, List<object> keys, JsonNode value)
{
    var parent = Nav(root, keys, keys.Count - 1);
    if (keys[^1] is int idx) ((JsonArray)parent)[idx] = value; else ((JsonObject)parent)[(string)keys[^1]] = value;
}

JsonNode[] Replacements() => new JsonNode[]
{
    null, JsonValue.Create(""), JsonValue.Create("x"), JsonValue.Create("North"), JsonValue.Create("south"), JsonValue.Create(1.5), JsonValue.Create(-1), JsonValue.Create(0), JsonValue.Create(1),
    JsonValue.Create(2), JsonValue.Create(3), JsonValue.Create(true), JsonValue.Create(12), JsonValue.Create(13), JsonValue.Create(5000000000), JsonValue.Create("left"), JsonValue.Create("up"), new JsonObject(), new JsonArray(),
};

void Mutate(string label, string json, Func<string, string> read, Func<List<object>, bool> keep)
{
    var root = JsonNode.Parse(json)!;
    Record(label + " original", read(root.ToJsonString()));
    foreach (var (path, keys) in Walk(root, new List<object>(), keep).ToList())
    {
        if (keys.Count == 0)
        {
            foreach (var r in Replacements())
                Record($"{label} {path}=>{r?.ToJsonString() ?? "null"}", read(r?.ToJsonString() ?? "null"));
            continue;
        }
        var parent = Nav(root, keys, keys.Count - 1);
        var original = parent is JsonArray pa ? pa[(int)keys[^1]] : ((JsonObject)parent)[(string)keys[^1]];
        foreach (var r in Replacements())
        {
            SetAt(root, keys, r?.DeepClone());
            Record($"{label} {path}=>{r?.ToJsonString() ?? "null"}", read(root.ToJsonString()));
        }
        SetAt(root, keys, original);
        if (parent is JsonObject po)
        {
            var key = (string)keys[^1];
            var keep2 = po.ToList();
            po.Remove(key);
            Record($"{label} {path} removed", read(root.ToJsonString()));
            po.Clear();
            foreach (var kv in keep2) po[kv.Key] = kv.Value;
            Record($"{label} {path} duplicated", read(Duplicate(root.ToJsonString(), keys)));
        }
        else
        {
            var arr = (JsonArray)parent;
            var idx = (int)keys[^1];
            arr.Insert(idx, original.DeepClone());
            Record($"{label} {path} element duplicated", read(root.ToJsonString()));
            arr.RemoveAt(idx);
        }
    }
}

string Duplicate(string json, List<object> keys)
{
    using var doc = JsonDocument.Parse(json);
    var ms = new MemoryStream();
    using (var w = new Utf8JsonWriter(ms))
        Copy(doc.RootElement, new List<object>(), keys, w);
    return Encoding.UTF8.GetString(ms.ToArray());
}
void Copy(JsonElement e, List<object> cur, List<object> target, Utf8JsonWriter w)
{
    switch (e.ValueKind)
    {
        case JsonValueKind.Object:
            w.WriteStartObject();
            foreach (var p in e.EnumerateObject())
            {
                cur.Add(p.Name);
                var times = cur.SequenceEqual(target) ? 2 : 1;
                for (var t = 0; t < times; t++) { w.WritePropertyName(p.Name); Copy(p.Value, cur, target, w); }
                cur.RemoveAt(cur.Count - 1);
            }
            w.WriteEndObject();
            break;
        case JsonValueKind.Array:
            w.WriteStartArray();
            var i = 0;
            foreach (var x in e.EnumerateArray()) { cur.Add(i++); Copy(x, cur, target, w); cur.RemoveAt(cur.Count - 1); }
            w.WriteEndArray();
            break;
        default: e.WriteTo(w); break;
    }
}

// ---------- catalog
var catalogText = File.ReadAllText(Path.Combine(repo, "data/catalog/Stadium.json"));
var interesting = new HashSet<int> { 0, 1, 2 };
{
    var blocksArr = (JsonArray)JsonNode.Parse(catalogText)!["blocks"]!;
    foreach (var p in new[] { "skins", "unconfirmed", "intendedEntry", "cost", "directions", "placement", "variant", "weight", "description" })
        for (var i = 0; i < blocksArr.Count; i++)
            if (((JsonObject)blocksArr[i]!).ContainsKey(p) && interesting.Count(x => x > 2 && ((JsonObject)blocksArr[x]!).ContainsKey(p)) < 2) interesting.Add(i);
    // blocks with several connectors / multi-cell
    foreach (var i in new[] { 5, 10, 20, 40 }) if (i < blocksArr.Count) interesting.Add(i);
    Console.WriteLine("interesting blocks: " + string.Join(",", interesting.OrderBy(x => x)));
}
Mutate("catalog", catalogText, ReadCatalog, keys =>
{
    if (keys.Count >= 2 && keys[0] as string == "blocks" && keys[1] is int bi && !interesting.Contains(bi)) return false;
    if (keys.Skip(keys.Count >= 1 && keys[0] as string == "blocks" ? 2 : 0).Any(k => k is int i && i > 3) && !(keys.Count >= 1 && keys[0] as string == "areas")) return false;
    if (keys.Count >= 2 && keys[0] as string == "areas" && keys.Skip(2).Any(k => k is int i && i > 2)) return false;
    return true;
});

// ---------- catalog: extra fields injected into the top level and area objects (every known field name)
string[] catalogFields = { "id","floor","connectorType","clearance","border","strips","checkpoints","slope","stunt","widthWeights","description","sources","straight","innerCorner","outerCorner","diagIn","diagOut","curves","block","open","pipe","walls","top","corners","signs","gap","road","ramp","start","end","bank","turbos","topLeft","topRight","steps","bottom","startLeft","startRight","straightLeft","straightRight","endLeft","endRight","x","z","y","gameName","role","variant","directions","placement","intendedEntry","cells","connectors","cost","weight","skins","unconfirmed","side","type","flow","incline","ref","note","left","right","up","environment","grid","connectorTypes","connectorPairs","openEndClip","blocks","areas","formatVersion","groundY","sizeX","zzz" };
{
    var root = JsonNode.Parse(catalogText)!;
    var objs = Walk(root, new List<object>(), k => k.Count <= 6 && (k.Count == 0 || (k[0] as string == "areas" && k.Skip(1).All(x => x is int i2 ? i2 <= 3 : true)) || (k[0] as string == "blocks" && k.Count <= 4 && (k.Count < 2 || (k[1] is int bi2 && interesting.Contains(bi2))) && k.Skip(2).All(x => x is int i3 ? i3 <= 2 : true)))).Where(p => Nav(root, p.Keys, p.Keys.Count) is JsonObject).ToList();
    foreach (var (path, keys) in objs)
    {
        var node = (JsonObject)Nav(root, keys, keys.Count);
        foreach (var field in catalogFields)
            foreach (var v in new JsonNode[] { JsonValue.Create(1), JsonValue.Create("road-straight"), JsonValue.Create("x"), new JsonObject(), new JsonArray(), JsonValue.Create(true) })
            {
                if (node.ContainsKey(field)) continue;
                node[field] = v.DeepClone();
                Record($"catalog+ {path}/{field}={v.ToJsonString()}", ReadCatalog(root.ToJsonString()));
                node.Remove(field);
            }
    }
}

// ---------- catalog: every block id referenced inside an area swapped for other block ids (hits the shape rules)
{
    var root = JsonNode.Parse(catalogText)!;
    var ids = ((JsonArray)root["blocks"]!).Select(b => b["id"]!.GetValue<string>()).ToList();
    var idSet = ids.ToHashSet();
    var candidates = new List<string>();
    var areasNode = (JsonArray)root["areas"]!;
    var refs = Walk(areasNode, new List<object>(), _ => true).Where(p => p.Keys.Count > 0 && Nav(areasNode, p.Keys, p.Keys.Count) is JsonValue v && v.TryGetValue<string>(out var s) && idSet.Contains(s)).ToList();
    foreach (var r in refs) { var s = Nav(areasNode, r.Keys, r.Keys.Count).GetValue<string>(); if (!candidates.Contains(s)) candidates.Add(s); }
    foreach (var i in new[] { 0, 1, 2, 3, 7, 15, 30, 60, 90 }) if (i < ids.Count && !candidates.Contains(ids[i])) candidates.Add(ids[i]);
    Console.WriteLine($"refs {refs.Count}, candidates {candidates.Count}");
    foreach (var (path, keys) in refs)
    {
        var original = Nav(areasNode, keys, keys.Count);
        foreach (var c in candidates)
        {
            SetAt(areasNode, keys, JsonValue.Create(c));
            Record($"catalog~ {path}={c}", ReadCatalog(root.ToJsonString()));
        }
        SetAt(areasNode, keys, original);
    }
}

// ---------- catalog: a minimal catalog
string minimal = """
{
  "formatVersion": 1, "environment": "Stadium",
  "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
  "connectorTypes": ["road"],
  "blocks": [
    { "id": "road-straight", "gameName": "Straight", "role": "normal", "cells": [{ "x": 0, "y": 0, "z": 0 }],
      "connectors": [
        { "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "both" },
        { "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "both" } ],
      "sources": [{ "type": "user", "ref": "test" }] }
  ]
}
""";
Mutate("minimal", minimal, ReadCatalog, _ => true);

// ---------- specs
var specFiles = Directory.GetFiles(Path.Combine(repo, "testdata/specs"), "*.spec.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).ToList();
specFiles.Add(Path.Combine(repo, "demos/road-wallride-r2/spec.json"));
string[] stepFields = { "straight","left","right","floor","across","along","slope","checkpoint","bank","side","rows","wall","runIn","runOut","uturn","radius","pipe","loop","climb","turnaround","catch","arrow","zzz" };
foreach (var file in specFiles)
{
    var name = Path.GetFileName(file);
    var text = File.ReadAllText(file);
    Mutate("spec:" + name, text, ReadSpec, keys => !keys.Any(k => k is int i && i > 3));
    var root = JsonNode.Parse(text)!;
    var pieces = root["pieces"] as JsonArray;
    if (pieces is null) continue;
    for (var pi = 0; pi < pieces.Count; pi++)
    {
        if (pieces[pi]?["path"] is not JsonArray path) continue;
        for (var si = 0; si < Math.Min(path.Count, 8); si++)
        {
            var step = (JsonObject)path[si];
            foreach (var field in stepFields)
                foreach (var v in new JsonNode[] { JsonValue.Create(1), JsonValue.Create(2), JsonValue.Create(0), JsonValue.Create(-3), JsonValue.Create("left"), JsonValue.Create("right"), JsonValue.Create("up"), JsonValue.Create("down"), JsonValue.Create("gap"), JsonValue.Create(true), JsonValue.Create(false), JsonValue.Create("x"), JsonValue.Create("platform-checkpoint"), JsonValue.Create(1.5), null })
                {
                    var had = step.TryGetPropertyValue(field, out var prev);
                    step[field] = v?.DeepClone();
                    Record($"spec+ {name} {pi}/{si}/{field}={v?.ToJsonString() ?? "null"}", ReadSpec(root.ToJsonString()));
                    if (had) step[field] = prev; else step.Remove(field);
                }
            var pairFields = new[] { "floor", "across", "along", "slope", "checkpoint", "bank", "side", "rows", "wall", "runIn", "uturn", "radius", "pipe", "loop", "climb", "turnaround", "catch", "arrow" };
            foreach (var a in pairFields)
                foreach (var b in pairFields)
                {
                    if (string.CompareOrdinal(a, b) >= 0) continue;
                    JsonNode Val(string f) => f switch
                    {
                        "floor" or "checkpoint" => JsonValue.Create("platform-checkpoint"),
                        "slope" => JsonValue.Create("up"), "side" or "pipe" => JsonValue.Create("left"), "loop" => JsonValue.Create("gap"),
                        "uturn" or "arrow" => JsonValue.Create(true), _ => JsonValue.Create(2),
                    };
                    var backup = step.ToList().Select(kv => (kv.Key, kv.Value?.DeepClone())).ToList();
                    step[a] = Val(a); step[b] = Val(b);
                    Record($"spec++ {name} {pi}/{si}/{a}+{b}", ReadSpec(root.ToJsonString()));
                    step.Clear();
                    foreach (var (k, v) in backup) step[k] = v;
                }
        }
    }
}

// ---------- junk
foreach (var junk in new[] { "", "{", "[]", "null", "{\"formatVersion\":1}", "﻿{\"formatVersion\":1,\"environment\":\"Stadium\",\"pieces\":[]}", "{\"formatVersion\":1,\"environment\":\"Stadium\",\"pieces\":[],}", "nope" })
{
    Record("specjunk " + junk, ReadSpec(junk));
    Record("catjunk " + junk, ReadCatalog(junk));
}
File.WriteAllLines(outFile, lines);
Console.WriteLine($"{lines.Count} cases, {lines.Count(l => l.Contains("=> OK"))} ok");
