using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Terrain;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Building;

/// <summary>A spec that can't be turned into map blocks (e.g. a block id the catalog doesn't have).</summary>
public sealed class BuildException(string checkId, string message, int? pieceIndex = null) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public int? PieceIndex { get; } = pieceIndex;
}

/// <summary>
/// Turns a track spec into the blocks of a map (task 3.6). Every piece already has its grid
/// position and rotation as the game stores them (decision 39), so the builder looks up
/// the game name and variant in the catalog, sets the ground flag and picks sub-variants.
/// A prefab piece is expanded into its blocks first (decision 62); areas get their border
/// ring, chosen for the whole track at once (decision 95), and the ground the blocks need is laid under them (decision 221).
/// Whether the pieces connect is the validator's job (task 4.3), not the builder's.
/// </summary>
public static class TrackBuilder
{
    /// <summary>Sub-variant of a variant block at either end of a run of the same block (decision 35).</summary>
    public const byte SubVariantRunEnd = 2;

    /// <summary>Sub-variant of a variant block with the same block before and after it (decision 35).</summary>
    public const byte SubVariantRunMiddle = 0;

    /// <param name="prefabs">The environment's prefabs; null = none (tracks of blocks only).</param>
    public static IReadOnlyList<MapBlock> ToBlocks(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs = null)
    {
        var (shapes, variants, areas) = Resolve(spec, catalog, prefabs);
        var placed = PlaceAll(spec, shapes);
        var path = TrackPath.Follow(placed, catalog.IntoAir, jumps: true);
        var occupied = placed.SelectMany(p => p.Cells).ToHashSet();
        var expanded = PrefabExpansion.ExpandTrack(spec, shapes, variants, path).Concat(AreaBorders.Place(areas, occupied, catalog.Grid, path)).ToList();
        var blocks = expanded.Select(b => b.Block).ToArray();
        var ground = TerrainLayer.Solve(spec, catalog, shapes, variants, placed);
        return [.. expanded.Select((b, i) => new MapBlock(
            b.Block.GameName, b.X, b.Y, b.Z, b.Direction.ToString(),
            IsGround: b.Y == catalog.Grid.GroundY || b.Block.Terrain is not null || ground is not null && OnGround(ground, b.X, b.Y, b.Z, catalog.Grid),
            Variant: (byte)b.Block.Variant,
            SubVariant: SubVariant(blocks, i),
            Skin: b.Skin)),
            .. OpenEndClips(expanded, catalog, ground),
            .. ground is null ? [] : TerrainLayer.Blocks(ground, catalog.Terrain!, catalog.Grid)];
    }

    /// <summary>Whether a cell lies on flat ground (<see cref="TerrainSolver"/>).</summary>
    private static bool OnGround(TerrainSolver ground, int x, int y, int z, CatalogGrid grid) =>
        x >= 0 && x < grid.SizeX && z >= 0 && z < grid.SizeZ && ground.FlatAt(x, z) == y - 1;

    /// <summary>Sub-variant the editor stores on every clip block (decision 189).</summary>
    public const byte ClipSubVariant = 63;

    /// <summary>
    /// The caps on road ends that join nothing (task L3, decision 189), as the editor adds them: one clip block, facing
    /// North, in each empty cell inside the map that such an end of a catalog type in <see cref="BlockCatalog.OpenEndClip"/>
    /// faces. A "smart" road (a block with a variant) gets none: its variant decides its ends. On flat ground the terrain's own cap
    /// goes there instead, on its own types of road end; on a border or a hill none (decision 221).
    /// </summary>
    private static List<MapBlock> OpenEndClips(IReadOnlyList<ExpandedBlock> expanded, BlockCatalog catalog, TerrainSolver? ground)
    {
        if (catalog.OpenEndClip is null && ground is null)
            return [];
        var placed = expanded.Select(b => (b.Block, Placed: Placement.Place(b.Block, b.X, b.Y, b.Z, b.Direction))).ToList();
        var occupied = placed.SelectMany(p => p.Placed.Cells).ToHashSet();
        var grid = catalog.Grid;
        var caps = new List<MapBlock>();
        foreach (var (block, p) in placed)
        {
            if (block.Variant != 0)
                continue;
            foreach (var c in p.Connectors)
            {
                var cell = c.Target;
                if (cell.X < 0 || cell.X >= grid.SizeX || cell.Z < 0 || cell.Z >= grid.SizeZ || cell.Y < grid.GroundY || cell.Y >= grid.SizeY)
                    continue;
                var onFlat = ground is not null && OnGround(ground, cell.X, cell.Y, cell.Z, grid);
                if (!onFlat && ground?.HeightAt(cell.X, cell.Z) >= cell.Y - catalog.Terrain!.Step)
                    continue;
                var (clip, types) = onFlat ? (catalog.Terrain!.Clip, catalog.Terrain.ClipConnectorTypes) : (catalog.OpenEndClip?.Block, catalog.OpenEndClip?.ConnectorTypes ?? []);
                if (clip is null || !types.Contains(c.Type) || !occupied.Add(cell))
                    continue;
                caps.Add(new MapBlock(clip, cell.X, cell.Y, cell.Z, nameof(Direction.North),
                    IsGround: cell.Y == grid.GroundY || onFlat, SubVariant: ClipSubVariant, IsClip: true));
            }
        }
        return caps;
    }

