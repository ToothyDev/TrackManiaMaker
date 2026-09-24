using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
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

    /// <summary>Same, for pieces already placed and followed (the validator has them).</summary>
    public static SpeedProfile? Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PlacedBlock?> placed, TrackPath path, PhysicsTable physics)
    {
        if (blocks.Count < 2 || placed.Any(p => p is null) || path.Links.Any(l => l is null))
            return null;
        var links = path.Links.Select(l => (l!.Exit, l.Entry)).ToList();
        return SpeedSimulation.Run(DrivingLine.Build(blocks, links, physics), blocks, physics);
    }
}
