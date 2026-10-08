using System.Text.Json;
using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

var root = "/home/user/TrackManiaMaker";
var catalog = CatalogJson.LoadForEnvironment(Path.Combine(root, "data/catalog"), "Stadium");
var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(root, "data/prefabs"), catalog);
var physics = PhysicsJson.LoadForEnvironment(Path.Combine(root, "data/physics"), catalog);
// input: JSON list of pieces without positions, first one with position
var input = SpecJson.Read(File.ReadAllBytes(args[0]));
var pieces = new List<SpecPiece> { input.Pieces[0] };
var shapes = new Dictionary<string, CatalogBlock>();
CatalogBlock ShapeOf(SpecPiece p)
{
    var key = System.Text.Json.JsonSerializer.Serialize(new { p.Area, p.Width, p.Shift, Path = p.Path!.Select(s => s.ToString()) });
    if (!shapes.TryGetValue(key, out var shape))
        shapes[key] = shape = AreaLayouts.Resolve(p with { X = 0, Y = 0, Z = 0, Direction = Direction.North }, catalog).Layout!.Shape;
    return shape;
}
PlacedBlock PlaceOf(SpecPiece p) => p.Area is not null
    ? Placement.Place(ShapeOf(p), p)
    : p.Prefab is not null ? Placement.Place(prefabs.Find(p.Prefab)!.Resolve(p.Params).Variant!.Shape, p)
    : Placement.Place(catalog.Find(p.Block!)!, p);
WorldConnector? exit = null;
{
    var first = PlaceOf(pieces[0]);
    exit = first.Connectors.First(c => c.CanExit);
}
for (var k = 1; k < input.Pieces.Count; k++)
{
    var want = input.Pieces[k];
    if (want.Area is not null && AreaLayouts.Resolve(want with { X = 0, Y = 0, Z = 0 }, catalog).Error is { } err) { Console.WriteLine($"piece {k}: {err}"); return; }
    SpecPiece? found = null; WorldConnector? next = null;
    foreach (var d in Enum.GetValues<Direction>())
    for (var y = Math.Max(1, exit!.Cell.Y - 12); y <= exit.Cell.Y + 12 && found is null; y++)
    for (var x = -12; x < 44 && found is null; x++)
    for (var z = -12; z < 44 && found is null; z++)
    {
        var p = want with { X = x, Y = y, Z = z, Direction = d };
        var placed = PlaceOf(p);
        var entryIdx = placed.Connectors.ToList().FindIndex(c => c.CanEnter && c.Cell == exit.Target && c.Side == Placement.Opposite(exit.Side) && catalog.Fits(exit.Type, c.Type) && c.Incline == Placement.Reverse(exit.Incline));
        if (entryIdx < 0) continue;
        found = p;
        next = placed.Connectors.Where((c, i) => i != entryIdx && c.CanExit).FirstOrDefault();
    }
    if (found is null) { Console.WriteLine($"piece {k}: no place"); return; }
    pieces.Add(found); exit = next; Console.Error.WriteLine($"#{k} {found.Block ?? found.Prefab} at {found.X},{found.Y},{found.Z} {found.Direction} exit {exit?.Cell} {exit?.Side} {exit?.Type}");
    if (exit is null) break;
}
var spec = input with { Pieces = pieces };
File.WriteAllBytes(args[1], SpecJson.Write(spec));
foreach (var (p, i) in pieces.Select((p, i) => (p, i))) Console.WriteLine($"#{i} {p.Block ?? p.Area} {p.X},{p.Y},{p.Z} {p.Direction}");
var result = TrackValidator.Validate(spec, catalog, prefabs, physics);
foreach (var e in result.Errors) Console.WriteLine($"ERR {e.PieceIndex} {e.CheckId} {e.Message}");
foreach (var e in result.Warnings) Console.WriteLine($"WARN {e.PieceIndex} {e.CheckId}");
if (result.Profile is { } prof)
{
    foreach (var ps in prof.Pieces) Console.WriteLine($"piece {ps.PieceIndex}: in {ps.EntryKmh:F0} min {ps.MinKmh:F0} out {ps.ExitKmh:F0}");
    Console.WriteLine($"time {prof.Seconds:F1}s");
}