    /// <summary>
    /// The camera clips of a track (task 10.11, decision 173): first person from the quarter pipes at every stunt's entrance, back after it
    /// (<see cref="CameraTriggers"/>). The track must be valid (every piece joins the next).
    /// </summary>
    public static IReadOnlyList<CameraClip> CameraClips(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs, PhysicsTable physics)
    {
        var (shapes, variants, areas) = Resolve(spec, catalog, prefabs);
        var (path, line) = Line(spec, catalog, physics, shapes, variants);
        var expanded = PrefabExpansion.ExpandTrack(spec, shapes, variants, path);
        var stunts = new AreaStunt?[spec.Pieces.Count];
        foreach (var (i, layout, _) in areas)
            stunts[i] = layout.Area.Stunt;
        var pipes = catalog.Areas.Select(a => a.Stunt).OfType<AreaStunt>()
            .SelectMany(s => s.Gap is { } gap ? new[] { s.Pipe.Id, gap.Pipe.Id } : [s.Pipe.Id]).ToHashSet();
        var spaces = PlaceAll(spec, shapes).Select(p => p.Cells).ToList();
        return CameraTriggers.Place(spec, line, expanded, stunts, spaces, pipes, physics, catalog.Grid);
    }

    /// <summary>The driving line of a valid track, as the validator simulates it: for its thumbnail (task 14.1).</summary>
    public static DrivingLine Line(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs, PhysicsTable physics)
    {
        var (shapes, variants, _) = Resolve(spec, catalog, prefabs);
        return Line(spec, catalog, physics, shapes, variants).Line;
    }

    private static (TrackPath Path, DrivingLine Line) Line(TrackSpec spec, BlockCatalog catalog, PhysicsTable physics, CatalogBlock[] shapes, PrefabVariant?[] variants)
    {
        var path = TrackPath.Follow(PlaceAll(spec, shapes), catalog.IntoAir, jumps: true);
        var placedVariants = variants.Select((v, i) => spec.Pieces[i].Prefab is not null ? v?.Placed(spec.Pieces[i]) : v).ToList();
        return (path, TrackPhysics.Line(shapes, path, physics, placedVariants));
    }

    /// <summary>Each piece's shape, placed where the spec puts it.</summary>
    private static List<PlacedBlock> PlaceAll(TrackSpec spec, CatalogBlock[] shapes) =>
        [.. shapes.Select((s, i) => Placement.Place(s, spec.Pieces[i]))];

    /// <summary>Each piece's shape and prefab variant (areas placed, prefabs not), and the areas with their layouts.</summary>
    private static (CatalogBlock[] Shapes, PrefabVariant?[] Variants, List<(int, AreaLayout, SpecPiece)> Areas) Resolve(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs)
    {
        if (spec.Environment != catalog.Environment)
            throw new BuildException("build.environment",
                $"The spec is for '{spec.Environment}' but the catalog is for '{catalog.Environment}'.");

        var shapes = new CatalogBlock[spec.Pieces.Count];
        var variants = new PrefabVariant?[spec.Pieces.Count];
        var areas = new List<(int, AreaLayout, SpecPiece)>();
        for (var i = 0; i < spec.Pieces.Count; i++)
        {
            var piece = spec.Pieces[i];
            if (piece.Block is not null)
            {
                shapes[i] = catalog.Find(piece.Block)
                    ?? throw new BuildException("build.unknown-block", $"Piece {i}: block '{piece.Block}' is not in the {catalog.Environment} catalog.", i);
                continue;
            }
            if (piece.Area is not null)
            {
                var (layout, areaVariant, areaError, field) = AreaLayouts.Resolve(piece, catalog);
                if (areaVariant is null)
                    throw new BuildException(field == "area" ? "build.unknown-area" : "build.invalid-area", $"Piece {i}: {areaError}", i);
                (shapes[i], variants[i]) = (areaVariant.Shape, areaVariant);
                areas.Add((i, layout!, piece));
                continue;
            }
            var prefab = prefabs?.Find(piece.Prefab!)
                ?? throw new BuildException("build.unknown-prefab", $"Piece {i}: prefab '{piece.Prefab}' is not in the {catalog.Environment} prefabs.", i);
            var (variant, error, _) = prefab.Resolve(piece.Params);
            if (variant is null)
                throw new BuildException("build.invalid-param", $"Piece {i}: {error}", i);
            (shapes[i], variants[i]) = (variant.Shape, variant);
        }
        return (shapes, variants, areas);
    }

    /// <summary>
    /// The editor stores a sub-variant for "smart" road blocks (those with a variant) that
    /// only changes their textures slightly. Observed (decision 35): 2 next to a different
    /// block, 0 between two of the same. Other cases are unknown (issue #46); this rule
    /// reproduces the user's hand-built straight exactly and the curve map but for one block.
    /// Blocks without a variant always get 0, as in both reference maps.
    /// </summary>
    private static byte SubVariant(CatalogBlock[] blocks, int i)
    {
        if (blocks[i].Variant == 0)
            return 0;
        var sameBefore = i > 0 && blocks[i - 1].Id == blocks[i].Id;
        var sameAfter = i < blocks.Length - 1 && blocks[i + 1].Id == blocks[i].Id;
        return sameBefore && sameAfter ? SubVariantRunMiddle : SubVariantRunEnd;
    }

    /// <summary>A map UID seed that is the same for the same spec (FNV-1a over the spec's stable JSON).</summary>
    public static int UidSeed(TrackSpec spec)
    {
        var hash = 2166136261u;
        foreach (var b in SpecJson.Write(spec))
            hash = (hash ^ b) * 16777619u;
        return (int)(hash & int.MaxValue);
    }
}
