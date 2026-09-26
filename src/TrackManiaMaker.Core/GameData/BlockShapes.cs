using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.GameData;

/// <summary>One cell of a block as the game defines it: its offset and the clip on each side (North, East, South, West; null = none).</summary>
public sealed record ShapeUnit(GridCell Cell, IReadOnlyList<string?> Clips);

/// <summary>A block's shape from the game data: its class and its ground and air cells (decision 49).</summary>
public sealed record BlockShape(string Name, string ClassName, string? WayPointType, IReadOnlyList<ShapeUnit> GroundUnits, IReadOnlyList<ShapeUnit> AirUnits)
{
    /// <summary>"Smart" road blocks (class Road) change shape with their neighbours; the variant stores which.</summary>
    public bool IsSmartRoad => ClassName == "CGameCtnBlockInfoRoad";

    /// <summary>The cells the block has on the ground or in the air (the other list if that one is empty).</summary>
    public IReadOnlyList<ShapeUnit> Units(bool ground) =>
        (ground ? GroundUnits : AirUnits) is { Count: > 0 } units ? units : ground ? AirUnits : GroundUnits;
}

/// <summary>A unit of a block placed in a map: its world cell and, per world side, the clip there.</summary>
public sealed record PlacedUnit(ShapeUnit Unit, GridCell World, IReadOnlyList<string?> WorldClips);

/// <summary>
/// The game's block shapes, read from the raw dump that <c>extract-blocks</c> writes
/// (<c>data/raw/tmnf-blocks.json</c>). Clips are named by their file name (decision 49).
/// </summary>
public sealed class BlockShapes
{
    private readonly Dictionary<string, BlockShape> shapes;

    private BlockShapes(Dictionary<string, BlockShape> shapes) => this.shapes = shapes;

    public IReadOnlyCollection<BlockShape> All => shapes.Values;

    public BlockShape? Find(string name) => shapes.GetValueOrDefault(name);

    public static BlockShapes Load(string path) => Read(File.ReadAllBytes(path));

    public static BlockShapes Read(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        using var doc = JsonDocument.ParseValue(ref reader);
        var shapes = new Dictionary<string, BlockShape>(StringComparer.Ordinal);
        foreach (var b in doc.RootElement.GetProperty("blocks").EnumerateArray())
        {
            if (!b.TryGetProperty("name", out var name) || name.GetString() is not { } n)
                continue;
            shapes[n] = new BlockShape(n, b.GetProperty("class").GetString()!,
                b.TryGetProperty("wayPointType", out var wp) ? wp.GetString() : null,
                Units(b, "groundUnits"), Units(b, "airUnits"));
        }
        return new BlockShapes(shapes);
    }

    private static List<ShapeUnit> Units(JsonElement block, string name)
    {
        var units = new List<ShapeUnit>();
        if (!block.TryGetProperty(name, out var list))
            return units;
        foreach (var u in list.EnumerateArray())
        {
            var clips = new string?[4];
            if (u.GetProperty("clips").TryGetProperty("all", out var all))
            {
                var i = 0;
                foreach (var clip in all.EnumerateArray())
                {
                    if (i < 4 && clip.TryGetProperty("file", out var file))
                        clips[i] = Path.GetFileName(file.GetString()!).Split('.')[0];
                    i++;
                }
            }
            units.Add(new ShapeUnit(new GridCell(u.GetProperty("x").GetInt32(), u.GetProperty("y").GetInt32(), u.GetProperty("z").GetInt32()), clips));
        }
        return units;
    }

    /// <summary>
    /// Where a map block's cells and clips are in the world, by the catalog's rotation rule
    /// (turn right, shift the smallest x/z to the stored coordinate). Null for unknown blocks.
    /// </summary>
    public IReadOnlyList<PlacedUnit>? Place(MapBlock block)
    {
        if (Find(block.Name) is not { } shape || !Enum.TryParse<Direction>(block.Direction, out var direction))
            return null;
        var units = shape.Units(block.IsGround);
        if (units.Count == 0)
            return null;
        var toWorld = Placement.Transform([.. units.Select(u => u.Cell)], block.X, block.Y, block.Z, direction);
        var turns = (int)direction;
        return [.. units.Select(u =>
        {
            var world = new string?[4];
            for (var s = 0; s < 4; s++)
                world[(s + turns) % 4] = u.Clips[s];
            return new PlacedUnit(u, toWorld(u.Cell), world);
        })];
    }
}
