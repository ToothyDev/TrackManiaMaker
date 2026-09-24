using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

/// <summary>The generator could not find a track for these inputs (e.g. too long for the map).</summary>
public sealed class GenerationException(string message) : Exception(message);

/// <summary>
/// Random mode (tasks 5.2, 7.6): a random walk over the catalog's blocks with
/// backtracking. Start at a random spot, keep appending a random block whose entry fits the
/// current road end until the simulated run takes the wanted time, and end with a finish;
/// when stuck, undo and try the next option. Every result passes the validator, physics
/// included, with no warnings (inclines always match, blocks with an intended orientation
/// are entered the intended way, no flight ends in a curve; decisions 59, 60, 77).
/// Same catalog + physics table + seed + time + <see cref="Version"/> → same spec (decision 13).
/// </summary>
public static class RandomGenerator
{
    public const string Name = "random";

    /// <summary>Raise whenever a change makes the same seed give a different track.</summary>
    public const string Version = "0.4.0";

    public const int MinSeconds = 1;

    /// <summary>A track never gets more pieces than this (the map can't hold many more).</summary>
    public const int MaxPieces = 400;

    /// <summary>How many start spots are tried before giving up.</summary>
    private const int StartAttempts = 50;

    /// <summary>How many block placements one start spot may try before the next spot is tried.</summary>
    private const int PlacementBudget = 20_000;

    /// <param name="seconds">Wanted driving time: pieces are added until the simulated run
    /// (a careful driver, decision 76) takes at least this long, then the finish (decision 22).</param>
    public static TrackSpec Generate(BlockCatalog catalog, PhysicsTable physics, int seed, int seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        if (seconds < MinSeconds)
            throw new GenerationException($"The driving time must be at least {MinSeconds} s.");

        var starts = catalog.Blocks.Where(b => b.Role == BlockRole.Start).ToList();
        var finishes = catalog.Blocks.Where(b => b.Role == BlockRole.Finish).ToList();
        var middle = catalog.Blocks.Where(b => b.Role is BlockRole.Normal or BlockRole.Checkpoint).ToList();
        if (starts.Count == 0 || finishes.Count == 0)
            throw new GenerationException($"The {catalog.Environment} catalog needs a start and a finish block.");

        var random = new SeededRandom(seed);
        for (var attempt = 0; attempt < StartAttempts; attempt++)
        {
            var walk = new Walk(catalog, physics, random, middle, finishes, seconds);
            if (walk.TryFrom(PickStart(catalog, random, starts)))
            {
                var spec = new TrackSpec
                {
                    Name = $"Random {seed}",
                    Environment = catalog.Environment,
                    Generator = new SpecGenerator
                    {
                        Name = Name,
                        Version = Version,
                        Seed = seed,
                        Options = new Dictionary<string, ParamValue> { ["time"] = seconds },
                    },
                    Pieces = walk.Pieces,
                };
                var result = TrackValidator.Validate(spec, catalog, physics);
                if (!result.Valid || result.Warnings.Count > 0)
                    throw new InvalidOperationException("Generator bug: produced a track the validator rejects:\n" + ValidationJson.WriteString(result));
                return spec;
            }
        }
        throw new GenerationException($"No {seconds} s track found for seed {seed}; try a shorter time.");
    }

    private static Candidate PickStart(BlockCatalog catalog, SeededRandom random, List<CatalogBlock> starts)
    {
        var grid = catalog.Grid;
        var block = starts[random.Next(starts.Count)];
        var direction = block.Directions[random.Next(block.Directions.Count)];
        var piece = new SpecPiece
        {
            Block = block.Id,
            X = random.Next(grid.SizeX),
            Y = grid.GroundY,
            Z = random.Next(grid.SizeZ),
            Direction = direction,
        };
        return new Candidate(block, piece, Placement.Place(block, piece), Entry: null);
    }

    /// <summary>A block placed at a spot, and the connector it is entered by (null for the start).</summary>
    private sealed record Candidate(CatalogBlock Block, SpecPiece Piece, PlacedBlock Placed, WorldConnector? Entry);

    /// <summary>One depth-first search for a track from one start spot.</summary>
    private sealed class Walk(BlockCatalog catalog, PhysicsTable physics, SeededRandom random, List<CatalogBlock> middle, List<CatalogBlock> finishes, int seconds)
    {
        private readonly List<Candidate> path = [];
        private readonly List<double> times = [];
        private readonly HashSet<GridCell> occupied = [];
        private int budget = PlacementBudget;

