using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;

namespace TrackManiaMaker.Core.Generation;

public static partial class RandomGenerator
{
    /// <summary>
    /// Run-ups (issue #77, decision 229): a stunt that must be entered at this speed (km/h, with the margin) or faster gets one;
    /// slower ones (the road loop) come often enough without.
    /// </summary>
    private const int FastStuntKmh = 400;

    /// <summary>The longest run-up (m) from where the car comes onto the road: the user's replays reach these stunts over 100 to 420 m of road.</summary>
    private const int MaxRunUp = 420;

    /// <summary>Offset of the run-ups' random stream from the seed, as the rings' (task 9.17): a type without fast stunts gives the same tracks as before.</summary>
    private const long RunUpStream = 0x5255_4E00_0000L;

    private sealed partial class Walk
    {
        // For each piece: how far (m) it ends into a run-up, or null when it is in none.
        private readonly List<double?> runUps = [];

        // The type's stunts a car must come to fast, each with the speed it needs (km/h, with the margin), and the flat straights and turbos laid before them.
        private readonly List<(Part Part, double Kmh)> fastStunts = type?.MaxTransitions is null ? [] :
            [.. middle.Where(p => p.Prefab is not null).Select(p => (p, p.Shapes.Min(s => NeededKmh(physics, s.Variant)))).Where(s => s.Item2 >= FastStuntKmh)];
        private readonly List<Part> runUpRoad = [.. middle.Where(p => p.Shapes is [var (shape, variant)] && variant is null
            && (straights.Contains(shape.Id) || physics.Blocks.GetValueOrDefault(shape.Id)?.Turbo is not null)
            && shape.Role == BlockRole.Normal && shape.Connectors.Count == 2 && shape.Connectors.All(c => c.Incline == Incline.Flat))];

        /// <summary>The speed (km/h, with the margin) the first wall of a prefab's variant must be entered at; 0 = any.</summary>
        private static double NeededKmh(PhysicsTable physics, Prefabs.PrefabVariant? variant) =>
            variant?.LineWalls is [var wall, ..] && physics.Blocks.GetValueOrDefault(wall.Block)?.MinEntrySpeed is { } entry ? entry * physics.Margins.MinSpeed.Value : 0;

        /// <summary>
        /// What to try first on a run-up to a fast stunt. One starts where the car comes off the type's surface (a transition) onto a road the stunts
        /// attach to, fast enough for one of them, drawn by the stunts' weights against the transition's. On it a stunt comes as
        /// soon as the car has landed and is fast enough, else a flat straight or a turbo, up to <see cref="MaxRunUp"/>. The other parts still
        /// follow, so the search can give a run-up up. No random number is drawn for a type without fast stunts.
        /// </summary>
        private IEnumerable<Candidate> RunUpOptions(Candidate last, List<WorldConnector> exits)
        {
            if (fastStunts.Count == 0 || path.Count < 2 || exits.Count == 0)
                yield break;
            var limit = type!.MaxTransitions!;
            if (limit.IsTransition(last.Block))
            {
                runUps[^1] = null;
                var road = exits.Where(e => !limit.ConnectorTypes.Contains(e.Type)).ToList();
                bool Attaches(CatalogBlock shape) => AtOrigin(shape, shape.Directions[0]).Connectors.Any(c => Enterable(shape, c) && road.Any(e => catalog.Fits(e.Type, c.Type)));
                var fit = fastStunts.Where(s => exitKmh[^1] >= s.Kmh && Attaches(s.Part.Shapes[0].Shape)).ToList();
                var weight = fit.Sum(s => s.Part.Weight);
                if (weight > 0 && runs.Next(weight + WeightOf(last.Piece.Block ?? last.Piece.Prefab!)) < weight)
                    runUps[^1] = 0;
            }
            else
                runUps[^1] = runUps[^2] is { } before && last.Variant is null && runUpRoad.Any(p => p.Id == last.Block.Id) ? before + metres[^1] : null;
            if (runUps[^1] is not { } driven)
                yield break;

            List<Candidate> Of(Part part)
            {
                var options = new List<Candidate>();
                var weights = new List<int>();
                foreach (var (block, variant) in part.Shapes)
                    foreach (var exit in exits)
                        Attach(last, part, block, variant, null, exit, options, weights);
                WeightedShuffle(options, weights, runs);
                return options;
            }
            if (!flying[^1])
            {
                var ready = fastStunts.Where(s => exitKmh[^1] >= s.Kmh).Select(s => s.Part).ToList();
                WeightedShuffle(ready, [.. ready.Select(p => p.Weight)], runs);
                foreach (var option in ready.SelectMany(Of))
                    yield return option;
            }
            if (driven >= MaxRunUp)
                yield break;
            var ahead = runUpRoad.ToList();
            WeightedShuffle(ahead, [.. ahead.Select(p => p.Weight)], runs);
            foreach (var option in ahead.SelectMany(Of))
                yield return option;
        }
    }
}
