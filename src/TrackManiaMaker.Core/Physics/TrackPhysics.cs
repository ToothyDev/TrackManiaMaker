using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Runs the physics model on a spec: driving line + simulated run.</summary>
public static class TrackPhysics
{
    /// <summary>
    /// The simulated run of a track, or null when the track can't be driven from start to
    /// finish geometrically (unknown blocks, pieces that don't join, fewer than 2 pieces) —
    /// the geometry checks report those.
    /// </summary>
    public static SpeedProfile? Simulate(TrackSpec spec, BlockCatalog catalog, PhysicsTable physics)
    {
        var blocks = new List<CatalogBlock>();
        foreach (var piece in spec.Pieces)
        {
            if (piece.Block is null || catalog.Find(piece.Block) is not { } block)
                return null;
            blocks.Add(block);
        }
        var placed = blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i])).ToList();
        return Simulate(blocks, placed, TrackPath.Follow(placed, catalog.IntoAir, jumps: true), physics);
    }

    /// <summary>
    /// Same, for pieces already placed and followed (the validator has them);
    /// <paramref name="variants"/> = the prefab variant of each piece (null = a catalog block);
    /// <paramref name="walls"/> = where the areas' border walls can stand (<see cref="Walls"/>; null = not checked).
    /// </summary>
    public static SpeedProfile? Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PlacedBlock?> placed, TrackPath path, PhysicsTable physics, IReadOnlyList<PrefabVariant?>? variants = null,
        IReadOnlyDictionary<GridCell, int>? walls = null)
    {
        if (blocks.Count < 2 || placed.Any(p => p is null) || path.Links.Any(l => l is null))
            return null;
        var links = path.Links.Select(l => (l!.Exit, l.Entry)).ToList();
        var entries = new WorldConnector?[blocks.Count];
        for (var i = 1; i < blocks.Count; i++)
            entries[i] = links[i - 1].Entry;
        return SpeedSimulation.Run(DrivingLine.Build(blocks, links, physics, Lines(variants), Effects(variants), Knots(variants), Gates(variants), Rows(variants), Walls(variants), Rides(variants)), blocks, physics,
            entryBlocks: EntryBlocks(blocks, variants, entries), solid: Solid(placed!),
            walls: walls, prefabs: Prefabs(variants));
    }

    /// <summary>
    /// The driving line of a track whose pieces all join (the geometry checks passed), as <see cref="Simulate(IReadOnlyList{CatalogBlock}, IReadOnlyList{PlacedBlock?}, TrackPath, PhysicsTable, IReadOnlyList{PrefabVariant?}?, IReadOnlyDictionary{GridCell, int}?)"/>
    /// builds it; <paramref name="variants"/> placed as the validator places them. For the camera triggers (task 10.11).
    /// </summary>
    public static DrivingLine Line(IReadOnlyList<CatalogBlock> blocks, TrackPath path, PhysicsTable physics, IReadOnlyList<PrefabVariant?>? variants) =>
        DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], physics, Lines(variants), Effects(variants), Knots(variants), Gates(variants), Rows(variants), Walls(variants), Rides(variants));

    /// <summary>
    /// The cells the areas' border walls stand in, and whose they are (task 9.5): each area piece
    /// with its layout, spec piece and whether the car jumps into and out of it (those end rows
    /// stay open, <see cref="AreaBorders.Place"/>); <paramref name="occupied"/> = the cells pieces fill.
    /// </summary>
    public static Dictionary<GridCell, int> Walls(IEnumerable<(AreaLayout Layout, SpecPiece Piece, int Index, (bool Entry, bool Exit) Jumped)> areas,
        Func<GridCell, bool> occupied, CatalogGrid grid)
    {
        var walls = new Dictionary<GridCell, int>();
        foreach (var (layout, piece, index, jumped) in areas)
            foreach (var cell in AreaBorders.WallCells(layout, piece, jumped.Entry, jumped.Exit, occupied, grid))
                walls.TryAdd(cell, index);
        return walls;
    }

    /// <summary>Which piece fills each grid cell (the first, where pieces overlap): jumps must not fly into them (task 9.5).</summary>
    public static Dictionary<GridCell, int> Solid(IReadOnlyList<PlacedBlock?> placed)
    {
        var solid = new Dictionary<GridCell, int>();
        for (var i = 0; i < placed.Count; i++)
            foreach (var cell in placed[i]?.Cells ?? [])
                solid.TryAdd(cell, i);
        return solid;
    }

    /// <summary>
    /// The simulated run through pieces given with the road ends the car uses (entry null =
    /// the start, exit null = the finish). Used by the generator on unfinished tracks: the
    /// run then ends at the last piece's exit, and flights beyond it aren't judged yet.
    /// </summary>
    /// <param name="solid">Which piece fills each grid cell (<see cref="Solid"/>); null = jumps aren't checked for pieces in their way.</param>
    public static SpeedProfile Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends, PhysicsTable physics, double startKmh = 0, IReadOnlyList<PrefabVariant?>? variants = null,
        IReadOnlyDictionary<GridCell, int>? solid = null, IReadOnlyDictionary<GridCell, int>? walls = null) =>
        SpeedSimulation.Run(DrivingLine.FromEnds(blocks, ends, physics, Lines(variants), Effects(variants), Knots(variants), Gates(variants), Rows(variants), Walls(variants), Rides(variants)), blocks, physics, startKmh,
            EntryBlocks(blocks, variants, [.. ends.Select(e => e.Entry)]), solid, walls, Prefabs(variants));

    /// <summary>Per piece, whether it is a prefab simulated as one piece (a loop or wallride, decision 79; not an area), or null.</summary>
    private static IReadOnlyList<bool>? Prefabs(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v is { Line: null }).ToList();

    /// <summary>Per piece, an area's own driving line (decision 94), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(double X, double Z)>?>? Lines(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.Line).ToList();

    /// <summary>Per piece, the blocks along an area's line whose effect the car gets (a turbo strip, decision 97), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(int Point, string Block)>?>? Effects(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineEffects).ToList();

    /// <summary>Per piece, where an area's line climbs or falls (its slopes, decision 101), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(int Point, int Level, Incline Incline)>?>? Knots(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineKnots).ToList();

    /// <summary>Per piece, the road under an area's line where it crosses slopes at an angle (decision 110), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<LineRow>?>? Rows(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineRows).ToList();

    /// <summary>Per piece, the walled turns along an area's line (task 10.5), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(int From, int To, string Wall)>?>? Walls(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineWalls).ToList();

    /// <summary>Per piece, where the car comes over to an area's walled turns and goes back (task 10.5d), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(int From, int To)>?>? Rides(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineRides).ToList();

    /// <summary>Per piece, the checkpoints along an area's line (decision 104), or null.</summary>
    private static IReadOnlyList<IReadOnlyList<(int From, int To, string Block)>?>? Gates(IReadOnlyList<PrefabVariant?>? variants) =>
        variants?.Select(v => v?.LineGates).ToList();

    /// <summary>
    /// Per piece, the block whose minimum entry speed applies (task 9.8): a prefab is entered on
    /// one of its inside blocks (a loop on its first loop half, a wallride on the road-to-platform
    /// block), so that block's value counts; a catalog block's is its own.
    /// </summary>
    private static IReadOnlyList<string>? EntryBlocks(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PrefabVariant?>? variants, IReadOnlyList<WorldConnector?> entries)
    {
        if (variants is null)
            return null;
        return [.. blocks.Select((b, i) => variants[i] is { } v && entries[i] is { } e
            ? v.Blocks[v.ConnectorBlocks[e.Index]].Block.Id
            : b.Id)];
    }
}