        public List<SpecPiece> Pieces => [.. path.Select(c => c.Piece)];

        public bool TryFrom(Candidate start) => Fits(start) && Push(start, 0) && (Extend() || Pop());

        /// <summary>Appends pieces until the run takes <c>seconds</c>, finish last; undoes on failure.</summary>
        private bool Extend()
        {
            var last = path[^1];
            var isLast = times[^1] >= seconds || path.Count >= MaxPieces - 1;
            foreach (var candidate in Options(last, isLast ? finishes : middle))
            {
                if (--budget < 0)
                    return false;
                if (!Fits(candidate))
                    continue;
                Push(candidate, 0);
                if (Physics() is not { } time)
                {
                    Pop();
                    continue;
                }
                times[^1] = time;
                if (isLast || Extend())
                    return true;
                Pop();
            }
            return false;
        }

        /// <summary>
        /// Simulates the track so far (it ends at the last piece's exit, or at the finish line).
        /// Returns its driving time, or null when the run breaks a physics rule.
        /// </summary>
        private double? Physics()
        {
            var ends = new List<(WorldConnector?, WorldConnector?)>();
            for (var i = 0; i < path.Count; i++)
            {
                var exit = path[i].Block.Role == BlockRole.Finish ? null : TrackPath.Exits(path[i].Placed, path[i].Entry).First();
                ends.Add((path[i].Entry, exit));
            }
            var profile = TrackPhysics.Simulate([.. path.Select(c => c.Block)], ends, physics);
            return profile.Problems.Count == 0 ? profile.Seconds : null;
        }

        /// <summary>Every way to attach one of <paramref name="blocks"/> to the road end(s) of <paramref name="last"/>, in random order.</summary>
        private IEnumerable<Candidate> Options(Candidate last, List<CatalogBlock> blocks)
        {
            var exits = TrackPath.Exits(last.Placed, last.Entry).ToList();
            var order = blocks.ToList();
            random.Shuffle(order);
            foreach (var block in order)
            {
                var options = new List<Candidate>();
                foreach (var exit in exits)
                    foreach (var direction in block.Directions)
                    {
                        var atOrigin = Placement.Place(block, 0, 0, 0, direction);
                        foreach (var entry in atOrigin.Connectors)
                        {
                            if (!entry.CanEnter || entry.Side != Placement.Opposite(exit.Side)
                                || (block.IntendedEntry is { } intended && entry.Index != intended))
                                continue;
                            var target = exit.Target;
                            var piece = new SpecPiece
                            {
                                Block = block.Id,
                                X = target.X - entry.Cell.X,
                                Y = target.Y - entry.Cell.Y,
                                Z = target.Z - entry.Cell.Z,
                                Direction = direction,
                            };
                            var placed = Placement.Place(block, piece);
                            var placedEntry = placed.Connectors[entry.Index];
                            if (placedEntry.Type == exit.Type && Placement.Reverse(placedEntry.Incline) == exit.Incline)
                                options.Add(new Candidate(block, piece, placed, placedEntry));
                        }
                    }
                random.Shuffle(options);
                foreach (var option in options)
                    yield return option;
            }
        }

        /// <summary>The same rules the validator checks per piece: inside the map, ground/air, no overlap.</summary>
        private bool Fits(Candidate c)
        {
            var grid = catalog.Grid;
            foreach (var cell in c.Placed.Cells)
            {
                if (cell.X < 0 || cell.X >= grid.SizeX || cell.Z < 0 || cell.Z >= grid.SizeZ
                    || cell.Y < grid.GroundY || cell.Y >= grid.SizeY || occupied.Contains(cell))
                    return false;
            }
            var onGround = c.Piece.Y == grid.GroundY;
            return c.Block.Placement switch
            {
                BlockPlacement.Ground => onGround,
                BlockPlacement.Air => !onGround,
                _ => true,
            };
        }

        private bool Push(Candidate c, double time)
        {
            path.Add(c);
            times.Add(time);
            occupied.UnionWith(c.Placed.Cells);
            return true;
        }

        private bool Pop()
        {
            occupied.ExceptWith(path[^1].Placed.Cells);
            path.RemoveAt(path.Count - 1);
            times.RemoveAt(times.Count - 1);
            return false;
        }
    }
}
