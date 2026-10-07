using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Generation;

/// <summary>The generator could not find a track for these inputs (e.g. too long for the map).</summary>
public sealed class GenerationException(string message) : Exception(message);

/// <summary>
/// Random mode, first version (task 5.2): a random walk over the catalog's blocks with
/// backtracking. Start at a random spot, keep appending a random block whose entry fits the
/// current road end until the simulated run takes the wanted time, and end with a finish;
/// when stuck, undo and try the next option. Each prefab is one more option next to the
/// blocks (task 6.4), with its variant picked at random among those that fit. Blocks and
/// prefabs are tried in a random order weighted by how common they are in real maps (decision 85).
/// Every result passes the validator, physics included, with no warnings (inclines always
/// match, blocks with an intended orientation are entered the intended way, no flight ends
/// in a curve; decisions 59, 60, 77).
/// A <see cref="TrackType"/> (task 8.2, decision 80) makes some parts likelier than others, leaves
/// out those with weight 0, and can cap the run's speed. A type that weighs a catalog area
/// (decision 94) also lays wide areas: each pick draws a few random layouts (width from the
/// area's real-map weights, straight on or a quarter turn about as wide as the car's speed
/// there needs), and the physics keeps those the car can drive.
/// Same catalog + prefabs + physics table + track type + seed + time + <see cref="Version"/> → same spec (decision 13).
/// </summary>
public static class RandomGenerator
{
    public const string Name = "random";

    /// <summary>Raise whenever a change makes the same seed give a different track.</summary>
    public const string Version = "0.61.0";

    public const int MinSeconds = 1;

    /// <summary>A track never gets more pieces than this (the map can't hold many more).</summary>
    public const int MaxPieces = 400;

    /// <summary>How many simulations one start spot may run before the next spot is tried: a dead end is left sooner.</summary>
    private const int SimulationBudget = 1500;

    /// <summary>How many start spots are tried before giving up.</summary>
    private const int StartAttempts = 50;

    /// <summary>How many block placements one start spot may try before the next spot is tried.</summary>
    private const int PlacementBudget = 20_000;

    /// <summary>Share of the wanted time during which a type's minimum share steers the search order (decision 107).</summary>
    private const double ShareLeadFraction = 0.5;

    /// <summary>
    /// How short of the wanted time (s) the run may be when it makes a last transition that leads
    /// into the finish (task 8.14): that block and the finish add well under a second.
    /// </summary>
    private const double FinishLeadSeconds = 1.0;

    /// <summary>Random layouts drawn each time an area is tried.</summary>
    private const int AreaLayoutsPerPick = 6;

    /// <summary>The largest quarter turn (cells) an area gets; a car faster than it fits isn't given a turn.</summary>
    private const int MaxTurnCells = 24;

    /// <summary>Cells an area's turn is made wider than the tightest the car can take without braking, drawn at random.</summary>
    private static readonly int[] TurnWidening = [0, 1, 2, 3];

    /// <summary>Rows of a slope across an area (decision 101): start and end, and up to 2 slope straights between (2 to 6 levels).</summary>
    private const int MinSlopeRows = 2, MaxSlopeRows = 4;

    /// <summary>
    /// Banks and sideways slopes (decision 110): rows a bank reaches in from the band's outer
    /// half (2–3; with the outer half, a slope start and 1–4 straights in all, as in real maps), rows
    /// of a sideways slope (2–4 levels), and how many more cells than the tightest lane change a
    /// sideways slope may get.
    /// </summary>
    private const int MinBankRows = 2, MaxBankRows = 4, MinSidewaysRows = 2, MaxSidewaysRows = 3, SidewaysWidening = 5;

    /// <summary>
    /// How a flat turbo strip is shaped (task 8.18, decision 122), as the user's fast maps lay
    /// them where the line keeps to its lane (it does on every straight step): by the band's
    /// width, the weights of a single cell (on the line), two cells (the line's and one beside
    /// it) and the whole width; then, by that shape, the weights of 1–5 rows along the line.
    /// </summary>
    private static readonly (int Single, int Two, int Full)[] StripShapes = [(0, 0, 1), (0, 0, 1), (50, 0, 31), (54, 10, 8), (21, 12, 2)];
    private static readonly int[] SingleStripRows = [129, 52, 47, 32, 14], TwoStripRows = [67, 9, 11, 8, 5], FullStripRows = [119, 25, 19, 9, 9];

    /// <summary>
    /// How a banked turbo is shaped (task 8.24, decision 123), as the user's maps lay them: by the
    /// bank's slope straights (2, 3 or more), the weights of one row and of all rows across; then,
    /// by that shape, the weights of 1–6 cells along the row (1–5 for all rows).
    /// </summary>
    private static readonly (int One, int All)[] BankTurboShapes = [(1, 0), (1, 0), (11, 10), (10, 2)];
    private static readonly int[] OneRowBankAlong = [37, 11, 10, 2, 1, 2], AllRowsBankAlong = [6, 2, 1, 2, 1];

    /// <summary>Rows of a sloped turn (task 8.16): 2–4 levels (the user's fast descents: mostly 2 rows).</summary>
    private const int MinSlopedTurnRows = 2, MaxSlopedTurnRows = 3;

    /// <summary>
    /// Walled turns (task 10.5, decision 142): the cells of full-height wall a free row of quarter pipes
    /// has beside the corner before it steps down to a bare pipe (task 10.5d, decision 146; the user's
    /// maps: 2–9, so the rows are 6–11 pipes long).
    /// </summary>
    private const int MinFullWall = 2, MaxFullWall = 6;

    /// <summary>
    /// How high the corners of walled turns are (levels), weighted by how often the user's maps build
    /// them so (decision 144: the 82 corners with pipes on both sides). Never 1 high: too thin to ride
    /// (decision 143); not above 4: the car uses 1–1.5 levels and the user found 6 "much too high"
    /// (task 10.5d, decision 146).
    /// </summary>
    private static readonly (int Height, int Weight)[] WallHeights = [(2, 2), (3, 7), (4, 62)];

    /// <summary>
    /// The radius of a walled corner (task 10.5f, decision 153), weighted by how many of the user's maps' corner walls on
    /// the circuit quarter pipes have it (357 radius 3, 139 radius 2), among those the car is fast enough for; and the
    /// radius-2 corners' heights (2–4) by their counts there. A smooth 180°'s radius by the maps' smooth 180°s on those pipes
    /// (task 10.5g: 16 radius 3, 9 radius 2; the user: build them "with the appropriate rarity factor").
    /// </summary>
    private static readonly (int Radius, int Weight)[] WallRadii = [(3, 357), (2, 139)];
    private static readonly (int Radius, int Weight)[] UTurnRadii = [(3, 16), (2, 9)];
    private static readonly (int Height, int Weight)[] WallHeights2 = [(2, 9), (3, 18), (4, 31)];

    /// <summary>
    /// Turnarounds (task 10.10, decision 172): one U-turn drawn in <see cref="TurnaroundRarity"/> is a turnaround (the replays: 37
    /// driven to ~70 pairs of touching corner walls); its row's quarter pipes by the user's maps (5–11, decision 169), its catch 1
    /// or 2 wide alike (17 : 13), always with its checkpoint (the user: so it can't be skipped).
    /// </summary>
    private const int TurnaroundRarity = 3;
    private static readonly (int Pipes, int Weight)[] TurnaroundRows = [(5, 2), (6, 3), (7, 9), (8, 9), (9, 5), (10, 6), (11, 1)];

    /// <summary>
    /// The wall on a straight's row of quarter pipes (task 10.6, decision 155), weighted by the user's free rows of circuit
    /// pipes (no corner wall at their ends, no loop top): 100 bare, 24 with a 4-high wall (the other tops are border walls,
    /// signs and decoration, not the area's walls).
    /// </summary>
    private static readonly (int Height, int Weight)[] PipeRowWalls = [(0, 100), (4, 24)];

    /// <summary>
    /// How much rarer a straight's row of quarter pipes is than the type's pipe weight alone would make it (task 10.6, the
    /// user: "if it's much more often, it should be toned down"): at the pipe's weight, fullspeed laid about as many rows as
    /// walled turns (111 : 116 in 58 tracks); the user's maps have ~0.18 rows along the floor per walled corner (56 : ~311)
    /// and their replays ride ~0.18 along a row per wallride (75 : 406).
    /// </summary>
    private const int PipeRowRarity = 5;

    /// <summary>
    /// How many times rarer a lane-swap loop climbing high (<see cref="Areas.AreaLayouts.HighLoopClimb"/> or more) is drawn
    /// than its replay count says (task 10.7h, decision 161): the search keeps them readily (each fills ~2.3 s of the wanted
    /// time), so at their plain weight they came out 14 of 76 lane-swap loops in seeds 0–99 (the user's replays ~6 %).
    /// </summary>
    private const int HighClimbRarity = 3;

    /// <summary>
    /// How many levels a lane-swap pipe loop climbs (task 10.7a, decision 156; negative: drops), weighted by the user's replay
    /// rides through one on a platform floor at both ends (task 10.7h, decision 161, `variants.py`: −8 3, −7 1, −6 5, −5 7,
    /// −4 5, −3 3, −2 12, −1 5, 0 10, +1 6, +2 30, +3 1, +4 11, +5 1, +6 2, +7 1, +9 2, +10 1; one more drops 17): 2 × rides, 1
    /// for a climb not seen, −10 to +10.
    /// </summary>
    private static readonly (int Climb, int Weight)[] LoopClimbs =
        [(-10, 1), (-9, 1), (-8, 6), (-7, 2), (-6, 10), (-5, 14), (-4, 10), (-3, 6), (-2, 24), (-1, 10), (0, 20), (1, 12), (2, 60), (3, 2), (4, 22), (5, 2), (6, 4), (7, 2), (8, 1), (9, 4), (10, 2)];

    /// <summary>
    /// How many levels a gap loop climbs (task 10.7b, decision 157), weighted by the user's replay rides through one on a
    /// platform floor at both ends (decision 161: +5 14, +6 15, +7 1, +8 2; one more climbs 14): 2 × rides, up to +8.
    /// </summary>
    private static readonly (int Climb, int Weight)[] GapClimbs = [(5, 28), (6, 30), (7, 2), (8, 4)];

    /// <summary>
    /// How many levels a gap loop driven down drops (task 10.7c, decision 158), weighted by the user's replay rides through
    /// one on a platform floor at both ends (decision 161: −4 1, −5 4, −6 2, −7 1; −3 and −2 one each are another build, the
    /// drop under the pipe's height): 2 × rides.
    /// </summary>
    private static readonly (int Climb, int Weight)[] GapDrops = [(-4, 2), (-5, 8), (-6, 4), (-7, 2)];

    /// <summary>
    /// How often a gap loop is driven down against up where a drop fits (task 10.7c, decision 158). The user's replay runs
    /// through one, measured alike: 10 down to 44 up; but a drop fits only where the area lies high enough (few fullspeed
    /// areas do), so down is drawn there this much more often, fitted to give about that share over the test seeds.
    /// </summary>
    private const int GapDownWeight = 3, GapUpWeight = 1;

