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
        return Simulate(blocks, placed, TrackPath.Follow(placed), physics);
    }

    /// <summary>
    /// Same, for pieces already placed and followed (the validator has them);
    /// <paramref name="variants"/> = the prefab variant of each piece (null = a catalog block).
    /// </summary>
    public static SpeedProfile? Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PlacedBlock?> placed, TrackPath path, PhysicsTable physics, IReadOnlyList<PrefabVariant?>? variants = null)
    {
        if (blocks.Count < 2 || placed.Any(p => p is null) || path.Links.Any(l => l is null))
            return null;
        var links = path.Links.Select(l => (l!.Exit, l.Entry)).ToList();
        var entries = new WorldConnector?[blocks.Count];
        for (var i = 1; i < blocks.Count; i++)
            entries[i] = links[i - 1].Entry;
        return SpeedSimulation.Run(DrivingLine.Build(blocks, links, physics, Lines(variants), Effects(variants), Knots(variants), Gates(variants), Rows(variants)), blocks, physics,
            entryBlocks: EntryBlocks(blocks, variants, entries));
    }

    /// <summary>
    /// The simulated run through pieces given with the road ends the car uses (entry null =
    /// the start, exit null = the finish). Used by the generator on unfinished tracks: the
    /// run then ends at the last piece's exit, and flights beyond it aren't judged yet.
    /// </summary>
    public static SpeedProfile Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends, PhysicsTable physics, double startKmh = 0, IReadOnlyList<PrefabVariant?>? variants = null) =>
        SpeedSimulation.Run(DrivingLine.FromEnds(blocks, ends, physics, Lines(variants), Effects(variants), Knots(variants), Gates(variants), Rows(variants)), blocks, physics, startKmh,
            EntryBlocks(blocks, variants, [.. ends.Select(e => e.Entry)]));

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
