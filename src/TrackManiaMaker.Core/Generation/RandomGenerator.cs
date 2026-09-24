using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

/// <summary>The generator could not find a track for these inputs (e.g. too long for the map).</summary>
public sealed class GenerationException(string message) : Exception(message);

/// <summary>
/// Random mode, first version (task 5.2): a random walk over the catalog's blocks with
/// backtracking. Start at a random spot, keep appending a random block whose entry fits the
/// current road end, and end with a finish; when stuck, undo and try the next option.
/// Every result passes the validator with no warnings (inclines always match, blocks with an
/// intended orientation are entered the intended way; decisions 59, 60).
/// Same catalog + seed + length + <see cref="Version"/> → same spec (decision 13).
/// </summary>
public static class RandomGenerator
{
    public const string Name = "random";

    /// <summary>Raise whenever a change makes the same seed give a different track.</summary>
    public const string Version = "0.2.0";

    public const int MinLength = 2;

    /// <summary>How many start spots are tried before giving up.</summary>
    private const int StartAttempts = 50;

    /// <summary>How many block placements one start spot may try before the next spot is tried.</summary>
    private const int PlacementBudget = 20_000;

    /// <param name="length">Number of pieces including start and finish (piece count stands in for driving time until Phase 7, decision 22).</param>
    public static TrackSpec Generate(BlockCatalog catalog, int seed, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        if (length < MinLength)
            throw new GenerationException($"length must be at least {MinLength} (a start and a finish).");

        var starts = catalog.Blocks.Where(b => b.Role == BlockRole.Start).ToList();
        var finishes = catalog.Blocks.Where(b => b.Role == BlockRole.Finish).ToList();
        var middle = catalog.Blocks.Where(b => b.Role is BlockRole.Normal or BlockRole.Checkpoint).ToList();
        if (starts.Count == 0 || finishes.Count == 0)
            throw new GenerationException($"The {catalog.Environment} catalog needs a start and a finish block.");

        var random = new SeededRandom(seed);
        for (var attempt = 0; attempt < StartAttempts; attempt++)
        {
            var walk = new Walk(catalog, random, middle, finishes, length);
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
                        Options = new Dictionary<string, ParamValue> { ["length"] = length },
                    },
                    Pieces = walk.Pieces,
                };
                var result = TrackValidator.Validate(spec, catalog);
                if (!result.Valid || result.Warnings.Count > 0)
                    throw new InvalidOperationException("Generator bug: produced a track the validator rejects:\n" + ValidationJson.WriteString(result));
                return spec;
            }
        }
        throw new GenerationException($"No track of {length} pieces found for seed {seed}; try a shorter length.");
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
    private sealed class Walk(BlockCatalog catalog, SeededRandom random, List<CatalogBlock> middle, List<CatalogBlock> finishes, int length)
    {
        private readonly List<Candidate> path = [];
        private readonly HashSet<GridCell> occupied = [];
        private int budget = PlacementBudget;

        public List<SpecPiece> Pieces => [.. path.Select(c => c.Piece)];

        public bool TryFrom(Candidate start) => Fits(start) && Push(start) && (Extend() || Pop());

        /// <summary>Appends pieces until the track is <c>length</c> long, finish last; undoes on failure.</summary>
        private bool Extend()
        {
            var last = path[^1];
            var isLast = path.Count == length - 1;
            foreach (var candidate in Options(last, isLast ? finishes : middle))
            {
                if (--budget < 0)
                    return false;
                if (!Fits(candidate))
                    continue;
                Push(candidate);
                if (isLast || Extend())
                    return true;
                Pop();
            }
            return false;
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

        private bool Push(Candidate c)
        {
            path.Add(c);
            occupied.UnionWith(c.Placed.Cells);
            return true;
        }

        private bool Pop()
        {
            occupied.ExceptWith(path[^1].Placed.Cells);
            path.RemoveAt(path.Count - 1);
            return false;
        }
    }
}