    /// <summary>How much rarer a gap loop is than its weight alone would make it where one driven down fits (task 10.7c, decision 158): not at all.</summary>
    private const int GapDownRarity = 1;

    /// <summary>
    /// How much rarer a gap loop is than the type's exit pipe weight alone would make it (task 10.7b, the user: lane-swap
    /// loops are at the right frequency, fit the gap loops to it): the user's replays ride ~0.22 gap loops up per lane-swap
    /// loop (56 : 259); the search keeps gap loops readily (2.3 s of the wanted time each).
    /// </summary>
    private const int GapLoopRarity = 3;

    /// <summary>The straight cells a lane-swap loop's area has before and after it (task 10.7a).</summary>
    private const int MinLoopStraight = 1, MaxLoopStraight = 4;

    /// <summary>Speed (km/h) an area's turn is sized for beyond the car's speed at its entry: the car keeps accelerating.</summary>
    private const double AreaSpeedHeadroomKmh = 60;

    /// <summary>
    /// Jumps over gaps (task 9.5, decision 124): the most empty cells between takeoff and landing,
    /// the levels the landing may lie below (and above) the takeoff, and how much steeper (degrees)
    /// than a clean landing a jump may look in the quick estimate before the physics judges it.
    /// </summary>
    private const int MaxGapCells = 10, MaxDropLevels = 3, MaxClimbLevels = 1;

    /// <summary>How many levels above the takeoff a ring's opening may be (task 9.17): a steep ramp throws the car up ~3 levels.</summary>
    private const int MaxRingClimbLevels = 4;

    /// <summary>Offset of the ring checkpoints' random stream from the seed (task 9.17).</summary>
    private const long RingStream = 0x5249_4E47_0000L;

    /// <summary>
    /// How many jumps one step simulates at most before it moves on (task 9.5): each costs a
    /// simulation, and without a cap a step that tries jumps used up the search's budget
    /// (fullspeed found a track for 3 of 16 seeds instead of 8 of 8).
    /// </summary>
    private const int MaxJumpTries = 4;
    private const double JumpEstimateSlack = 2;

    /// <summary>Points across a sloped turn's slope end row at which <see cref="CrestFit"/> checks for a takeoff.</summary>
    private const int CrestSamples = 16;

    /// <param name="seconds">Wanted driving time: pieces are added until the simulated run
    /// (a careful driver, decision 76) takes at least this long, then the finish (decision 22).</param>
    /// <param name="prefabs">The environment's prefabs; null = none (blocks only).</param>
    /// <param name="type">Track type; null = blocks and prefabs weighted by their own <c>weight</c> (real-map usage), no speed cap.</param>
    public static TrackSpec Generate(BlockCatalog catalog, PhysicsTable physics, int seed, int seconds, PrefabLibrary? prefabs = null, TrackType? type = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        if (seconds < MinSeconds)
            throw new GenerationException($"The driving time must be at least {MinSeconds} s.");

        var starts = catalog.Blocks.Where(b => b.Role == BlockRole.Start).ToList();
        var finishes = catalog.Blocks.Where(b => b.Role == BlockRole.Finish).ToList();
        // A middle block needs a way in and a way out; one with a single road end (a loop half)
        // is only used inside a prefab.
        // Weight 0 = never picked: a block whose behaviour isn't modelled yet, or a part the
        // track type doesn't list.
        // A strip block of an area the type lays (a turbo, decision 97) comes only as a strip
        // across that area, never as a one-cell piece of its own; so do its slope pieces (a slope
        // across the whole area, decision 101), its checkpoints (on the area's line, decision 104) and
        // its bank's turbos and checkpoints (on a banked turn, decision 111).
        var laid = catalog.Areas.Where(a => type?.Weight(a.Id) > 0).ToList();
        var strips = laid.SelectMany(a => a.Strips.Concat(a.Checkpoints))
            .Concat(laid.SelectMany(a => a.Slope?.Bank is { } bank ? bank.Turbos.Concat(bank.Checkpoints) : []))
            .Concat(laid.Where(a => a.Slope is not null).SelectMany(a => new[] { a.Slope!.Start, a.Slope.Straight, a.Slope.End }))
            .Select(b => b.Id).ToHashSet();
        var middle = catalog.Blocks.Where(b => b.Role is BlockRole.Normal or BlockRole.Checkpoint && b.Connectors.Count >= 2 && !strips.Contains(b.Id))
            .Select(b => new Part(b.Id, [(b, null)], type?.Weight(b.Id) ?? b.Weight))
            .Concat((prefabs?.Prefabs ?? []).Select(p => new Part(p.Id, [.. p.Variants.Select(v => (v.Shape, (PrefabVariant?)v))], type?.Weight(p.Id) ?? p.Weight, p)))
            // Areas only where a track type asks for them: untyped tracks stay as they were.
            .Concat(catalog.Areas.Select(a => new Part(a.Id, [], type?.Weight(a.Id) ?? 0, Area: a)))
            .Where(p => p.Weight > 0)
            .ToList();
        var finishParts = finishes.Select(b => new Part(b.Id, [(b, null)], 1)).ToList();
        if (starts.Count == 0 || finishes.Count == 0)
            throw new GenerationException($"The {catalog.Environment} catalog needs a start and a finish block.");

        var random = new SeededRandom(seed);
        // Ring checkpoints draw from their own stream (task 9.17): where no ring is tried, a track stays as before.
        var rings = new SeededRandom(seed + RingStream);
        var laidOut = new Dictionary<string, AreaLayout?>(StringComparer.Ordinal);
        for (var attempt = 0; attempt < StartAttempts; attempt++)
        {
            var walk = new Walk(catalog, physics, random, rings, middle, finishParts, seconds, type, laidOut);
            if (walk.TryFrom(PickStart(catalog, random, starts, type?.StartHeight ?? 0)))
            {
                var spec = new TrackSpec
                {
                    Name = type is null ? $"Random {seed}" : $"Random {type.Id} {seed}",
                    Environment = catalog.Environment,
                    Generator = new SpecGenerator
                    {
                        Name = Name,
                        Version = Version,
                        Seed = seed,
                        Options = type is null
                            ? new Dictionary<string, ParamValue> { ["time"] = seconds }
                            : new Dictionary<string, ParamValue> { ["time"] = seconds, ["type"] = type.Id },
                    },
                    Pieces = walk.Pieces,
                };
                var result = TrackValidator.Validate(spec, catalog, prefabs, physics);
                if (!result.Valid || result.Warnings.Count > 0)
                    throw new InvalidOperationException("Generator bug: produced a track the validator rejects:\n" + ValidationJson.WriteString(result));
                return spec;
            }
        }
        throw new GenerationException($"No {seconds} s {(type is null ? "" : type.Id + " ")}track found for seed {seed}; try a shorter time.");
    }

    private static Candidate PickStart(BlockCatalog catalog, SeededRandom random, List<CatalogBlock> starts, int height)
    {
        var grid = catalog.Grid;
        var block = starts[random.Next(starts.Count)];
        var direction = block.Directions[random.Next(block.Directions.Count)];
        var piece = new SpecPiece
        {
            Block = block.Id,
            X = random.Next(grid.SizeX),
            Y = grid.GroundY + height,
            Z = random.Next(grid.SizeZ),
            Direction = direction,
        };
        return new Candidate(block, null, piece, Placement.Place(block, piece), Entry: null);
    }

    /// <summary>
    /// Something the walk can append: a catalog block (one shape, no variant) or a prefab (the
    /// shape of each of its variants). <see cref="Id"/>: the block or prefab id, as track types weigh it.
    /// </summary>
    /// <param name="Weight">How likely the walk tries it early: the track type's weight, or
    /// without a type the block's or prefab's own (real-map usage, decision 85).</param>
    /// <param name="Area">An area kind: its shapes are drawn anew each time (<see cref="Walk.AreaLayouts"/>).</param>
    private sealed record Part(string Id, IReadOnlyList<(CatalogBlock Shape, PrefabVariant? Variant)> Shapes, int Weight, Prefab? Prefab = null, CatalogArea? Area = null);

    /// <summary>
    /// A block or prefab variant placed at a spot, and the connector it is entered by (null for the
    /// start); <see cref="Jump"/>: the car jumps onto it over a gap (task 9.5).
    /// </summary>
    private sealed record Candidate(CatalogBlock Block, PrefabVariant? Variant, SpecPiece Piece, PlacedBlock Placed, WorldConnector? Entry, bool Jump = false, AreaLayout? Layout = null);

    /// <summary>A block and a direction, the block compared by reference (hashing a whole shape would cost more than placing it).</summary>
    private sealed class ShapeComparer : IEqualityComparer<(CatalogBlock Block, Direction Direction)>
    {
        public static readonly ShapeComparer Instance = new();

        public bool Equals((CatalogBlock Block, Direction Direction) a, (CatalogBlock Block, Direction Direction) b) =>
            ReferenceEquals(a.Block, b.Block) && a.Direction == b.Direction;

        public int GetHashCode((CatalogBlock Block, Direction Direction) key) =>
            HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(key.Block), key.Direction);
    }

    /// <summary>One depth-first search for a track from one start spot.</summary>
    /// <param name="laidOut">Area layouts already made in this run, by <c>LayoutKey</c> (null = can't be laid out):
    /// the random draws repeat the same shapes often, and laying one out is costly (task 11.1).</param>
    private sealed class Walk(BlockCatalog catalog, PhysicsTable physics, SeededRandom random, SeededRandom rings, List<Part> middle, List<Part> finishes, int seconds, TrackType? type,
        Dictionary<string, AreaLayout?> laidOut)
    {
        private readonly List<Candidate> path = [];
        private readonly List<double> times = [];
        private readonly List<double> exitKmh = [];
        private readonly List<bool> flying = [];
        private readonly List<double> metres = [];
        private int simulations = SimulationBudget;
        // Each grid cell the pieces so far fill, and which piece fills it (jumps must not fly into them, task 9.5).
        private readonly Dictionary<GridCell, int> solid = [];
        // Area floor (world x, z → levels) and slope border walls of the pieces so far, and each piece's own (task 8.11).
        private readonly Dictionary<(int X, int Z), List<int>> floorAt = [];
        private readonly List<ExpandedBlock> walls = [];
        private readonly List<(List<ExpandedBlock> Floor, List<ExpandedBlock> Walls)> edges = [];
        private int budget = PlacementBudget;
        // Each shape's smallest turned x and z per direction (by reference: an area's shape is its own block).
        private readonly Dictionary<(CatalogBlock, Direction), (int, int)> turnedMin = new(ShapeComparer.Instance);

        /// <summary>A candidate's placement; its cells are only worked out when read (most candidates are never kept).</summary>
        private PlacedBlock Place(CatalogBlock block, int x, int y, int z, Direction direction)
        {
            if (!turnedMin.TryGetValue((block, direction), out var min))
                turnedMin[(block, direction)] = min = Placement.TurnedMin(block.Cells, direction);
            return Placement.PlaceLazily(block, x, y, z, direction, min);
        }

        public List<SpecPiece> Pieces => [.. path.Select(c => c.Piece)];

        public bool TryFrom(Candidate start) => Fits(start) && Push(start) && (Extend() || Pop());

        /// <summary>Appends pieces until the run takes <c>seconds</c>, finish last; undoes on failure.</summary>
        private bool Extend()
        {
            var last = path[^1];
            var longEnough = times[^1] >= seconds;
            var intoFinish = LastTransitionDone();
            // Long enough but the finish has to come after the last transition: that one first.
            var leaving = longEnough && !intoFinish && path.Count < MaxPieces - 1 && LastTransitionAhead();
            var isLast = (longEnough && !leaving) || path.Count >= MaxPieces - 1 || intoFinish;
            var parts = isLast ? finishes : leaving ? [.. middle.Where(p => p.Shapes.Any(s => type!.MaxTransitions!.IsTransition(s.Shape)))] : middle;
            // A ramp's lip leads into the air: only a jump can follow. Off a plain road end a jump is
            // tried first as often as the type's real maps have one per cell driven (task 9.5).
            var exits = TrackPath.Exits(last.Placed, last.Entry).ToList();
            var lip = exits.Count > 0 && exits.All(e => catalog.IntoAir(e.Type));
            var gap = !lip && !flying[^1] && type?.Gaps > 0 && path.Count > 1
                && random.Next(1_000_000) < type.Gaps / 1000 * metres[^1] / physics.CellWidth * 1_000_000;
            bool Viable(Candidate c) =>
                Fits(c) && (!flying[^1] || Straight(c)) && Approached(c) && Departed(c) && TransitionsLeft(c);
            // Now and then a jump flies through a ring checkpoint first, as often as the type's real maps
            // (task 9.17, decision 132); the landing follows as the next step (a ring leads into the air).
            var ring = (lip || gap) && !isLast && type?.Rings > 0 && !catalog.IsRing(last.Block) && rings.Next(100) < type.Rings;
            var jumps = lip || gap
                ? (ring ? RingOptions(last).Where(Viable).Take(MaxJumpTries) : []).Concat(JumpOptions(last, parts).Where(Viable).Take(MaxJumpTries))
                : [];
            var options = lip ? jumps : gap ? jumps.Concat(Options(last, parts)) : Options(last, parts);
            foreach (var candidate in options)
            {
                // A ring that leads nowhere leaves no trace (task 9.17): the search goes on with the
                // budgets and random numbers it had before, as if no ring had been tried.
                var undo = catalog.IsRing(candidate.Block) ? (budget, simulations, random.State) : default((int, int, (ulong, ulong, ulong, ulong))?);
                if (--budget < 0)
                    return false;
                if (!candidate.Jump && !Viable(candidate))
                    continue;
                if (--simulations < 0)
                    return false;
                Push(candidate);
                // The finish can change the racing line before it, so the whole run can end up
                // shorter than the unfinished one: such a finish doesn't make the time.
                if (Physics() is null || (isLast && (longEnough || intoFinish) && times[^1] < seconds))
                {
                    Pop();
                    Undo(undo);
                    continue;
                }
                if (isLast || Extend())
                    return true;
                Pop();
                Undo(undo);
            }
            return false;
        }

        private void Undo((int Budget, int Simulations, (ulong, ulong, ulong, ulong) Random)? undo)
        {
            if (undo is { } u)
            {
                (budget, simulations) = (u.Budget, u.Simulations);
                random.Restore(u.Random);
            }
        }

        /// <summary>
        /// Plain road straight ahead: no curve, gate or prefab (a straight area without a checkpoint is fine; a ring is flown through). While the car is still in the
        /// air at the end of the track so far, only such pieces can follow; anything else would
        /// be flown over (a physics error), so it isn't even simulated.
        /// </summary>
        private bool Straight(Candidate c) =>
            (c.Variant is null || c.Piece.Path?.All(s => s.Turn == AreaTurn.Straight && s.Checkpoint is null) == true) && (c.Block.Role == BlockRole.Normal || catalog.IsRing(c.Block))
            && TrackPath.Exits(c.Placed, c.Entry).All(e => e.Side == Placement.Opposite(c.Entry!.Side));

        /// <summary>A prefab with an approach rule is reached the way it needs (the validator's <c>track.approach</c>).</summary>
        private bool Approached(Candidate c) =>
            c.Variant?.Approach is not { } rule || ApproachCheck.Evaluate(rule, Before(c)).Ok;

        /// <summary>
        /// The road after the last prefab with a departure rule still keeps it with
        /// <paramref name="c"/> added (the validator's <c>track.departure</c>). A finish ends it.
        /// </summary>
        private bool Departed(Candidate c)
        {
            var from = path.FindLastIndex(p => p.Variant?.Departure is not null);
            return from < 0 || c.Block.Role == BlockRole.Finish
                || ApproachCheck.Evaluate(path[from].Variant!.Departure!.Value, After(from, c)).Ok;
        }

        /// <summary>The pieces after path[<paramref name="from"/>] up to <paramref name="c"/>, nearest first.</summary>
        private IEnumerable<(WorldConnector, WorldConnector)?> After(int from, Candidate c)
        {
            for (var k = from + 1; k <= path.Count; k++)
            {
                var piece = k < path.Count ? path[k] : c;
                if (piece.Variant is not null || piece.Jump)
                {
                    yield return null;
                    yield break;
                }
                var exit = k + 1 < path.Count
                    ? TrackPath.Exits(piece.Placed, piece.Entry).First(e => Leads(e, path[k + 1]))
                    : k + 1 == path.Count
                        ? TrackPath.Exits(piece.Placed, piece.Entry).First(e => Leads(e, c))
                        : TrackPath.Exits(piece.Placed, piece.Entry).First();
                yield return (piece.Entry!, exit);
            }
        }

        /// <summary>The pieces before <paramref name="c"/>, nearest first, as <see cref="ApproachCheck.Evaluate"/> takes them.</summary>
        private IEnumerable<(WorldConnector, WorldConnector)?> Before(Candidate c)
        {
            var next = c;
            for (var k = path.Count - 1; k >= 0 && !next.Jump; k--)
            {
                var piece = path[k];
                if (piece.Entry is null || piece.Variant is not null)
                    break;
                var exit = TrackPath.Exits(piece.Placed, piece.Entry).First(e => Leads(e, next));
                yield return (piece.Entry, exit);
                next = piece;
            }
            yield return null;
        }

        /// <summary>Whether the car leaves a piece through <paramref name="exit"/> into <paramref name="next"/>: the road ends touch, or it jumps there.</summary>
        private bool Leads(WorldConnector exit, Candidate next) =>
            next.Jump
                ? TrackPath.JumpsTo(exit, next.Entry!, catalog.IntoAir(exit.Type))
                : exit.Target == next.Entry!.Cell && exit.Side == Placement.Opposite(next.Entry.Side);

        /// <summary>
        /// Every way to jump from a road end of <paramref name="last"/> onto one of <paramref name="parts"/>
        /// (task 9.5, decision 124), in random order: a piece whose road runs straight on (the car can't
        /// steer in the air), up to <see cref="MaxGapCells"/> cells straight ahead, a few levels lower or
        /// one higher, and only where a quick estimate of the flight (at the car's speed there, full
        /// throttle) reaches it with margin and lands about as cleanly as the physics wants; the
        /// simulation then judges it. Off a plain road end the landing is of the same kind (platform
        /// to platform, road to road: real maps' gaps, and fullspeed keeps its few surface changes);
        /// off a ramp's lip it may be any. An area lands as a few random straight layouts.
        /// </summary>
        private IEnumerable<Candidate> JumpOptions(Candidate last, List<Part> parts)
        {
            var order = parts.ToList();
            WeightedShuffle(order);
            double g = physics.Gravity, width = physics.CellWidth;
            var margin = physics.Margins.JumpSpeed.Value;
            var steepest = physics.Margins.LandingAngle.Value + JumpEstimateSlack;
            var exits = TrackPath.Exits(last.Placed, last.Entry).ToList();
            // After a ring (task 9.17) the car is still on the flight from the piece before it.
            var from = Takeoff(last);
            var speed = from.Kmh / PhysicsTable.KmhPerMs;
            foreach (var part in order)
            {
                var options = new List<Candidate>();
                var weights = new List<int>();
                var shapes = part.Area is { } area
                    ? AreaLayouts(area, exitKmh[^1], exits.Any(e => catalog.IntoAir(e.Type) || catalog.Fits(e.Type, area.ConnectorType)), straightOnly: true, entryY: exits.Select(e => e.Cell.Y).DefaultIfEmpty(int.MaxValue).Max())
                        .Select(l => (l.Shape, (PrefabVariant?)l.Variant, (AreaLayout?)l)).ToList()
                    : [.. part.Shapes.Select(s => (s.Shape, s.Variant, (AreaLayout?)null))];
                foreach (var (block, variant, layout) in shapes)
                foreach (var exit in exits)
                {
                    // (a launching block throws the car up when left through its upper road end, decision 105)
                    var (takeoff, h0, g0, before) = from.Exit is { } origin
                        ? (origin, from.H0, from.G0, Cells(origin, exit) * width)
                        : (exit, TakeoffEnd(last, exit).H0, TakeoffEnd(last, exit).G0, 0.0);
                    // (off a plain road end the landing is the same kind of road; off a lip, or a ring after one, any)
                    var air = catalog.IntoAir(takeoff.Type);
                    foreach (var direction in block.Directions)
                    {
                        var atOrigin = Place(block, 0, 0, 0, direction);
                        foreach (var entry in atOrigin.Connectors)
                        {
                            if (!entry.CanEnter || entry.Side != Placement.Opposite(exit.Side)
                                || (block.IntendedEntry is { } intended && entry.Index != intended)
                                || (!air && !catalog.Fits(takeoff.Type, entry.Type)))
                                continue;
                            // Straight on (or the finish) wherever it lies: checked once, before placing it anywhere.
                            var shape = new Candidate(block, variant, new SpecPiece { Area = layout?.Area.Id, Path = layout?.Path, X = 0, Y = 0, Z = 0, Direction = direction }, atOrigin, entry);
                            if (!Straight(shape) && block.Role != BlockRole.Finish)
                                continue;
                            var target = exit.Target;
                            for (var k = 0; k <= MaxGapCells; k++, target = Placement.Neighbour(target, exit.Side))
                            for (var dy = -MaxDropLevels; dy <= MaxClimbLevels; dy++)
                            {
                                if ((k == 0 && dy == 0 && !catalog.IntoAir(exit.Type)) || !Reaches(k, entry with { Cell = target with { Y = target.Y + dy } }))
                                    continue;
                                var piece = new SpecPiece
                                {
                                    Block = variant is null ? block.Id : null,
                                    Prefab = variant is null || layout is not null ? null : part.Prefab!.Id,
                                    Area = layout?.Area.Id,
                                    Width = layout?.Width,
                                    Shift = layout is null || layout.Shift == 0 ? null : layout.Shift,
                                    Path = layout?.Path,
                                    Params = variant is null || variant.When.Count == 0 ? null : new SortedDictionary<string, ParamValue>(variant.When.ToDictionary(), StringComparer.Ordinal),
                                    X = target.X - entry.Cell.X,
                                    Y = target.Y + dy - entry.Cell.Y,
                                    Z = target.Z - entry.Cell.Z,
                                    Direction = direction,
                                };
                                var placed = Place(block, piece.X, piece.Y, piece.Z, piece.Direction);
                                options.Add(new Candidate(block, layout is null ? variant?.Placed(piece) : Areas.AreaLayouts.Place(layout, piece), piece, placed, placed.Connectors[entry.Index], Jump: true, Layout: layout));
                            }
                        }
                    }

                    // The quick estimate: reached at the margin's share of the speed, and the car comes
                    // down on the entry's road about as steeply as a clean landing allows.
                    bool Reaches(int cells, WorldConnector entry)
                    {
                        var d = before + cells * width;
                        var h1 = DrivingLine.EndHeight(entry, physics);
                        if (speed * margin < SpeedSimulation.JumpSpeed(h0, g0, d, h1, g) - 1e-9)
                            return false;
                        var vh = speed / Math.Sqrt(1 + g0 * g0);
                        // Where it comes down to the entry's height (the far root), and how steeply.
                        var (a, b, c) = (g / (2 * vh * vh), -g0, h1 - h0);
                        var x = (-b + Math.Sqrt(Math.Max(0, b * b - 4 * a * c))) / (2 * a);
                        var slope = g0 - g * Math.Max(x, d) / (vh * vh);
                        var angle = (Math.Atan(-slope) - Math.Atan(DrivingLine.EndGrade(entry, physics))) * 180 / Math.PI;
                        return angle <= steepest;
                    }

                }
                random.Shuffle(options);
                foreach (var option in options)
                    yield return option;
            }
        }

        /// <summary>
        /// Where a jump from <paramref name="last"/> really takes off (task 9.17): after a ring the car is
        /// still flying from the piece before it, so that piece's exit, its height and grade (launch
        /// included) and the speed there; otherwise no exit and the speed at <paramref name="last"/>'s exit.
        /// </summary>
        private (WorldConnector? Exit, double Kmh, double H0, double G0) Takeoff(Candidate last)
        {
            if (!catalog.IsRing(last.Block) || path.Count < 2)
                return (null, exitKmh[^1], 0, 0);
            var origin = path[^2];
            var exit = TrackPath.Exits(origin.Placed, origin.Entry).First(e => Leads(e, last));
            var (h0, g0) = TakeoffEnd(origin, exit);
            return (exit, exitKmh[^2], h0, g0);
        }

        /// <summary>The height and grade the car leaves <paramref name="piece"/> at through <paramref name="exit"/> (with a launch, decision 105).</summary>
        private (double H0, double G0) TakeoffEnd(Candidate piece, WorldConnector exit)
        {
            var h0 = DrivingLine.EndHeight(exit, physics);
            var launch = physics.Blocks.TryGetValue(piece.Block.Id, out var lp) && lp.Launch is { } l ? l.Value : 0;
            return (h0, DrivingLine.EndGrade(exit, physics) + (piece.Entry is { } entered && h0 > DrivingLine.EndHeight(entered, physics) + 1e-6 ? launch : 0));
        }

        /// <summary>Cells straight on from the cell after road end <paramref name="a"/> to the cell after <paramref name="b"/>.</summary>
        private static int Cells(WorldConnector a, WorldConnector b) =>
            Math.Abs(a.Target.X - b.Target.X) + Math.Abs(a.Target.Z - b.Target.Z);

        /// <summary>
        /// Ring checkpoints (task 9.17, decision 132) straight ahead of a road end of <paramref name="last"/>
        /// that a jump from there flies through, in random order: up to <see cref="MaxGapCells"/> cells on and
        /// at any level where a quick estimate of the flight (at the car's speed and at the jumpSpeed share
        /// of it) passes through the ring's opening; the simulation then judges it.
        /// </summary>
        private IEnumerable<Candidate> RingOptions(Candidate last)
        {
            var options = new List<Candidate>();
            var speed = exitKmh[^1] / PhysicsTable.KmhPerMs;
            double g = physics.Gravity, width = physics.CellWidth;
            foreach (var block in catalog.Blocks.Where(catalog.IsRing))
            {
                if (!physics.Blocks.TryGetValue(block.Id, out var bp) || bp is not { RingBelow: { } below, RingAbove: { } above })
                    continue;
                foreach (var exit in TrackPath.Exits(last.Placed, last.Entry))
                {
                    var (h0, g0) = TakeoffEnd(last, exit);
                    foreach (var direction in block.Directions)
                    {
                        var atOrigin = Place(block, 0, 0, 0, direction);
                        foreach (var entry in atOrigin.Connectors.Where(c => c.CanEnter && c.Side == Placement.Opposite(exit.Side)))
                        {
                            var target = exit.Target;
                            for (var k = 0; k <= MaxGapCells; k++, target = Placement.Neighbour(target, exit.Side))
                            for (var dy = -MaxDropLevels; dy <= MaxRingClimbLevels; dy++)
                            {
                                // (right against a plain road end on its level the car wouldn't be flying yet)
                                if (k == 0 && dy == 0 && !catalog.IntoAir(exit.Type))
                                    continue;
                                var opening = DrivingLine.EndHeight(entry with { Cell = target with { Y = target.Y + dy } }, physics);
                                bool Through(double share, double d)
                                {
                                    var vh = speed * share / Math.Sqrt(1 + g0 * g0);
                                    var rel = h0 + g0 * d - g * d * d / (2 * vh * vh) - opening;
                                    return rel >= -below.Value && rel <= above.Value;
                                }
                                if (!new[] { 1.0, physics.Margins.JumpSpeed.Value }.All(share => Through(share, k * width) && Through(share, (k + 1) * width)))
                                    continue;
                                var piece = new SpecPiece
                                {
                                    Block = block.Id,
                                    X = target.X - entry.Cell.X,
                                    Y = target.Y + dy - entry.Cell.Y,
                                    Z = target.Z - entry.Cell.Z,
                                    Direction = direction,
                                };
                                var placed = Place(block, piece.X, piece.Y, piece.Z, piece.Direction);
                                options.Add(new Candidate(block, null, piece, placed, placed.Connectors[entry.Index], Jump: true));
                            }
                        }
                    }
                }
            }
            rings.Shuffle(options);
            return options;
        }

        /// <summary>
        /// Simulates the track so far (it ends at the last piece's exit, or at the finish line).
        /// Returns its driving time, or null when the run breaks a physics rule.
        /// </summary>
        private double? Physics()
        {
            // Each piece is left through the road end the next piece is entered by (a platform cell
            // or a junction has several); the last one through its first road end.
            var ends = new List<(WorldConnector?, WorldConnector?)>();
            for (var k = 0; k < path.Count; k++)
            {
                var c = path[k];
                WorldConnector? exit = null;
                if (c.Block.Role != BlockRole.Finish)
                    exit = k + 1 < path.Count
                        ? TrackPath.Exits(c.Placed, c.Entry).First(e => Leads(e, path[k + 1]))
                        : TrackPath.Exits(c.Placed, c.Entry).First();
                ends.Add((c.Entry, exit));
            }
            var jumps = path.Any(c => c.Jump);
            var profile = TrackPhysics.Simulate([.. path.Select(c => c.Block)], ends, physics, variants: [.. path.Select(c => c.Variant)],
                solid: jumps ? solid : null, walls: jumps ? Walls() : null);
            if (profile.Problems.Count > 0 || !SpeedFitsType(profile) || !ShareFitsType(profile))
                return null;
            flying[^1] = profile.Flights.Any(f => f.LandingPiece is null);
            exitKmh[^1] = profile.Pieces[^1].ExitKmh;
            metres[^1] = profile.Pieces[^1].Metres;
            return times[^1] = profile.Seconds;
        }

        /// <summary>
        /// Where the areas so far have border walls (task 9.5), as the validator sees them: an end
        /// row stays open where the car jumps in or out, and where pieces fill it. The last piece's
        /// exit row counts as walled but for its exit's target cell, where the next piece goes.
        /// </summary>
        private Dictionary<GridCell, int> Walls()
        {
            var last = path[^1];
            var next = path[^1].Block.Role == BlockRole.Finish ? null : TrackPath.Exits(last.Placed, last.Entry).FirstOrDefault()?.Target;
            return TrackPhysics.Walls(path.Select((c, i) => (c, i)).Where(a => a.c.Layout is not null)
                    .Select(a => (a.c.Layout!, a.c.Piece, a.i, (a.c.Jump, a.i + 1 < path.Count && path[a.i + 1].Jump))),
                c => solid.ContainsKey(c) || c == next, catalog.Grid);
        }

        /// <summary>Every way to attach one of <paramref name="parts"/> to the road end(s) of <paramref name="last"/>, in random order.</summary>
        private IEnumerable<Candidate> Options(Candidate last, List<Part> parts)
        {
            var exits = TrackPath.Exits(last.Placed, last.Entry).ToList();
            var order = parts.ToList();
            WeightedShuffle(order);
            if (Preference(exits) is { } preferred)
                order = [.. order.Where(preferred), .. order.Where(p => !preferred(p))];
            foreach (var part in order)
            {
                var options = new List<Candidate>();
                var weights = new List<int>();
                // An area's entry is flat and of its connector type: when no road end takes that, its
                // layouts are still drawn (the same random numbers) but not laid out (task 11.1).
                var shapes = part.Area is { } area
                    ? AreaLayouts(area, exitKmh[^1], exits.Any(e => catalog.Fits(e.Type, area.ConnectorType) && Placement.Reverse(Incline.Flat) == e.Incline), entryY: exits.Select(e => e.Cell.Y).DefaultIfEmpty(int.MaxValue).Max()).Select(l => (l.Shape, (PrefabVariant?)l.Variant, (AreaLayout?)l)).ToList()
                    : [.. part.Shapes.Select(s => (s.Shape, s.Variant, (AreaLayout?)null))];
                foreach (var (block, variant, layout) in shapes)
                foreach (var exit in exits)
                    foreach (var direction in block.Directions)
                    {
                        var atOrigin = Place(block, 0, 0, 0, direction);
                        foreach (var entry in atOrigin.Connectors)
                        {
                            if (!entry.CanEnter || entry.Side != Placement.Opposite(exit.Side)
                                || (block.IntendedEntry is { } intended && entry.Index != intended))
                                continue;
                            var target = exit.Target;
                            var piece = new SpecPiece
                            {
                                Block = variant is null ? block.Id : null,
                                Prefab = variant is null || layout is not null ? null : part.Prefab!.Id,
                                Area = layout?.Area.Id,
                                Width = layout?.Width,
                                Shift = layout is null || layout.Shift == 0 ? null : layout.Shift,
                                Path = layout?.Path,
                                Params = variant is null || variant.When.Count == 0 ? null : new SortedDictionary<string, ParamValue>(variant.When.ToDictionary(), StringComparer.Ordinal),
                                X = target.X - entry.Cell.X,
                                Y = target.Y - entry.Cell.Y,
                                Z = target.Z - entry.Cell.Z,
                                Direction = direction,
                            };
                            var placed = Place(block, piece.X, piece.Y, piece.Z, piece.Direction);
                            var placedEntry = placed.Connectors[entry.Index];
                            // Only the joint the validator follows: pieces touching through several road ends
                            // (wide platform curves) would otherwise be simulated along another line (decision 129).
                            if (catalog.Fits(exit.Type, placedEntry.Type) && Placement.Reverse(placedEntry.Incline) == exit.Incline
                                && TrackPath.Joint(last.Placed, last.Entry, placed, catalog.IntoAir) is { Jump: false } joint
                                && joint.Exit.Index == exit.Index && joint.Entry.Index == placedEntry.Index)
                            {
                                options.Add(new Candidate(block, layout is null ? variant?.Placed(piece) : Areas.AreaLayouts.Place(layout, piece), piece, placed, placedEntry, Layout: layout));
                                weights.Add(part.Prefab is { WeighsOptions: true } weighed && variant is not null ? weighed.VariantWeight(variant) : 1);
                            }
                        }
                    }
                // A prefab that weighs its options (task 10.7h, decision 161) tries its variants in a weighted order.
                if (part.Prefab is { WeighsOptions: true })
                    WeightedShuffle(options, weights);
                else
                    random.Shuffle(options);
                foreach (var option in options)
                    yield return option;
            }
        }

        /// <summary>
        /// Which parts to try first (decision 107) for a type with a minimum share on a surface it
        /// may only go onto and off a few times (fullspeed: one stint on the platform must carry
        /// the share), while the run is shorter than <see cref="ShareLeadFraction"/> of the wanted
        /// time: before the track has reached the counted surface, the parts that lead onto it;
        /// while on it, those that stay on it (all road ends counted, e.g. an area). The rest follow
        /// in their random order, so the search can still use them. Null = no preference (no such
        /// type, the run long enough, or the track has left the surface).
        /// </summary>
        private Func<Part, bool>? Preference(List<WorldConnector> exits)
        {
            if (type?.MinShare is not { } share || type.MaxTransitions is not { } limit || !limit.ConnectorTypes.Intersect(share.ConnectorTypes).Any()
                || times[^1] >= seconds * ShareLeadFraction)
                return null;
            var counted = share.ConnectorTypes;
            if (!path.Skip(1).Any(c => share.Counts(c.Block)))
                return p => p.Area is { } a ? counted.Contains(a.ConnectorType) : p.Shapes.Any(s => share.Counts(s.Shape));
            if (exits.Any(e => counted.Contains(e.Type)))
                return p => p.Area is { } a ? counted.Contains(a.ConnectorType)
                    : p.Shapes.Count > 0 && p.Shapes.All(s => s.Shape.Connectors.All(c => counted.Contains(c.Type)));
            return null;
        }

        /// <summary>
        /// A few random layouts of <paramref name="area"/> for a car arriving at
        /// <paramref name="kmh"/>: a width by the area's weights; straight on (2–6 cells), or a
        /// quarter turn (sometimes two) with a little straight before and after, its size the
        /// smallest the car can take without braking, or a bit wider.
        /// </summary>
        /// <param name="lay">False: only draw them (the walk's random numbers stay the same), return none.</param>
        /// <param name="straightOnly">Lay out only those a jump can land on (<see cref="Straight"/>: no turn, no
        /// checkpoint); the others are still drawn. Laying out is costly and a jump would drop them anyway.</param>
        /// <param name="entryY">The level the area is entered at (the road end before it): a gap loop is driven down only where its drop fits above the ground.</param>
        private List<AreaLayout> AreaLayouts(CatalogArea area, double kmh, bool lay, bool straightOnly = false, int entryY = int.MaxValue)
        {
            var fit = TurnFit(kmh + AreaSpeedHeadroomKmh);
            var wanted = new List<(int Width, List<AreaStep> Steps, int Shift)>();
            for (var k = 0; k < AreaLayoutsPerPick; k++)
            {
                var width = PickWidth(area);
                var steps = new List<AreaStep>();
                var kind = random.Next(3);
                // A walled turn (task 10.5): a corner ridden on the wall, or a U-turn of two; no grip
                // limit there, so also when the car is too fast for a turn on the floor.
                var wall = kind != 0 ? PickWall(area, kmh, turnAway: fit is not null) : null;
                var straightArea = wall is null && (kind == 0 || fit is null);
                // A pipe loop (lane-swap, task 10.7a, or gap, task 10.7b) in a straight area: its lanes are 1 cell wide.
                var loop = straightArea ? PickLoop(area, kmh, entryY) : null;
                // A turnaround's area ends with its lane back, shorter than its lane in: nothing is added after it (task 10.10).
                var turnaround = wall is { Turnaround: > 0 };
                if (loop is { } pipeLoop)
                {
                    width = 1;
                    steps.Add(new AreaStep(AreaTurn.Straight, random.Next(MinLoopStraight, MaxLoopStraight + 1)));
                    steps.Add(new AreaStep(AreaTurn.Straight, Areas.AreaLayouts.LoopCells, Loop: pipeLoop.Kind, Climb: pipeLoop.Climb == 0 ? null : pipeLoop.Climb));
                    steps.Add(new AreaStep(AreaTurn.Straight, random.Next(MinLoopStraight, MaxLoopStraight + 1)));
                }
                else if (wall is { Turnaround: > 0 } around)
                {
                    width = 1;
                    TurnaroundSteps(steps, area, around.Turnaround, around.Catch, kind == 1 ? AreaTurn.Left : AreaTurn.Right);
                }
                else if (wall is not null)
                {
                    // Walled turns run along lanes 2 cells wide (decision 145); a radius-2 smooth 180°'s are 1 wide (task 10.5g).
                    width = wall.Value.UTurn && wall.Value.Radius == 2 ? 1 : Areas.AreaLayouts.WalledWidth;
                    WalledSteps(steps, wall.Value.Height, wall.Value.Radius, wall.Value.UTurn, width, kind == 1 ? AreaTurn.Left : AreaTurn.Right);
                    // A radius-2 smooth 180°'s exit lane touches its entry lane (task 10.5g): the area turns away from it
                    // after the room the car needs, else the next piece would run into the entry lane.
                    // The run-up is long enough that the exit and the turn stay beside it, off the piece before the area.
                    if (wall.Value.UTurn && wall.Value.Radius == 2)
                    {
                        var away = Math.Max(fit!.Value + TurnWidening[random.Next(TurnWidening.Length)], width + 1);
                        steps[0] = steps[0] with { Cells = Math.Max(steps[0].Cells, steps[^1].Cells + away + 1) };
                        steps.Add(new AreaStep(kind == 1 ? AreaTurn.Right : AreaTurn.Left, away));
                        AddStraight(steps, random.Next(3));
                    }
                }
                else if (straightArea)
                    steps.Add(new AreaStep(AreaTurn.Straight, random.Next(2, 7)));
                else
                {
                    AddStraight(steps, random.Next(3));
                    var size = fit!.Value + TurnWidening[random.Next(TurnWidening.Length)];
                    var turn = kind == 1 ? AreaTurn.Left : AreaTurn.Right;
                    // A banked turn (decision 110) is a hairpin: its outside banked where the two
                    // quarter turns meet, the line crossing the bank as it turns.
                    var bank = PickBank(area);
                    var rows = bank ? Math.Min(Areas.AreaLayouts.MaxSideRows, (width - 1) / 2 + random.Next(MinBankRows, MaxBankRows)) : (int?)null;
                    var (turbo, gate) = bank ? PickOnBank(area, turn) : (null, null);
                    var (across, along) = turbo is null ? (null, null) : BankTurboShape(rows!.Value);
                    steps.Add(new AreaStep(turn, Math.Max(size, width + 1), Floor: turbo, Checkpoint: gate, Bank: rows, Across: across, Along: along));
                    AddStraight(steps, random.Next(3));
                    if (bank || random.Next(4) == 0)
                    {
                        steps.Add(new AreaStep(bank ? turn : random.Next(2) == 0 ? AreaTurn.Left : AreaTurn.Right, Math.Max(size + random.Next(3), width + 1)));
                        AddStraight(steps, random.Next(3));
                    }
                }
                // A strip (a turbo, decision 97), as often as the type weighs the strip block against
                // the area: in a straight area anywhere, else after the turns (not right before one).
                if (loop is null && !turnaround && PickStrip(area) is { } strip)
                {
                    if (straightArea)
                    {
                        var cells = steps[0].Cells;
                        var stripStep = StripStep(strip, width, cells);
                        var before = random.Next(cells - stripStep.Cells + 1);
                        steps.Clear();
                        AddStraight(steps, before);
                        steps.Add(stripStep);
                        AddStraight(steps, cells - stripStep.Cells - before);
                    }
                    else
                    {
                        steps.Add(StripStep(strip, width, SingleStripRows.Length));
                        AddStraight(steps, random.Next(2));
                    }
                }
                // A slope (decision 101), as often as the type weighs the slope pieces against the
                // area. In a straight area anywhere, mostly laid sideways, the line changing lanes
                // over it (decision 110), sometimes driven straight up or down. In an area that
                // turns, mostly the first turn slopes (task 8.16: real maps go down while turning;
                // not a banked one), sometimes a straight slope after the turns.
                if (loop is null && !turnaround && PickSlope(area) is { } way)
                {
                    var straight = random.Next(4) == 0;
                    var turning = !straightArea;
                    var first = steps.FindIndex(s => s.Turn != AreaTurn.Straight);
                    if (turning && !straight && steps[first].Bank is null && steps[first].Wall is null && CrestFit(area, kmh + AreaSpeedHeadroomKmh) is { } crest)
                    {
                        var rows = random.Next(MinSlopedTurnRows, MaxSlopedTurnRows + 1);
                        steps[first] = steps[first] with { Cells = Math.Max(Math.Max(steps[first].Cells, width + rows), crest), Slope = way, Rows = rows };
                    }
                    else
                    {
                        var slope = straight || turning
                            ? new AreaStep(AreaTurn.Straight, random.Next(MinSlopeRows, MaxSlopeRows + 1), Slope: way)
                            : Sideways(width, fit, way);
                        if (!turning)
                            steps.Insert(random.Next(steps.Count + 1), slope);
                        else
                        {
                            steps.Add(slope);
                            AddStraight(steps, random.Next(2));
                        }
                    }
                }
                // A checkpoint on the line (decision 104), as often as the type weighs the checkpoint
                // blocks against the area: anywhere in a straight area, else after the turns.
                if (loop is null && !turnaround && Pick(area.Checkpoints, area) is { } checkpoint)
                {
                    var gate = new AreaStep(AreaTurn.Straight, 1, Checkpoint: checkpoint);
                    if (straightArea)
                        steps.Insert(random.Next(steps.Count + 1), gate);
                    else
                    {
                        steps.Add(gate);
                        AddStraight(steps, random.Next(2));
                    }
                }
                // A row of quarter pipes beside a straight (task 10.6, decision 155), as often as the type weighs the area's
                // pipe against the area: on the outside of a turn on the floor, before or after it (the user's maps: the car
                // brushes the pipes coming into or out of a bend), or on either side of a straight area.
                if (wall is null && loop is null && PickPipeRow(area, steps, straightArea) is { } row)
                    steps[row.Step] = steps[row.Step] with { Pipe = row.Side, Wall = row.Wall == 0 ? null : row.Wall };
                if (!lay || (straightOnly && !steps.All(s => s.Turn == AreaTurn.Straight && s.Checkpoint is null)))
                    continue;
                // The band centred, or all on one side of the line: along a map edge only one of them fits.
                var (min, max) = Areas.AreaLayouts.ShiftRange(width, steps);
                foreach (var shift in new[] { 0, min, max }.Distinct())
                    wanted.Add((width, steps, shift));
            }
            return LayAll(area, wanted);
        }

        /// <summary>
        /// Lays out each wanted (width, steps, shift), in order; null ones are left out. A banked turbo
        /// too long for the line's stay in its row gets shorter (decision 123). Laying out uses no
        /// random numbers, so those not in <c>laidOut</c> yet are laid out side by side on the
        /// machine's cores (task 11.3); the results then go into <c>laidOut</c> in order, the first of
        /// equal ones kept, as if laid out one after the other.
        /// </summary>
        private List<AreaLayout> LayAll(CatalogArea area, List<(int Width, List<AreaStep> Steps, int Shift)> wanted)
        {
            // Each one's tries, key and layout, the shorter banked turbos after the first.
            var tries = new List<(string Key, AreaLayout? Layout)>[wanted.Count];
            List<(string, AreaLayout?)> Tries((int Width, List<AreaStep> Steps, int Shift) w)
            {
                var made = new List<(string, AreaLayout?)>();
                for (var tried = w.Steps; ;)
                {
                    var key = LayoutKey(area, w.Width, tried, w.Shift);
                    // (only read here: laidOut is written below, after all are laid out)
                    if (!laidOut.TryGetValue(key, out var layout))
                        layout = Areas.AreaLayouts.Lay(area, w.Width, tried, w.Shift).Layout;
                    made.Add((key, layout));
                    if (layout is not null || tried.FindIndex(s => s.Along > 1) is not (>= 0 and var i))
                        return made;
                    tried = [.. tried];
                    tried[i] = tried[i] with { Along = tried[i].Along - 1 == 1 ? null : tried[i].Along - 1 };
                }
            }
            var fresh = Enumerable.Range(0, wanted.Count).Where(j => !laidOut.ContainsKey(LayoutKey(area, wanted[j].Width, wanted[j].Steps, wanted[j].Shift))).ToList();
            if (fresh.Count > 1)
                Parallel.ForEach(fresh, j => tries[j] = Tries(wanted[j]));
            var layouts = new List<AreaLayout>();
            for (var j = 0; j < wanted.Count; j++)
            {
                AreaLayout? layout = null;
                foreach (var (key, made) in tries[j] ?? Tries(wanted[j]))
                    if (!laidOut.TryGetValue(key, out layout))
                        laidOut[key] = layout = made;
                if (layout is not null)
                    layouts.Add(layout);
            }
            return layouts;
        }

        /// <summary>
        /// A straight step of <paramref name="strip"/> in a band <paramref name="width"/> cells wide:
        /// a single cell, two cells or the whole width, 1 to <paramref name="maxRows"/> rows, as
        /// weighed in <see cref="StripShapes"/> (decision 122).
        /// </summary>
        private AreaStep StripStep(string strip, int width, int maxRows)
        {
            var (single, two, full) = StripShapes[Math.Min(width, StripShapes.Length - 1)];
            var pick = random.Next(single + two + full);
            var (across, rowWeights) = pick < single ? (1, SingleStripRows) : pick < single + two ? (2, TwoStripRows) : (width, FullStripRows);
            var weights = rowWeights.Take(Math.Min(maxRows, rowWeights.Length)).ToArray();
            var row = random.Next(weights.Sum());
            var rows = 1;
            for (; row >= weights[rows - 1]; rows++)
                row -= weights[rows - 1];
            return new AreaStep(AreaTurn.Straight, rows, strip, Across: across < width ? across : null);
        }

        /// <summary>
        /// A strip block for one layout of <paramref name="area"/>, or null (most layouts): the
        /// strips' type weights against the area's own, e.g. a turbo 3 to an area 30 → one in 10.
        /// </summary>
        private string? PickStrip(CatalogArea area) => Pick(area.Strips, area);

        /// <summary>
        /// One of <paramref name="blocks"/> (an area's strips or checkpoints) for one layout of
        /// <paramref name="area"/>, or null: their type weights against the area's own.
        /// </summary>
        private string? Pick(IReadOnlyList<CatalogBlock> blocks, CatalogArea area)
        {
            var strips = blocks.Select(b => (b.Id, Weight: type?.Weight(b.Id) ?? 0)).Where(s => s.Weight > 0).ToList();
            var total = strips.Sum(s => s.Weight);
            if (total == 0)
                return null;
            var pick = random.Next(Math.Max(total, type!.Weight(area.Id)));
            foreach (var (id, weight) in strips)
            {
                if (pick < weight)
                    return id;
                pick -= weight;
            }
            return null;
        }

        /// <summary>
        /// Whether one layout of <paramref name="area"/> gets a slope and which way (null = none,
        /// most layouts): its slope pieces' type weights together against the area's own.
        /// </summary>
        private AreaSlopeWay? PickSlope(CatalogArea area)
        {
            if (area.Slope is not { } slope)
                return null;
            var weight = new[] { slope.Start, slope.Straight, slope.End }.Sum(b => type?.Weight(b.Id) ?? 0);
            if (weight == 0 || random.Next(Math.Max(weight, type!.Weight(area.Id))) >= weight)
                return null;
            return random.Next(2) == 0 ? AreaSlopeWay.Up : AreaSlopeWay.Down;
        }

        /// <summary>
        /// The wall of a walled turn (task 10.5, decision 142) for a car arriving at <paramref name="kmh"/>,
        /// or null (most turns): the type's weight of the area's quarter pipe against the area's own, and
        /// only for a car fast enough for it (each radius's minimum entry speed, task 10.5f: radius 2 from ~321 km/h, 3 from
        /// ~439); the radius by how often the user's maps build each of those; the wall's height by how often they build
        /// corners of that radius that high (of those the area's walls and corners can stack).
        /// No random number is drawn for a type without the pipe. <paramref name="turnAway"/>: the car can take a turn on the
        /// floor after it (a radius-2 smooth 180° needs one).
        /// </summary>
        private (int Height, int Radius, bool UTurn, int Turnaround, int Catch)? PickWall(CatalogArea area, double kmh, bool turnAway)
        {
            if (area.Stunt is not { } stunt)
                return null;
            var weight = type?.Weight(stunt.Pipe.Id) ?? 0;
            if (weight <= 0 || random.Next(Math.Max(weight, type!.Weight(area.Id))) >= weight)
                return null;
            bool Fast(int radius) => physics.Blocks.GetValueOrDefault(Areas.AreaLayouts.WallPhysicsBlock(stunt, radius))?.MinEntrySpeed is not { } entry
                || kmh >= entry * physics.Margins.MinSpeed.Value;
            // Half the walled turns are a smooth 180° (task 10.5d), a third of those a turnaround (task 10.10) where the car is
            // fast enough for it.
            var uturn = random.Next(2) == 1;
            if (uturn && stunt.Top is not null && random.Next(TurnaroundRarity) == 0)
            {
                if (physics.Blocks.GetValueOrDefault(stunt.Pipe.Id + TrackManiaMaker.Core.Physics.BlockPhysics.TurnaroundSuffix)?.MinEntrySpeed is { } least
                    && kmh < least * physics.Margins.MinSpeed.Value)
                    return null;
                var rowPick = random.Next(TurnaroundRows.Sum(r => r.Weight));
                return (0, 0, true, TurnaroundRows.First(r => (rowPick -= r.Weight) < 0).Pipes, random.Next(2) + 1);
            }
            // A radius-2 smooth 180° needs a turn on the floor after it (its exit lane touches its entry lane, task 10.5g).
            var radii = (uturn ? UTurnRadii : WallRadii).Where(r => stunt.CornersOf(r.Radius).Count > 0 && Fast(r.Radius) && (!uturn || r.Radius != 2 || turnAway)).ToList();
            if (radii.Count == 0)
                return null;
            var radiusPick = radii.Count == 1 ? 0 : random.Next(radii.Sum(r => r.Weight));
            var radius = radii.First(r => (radiusPick -= r.Weight) < 0).Radius;
            var walls = (radius == Areas.AreaLayouts.DefaultWallRadius ? WallHeights : WallHeights2)
                .Where(w => Enumerable.Range(1, w.Height).All(h => AreaStunt.Stack(stunt.Walls, h) is not null) && AreaStunt.Stack(stunt.CornersOf(radius), w.Height) is not null).ToList();
            if (walls.Count == 0)
                return null;
            var pick = random.Next(walls.Sum(w => w.Weight));
            return (walls.First(w => (pick -= w.Weight) < 0).Height, radius, uturn, 0, 0);
        }

        /// <summary>
        /// A pipe loop for a straight area a car enters at <paramref name="kmh"/>, or null (most). A lane-swap loop (task 10.7a,
        /// decision 156) as before: the type's weight of the area's loop end against the area's own, only for a car fast enough
        /// for it (its minimum entry speed), the side at random, its climb by <see cref="LoopClimbs"/> (those it is fast enough for). Else a gap loop (task
        /// 10.7b, decision 157): the type's weight of the area's gap loop exit pipe against <see cref="GapLoopRarity"/> times
        /// the area's own, driven down (task 10.7c, decision 158) by <see cref="GapDownWeight"/> against <see cref="GapUpWeight"/>,
        /// likewise only fast enough, its climb by <see cref="GapClimbs"/> or <see cref="GapDrops"/> (those the area's walls stack to).
        /// No random number is drawn for a kind of loop the type doesn't weigh.
        /// </summary>
        private (AreaLoop Kind, int Climb)? PickLoop(CatalogArea area, double kmh, int entryY)
        {
            if (area.Stunt is not { Top: { } top } stunt)
                return null;
            bool Fast(string id) => physics.Blocks.GetValueOrDefault(id)?.MinEntrySpeed is not { } entry || kmh >= entry * physics.Margins.MinSpeed.Value;
            var laneWeight = type?.Weight(top.Id) ?? 0;
            if (laneWeight > 0 && random.Next(Math.Max(laneWeight, type!.Weight(area.Id))) < laneWeight)
            {
                if (!Fast(top.Id))
                    return null;
                var side = random.Next(2) == 0 ? AreaLoop.Left : AreaLoop.Right;
                // A high climb needs more speed (task 10.7e, decision 160): only those the car is fast enough for.
                // The search keeps high climbs readily (they take time), so they weigh a third (decision 161).
                var climbs = LoopClimbs.Where(c => (c.Climb == 0 || AreaStunt.Stack(stunt.Walls, Math.Abs(c.Climb)) is not null)
                    && Fast(Areas.AreaLayouts.LoopPhysicsBlock(top.Id, c.Climb)))
                    .Select(c => (c.Climb, Weight: c.Climb >= Areas.AreaLayouts.HighLoopClimb ? c.Weight : c.Weight * HighClimbRarity)).ToList();
                var pick = random.Next(climbs.Sum(c => c.Weight));
                return (side, climbs.First(c => (pick -= c.Weight) < 0).Climb);
            }
            var gapWeight = stunt.Gap is { } gapParts ? type?.Weight(gapParts.Pipe.Id) ?? 0 : 0;
            if (gapWeight <= 0)
                return null;
            // Driven down (task 10.7c) only where the drop fits (its lower floor at least a level above the ground) and the car
            // is fast enough for it; there gap loops aren't made rarer (few areas lie that high).
            var drops = stunt.Gap!.Ramp is null ? [] : GapDrops.Where(c => entryY + c.Climb > catalog.Grid.GroundY
                && Areas.AreaLayouts.GapDownWallBelow(stunt, -c.Climb) is var below && below >= 0
                && (below == 0 || AreaStunt.Stack(stunt.Walls, below) is not null)).ToList();
            var downFits = drops.Count > 0 && Fast(Areas.AreaLayouts.GapPhysicsBlock(stunt, down: true));
            if (random.Next((downFits ? GapDownRarity : GapLoopRarity) * Math.Max(gapWeight, type!.Weight(area.Id))) >= gapWeight)
                return null;
            var down = downFits && random.Next(GapDownWeight + GapUpWeight) < GapDownWeight;
            if (!Fast(Areas.AreaLayouts.GapPhysicsBlock(stunt, down)))
                return null;
            var gapClimbs = down
                ? drops
                : GapClimbs.Where(c => Areas.AreaLayouts.GapWallBelow(stunt, c.Climb) is var below && below > 0
                    && AreaStunt.Stack(stunt.Walls, below) is not null).ToList();
            if (gapClimbs.Count == 0)
                return null;
            var gapPick = random.Next(gapClimbs.Sum(c => c.Weight));
            return (AreaLoop.Gap, gapClimbs.First(c => (gapPick -= c.Weight) < 0).Climb);
        }

        /// <summary>
        /// Where one layout of <paramref name="area"/> gets a row of quarter pipes (task 10.6, decision 155), or null (most
        /// layouts): the type's weight of the area's pipe against the area's own; then one of the plain straight steps (flat,
        /// no sideways slope) next to a turn on the floor (not banked, sloped or walled), the row on the turn's outside, or in
        /// a straight area any plain straight step and either side; its wall by <see cref="PipeRowWalls"/>. No random number is
        /// drawn for a type without the pipe.
        /// </summary>
        private (int Step, AreaSide Side, int Wall)? PickPipeRow(CatalogArea area, List<AreaStep> steps, bool straightArea)
        {
            if (area.Stunt is not { } stunt)
                return null;
            var weight = type?.Weight(stunt.Pipe.Id) ?? 0;
            if (weight <= 0 || random.Next(PipeRowRarity * Math.Max(weight, type!.Weight(area.Id))) >= weight)
                return null;
            static bool Plain(AreaStep s) => s is { Turn: AreaTurn.Straight, Slope: null, Side: null, Pipe: null };
            var spots = new List<(int Step, AreaSide? Side)>();
            for (var i = 0; i < steps.Count; i++)
            {
                if (!Plain(steps[i]))
                    continue;
                if (straightArea)
                    spots.Add((i, null));
                foreach (var j in new[] { i - 1, i + 1 })
                    if (j >= 0 && j < steps.Count && steps[j] is { Turn: not AreaTurn.Straight, Bank: null, Slope: null, Wall: null } turn)
                        spots.Add((i, turn.Turn == AreaTurn.Left ? AreaSide.Right : AreaSide.Left));
            }
            if (spots.Count == 0)
                return null;
            var (step, side) = spots[random.Next(spots.Count)];
            var walls = PipeRowWalls.Where(w => w.Height == 0 || AreaStunt.Stack(stunt.Walls, w.Height) is not null).ToList();
            var pick = random.Next(walls.Sum(w => w.Weight));
            return (step, side ?? (random.Next(2) == 0 ? AreaSide.Left : AreaSide.Right), walls.First(w => (pick -= w.Weight) < 0).Height);
        }

        /// <summary>
        /// A turnaround (task 10.10, decisions 169–172) coming back on the <paramref name="turn"/> side, with a row of
        /// <paramref name="row"/> pipes, a catch <paramref name="catchWidth"/> wide and its checkpoint, on a 1-wide band. The lane in
        /// is long enough for the row (a 2-wide catch's stands beside it) and for the car's move onto the row; the lane back for
        /// the row (a 1-wide catch's) or the checkpoint and one more cell. The area ends there, its lane back shorter than its lane
        /// in, so the next piece starts beside the lane in and the track leads away from there (as the user's maps: a drop, a jump,
        /// another wall; a turn away on the floor inside the area at full speed made it too big to fit, decision 172).
        /// </summary>
        private void TurnaroundSteps(List<AreaStep> steps, CatalogArea area, int row, int catchWidth, AreaTurn turn)
        {
            var back = catchWidth == 2 ? Areas.AreaLayouts.TurnaroundGate + 1 + random.Next(4) : row + 1 + random.Next(3);
            var lead = (int)Math.Ceiling(catchWidth == 2 ? Areas.AreaLayouts.TurnaroundLeave : Areas.AreaLayouts.TurnaroundLeaveFar);
            steps.Add(new AreaStep(AreaTurn.Straight, Math.Max(Math.Max(row, lead), back + 2) + random.Next(3)));
            steps.Add(new AreaStep(turn, Areas.AreaLayouts.TurnaroundSize, Checkpoint: area.Checkpoints.FirstOrDefault(b => type?.Weight(b.Id) > 0)?.Id ?? area.Checkpoints.FirstOrDefault()?.Id,
                Turnaround: row, Catch: catchWidth == 2 ? null : catchWidth));
            steps.Add(new AreaStep(AreaTurn.Straight, back));
        }

        /// <summary>
        /// A walled corner turning <paramref name="turn"/> with its quarter pipes along the straights before
        /// and after it, or (half the time) a smooth 180° wallride turning that way: two corner walls side by
        /// side, no wall between them (task 10.5d; the user: "this is better" than two corners joined by a wall,
        /// which the generator no longer lays). The corner is as tight as the band allows; a smooth 180° is its corner walls' size.
        /// </summary>
        private void WalledSteps(List<AreaStep> steps, int wall, int radius, bool uturn, int width, AreaTurn turn)
        {
            // A free row steps down one level per pipe to a bare one (task 10.5d): its run reaches that far
            // past its full-height part (a corner's row also holds the 1–2 pipes beside the turn itself).
            int Run() => wall + random.Next(MinFullWall, MaxFullWall + 1) - (uturn ? 0 : 1);
            var (runIn, runOut) = (Run(), Run());
            steps.Add(new AreaStep(AreaTurn.Straight, runIn));
            steps.Add(uturn
                ? new AreaStep(turn, radius, Wall: wall, RunIn: runIn, RunOut: runOut, UTurn: true, Radius: radius == Areas.AreaLayouts.DefaultWallRadius ? null : radius)
                : new AreaStep(turn, width + 1, Wall: wall, RunIn: runIn, RunOut: runOut,
                    Radius: radius == Areas.AreaLayouts.DefaultWallRadius ? null : radius));
            // The car drifts back into its lane after the wall (task 10.5d step 4): the straight after it gives it room.
            steps.Add(new AreaStep(AreaTurn.Straight, Math.Max(runOut, Areas.AreaLayouts.WalledRoom)));
        }

        /// <summary>
        /// Whether one turn of a layout of <paramref name="area"/> is banked (most aren't): the
        /// type's weight of the bank's top wall against the area's own (decision 110).
        /// </summary>
        private bool PickBank(CatalogArea area)
        {
            if (area.Slope?.Border.Top is not { } top)
                return false;
            var weight = type?.Weight(top.Id) ?? 0;
            return weight > 0 && random.Next(Math.Max(weight, type!.Weight(area.Id))) < weight;
        }

        /// <summary>
        /// A banked turbo or checkpoint for a banked <paramref name="turn"/> (decision 111), or
        /// neither (most banks): the weights of those that tilt the right way for it against the
        /// bank's top wall.
        /// </summary>
        private (string? Turbo, string? Gate) PickOnBank(CatalogArea area, AreaTurn turn)
        {
            if (area.Slope?.Bank is not { } bank || area.Slope.Border.Top is not { } top)
                return (null, null);
            // In the turn end's frame: heading North, the bank on the outside (the right of a left turn).
            var uphill = turn == AreaTurn.Left ? Direction.East : Direction.West;
            var fitting = bank.Turbos.Select(b => (Block: b, Gate: false)).Concat(bank.Checkpoints.Select(b => (Block: b, Gate: true)))
                .Where(b => Areas.AreaLayouts.BankDirection(bank, b.Block, uphill, Direction.North) is not null)
                .Select(b => (b.Block.Id, b.Gate, Weight: type?.Weight(b.Block.Id) ?? 0)).Where(b => b.Weight > 0).ToList();
            var total = fitting.Sum(b => b.Weight);
            if (total == 0)
                return (null, null);
            var pick = random.Next(Math.Max(total, type!.Weight(top.Id)));
            foreach (var (id, isGate, weight) in fitting)
            {
                if (pick < weight)
                    return isGate ? (null, id) : (id, null);
                pick -= weight;
            }
            return (null, null);
        }

        /// <summary>
        /// A banked turbo's cells (decision 123) on a bank of <paramref name="rows"/> rows (a slope
        /// start and rows − 1 slope straights): rows across (all or one) and cells along, as weighed
        /// in <see cref="BankTurboShapes"/>; null = 1.
        /// </summary>
        private (int? Across, int? Along) BankTurboShape(int rows)
        {
            var straights = rows - 1;
            var (one, all) = BankTurboShapes[Math.Min(straights, BankTurboShapes.Length - 1)];
            var allRows = random.Next(one + all) >= one;
            var weights = allRows ? AllRowsBankAlong : OneRowBankAlong;
            var pick = random.Next(weights.Sum());
            var along = 1;
            for (; pick >= weights[along - 1]; along++)
                pick -= weights[along - 1];
            return (allRows && straights > 1 ? straights : null, along > 1 ? along : null);
        }

        /// <summary>A slope laid sideways (decision 110): 2–4 levels, to either side, a lane change the car can take.</summary>
        private AreaStep Sideways(int width, int? fit, AreaSlopeWay way)
        {
            var rows = random.Next(MinSidewaysRows, MaxSidewaysRows + 1);
            var side = random.Next(2) == 0 ? AreaSide.Left : AreaSide.Right;
            var cells = LaneChangeCells(width + 2 + rows, fit) + random.Next(SidewaysWidening + 1);
            return new AreaStep(AreaTurn.Straight, cells, Slope: way, Side: side, Rows: rows);
        }

        /// <summary>
        /// Cells a half-cosine lane change of <paramref name="reach"/> cells needs so that its
        /// tightest bend (radius 2 L² / (π² reach)) is no tighter than the quarter turn the car
        /// takes without braking (<paramref name="fit"/>; null = faster than the widest).
        /// </summary>
        private static int LaneChangeCells(double reach, int? fit)
        {
            var radius = (fit ?? MaxTurnCells) - 0.5;
            return Math.Max(2, (int)Math.Ceiling(Math.PI * Math.Sqrt(reach * radius / 2)));
        }

        /// <summary>Everything <see cref="Areas.AreaLayouts.Lay"/> depends on (the steps are records: their text holds every field).</summary>
        private static string LayoutKey(CatalogArea area, int width, List<AreaStep> steps, int shift) =>
            $"{area.Id}|{width}|{shift}|{string.Join("|", steps)}";

        private static void AddStraight(List<AreaStep> steps, int cells)
        {
            if (cells > 0)
                steps.Add(new AreaStep(AreaTurn.Straight, cells));
        }

        /// <summary>The smallest quarter turn (cells) the car can take at <paramref name="kmh"/> without braking; null = none up to <see cref="MaxTurnCells"/>.</summary>
        private int? TurnFit(double kmh)
        {
            var margin = physics.Margins.CurveSpeed.Value;
            for (var n = 2; n <= MaxTurnCells; n++)
                if (margin * SpeedSimulation.CurveSpeed(physics.CornerGrip, (n - 0.5) * physics.CellWidth.Value) * PhysicsTable.KmhPerMs >= kmh)
                    return n;
            return null;
        }

        /// <summary>
        /// The smallest sloped turn (task 8.16, decisions 113 and 121) the car crosses at
        /// <paramref name="kmh"/> without taking off, judged as the physics judges it: the car
        /// starts the turn <see cref="Areas.AreaLayouts.SlopedTurnEdgeGap"/> beside the slope end row's
        /// top edge and crosses the row at the angle the turn has reached there; the road bends
        /// down by the row's curvature (<see cref="DrivingLine.RowProfile"/>) times the square of
        /// that angle's sine, and the car flies where speed² × that exceeds gravity. Null = none up
        /// to <see cref="MaxTurnCells"/>.
        /// </summary>
        private int? CrestFit(CatalogArea area, double kmh)
        {
            var v = kmh / PhysicsTable.KmhPerMs;
            var width = physics.CellWidth.Value;
            var grade = physics.SurfaceGrade(area.ConnectorType);
            // The slope end row going down: flat at its top edge, falling by its levels to the slope's grade.
            var end = area.Slope!.End;
            var levels = end.Connectors.Single(c => c.Side == Direction.North).Cell.Y - end.Connectors.Single(c => c.Side == Direction.South).Cell.Y;
            var drop = levels * physics.CellHeight;
            for (var n = 2; n <= MaxTurnCells; n++)
            {
                var radius = n - 0.5;
                var fits = true;
                for (var k = 0; k <= CrestSamples && fits; k++)
                {
                    var e = k / (double)CrestSamples;
                    var cos = Math.Max(0, 1 - (Areas.AreaLayouts.SlopedTurnEdgeGap + e) / radius);
                    var rate2 = 1 - cos * cos;
                    var (_, dh, ddh) = DrivingLine.RowProfile(0, -drop, 0, -grade, width, e);
                    var along = dh * Math.Sqrt(rate2);
                    fits = v * v * -ddh * rate2 <= physics.Gravity.Value / Math.Sqrt(1 + along * along);
                }
                if (fits)
                    return n;
            }
            return null;
        }

        /// <summary>A width drawn by the area's weights.</summary>
        private int PickWidth(CatalogArea area)
        {
            var pick = random.Next(area.WidthWeights.Values.Sum());
            foreach (var (width, weight) in area.WidthWeights)
            {
                if (pick < weight)
                    return width;
                pick -= weight;
            }
            throw new InvalidOperationException("Unreachable: the weights add up.");
        }

        /// <summary>
        /// The track type's limit on going onto or off a surface (decision 93). When the last one
        /// leads into the finish (task 8.14), it waits until the run is nearly long enough.
        /// </summary>
        private bool TransitionsLeft(Candidate c)
        {
            if (type?.MaxTransitions is not { } limit || !limit.IsTransition(c.Block))
                return true;
            var used = path.Count(p => limit.IsTransition(p.Block));
            return used < limit.Count && (!limit.LastIntoFinish || used + 1 < limit.Count || times[^1] >= seconds - FinishLeadSeconds);
        }

        /// <summary>The last transition the track's type allows is still to come, and it leads into the finish (task 8.14).</summary>
        private bool LastTransitionAhead() =>
            type?.MaxTransitions is { LastIntoFinish: true } limit && path.Count(p => limit.IsTransition(p.Block)) == limit.Count - 1;

        /// <summary>The track just made the last transition its type allows, and that one leads into the finish (task 8.14).</summary>
        private bool LastTransitionDone() =>
            type?.MaxTransitions is { LastIntoFinish: true } limit && limit.IsTransition(path[^1].Block)
            && path.Count(p => limit.IsTransition(p.Block)) == limit.Count;

        /// <summary>
        /// The track type's minimum share of a surface (dirt tracks, decision 93), by driven
        /// distance.
        /// </summary>
        private bool ShareFitsType(SpeedProfile profile)
        {
            if (type?.MinShare is not { } share)
                return true;
            // While the track grows the share is checked only once it is a quarter of the wanted
            // time long (a platform track must climb before it gets onto the platform) and without
            // the start (there is no dirt start); the finished track must have it over its whole length.
            var finished = path[^1].Block.Role == BlockRole.Finish;
            if (!finished && profile.Seconds < seconds / 4.0)
                return true;
            var pieces = profile.Pieces.Where(p => finished || path[p.PieceIndex].Block.Role != BlockRole.Start).ToList();
            var total = pieces.Sum(p => p.Metres);
            var on = pieces.Where(p => share.Counts(path[p.PieceIndex].Block)).Sum(p => p.Metres);
            return total <= 0 || on * 100 >= share.Percent * total;
        }

        /// <summary>
        /// The track type's speed range: never faster than its <c>maxSpeed</c>; once the run has
        /// reached its <c>minSpeed</c>, never slower again (the finish piece is let off).
        /// </summary>
        private bool SpeedFitsType(SpeedProfile profile)
        {
            if (type?.MaxSpeedKmh is { } max && profile.Pieces.Any(p => p.MaxKmh > max))
                return false;
            if (type?.MinSpeedKmh is not { } min)
                return true;
            var reached = false;
            foreach (var p in profile.Pieces)
            {
                if (reached && p.MinKmh < min && path[p.PieceIndex].Block.Role != BlockRole.Finish)
                    return false;
                reached |= p.MaxKmh >= min;
            }
            return true;
        }

        /// <summary>
        /// Random order where a part comes early in proportion to its weight: each place is drawn
        /// among the parts still left, weighted (integers only, so the same everywhere).
        /// </summary>
        private void WeightedShuffle(List<Part> parts) => WeightedShuffle(parts, [.. parts.Select(p => p.Weight)]);

        /// <summary>Shuffles <paramref name="items"/> so that heavier ones (<paramref name="weights"/>, alongside) tend to come first.</summary>
        private void WeightedShuffle<T>(List<T> items, List<int> weights)
        {
            var total = weights.Sum();
            for (var i = 0; i < items.Count - 1; i++)
            {
                var pick = random.Next(total);
                var j = i;
                while (pick >= weights[j])
                    pick -= weights[j++];
                total -= weights[j];
                (items[i], items[j]) = (items[j], items[i]);
                (weights[i], weights[j]) = (weights[j], weights[i]);
            }
        }

        /// <summary>The same rules the validator checks per piece: inside the map, ground/air (each block of a prefab), no overlap.</summary>
        private bool Fits(Candidate c)
        {
            var grid = catalog.Grid;
            foreach (var cell in c.Placed.Cells)
            {
                if (cell.X < 0 || cell.X >= grid.SizeX || cell.Z < 0 || cell.Z >= grid.SizeZ
                    || cell.Y < grid.GroundY || cell.Y >= grid.SizeY || solid.ContainsKey(cell))
                    return false;
            }
            return (c.Variant is null
                ? FitsPlacement(c.Block, c.Piece.Y)
                : c.Variant.Blocks.All(b => FitsPlacement(b.Block, c.Piece.Y + b.Y))) && !OpenEdge(Edges(c));
        }

        /// <summary>The candidate's area floor and slope border walls, placed.</summary>
        private (List<ExpandedBlock> Floor, List<ExpandedBlock> Walls) Edges(Candidate c) =>
            AreaBorders.FloorAndSlopeWalls(c.Variant is null
                ? [new ExpandedBlock(path.Count, null, c.Block, c.Piece.X, c.Piece.Y, c.Piece.Z, c.Piece.Direction)]
                : PrefabExpansion.Expand(path.Count, c.Piece, c.Variant), catalog.Areas);

        /// <summary>The validator's <c>geometry.open-edge</c> rule: new floor beside an earlier slope wall, or a new slope wall beside any floor.</summary>
        private bool OpenEdge((List<ExpandedBlock> Floor, List<ExpandedBlock> Walls) e)
        {
            if (e.Floor.Count == 0 && e.Walls.Count == 0)
                return false;
            var own = e.Floor.ToLookup(f => (f.X, f.Z), f => f.Y);
            return walls.Any(w => Directions.Any(d => own[AreaBorders.Beside((w.X, w.Z), d)].Any(y => AreaBorders.Covers(w, y))))
                || e.Walls.Any(w => Directions.Any(d => AreaBorders.Beside((w.X, w.Z), d) is var n
                    && (own[n].Any(y => AreaBorders.Covers(w, y)) || floorAt.TryGetValue(n, out var ys) && ys.Any(y => AreaBorders.Covers(w, y)))));
        }

        private static readonly Direction[] Directions = Enum.GetValues<Direction>();

        private bool FitsPlacement(CatalogBlock block, int y)
        {
            var onGround = y == catalog.Grid.GroundY;
            return block.Placement switch
            {
                BlockPlacement.Ground => onGround,
                BlockPlacement.Air => !onGround,
                _ => true,
            };
        }

        private bool Push(Candidate c)
        {
            path.Add(c);
            times.Add(0);
            exitKmh.Add(0);
            flying.Add(false);
            metres.Add(0);
            foreach (var cell in c.Placed.Cells)
                solid.TryAdd(cell, path.Count - 1);
            var e = Edges(c);
            edges.Add(e);
            foreach (var f in e.Floor)
            {
                if (!floorAt.TryGetValue((f.X, f.Z), out var ys))
                    floorAt[(f.X, f.Z)] = ys = [];
                ys.Add(f.Y);
            }
            walls.AddRange(e.Walls);
            return true;
        }

        private bool Pop()
        {
            foreach (var cell in path[^1].Placed.Cells)
                if (solid.TryGetValue(cell, out var owner) && owner == path.Count - 1)
                    solid.Remove(cell);
            var e = edges[^1];
            edges.RemoveAt(edges.Count - 1);
            foreach (var f in e.Floor)
                floorAt[(f.X, f.Z)].Remove(f.Y);
            walls.RemoveRange(walls.Count - e.Walls.Count, e.Walls.Count);
            path.RemoveAt(path.Count - 1);
            times.RemoveAt(times.Count - 1);
            exitKmh.RemoveAt(exitKmh.Count - 1);
            flying.RemoveAt(flying.Count - 1);
            metres.RemoveAt(metres.Count - 1);
            return false;
        }
    }
}
