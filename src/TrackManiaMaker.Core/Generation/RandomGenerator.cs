using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Terrain;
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
public static partial class RandomGenerator
{
    public const string Name = "random";

    /// <summary>Raise whenever a change makes the same seed give a different track.</summary>
    public const string Version = "0.97.0";

    public const int MinSeconds = 1;

    /// <summary>A track never gets more pieces than this (the map can't hold many more).</summary>
    public const int MaxPieces = 400;

    /// <summary>
    /// The search runs in this many lines side by side, each trying one start spot after another, and the line that finds a track with the
    /// least work wins (decision 239): how much work a spot needs varies a lot, so many at once find one far sooner than one after another.
    /// The same number on every machine: the track depends on it.
    /// </summary>
    private const int Lines = 8;

    /// <summary>
    /// The work of the lines is compared in slices of this much (about 400 simulations): of those that find a track in the same slice the first
    /// wins, not the fastest, or most tracks would be the simplest to find.
    /// </summary>
    private const int WorkSlice = 32_000;

    /// <summary>How many start spots a line tries before giving up.</summary>
    private const int SpotsPerLine = 25;

    /// <summary>
    /// The first spots of a line that are quick ones, for a track shorter than <see cref="LongFromSeconds"/>: left once <see cref="QuickSimulations"/> are
    /// spent, not cut back to go on. Going on favours what is easy to add (platform after platform), so where quick spots do find tracks
    /// they come first: the tracks are as varied as they were (decision 239). For a long track they find next to nothing.
    /// </summary>
    private const int QuickSpots = 3, QuickSimulations = 400;

    /// <summary>The work a simulation counts as, in tries to place a piece (about what it takes).</summary>
    private const int SimulationWork = 64;

    /// <summary>
    /// A start spot's search (decision 204): how often it may cut the track back, the simulations it may run between two cuts, and how
    /// many cuts in a row that bring no longer track make the next ones take one more piece off (the first ones take one).
    /// </summary>
    private const int Cuts = 300, SimulationsPerCut = 40, CutsPerPiece = 4;

    /// <summary>
    /// From this wanted time (s) on the search is careful from its first spot on: it plans when to leave the platform and has the driver brake for turns
    /// (decision 205), without which hardly any long fullspeed track is found. For a shorter one only once the quick spots and one that goes on have
    /// found nothing: such tracks have more platform, fewer stunts and no jumps (decision 239).
    /// </summary>
    private const int LongFromSeconds = 45;

    /// <summary>
    /// On areas a careful search (decision 205) draws layouts this many times before it takes another part: each
    /// with flat turns for this much less (km/h) than the car's entry speed (decision 228), so tight ones the driver brakes hard
    /// for are only a way out where nothing wider fits. None is sized below <see cref="BrakedTurnKmh"/> (the headroom comes on top).
    /// </summary>
    private static readonly double[] TurnBraking = [0, 0, 100, double.PositiveInfinity];

    /// <summary>The speed (km/h) the tightest flat turns a driver brakes for are sized for, plus the headroom (decision 205).</summary>
    private const int BrakedTurnKmh = 250;

    /// <summary>
    /// When a careful search may leave the surface its type has to come back to: at a share of the wanted time drawn from the
    /// first to the second (percent), or never when it is above the last (no time left to leave and come back).
    /// </summary>
    private const int EarliestLeave = 15, LatestLeaveDrawn = 115, LatestLeave = 65;

    /// <summary>Start spot n draws from the seed's stream n: the seed plus n times this (above every seed and the ring and arrow streams).</summary>
    private const long SpotStream = 1L << 48;

    /// <summary>Offset of the subtype's random stream from the seed (issue #108): drawn once for all start spots, so a chosen subtype gives the same track.</summary>
    private const long SubtypeStream = 0x5355_4200_0000L;

    /// <summary>Stack of a thread searching a start spot: the search goes one call deeper per piece.</summary>
    private const int SearchStackBytes = 64 << 20;

    /// <summary>How many block placements one start spot may try before the next spot is tried.</summary>
    private const int PlacementBudget = 20_000;

    /// <summary>The draw that decides whether a plain road end is jumped off (the type's gaps per cell driven) is made in millionths.</summary>
    private const int GapChances = 1_000_000;

    /// <summary>Share of the wanted time during which a type's minimum share steers the search order (decision 107).</summary>
    private const double ShareLeadFraction = 0.5;

    /// <summary>
    /// The share of the wanted time from which a growing track must keep its type's minimum share: later for a start spot that
    /// drives some road first (<see cref="TrackType.StartRoad"/>, decision 206), which would lose it before the surface makes up for it.
    /// </summary>
    private const double ShareCheckedFrom = 0.25, ShareCheckedFromAfterRoad = 0.4;

    /// <summary>
    /// How short of the wanted time (s) the run may be when it makes a last transition that leads
    /// into the finish (task 8.14): that block and the finish add well under a second.
    /// </summary>
    private const double FinishLeadSeconds = 1.0;

    /// <summary>
    /// The most metres of road in a row on terrain (a dirt patch), without a piece that is made of it. Nadeo's tracks run plain road
    /// through their dirt for ~125 m at a time, 71 of 73 times for at most 330 m (decision 236).
    /// </summary>
    public const double MaxRoadOnTerrainMetres = 330;

    /// <summary>
    /// What the check before a simulation (<see cref="Walk.Hopeless"/>) allows for: the longest a new piece may add to the run
    /// (s), how much shorter the run may come out (s), and how far (m) the distances of the pieces before it may shift.
    /// </summary>
    private const double LongestPieceSeconds = 6, ShareSlackSeconds = 0.2, ShareSlackMetres = 10;

    /// <summary>The same for the speed a stunt needs: how much faster (km/h) the car may come out at the end of the road so far with the stunt there.</summary>
    private const double EntrySlackKmh = 15;

    /// <summary>Prefabs (all of them stunts) laid right after one another at most (decision 237): of 806 groups of loops in the user's replays 777 are single, 24 are two, 5 three.</summary>
    private const int MaxStuntsInARow = 2;

    /// <summary>Random layouts drawn each time an area is tried.</summary>
    private const int AreaLayoutsPerPick = 6;

    /// <summary>The largest quarter turn (cells) an area gets; a car faster than it fits isn't given a turn.</summary>
    private const int MaxTurnCells = 24;

    /// <summary>Cells an area may be wider or narrower than the area before it (decision 213).</summary>
    private const int WidthStep = 1;

    /// <summary>Cells an area's turn is made wider than the tightest the car can take without braking, drawn at random.</summary>
    private static readonly int[] TurnWidening = [0, 1, 2, 3];

    /// <summary>Rows of a slope across an area (decision 101): start and end, and up to 2 slope straights between (2 to 6 levels).</summary>
    private const int MinSlopeRows = 2, MaxSlopeRows = 4;

    /// <summary>
    /// How a banked hairpin is sized (decision 214): the weights of the slope straight the line runs along at its end when
    /// nothing lies on the bank (the 1st or 2nd above the slope start; a turbo or checkpoint is always on the 1st), the
    /// speed (km/h) beyond the car's at the area's entry that it is sized for, and the cells it is made wider than that, drawn at random.
    /// </summary>
    private static readonly int[] BankLineRows = [3, 1], BankWidening = [0, 1];
    private const double BankSpeedHeadroomKmh = 100;

    /// <summary>
    /// What a banked turn is (issue #83, decision 231), weighed by the passes over real banks: a hairpin, a curve with the
    /// bank along its way out (the car comes back down off it) or one with the bank along its way in.
    /// </summary>
    private static readonly int[] BankShapes = [5, 10, 2];

    /// <summary>
    /// Sideways slopes (decision 110): their rows (2–4 levels), and how many more cells than the
    /// tightest lane change one may get.
    /// </summary>
    private const int MinSidewaysRows = 2, MaxSidewaysRows = 3, SidewaysWidening = 5;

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

    /// <summary>Speed (km/h) an area's turn is sized for beyond the car's speed at its entry: the car keeps accelerating.</summary>
    private const double AreaSpeedHeadroomKmh = 60;

    /// <summary>Points across a sloped turn's slope end row at which <see cref="CrestFit"/> checks for a takeoff.</summary>
    private const int CrestSamples = 16;

    /// <param name="seconds">Wanted driving time: pieces are added until the simulated run
    /// (a careful driver, decision 76) takes at least this long, then the finish (decision 22).</param>
    /// <param name="prefabs">The environment's prefabs; null = none (blocks only).</param>
    /// <param name="type">Track type; null = blocks and prefabs weighted by their own <c>weight</c> (real-map usage), no speed cap.
    /// Of a type with subtypes the seed picks one; the same subtype given instead makes the same track.</param>
    /// <param name="cancel">Stops the search (<see cref="OperationCanceledException"/>); it never changes which track is found.</param>
    public static TrackSpec Generate(BlockCatalog catalog, PhysicsTable physics, int seed, int seconds, PrefabLibrary? prefabs = null, TrackType? type = null,
        CancellationToken cancel = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seed);
        if (seconds < MinSeconds)
            throw new GenerationException($"The driving time must be at least {MinSeconds} s.");
        var asked = type;
        type = type?.PickSubtype(new SeededRandom(seed + SubtypeStream));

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
        var middle = catalog.Blocks.Where(b => b.Role is BlockRole.Normal or BlockRole.Checkpoint && b.Connectors.Count >= 2 && !strips.Contains(b.Id) && !Crossings.IsHalfBridge(catalog, b))
            .Select(b => new Part(b.Id, [(b, null)], type?.Weight(b.Id) ?? b.Weight))
            .Concat((prefabs?.Prefabs ?? []).Select(p => new Part(p.Id, [.. p.Variants.Select(v => (v.Shape, (PrefabVariant?)v))], type?.Weight(p.Id) ?? p.Weight, p)))
            // Areas only where a track type asks for them: untyped tracks stay as they were.
            .Concat(catalog.Areas.Select(a => new Part(a.Id, [], type?.Weight(a.Id) ?? 0, Area: a)))
            .Where(p => p.Weight > 0)
            .Select((p, i) => p with { Index = i })
            .ToList();
        var finishParts = finishes.Select((b, i) => new Part(b.Id, [(b, null)], 1) { Index = middle.Count + i }).ToList();
        if (starts.Count == 0 || finishes.Count == 0)
            throw new GenerationException($"The {catalog.Environment} catalog needs a start and a finish block.");

        var crossings = (Kinds: CrossingKinds(catalog), Straights: PlainStraights(catalog), Moves: type?.Crossings > 0 || type?.Bridges > 0 ? Moves(catalog, middle) : []);
        var laidOut = new System.Collections.Concurrent.ConcurrentDictionary<LayoutKey, AreaLayout?>();
        // The room the track needs ahead to go on: to the finish (before a piece is simulated), or past it (after, task 11.6).
        var room = (ToEnd: RoomAhead(catalog, middle.Concat(finishParts)), On: RoomAhead(catalog, middle));
        var shapes = new Shapes(catalog, physics, room.ToEnd);
        // The lines search side by side on the machine's cores. Each spot has its own random streams (from the seed and the spot's number)
        // and work is counted, not timed, so which line wins doesn't depend on how many cores there are or which one ends first.
        var found = new Walk?[Lines];
        var failures = new Exception?[Lines];
        // The slice of work in which a line found a track first, and that line, as one number.
        var best = long.MaxValue;
        void Search(int line)
        {
            var spent = 0L;
            var quickSpots = seconds >= LongFromSeconds ? 0 : QuickSpots;
            long Rank(long work) => work / WorkSlice * Lines + line;
            for (var k = 0; k < SpotsPerLine; k++)
            {
                var spot = k * Lines + line;
                Walk? walk = null;
                try
                {
                    var random = new SeededRandom(seed + SpotStream * spot);
                    // Ring checkpoints draw from their own stream (task 9.17): where no ring is tried, a track stays as before.
                    var rings = new SeededRandom(seed + SpotStream * spot + RingStream);
                    // So do gap loop arrows (task L2): a track is laid out as before, only its gap loops driven up may show one.
                    var arrows = new SeededRandom(seed + SpotStream * spot + ArrowStream);
                    // And the aiming for a crossing (issue #41).
                    var aims = new SeededRandom(seed + SpotStream * spot + AimStream);
                    // And whether a fast car coming onto a road takes a run-up to a stunt (issue #77).
                    var runs = new SeededRandom(seed + SpotStream * spot + RunUpStream);
                    var before = spent;
                    walk = new Walk(catalog, physics, random, rings, arrows, aims, runs, middle, finishParts, seconds, type, laidOut, shapes, room, crossings.Kinds, crossings.Straights, crossings.Moves,
                        abandoned: work => Rank(before + work) > Volatile.Read(ref best) || cancel.IsCancellationRequested,
                        cuts: k < quickSpots ? 0 : Cuts, careful: k > quickSpots || seconds >= LongFromSeconds);
                    var ok = walk.TryFrom(PickStart(catalog, random, starts, type is null ? 0 : Draw(random, type.StartHeights)));
                    spent += walk.Work;
                    if (!ok)
                    {
                        if (Rank(spent) > Volatile.Read(ref best) || cancel.IsCancellationRequested)
                            return;
                        continue;
                    }
                    found[line] = walk;
                }
                catch (Exception e)
                {
                    spent += walk?.Work ?? 0;
                    failures[line] = e;
                }
                var mine = Rank(spent);
                for (var had = Volatile.Read(ref best); mine < had; had = Volatile.Read(ref best))
                    Interlocked.CompareExchange(ref best, mine, had);
                return;
            }
        }
        var searchers = Enumerable.Range(1, Lines - 1).Select(line => new Thread(() => Search(line), SearchStackBytes) { IsBackground = true }).ToList();
        searchers.ForEach(t => t.Start());
        Search(0);
        searchers.ForEach(t => t.Join());
        cancel.ThrowIfCancellationRequested();
        if (best < long.MaxValue)
        {
            var winner = (int)(best % Lines);
            if (failures[winner] is { } failure)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            var spec = new TrackSpec
            {
                Name = type is null ? $"Random {seed}" : $"Random {type.Id} {seed}",
                Environment = catalog.Environment,
                Generator = new SpecGenerator
                {
                    Name = Name,
                    Version = Version,
                    Seed = seed,
                    Options = Options(seconds, asked, type),
                },
                Pieces = found[winner]!.Pieces,
            };
            var result = TrackValidator.Validate(spec, catalog, prefabs, physics);
            if (!result.Valid || result.Warnings.Count > 0)
                throw new InvalidOperationException("Generator bug: produced a track the validator rejects:\n" + ValidationJson.WriteString(result));
            return spec;
        }
        throw new GenerationException($"No {seconds} s {(type is null ? "" : type.FullId + " ")}track found for seed {seed}; try a shorter time.");
    }

    /// <summary>The inputs besides the seed: the type as asked for ("race", "race/banked"), and the subtype if the seed picked it.</summary>
    private static Dictionary<string, ParamValue> Options(int seconds, TrackType? asked, TrackType? type)
    {
        var options = new Dictionary<string, ParamValue> { ["time"] = seconds };
        if (asked is not null)
            options["type"] = asked.FullId;
        if (type?.Subtype is { } subtype && asked?.Subtype is null)
            options["subtype"] = subtype;
        return options;
    }

    /// <summary>One of <paramref name="values"/>, each as likely; 0 for none. A single one draws no random number.</summary>
    private static int Draw(SeededRandom random, IReadOnlyList<int> values) =>
        values.Count switch { 0 => 0, 1 => values[0], _ => values[random.Next(values.Count)] };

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
    /// <param name="Area">An area kind: its shapes are drawn anew each time (<see cref="Walk.DrawLayouts"/>).</param>
    private sealed record Part(string Id, IReadOnlyList<(CatalogBlock Shape, PrefabVariant? Variant)> Shapes, int Weight, Prefab? Prefab = null, CatalogArea? Area = null)
    {
        /// <summary>Its number among all parts of the run, the finishes last.</summary>
        public int Index { get; init; }
    }

    /// <summary>
    /// A block or prefab variant placed at a spot, and the connector it is entered by (null for the
    /// start); <see cref="Jump"/>: the car jumps onto it over a gap (task 9.5); <see cref="Crosses"/>: it goes through the block of an
    /// earlier piece, which becomes a crossing (issue #41).
    /// </summary>
    private sealed record Candidate(CatalogBlock Block, PrefabVariant? Variant, SpecPiece Piece, PlacedBlock Placed, WorldConnector? Entry, bool Jump = false, AreaLayout? Layout = null,
        (int At, Candidate Old, Candidate New)? Crosses = null)
    {
        private WorldConnector[]? exits;

        /// <summary>The road ends the car can leave it through.</summary>
        public WorldConnector[] Exits => exits ??= [.. TrackPath.Exits(Placed, Entry)];
    }

    /// <summary>Whether a block can be entered by <paramref name="entry"/>: it takes cars in, and is the entry the block intends (if it has one).</summary>
    private static bool Enterable(CatalogBlock block, WorldConnector entry) =>
        entry.CanEnter && (block.IntendedEntry is not { } intended || entry.Index == intended);

    /// <summary>The largest of <paramref name="values"/>; no limit (<see cref="int.MaxValue"/>) where there are none.</summary>
    private static int MaxOrUnbounded(IEnumerable<int> values) => values.DefaultIfEmpty(int.MaxValue).Max();

    /// <summary>One depth-first search for a track from one start spot.</summary>
    /// <param name="laidOut">Area layouts already made in this run, by <see cref="LayoutKey"/> (null = can't be laid out):
    /// the random draws repeat the same shapes often, and laying one out is costly (task 11.1).</param>
    /// <param name="cuts">How often the search may cut the track back when its budget is spent (0 = a quick spot, decision 204).</param>
    /// <param name="careful">Whether it plans when to leave the platform and has the driver brake for turns (<see cref="LongFromSeconds"/>).</param>
    private sealed partial class Walk(BlockCatalog catalog, PhysicsTable physics, SeededRandom random, SeededRandom rings, SeededRandom arrows, SeededRandom aims, SeededRandom runs, List<Part> middle, List<Part> finishes, int seconds, TrackType? type,
        System.Collections.Concurrent.ConcurrentDictionary<LayoutKey, AreaLayout?> laidOut, Shapes shapes,
        (Func<(string Type, Incline Incline), int?> ToEnd, Func<(string Type, Incline Incline), int?> On) room,
        List<CrossingKind> crossings, HashSet<string> straights, Dictionary<(string Type, Incline Incline, Direction Side), List<Move>> moves, Func<long, bool> abandoned, int cuts, bool careful)
    {
        private readonly List<Candidate> path = [];
        private readonly List<double> times = [];
        private readonly List<double> exitKmh = [];
        // The speed the car leaves the start at (0 = not known yet): the start isn't simulated on its own.
        private double startExitKmh;
        private readonly List<bool> flying = [];
        private readonly List<double> metres = [];
        // The distance (m) driven on the surface the type wants a share of, and in all (without the start), up to and with each piece.
        private readonly List<(double On, double Total)> counted = [];
        private int simulations = cuts > 0 ? SimulationsPerCut : QuickSimulations;
        // Each grid cell the pieces so far fill, and which piece fills it (jumps must not fly into them, task 9.5).
        private readonly CellMap solid = new(catalog.Grid);
        // Per column (z × width + x): the levels of the area floor of the pieces so far, and the levels their slope border walls cover beside it (task 8.11).
        private readonly List<int>?[] floorAt = new List<int>?[catalog.Grid.SizeX * catalog.Grid.SizeZ];
        private readonly List<(int Low, int Top)>?[] wallsBeside = new List<(int, int)>?[catalog.Grid.SizeX * catalog.Grid.SizeZ];
        private int budget = PlacementBudget;
        /// <summary>The work this spot took so far, in tries to place a piece (decision 239): the same on every machine.</summary>
        public long Work { get; private set; }
        // Cutting back (decision 204): the cuts left, the length the track is being cut to (-1 = not being cut), the
        // longest it has been, what that was at the last cut, and the cuts since it last got longer.
        private readonly double leaveAt = careful && type?.MaxTransitions is { LastIntoFinish: true } ? DrawLeave(random, seconds) : 0;
        // How far (m) this spot drives before it heads for the surface its type wants a share of (decision 206).
        private readonly int startRoad = type is null ? 0 : Draw(random, type.StartRoad);
        private int cutsLeft = cuts, cutTo = -1, longest, longestAtCut, fruitlessCuts;
        /// <summary>A candidate's placement; its cells are only worked out when read (most candidates are never kept).</summary>
        private PlacedBlock Place(CatalogBlock block, PrefabVariant? variant, int x, int y, int z, Direction direction) => shapes.Of(block, variant).Facing(direction).At(x, y, z);

        // Each prefab variant's parameters.
        private readonly Dictionary<PrefabVariant, SortedDictionary<string, ParamValue>> variantParams = new(ReferenceEqualityComparer.Instance);

        private SortedDictionary<string, ParamValue> ParamsOf(PrefabVariant variant)
        {
            if (!variantParams.TryGetValue(variant, out var known))
                variantParams[variant] = known = new SortedDictionary<string, ParamValue>(variant.When.ToDictionary(), StringComparer.Ordinal);
            return known;
        }

        public List<SpecPiece> Pieces => [.. path.Select(c => c.Piece)];

        public bool TryFrom(Candidate start) => Fits(start) && Push(start) && (Extend() || Pop());

        /// <summary>Appends pieces until the run takes <c>seconds</c>, finish last; undoes on failure.</summary>
        private bool Extend()
        {
            longest = Math.Max(longest, path.Count);
            while (!ExtendOnce())
            {
                if (cutTo != path.Count)
                    return false;
                // Back at the length the track was cut to: on from here with a fresh budget and fresh draws.
                (cutTo, budget, simulations) = (-1, PlacementBudget, SimulationsPerCut);
            }
            return true;
        }

        /// <summary>
        /// The budget is spent: picks the length the track is cut back to, where <see cref="Extend"/> goes on (decision 204); a
        /// quick spot, or one without cuts left, is given up. Always false.
        /// </summary>
        private bool Spent()
        {
            if (cutsLeft == 0)
                return false;
            cutsLeft--;
            fruitlessCuts = longest > longestAtCut ? 0 : fruitlessCuts + 1;
            longestAtCut = longest;
            cutTo = Math.Max(1, path.Count - 1 - fruitlessCuts / CutsPerPiece);
            return false;
        }

        private bool ExtendOnce()
        {
            var last = path[^1];
            var exits = last.Exits;
            var longEnough = times[^1] >= seconds;
            var intoFinish = LastTransitionDone();
            var stranded = Stranded(exits);
            // Long enough but the finish has to come after the last transition: that one first (and,
            // off the surface after an earlier one, back onto it before).
            var leaving = longEnough && !intoFinish && path.Count < MaxPieces - 1 && (LastTransitionAhead() || stranded || LeavesToFinish());
            var isLast = (longEnough && !leaving) || path.Count >= MaxPieces - 1 || intoFinish;
            if (isLast && stranded)
                return false;
            var parts = isLast ? finishes : leaving ? [.. middle.Where(p => p.Shapes.Any(s => type!.MaxTransitions!.IsTransition(s.Shape)))] : middle;
            // A ramp's lip leads into the air: only a jump can follow. Off a plain road end a jump is
            // tried first as often as the type's real maps have one per cell driven (task 9.5).
            var lip = exits.Length > 0 && exits.All(e => catalog.IntoAir(e.Type));
            var gap = !lip && !flying[^1] && type?.Gaps > 0 && path.Count > 1 && !EndsInCrossing(last)
                && random.Next(GapChances) < type.Gaps / 1000 * metres[^1] / physics.CellWidth * GapChances;
            bool Viable(Candidate c) =>
                Fits(c) && LeadsOn(c) && (!flying[^1] || Straight(c)) && Approached(c) && !Chained(c) && Departed(c) && TransitionsLeft(c) && (longEnough || KeepsPlan(c));
            // Now and then a jump flies through a ring checkpoint first, as often as the type's real maps
            // (task 9.17, decision 132); the landing follows as the next step (a ring leads into the air).
            var ring = (lip || gap) && !isLast && type?.Rings > 0 && !catalog.IsRing(last.Block) && rings.Next(100) < type.Rings;
            var jumps = lip || gap
                ? (ring ? RingOptions(last).Where(Viable).Take(MaxJumpTries) : []).Concat(JumpOptions(last, parts).Where(Viable).Take(MaxJumpTries))
                : [];
            var options = lip ? jumps : (isLast || leaving ? [] : RunUpOptions(last, exits)).Concat(gap ? jumps : []).Concat(isLast || leaving ? [] : CrossingOptions(exits).Concat(Planned(last, exits))).Concat(Options(last, parts));
            foreach (var candidate in options)
            {
                // Another line found a track with less work (this one's is not needed), or the track is being cut back.
                Work++;
                if (abandoned(Work) || cutTo >= 0)
                    return false;
                // A try that can't fit, found before it was laid out (task 11.4): it costs a placement all the same.
                if (candidate is null)
                {
                    if (--budget < 0)
                        return Spent();
                    continue;
                }
                // A ring that leads nowhere leaves no trace (task 9.17): the search goes on with the
                // budgets and random numbers it had before, as if no ring had been tried.
                var undo = catalog.IsRing(candidate.Block) ? (budget, simulations, random.State) : default((int, int, (ulong, ulong, ulong, ulong))?);
                if (--budget < 0)
                    return Spent();
                if (!candidate.Jump && !Viable(candidate))
                    continue;
                if (--simulations < 0)
                    return Spent();
                // (it counts as a simulation all the same: the search goes the same way as if it had been run)
                if (!isLast && Hopeless(candidate))
                    continue;
                Work += SimulationWork;
                Push(WithLine(candidate));
                // The finish can change the racing line before it, so the whole run can end up
                // shorter than the unfinished one: such a finish doesn't make the time.
                if (Physics() is null || (isLast && (longEnough || intoFinish) && times[^1] < seconds) || !isLast && !RoomLeft(candidate))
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
            // (not while the track is cut back: the same draws would only lead to the same dead end)
            if (undo is { } u && cutTo < 0)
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
            && c.Exits.All(e => e.Side == Placement.Opposite(c.Entry!.Side));

        /// <summary>A prefab with an approach rule is reached the way it needs (the validator's <c>track.approach</c>).</summary>
        private bool Approached(Candidate c) =>
            c.Variant?.Approach is not { } rule || ApproachCheck.Evaluate(rule, Before(c)).Ok;

        /// <summary>
        /// One stunt too many in a row (decision 237): a car too fast for what comes next loses a bit of its speed on each loop, so the
        /// search would stack them instead of laying road to brake on.
        /// </summary>
        private bool Chained(Candidate c) =>
            c.Piece.Prefab is not null && path.Count >= MaxStuntsInARow && path.TakeLast(MaxStuntsInARow).All(p => p.Piece.Prefab is not null);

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
                yield return (piece.Entry!, ExitTo(piece, k + 1 < path.Count ? path[k + 1] : k + 1 == path.Count ? c : null));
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
                yield return (piece.Entry, ExitTo(piece, next));
                next = piece;
            }
            yield return null;
        }

        /// <summary>Whether the car leaves a piece through <paramref name="exit"/> into <paramref name="next"/>: the road ends touch, or it jumps there.</summary>
        private bool Leads(WorldConnector exit, Candidate next) =>
            next.Jump
                ? TrackPath.JumpsTo(exit, next.Entry!, catalog.IntoAir(exit.Type))
                : exit.Target == next.Entry!.Cell && exit.Side == Placement.Opposite(next.Entry.Side);

        /// <summary>The road end the car leaves <paramref name="piece"/> through into <paramref name="next"/>; the first one for the last piece (null).</summary>
        private WorldConnector ExitTo(Candidate piece, Candidate? next)
        {
            var exits = piece.Exits;
            return next is null || exits.Length == 1 ? exits[0] : exits.First(e => Leads(e, next));
        }

        /// <summary>
        /// Simulates the track so far (it ends at the last piece's exit, or at the finish line).
        /// Returns its driving time, or null when the run breaks a physics rule.
        /// </summary>
        private double? Physics()
        {
            // Each piece is left through the road end the next piece is entered by (a platform cell
            // or a junction has several); the last one through its first road end.
            // (the three lists are only read while the simulation runs: kept between calls)
            var (ends, blocks, variants) = (physicsEnds, physicsBlocks, physicsVariants);
            ends.Clear();
            blocks.Clear();
            variants.Clear();
            for (var k = 0; k < path.Count; k++)
            {
                var c = path[k];
                ends.Add((c.Entry, c.Block.Role == BlockRole.Finish ? null : ExitTo(c, k + 1 < path.Count ? path[k + 1] : null)));
                blocks.Add(c.Block);
                variants.Add(c.Variant);
            }
            var profile = TrackPhysics.SimulateIf(type?.MinShare is null ? null : shareInReach ??= ShareInReach, blocks, ends, physics, 0, variants, SolidWithHills(), WallEnds());
            ClearWallEnds();
            if (startExitKmh == 0 && profile is not null)
                startExitKmh = profile.Pieces[0].ExitKmh;
            if (profile is null || profile.Problems.Count > 0 || !SpeedFitsType(profile) || !ShareFitsType(profile) || !RoadLeavesTerrain(profile))
                return null;
            flying[^1] = profile.Flights.Any(f => f.LandingPiece is null);
            exitKmh[^1] = profile.Pieces[^1].ExitKmh;
            metres[^1] = profile.Pieces[^1].Metres;
            return times[^1] = profile.Seconds;
        }

        // Where the areas so far have border walls (task 9.5): their rings, noted as they are laid, and only while a simulation runs their end rows.
        private readonly CellMap walls = new(catalog.Grid);
        // Each area's end row cells (null: worked out when first needed), and whether the car jumped out of it then.
        private readonly List<(bool ExitJump, GridCell[] Cells)?> endRows = [];
        // The cells the end rows filled for the simulation running, and what was there before (−1 = nothing).
        private readonly List<(GridCell Cell, int Before)> endWalls = [];

        /// <summary>
        /// Puts up the end rows of the areas so far (task 9.5), as the validator sees them (<see cref="AreaBorders.WallCells"/>): an end
        /// row stays open where the car jumps in or out, and where pieces fill it. The last piece's
        /// exit row counts as walled but for its exit's target cell, where the next piece goes. A cell two areas have is the earlier one's.
        /// </summary>
        private CellMap WallEnds()
        {
            var last = path[^1];
            var next = last.Block.Role == BlockRole.Finish ? null : last.Exits.FirstOrDefault()?.Target;
            for (var i = 0; i < path.Count; i++)
            {
                var c = path[i];
                if (c.Layout?.Area is not { Border: not null } area)
                    continue;
                var exitJump = i + 1 < path.Count && path[i + 1].Jump;
                if (endRows[i] is not { } row || row.ExitJump != exitJump)
                {
                    var move = shapes.Of(c.Block, c.Variant).Facing(c.Piece.Direction).MoveTo(c.Piece.X, c.Piece.Y, c.Piece.Z);
                    endRows[i] = row = (exitJump, [.. AreaBorders.Ends(c.Layout, c.Jump, exitJump).Select(move.Of)]);
                }
                foreach (var cell in row.Cells)
                {
                    if (!InMap(cell) || !InMap(cell with { Y = cell.Y + area.Clearance }))
                        continue;
                    var free = true;
                    for (var y = cell.Y; y <= cell.Y + area.Clearance && free; y++)
                        free = solid.At(cell.X, y, cell.Z) < 0 && !(next is { } n && n.X == cell.X && n.Y == y && n.Z == cell.Z);
                    if (!free)
                        continue;
                    for (var y = cell.Y; y <= cell.Y + area.Clearance; y++)
                        if (walls.At(cell.X, y, cell.Z) is var before && (before < 0 || before > i))
                        {
                            var at = new GridCell(cell.X, y, cell.Z);
                            endWalls.Add((at, before));
                            walls[at] = i;
                        }
                }
            }
            return walls;
        }

        private void ClearWallEnds()
        {
            for (var k = endWalls.Count - 1; k >= 0; k--)
                if (endWalls[k] is (var cell, >= 0 and var before))
                    walls[cell] = before;
                else
                    walls.Remove(endWalls[k].Cell);
            endWalls.Clear();
        }

        /// <summary>Notes the border walls beside the last piece (<paramref name="add"/>), an area, or forgets them.</summary>
        private void NoteRing(Candidate c, bool add)
        {
            if (c.Layout?.Area is not { Border: not null } area)
                return;
            var piece = path.Count - 1;
            var move = shapes.Of(c.Block, c.Variant).Facing(c.Piece.Direction).MoveTo(c.Piece.X, c.Piece.Y, c.Piece.Z);
            foreach (var local in c.Layout.Ring)
                for (var dy = 0; dy <= area.Clearance; dy++)
                {
                    var cell = move.Of(local with { Y = local.Y + dy });
                    if (!InMap(cell))
                        continue;
                    if (add)
                        walls.TryAdd(cell, piece);
                    else if (walls.At(cell.X, cell.Y, cell.Z) == piece)
                        walls.Remove(cell);
                }
        }

        private readonly List<(WorldConnector?, WorldConnector?)> physicsEnds = [];
        private readonly List<CatalogBlock> physicsBlocks = [];
        private readonly List<PrefabVariant?> physicsVariants = [];

        /// <summary>Every way to attach one of <paramref name="parts"/> to the road end(s) of <paramref name="last"/>, in random order.</summary>
        private IEnumerable<Candidate?> Options(Candidate last, List<Part> parts)
        {
            var exits = last.Exits;
            var order = parts.ToList();
            WeightedShuffle(order);
            if (Preference(exits) is { } preferred)
                order = [.. order.Where(preferred), .. order.Where(p => !preferred(p))];
            var options = new List<(Way Way, WorldConnector Exit)>();
            foreach (var part in order)
            {
                if (part.Area is { } area)
                {
                    // (a careful search on the area draws more often: most layouts don't fit, and it can't just leave, decision 205)
                    var draws = careful && exits.Any(e => catalog.Fits(e.Type, area.ConnectorType)) ? TurnBraking.Length : 1;
                    for (var draw = 0; draw < draws; draw++)
                        foreach (var option in AreaOptions(last, part, area, exits, braking: TurnBraking[draw]))
                            yield return option;
                    continue;
                }
                Attach(part, exits, options);
                // A prefab that weighs its options (task 10.7h, decision 161) tries its variants in a weighted order.
                if (part.Prefab is { WeighsOptions: true })
                    WeightedShuffle(options, [.. options.Select(o => o.Way.Weight)]);
                else
                    random.Shuffle(options);
                foreach (var (way, exit) in options)
                    yield return Placed(part, way, exit);
            }
        }

        /// <summary>
        /// Every way to attach a layout of <paramref name="area"/> to the road ends of <paramref name="last"/>, in random
        /// order (task 11.4): drawn as before, each (layout, road end) a try; a try whose footprint
        /// (<see cref="Areas.AreaLayouts.Footprint"/>, <see cref="Areas.AreaLayouts.Reach"/>) leaves the map or runs into the track so far, or whose exit leads nowhere, is a null (it
        /// costs a placement, as a candidate that doesn't fit does) and its layout is never laid out; the others are
        /// laid out when the search gets to them (decision 201), one that can't be is left out.
        /// </summary>
        private IEnumerable<Candidate?> AreaOptions(Candidate last, Part part, CatalogArea area, WorldConnector[] exits, double braking)
        {
            var eligible = exits.Where(e => catalog.Fits(e.Type, area.ConnectorType) && Placement.Reverse(Incline.Flat) == e.Incline).ToList();
            var drawn = DrawLayouts(area, exitKmh[^1], eligible.Count > 0, entryY: MaxOrUnbounded(exits.Select(e => e.Cell.Y)), ahead: MaxOrUnbounded(eligible.Select(ToEdge)), braking: braking);
            var tries = new List<(int Drawn, WorldConnector Exit)>(drawn.Count * eligible.Count);
            for (var j = 0; j < drawn.Count; j++)
                foreach (var exit in eligible)
                    tries.Add((j, exit));
            random.Shuffle(tries);
            var footprints = new Dictionary<List<AreaStep>, List<(int X, int Z)>>(ReferenceEqualityComparer.Instance);
            var fits = new bool[tries.Count];
            for (var k = 0; k < tries.Count; k++)
            {
                var steps = drawn[tries[k].Drawn].Steps;
                if (!footprints.TryGetValue(steps, out var footprint))
                    footprints[steps] = footprint = Areas.AreaLayouts.Footprint(steps);
                fits[k] = FootprintFits(area, footprint, tries[k].Exit) && ReachFits(area, drawn[tries[k].Drawn], tries[k].Exit, tries[k].Exit.Target);
            }
            var ways = new List<Way>();
            for (var k = 0; k < tries.Count; k++)
            {
                if (!fits[k])
                {
                    yield return null;
                    continue;
                }
                var (width, steps, shift) = drawn[tries[k].Drawn];
                if (LayOut(area, width, steps, shift) is not { } layout)
                    continue;
                ways.Clear();
                shapes.AddWays(part, 0, layout.Shape, layout.Variant, tries[k].Exit, ways);
                foreach (var way in ways)
                    if (Joins(last.Exits, Array.IndexOf(last.Exits, tries[k].Exit), way))
                        yield return Placed(part, way, tries[k].Exit, layout);
            }
        }

        /// <summary>Whether an area's <paramref name="footprint"/> entered through <paramref name="exit"/> stays inside the map and off the track so far (floor and clearance).</summary>
        private bool FootprintFits(CatalogArea area, List<(int X, int Z)> footprint, WorldConnector exit)
        {
            // The area is entered from the South of its own grid at (0, 0, 0): turned so that its entry faces the road end.
            var direction = Directions.First(d => Placement.Turn(Direction.South, (int)d) == Placement.Opposite(exit.Side));
            var target = exit.Target;
            foreach (var (x, z) in footprint)
            {
                var turned = Placement.Turned(new GridCell(x, 0, z), direction);
                for (var y = 0; y <= area.Clearance; y++)
                {
                    var cell = new GridCell(target.X + turned.X, target.Y + y, target.Z + turned.Z);
                    if (!InMap(cell) || solid.TryGetValue(cell, out var at) && path[at].Layout?.Area.Id != area.Id)
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Whether a drawn layout of <paramref name="area"/>, entered in cell <paramref name="target"/> from the side of
        /// <paramref name="exit"/>, can fit and lead on, as far as its steps tell (decision 201): what surely belongs to it
        /// (<see cref="Areas.AreaLayouts.Reach"/>) stays inside the map, and its exit passes <see cref="LeadsOn"/>. One that
        /// doesn't would be dropped after laying it out, which costs far more.
        /// </summary>
        private bool ReachFits(CatalogArea area, (int Width, List<AreaStep> Steps, int Shift) drawn, WorldConnector exit, GridCell target)
        {
            var reach = Areas.AreaLayouts.Reach(area, drawn.Width, drawn.Steps, drawn.Shift);
            var direction = Directions.First(d => Placement.Turn(Direction.South, (int)d) == Placement.Opposite(exit.Side));
            GridCell World(GridCell c)
            {
                var turned = Placement.Turned(c, direction);
                return new GridCell(target.X + turned.X, target.Y + turned.Y, target.Z + turned.Z);
            }
            return InMap(World(reach.Min)) && InMap(World(reach.Max))
                && LeadsOn(new WorldConnector(1, World(reach.Exit), Placement.Turn(reach.ExitSide, (int)direction), area.ConnectorType, ConnectorFlow.Out, Incline.Flat));
        }

        /// <summary>
        /// Every way to attach a shape of <paramref name="part"/> to the road ends <paramref name="exits"/> of the track so far, by shape, then road end, into
        /// <paramref name="options"/>. Not placed yet (<see cref="Placed"/>): nine in ten don't fit.
        /// </summary>
        private void Attach(Part part, WorldConnector[] exits, List<(Way Way, WorldConnector Exit)> options)
        {
            options.Clear();
            if (exits.Length == 1)
            {
                foreach (var way in shapes.Into(part, exits[0], middle.Count + finishes.Count))
                    if (Joins(exits, 0, way))
                        options.Add((way, exits[0]));
                return;
            }
            var ways = new Way[exits.Length][];
            var next = new int[exits.Length];
            for (var x = 0; x < exits.Length; x++)
                ways[x] = shapes.Into(part, exits[x], middle.Count + finishes.Count);
            for (var number = 0; number < part.Shapes.Count; number++)
                for (var x = 0; x < exits.Length; x++)
                    for (; next[x] < ways[x].Length && ways[x][next[x]].Number == number; next[x]++)
                        if (Joins(exits, x, ways[x][next[x]]))
                            options.Add((ways[x][next[x]], exits[x]));
        }

        /// <summary>
        /// Whether a shape attached to road end <paramref name="x"/> of the track so far joins it there for the validator too (<see cref="TrackPath.Joint"/>:
        /// the first road end that touches one of the shape's): pieces touching through several road ends (wide platform
        /// curves) would otherwise be simulated along another line (decision 129).
        /// </summary>
        private bool Joins(WorldConnector[] exits, int x, Way way)
        {
            var (target, from) = (exits[x].Target, way.Entry.Cell);
            for (var i = 0; i <= x; i++)
            {
                if (i < x && catalog.IntoAir(exits[i].Type))
                    continue;
                // The road end's target cell, seen from the shape at the origin.
                var to = exits[i].Target;
                var cell = new GridCell(to.X - target.X + from.X, to.Y - target.Y + from.Y, to.Z - target.Z + from.Z);
                var facing = Placement.Opposite(exits[i].Side);
                foreach (var c in way.Turned.Connectors)
                    if (c.CanEnter && c.Side == facing && c.Cell == cell)
                        return i == x && c.Index == way.Entry.Index;
            }
            return false;
        }

        /// <summary>
        /// A shape attached to <paramref name="exit"/>, ready to be tried, or null when a cheap look tells that it can't fit (<see cref="Fits(Candidate)"/>) or
        /// lead on (<see cref="LeadsOn(Candidate)"/>): most end here (decision 239).
        /// </summary>
        private Candidate? Placed(Part part, Way way, WorldConnector exit, AreaLayout? layout = null)
        {
            var (target, entry) = (exit.Target, way.Entry.Cell);
            var (x, y, z) = (target.X - entry.X, target.Y - entry.Y, target.Z - entry.Z);
            if (!MayFit(part, way, x, y, z, layout))
                return null;
            var piece = PieceOf(part, way.Shape.Block, way.Variant, layout, x, y, z, way.Turned.Direction);
            var placed = way.Turned.At(x, y, z);
            return Shaped(way.Shape.Block, way.Variant, layout, piece, placed, placed.Connectors[way.Entry.Index]);
        }

        private bool MayFit(Part part, Way way, int x, int y, int z, AreaLayout? layout)
        {
            if (!way.Shape.StandsAt(y))
                return false;
            // (a finish leads nowhere; into a taken cell, only a crossing does: that takes a closer look)
            var leads = way.Shape.Block.Role == BlockRole.Finish;
            for (var i = 0; i < way.Leaves.Length && !leads; i++)
            {
                var (to, side, needed) = way.Leaves[i];
                var next = new GridCell(to.X + x, to.Y + y, to.Z + z);
                leads = InMap(next) && ToEdge(next, side) >= needed;
            }
            if (!leads)
                return false;
            var move = way.Turned.MoveTo(x, y, z);
            foreach (ref readonly var local in way.Turned.Cells)
            {
                var cell = move.Of(local);
                // (only an area may share cells with the track so far, CrossesIn)
                if (!InMap(cell) || layout is null && solid.ContainsKey(cell))
                    return false;
            }
            return true;
        }

        /// <summary>The spec piece for a shape at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>): a block, a prefab's variant or an area's layout.</summary>
        private SpecPiece PieceOf(Part part, CatalogBlock block, PrefabVariant? variant, AreaLayout? layout, int x, int y, int z, Direction direction) => new()
        {
            Block = variant is null ? block.Id : null,
            Prefab = variant is null || layout is not null ? null : part.Prefab!.Id,
            Area = layout?.Area.Id,
            Width = layout?.Width,
            Shift = layout is null || layout.Shift == 0 ? null : layout.Shift,
            Path = layout?.Path,
            Params = variant is null || variant.When.Count == 0 ? null : ParamsOf(variant),
            X = x,
            Y = y,
            Z = z,
            Direction = direction,
        };

        /// <summary>
        /// <paramref name="c"/> with its variant's driving line moved to where it lies: only the simulation reads that, and
        /// nine in ten candidates never get there (decision 201).
        /// </summary>
        private static Candidate WithLine(Candidate c) =>
            c.Variant is null ? c : c with { Variant = c.Layout is { } layout ? Areas.AreaLayouts.Place(layout, c.Piece) : c.Variant.Placed(c.Piece) };

        /// <summary>The candidate for a shape's <paramref name="piece"/>, placed and entered by <paramref name="entry"/> (its line isn't yet, <see cref="WithLine"/>).</summary>
        private static Candidate Shaped(CatalogBlock block, PrefabVariant? variant, AreaLayout? layout, SpecPiece piece, PlacedBlock placed, WorldConnector entry, bool jump = false) =>
            new(block, variant, piece, placed, entry, jump, layout);

        /// <summary>
        /// Which parts to try first (decision 107) for a type with a minimum share on a surface it
        /// may only go onto and off a few times (fullspeed: one stint on the platform must carry
        /// the share), while the run is shorter than <see cref="ShareLeadFraction"/> of the wanted
        /// time: before the track has reached the counted surface, the parts that lead onto it (until it has driven
        /// <see cref="startRoad"/>, those that don't);
        /// while on it, those that stay on it (all road ends counted, e.g. an area). The rest follow
        /// in their random order, so the search can still use them. Null = no preference (no such
        /// type, the run long enough, or the track has left the surface).
        /// </summary>
        private Func<Part, bool>? Preference(WorldConnector[] exits)
        {
            if (type?.MinShare is not { } share)
                return null;
            // Of several surfaces the next one's turn comes once the track has enough of one for its whole length (decision 239).
            var several = type.AlsoShares.Count > 0;
            if (type.MaxTransitions is { } limit && limit.ConnectorTypes.Intersect(share.ConnectorTypes).Any() && times[^1] < seconds * ShareLeadFraction && !(several && Enough(share)))
            {
                if (!path.Skip(1).Any(c => share.Counts(c.Block)))
                    return counted[^1].Total < startRoad ? p => !LeadsOnto(p, share) : p => LeadsOnto(p, share);
                return exits.Any(e => share.ConnectorTypes.Contains(e.Type)) ? p => StaysOn(p, share) : null;
            }
            if (several && Enough(share))
                foreach (var also in type.AlsoShares)
                    if (!Enough(also))
                        return exits.Any(e => also.ConnectorTypes.Contains(e.Type)) ? p => StaysOn(p, also) : p => LeadsOnto(p, also);
            return null;
        }

        private static bool LeadsOnto(Part p, SurfaceShare share) => p.Area is { } a ? share.ConnectorTypes.Contains(a.ConnectorType) : p.Shapes.Any(s => share.Counts(s.Shape));

        private static bool StaysOn(Part p, SurfaceShare share) => p.Area is { } a ? share.ConnectorTypes.Contains(a.ConnectorType)
            : p.Shapes.Count > 0 && p.Shapes.All(s => s.Shape.Connectors.All(c => share.ConnectorTypes.Contains(c.Type)));

        /// <summary>Whether the track so far has the share for its whole length, driven on as fast as until now.</summary>
        private bool Enough(SurfaceShare share)
        {
            double on = 0, total = 0;
            for (var k = 1; k < path.Count; k++)
            {
                total += metres[k];
                if (share.Counts(path[k].Block))
                    on += metres[k];
            }
            return on * 100 >= share.Percent * total * Math.Max(1, seconds / Math.Max(1, times[^1]));
        }

        /// <summary>
        /// The track type's limit on going onto or off a surface (decision 93). When the last one
        /// leads into the finish (task 8.14), it waits until the run is nearly long enough. Where the
        /// type wants the track to stay, none comes right after another (decision 233).
        /// </summary>
        private bool TransitionsLeft(Candidate c) => type is null || type.AllTransitions.All(limit => TransitionsLeft(c, limit));

        private bool TransitionsLeft(Candidate c, SurfaceTransitions limit)
        {
            if (!limit.IsTransition(c.Block))
                return true;
            if (limit.Stay && limit.IsTransition(path[^1].Block))
                return false;
            var used = TransitionsMade(limit);
            return used < limit.Count && (!limit.LastIntoFinish || used + 1 < limit.Count || times[^1] >= seconds - FinishLeadSeconds);
        }

        /// <summary>The run time (s) from which a careful search may leave its type's surface; infinity = only into the finish.</summary>
        private static double DrawLeave(SeededRandom random, int seconds)
        {
            var percent = EarliestLeave + random.Next(LatestLeaveDrawn - EarliestLeave);
            return percent > LatestLeave ? double.PositiveInfinity : seconds * percent / 100.0;
        }

        /// <summary>The track is on the surface its type's transitions count, or was when it took off into the air.</summary>
        private bool OnSurface(SurfaceTransitions limit)
        {
            for (var k = path.Count - 1; k >= 0; k--)
            {
                var exits = path[k].Exits;
                if (exits.Any(e => limit.ConnectorTypes.Contains(e.Type)))
                    return true;
                if (exits.Length == 0 || !exits.All(e => catalog.IntoAir(e.Type)))
                    return false;
            }
            return false;
        }

        /// <summary>A careful search's run is long enough while on the surface: it leaves it into the finish, whatever transitions are left.</summary>
        private bool LeavesToFinish() =>
            careful && type?.MaxTransitions is { LastIntoFinish: true } limit && TransitionsMade(limit) < limit.Count && OnSurface(limit);

        /// <summary>
        /// A careful search doesn't strand itself off the surface its last transition must lead into the finish from (decision
        /// 205: nearly every long fullspeed run ended on the road, its transitions used and the platform's share running out).
        /// On it, <paramref name="c"/> stays on it, or leaves it once <see cref="leaveAt"/> is reached and with the
        /// transitions left to come back and end. Ramps are out (each is a transition); gaps are jumped.
        /// </summary>
        private bool KeepsPlan(Candidate c)
        {
            if (!careful || c.Block.Role == BlockRole.Finish || type?.MaxTransitions is not { LastIntoFinish: true } limit || !OnSurface(limit))
                return true;
            var exits = c.Exits;
            if (exits.Any(e => limit.ConnectorTypes.Contains(e.Type)))
                return true;
            if (exits.All(e => catalog.IntoAir(e.Type)))
                return !limit.IsTransition(c.Block);
            return times[^1] >= leaveAt && TransitionsMade(limit) + 3 <= limit.Count;
        }

        /// <summary>The last transition the track's type allows is still to come, and it leads into the finish (task 8.14).</summary>
        private bool LastTransitionAhead() =>
            type?.MaxTransitions is { LastIntoFinish: true } limit && TransitionsMade(limit) == limit.Count - 1;

        /// <summary>The track just made the last transition its type allows, and that one leads into the finish (task 8.14).</summary>
        private bool LastTransitionDone() =>
            type?.MaxTransitions is { LastIntoFinish: true } limit && limit.IsTransition(path[^1].Block) && TransitionsMade(limit) == limit.Count;

        /// <summary>
        /// The track has gone off the surface whose last transition must lead into the finish (task 8.14) and runs on
        /// off it (on the road or in the air): it may not finish so, only come back onto the surface (issue #32: a fullspeed track
        /// jumped off the platform with transitions to spare and finished on the road).
        /// </summary>
        private bool Stranded(WorldConnector[] exits) =>
            type?.MaxTransitions is { LastIntoFinish: true } limit && TransitionsMade(limit) > 0 && !limit.IsTransition(path[^1].Block)
            && exits.Length > 0 && exits.All(e => !limit.ConnectorTypes.Contains(e.Type));

        /// <summary>How many pieces so far go onto or off the surface <paramref name="limit"/> counts.</summary>
        private int TransitionsMade(SurfaceTransitions limit) => path.Count(p => limit.IsTransition(p.Block));

        /// <summary>The run time (s) from which a growing track must keep the minimum share.</summary>
        private double ShareCheckedAt => seconds * (startRoad > 0 ? ShareCheckedFromAfterRoad : ShareCheckedFrom);

        /// <summary>
        /// The track type's minimum share of a surface (dirt tracks, decision 93), by driven
        /// distance.
        /// </summary>
        private bool ShareFitsType(SpeedProfile profile) =>
            type?.MinShare is null || shareKept || path[^1].Block.Role != BlockRole.Finish && profile.Seconds < ShareCheckedAt;

        /// <summary>
        /// Whether the track can still keep the share, given the <paramref name="metres"/> the car drives on each piece: known before the
        /// simulation, which a track that has lost it is spared (decision 239).
        /// </summary>
        private bool ShareInReach(ReadOnlySpan<double> metres)
        {
            // While the track grows the share is checked only once it is a quarter of the wanted
            // time long, longer after a road start (a platform track must climb before it gets onto the platform) and without
            // the start (there is no dirt start); the finished track must have it over its whole length.
            var share = type!.MinShare!;
            var finished = path[^1].Block.Role == BlockRole.Finish;
            var (on, total) = Metres(metres, share, withStart: finished);
            counted[^1] = (on, total);
            shareKept = total <= 0 || on * 100 >= share.Percent * total;
            if (finished && shareKept)
                foreach (var also in type.AlsoShares)
                {
                    var (alsoOn, all) = Metres(metres, also, withStart: true);
                    shareKept &= alsoOn * 100 >= also.Percent * all;
                }
            return shareKept || !finished && times[^2] < ShareCheckedAt + ShareSlackSeconds;
        }

        /// <summary>The metres on what <paramref name="share"/> counts, and all.</summary>
        private (double On, double Total) Metres(ReadOnlySpan<double> metres, SurfaceShare share, bool withStart)
        {
            double total = 0, on = 0;
            for (var k = 0; k < metres.Length; k++)
            {
                if (!withStart && path[k].Block.Role == BlockRole.Start)
                    continue;
                total += metres[k];
                if (share.Counts(path[k].Block))
                    on += metres[k];
            }
            return (on, total);
        }

        // Whether the track simulated last keeps the share, and the check before each simulation (null: made when first needed).
        private bool shareKept;
        private Func<ReadOnlySpan<double>, bool>? shareInReach;

        /// <summary>
        /// The track type's speed range: never faster than its <c>maxSpeed</c>; once the run has
        /// reached its <c>minSpeed</c>, never slower again (the finish piece is let off).
        /// </summary>
        private bool SpeedFitsType(SpeedProfile profile)
        {
            if (type?.MaxSpeedKmh is { } max)
                foreach (var p in profile.Pieces)
                    if (p.MaxKmh > max)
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
        private void WeightedShuffle<T>(List<T> items, List<int> weights, SeededRandom? from = null)
        {
            from ??= random;
            var total = weights.Sum();
            for (var i = 0; i < items.Count - 1; i++)
            {
                var pick = from.Next(total);
                var j = i;
                while (pick >= weights[j])
                    pick -= weights[j++];
                total -= weights[j];
                (items[i], items[j]) = (items[j], items[i]);
                (weights[i], weights[j]) = (weights[j], weights[i]);
            }
        }

        /// <summary>Whether a cell lies inside the map: within its footprint, from the ground up to the ceiling.</summary>
        private bool InMap(GridCell cell)
        {
            var grid = catalog.Grid;
            return cell.X >= 0 && cell.X < grid.SizeX && cell.Z >= 0 && cell.Z < grid.SizeZ && cell.Y >= grid.GroundY && cell.Y < grid.SizeY;
        }

        /// <summary>The same rules the validator checks per piece: inside the map, ground/air (each block of a prefab), no overlap.</summary>
        private bool Fits(Candidate c)
        {
            Dictionary<(int X, int Z), Crossings.Column>? columns = null;
            var shape = shapes.Of(c.Block, c.Variant);
            var turned = shape.Facing(c.Piece.Direction);
            var move = turned.MoveTo(c.Piece.X, c.Piece.Y, c.Piece.Z);
            foreach (ref readonly var local in turned.Cells)
            {
                var cell = move.Of(local);
                if (!InMap(cell) || solid.TryGetValue(cell, out var at) && !CrossesIn(c, cell, at, ref columns))
                    return false;
            }
            return shape.StandsAt(c.Piece.Y) && !OpenEdge(turned.Edges, c.Piece.X, c.Piece.Y, c.Piece.Z) && GroundFits(c);
        }

        // What each piece so far asks of the ground (worked out when first needed), and how many of them need any (decision 221).
        private readonly List<TerrainFootprint?> footprints = [];
        private int grounded;
        // The ground under the track so far, once a flight asked for its hills.
        private TerrainSolver? ground;

        private bool NeedsGround(Candidate c) => catalog.Terrain is not null
            && (c.Variant is null ? TerrainFootprint.Needed(c.Block, c.Piece.Y, catalog.Grid)
                : c.Layout is null && c.Variant.Blocks.Any(b => TerrainFootprint.Needed(b.Block, c.Piece.Y + b.Y, catalog.Grid)));

        private TerrainFootprint FootprintOf(int index, Candidate c) => TerrainLayer.Footprint(index, c.Piece, c.Block, c.Variant, c.Placed.Cells, catalog.Grid);

        /// <summary>The ground can be shaped for the track so far and <paramref name="c"/> (the validator's <c>terrain.*</c> checks).</summary>
        private bool GroundFits(Candidate c)
        {
            if (grounded == 0 && !NeedsGround(c))
                return true;
            return new TerrainSolver(catalog.Grid, catalog.Terrain!, [.. Footprints(), FootprintOf(path.Count, c)], firstOnly: true).Problems.Count == 0;
        }

        private IEnumerable<TerrainFootprint> Footprints()
        {
            for (var i = 0; i < path.Count; i++)
                yield return footprints[i] ??= FootprintOf(i, path[i]);
        }

        /// <summary>
        /// No stretch of road on the terrain is longer than <see cref="MaxRoadOnTerrainMetres"/>. The whole track is looked at: a patch also
        /// grows under road laid earlier. Right after the simulation, which works out <see cref="ground"/>.
        /// </summary>
        private bool RoadLeavesTerrain(SpeedProfile profile)
        {
            if (grounded == 0)
                return true;
            double row = 0;
            foreach (var p in profile.Pieces)
            {
                row = IsTerrainRoad(path[p.PieceIndex]) || !ground!.Carries(footprints[p.PieceIndex]!) ? 0 : row + p.Metres;
                if (row > MaxRoadOnTerrainMetres)
                    return false;
            }
            return true;

            static bool IsTerrainRoad(Candidate c) => c.Variant is null ? c.Block.Terrain is not null
                : c.Layout is null && c.Variant.Blocks.Any(b => b.Block.Terrain is not null);
        }

        /// <summary>The cells the track so far fills, with its hills: flights must not go into them.</summary>
        private CellMap SolidWithHills()
        {
            if (grounded == 0)
                return solid;
            var filled = new CellMap(solid);
            foreach (var (cell, piece) in (ground ??= new TerrainSolver(catalog.Grid, catalog.Terrain!, [.. Footprints()])).Solid())
                filled.TryAdd(cell, piece);
            return filled;
        }

        /// <summary>
        /// The candidate leaves room for the track to go on (task 11.6, decision 188): it is the finish, or one of its
        /// road ends leads into the air over the map, or into a cell the track so far doesn't fill with at least the
        /// cells <see cref="RoomAhead"/> needs before the map's edge. A piece whose every way on is blocked would only
        /// be found out after each next piece had been tried and failed, often several pieces later.
        /// </summary>
        private bool LeadsOn(Candidate c)
        {
            if (c.Block.Role == BlockRole.Finish)
                return true;
            foreach (var exit in c.Exits)
                if (LeadsOn(exit))
                    return true;
            return false;
        }

        private bool LeadsOn(WorldConnector exit)
        {
            var next = exit.Target;
            return InMap(next) && (catalog.IntoAir(exit.Type)
                || (!solid.TryGetValue(next, out var at) || CrossingAt(exit) is not null || catalog.Areas.Any(a => catalog.Fits(exit.Type, a.ConnectorType) && MayCross(a, next, exit.Side, at)))
                && room.ToEnd((exit.Type, exit.Incline)) is { } needed && ToEdge(exit) >= needed);
        }

        /// <summary>
        /// After the candidate (just simulated, the last piece) the track can go on (task 11.6, decision 188): one of its
        /// road ends has room for <see cref="RoomAhead"/> without the finish, or for the rest of the wanted time at the car's
        /// speed straight ahead and the finish (the finish's room is in <c>room.ToEnd</c>); into the air, it always has.
        /// </summary>
        private bool RoomLeft(Candidate c)
        {
            var left = Math.Max(0, seconds - times[^1]) * exitKmh[^1] / PhysicsTable.KmhPerMs / physics.CellWidth.Value;
            foreach (var exit in c.Exits)
            {
                if (catalog.IntoAir(exit.Type))
                    return true;
                var ahead = ToEdge(exit);
                if (room.On((exit.Type, exit.Incline)) is { } needed && ahead >= needed
                    || room.ToEnd((exit.Type, exit.Incline)) is { } end && ahead >= end + Math.Ceiling(left))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Whether the simulation of the track with <paramref name="c"/> added is sure to end in a rejection by
        /// <see cref="RoomLeft"/> or <see cref="ShareFitsType"/> (decision 201: most of fullspeed's did), told from the last
        /// run's time and distances and a type's minimum speed (only for types with one), or because the car is too slow for the
        /// stunt it would go into (decision 239). Always in the candidate's favour.
        /// </summary>
        private bool Hopeless(Candidate c)
        {
            if (TooSlow(c))
                return true;
            if (type?.MinSpeedKmh is not { } minKmh || exitKmh[^1] < minKmh || catalog.IsRing(c.Block))
                return false;
            // The candidate's length at least: straight from road end to road end.
            var exits = c.Exits;
            var length = double.PositiveInfinity;
            foreach (var exit in exits)
            {
                if (catalog.IntoAir(exit.Type))
                    return false;
                double dx = exit.Cell.X - c.Entry!.Cell.X, dz = exit.Cell.Z - c.Entry.Cell.Z;
                length = Math.Min(length, Math.Sqrt(dx * dx + dz * dz) * physics.CellWidth.Value);
            }
            return ShareLost(c, length) || !RoomPossible(exits, minKmh / PhysicsTable.KmhPerMs);
        }

        /// <summary>The car is too slow for the stunt <paramref name="c"/>: for the block it enters, or the wall it starts on.</summary>
        private bool TooSlow(Candidate c)
        {
            var kmh = path.Count > 1 ? exitKmh[^1] : startExitKmh;
            if (kmh <= 0 || c.Jump)
                return false;
            var entered = c.Variant is { } v && c.Entry is { } at ? v.Blocks[v.ConnectorBlocks[at.Index]].Block.Id : c.Block.Id;
            return Needs(entered) || c.Variant?.LineWalls is [(From: 0, _, var wall), ..] && Needs(wall);

            bool Needs(string block) => physics.Block(block)?.MinEntrySpeed is { } needed && needed * physics.Margins.MinSpeed > kmh + EntrySlackKmh;
        }

        /// <summary>
        /// <see cref="RoomLeft"/> can still say yes: a road end has the room to turn, or the rest of the wanted time fits
        /// straight ahead at no more than the type's minimum speed (m/s), <see cref="LongestPieceSeconds"/> spent on the candidate.
        /// </summary>
        private bool RoomPossible(IEnumerable<WorldConnector> exits, double slowest)
        {
            var left = Math.Max(0, seconds - times[^1] - LongestPieceSeconds) * slowest / physics.CellWidth.Value;
            foreach (var exit in exits)
            {
                var ahead = ToEdge(exit);
                if (room.On((exit.Type, exit.Incline)) is { } needed && ahead >= needed
                    || room.ToEnd((exit.Type, exit.Incline)) is { } end && ahead >= end + Math.Ceiling(left))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The candidate is off the surface the type wants a share of, and with its <paramref name="length"/> (m) the share
        /// is lost, the distances so far taken <see cref="ShareSlackMetres"/> in its favour (the racing line before a new piece still shifts a little).
        /// </summary>
        private bool ShareLost(Candidate c, double length)
        {
            if (type?.MinShare is not { } share || times[^1] < ShareCheckedAt + ShareSlackSeconds || share.Counts(c.Block))
                return false;
            return (counted[^1].On + ShareSlackMetres) * 100 < share.Percent * (counted[^1].Total + length - ShareSlackMetres);
        }

        /// <summary>Cells from the one a road end leads into to the map's edge, that one included.</summary>
        private int ToEdge(WorldConnector exit) => ToEdge(exit.Target, exit.Side);

        private int ToEdge(GridCell target, Direction side) => side switch
        {
            Direction.North => catalog.Grid.SizeZ - target.Z,
            Direction.East => target.X + 1,
            Direction.South => target.Z + 1,
            _ => catalog.Grid.SizeX - target.X,
        };

        /// <summary>The validator's <c>geometry.open-edge</c> rule for a shape's <paramref name="edges"/> at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>): new floor beside an earlier slope wall, or a new slope wall beside any floor.</summary>
        private bool OpenEdge(Edges edges, int x, int y, int z)
        {
            if (edges.Open)
                return true;
            foreach (var f in edges.Floor)
                if (wallsBeside[Column(f.X + x, f.Z + z)] is { } beside)
                    foreach (var (low, top) in beside)
                        if (f.Y + y >= low && f.Y + y <= top)
                            return true;
            foreach (var w in edges.Walls)
                foreach (var d in Directions)
                    if (AreaBorders.Beside((w.X + x, w.Z + z), d) is var (bx, bz) && InColumns(bx, bz) && floorAt[Column(bx, bz)] is { } levels)
                        foreach (var level in levels)
                            if (level >= w.Y + y && level <= w.Top + y)
                                return true;
            return false;
        }

        private int Column(int x, int z) => z * catalog.Grid.SizeX + x;

        private bool InColumns(int x, int z) => x >= 0 && x < catalog.Grid.SizeX && z >= 0 && z < catalog.Grid.SizeZ;

        /// <summary>Notes a piece's area floor and slope border walls (<paramref name="add"/>), or forgets them.</summary>
        private void NoteEdges(Candidate c, bool add)
        {
            var edges = shapes.Of(c.Block, c.Variant).Facing(c.Piece.Direction).Edges;
            foreach (var f in edges.Floor)
            {
                ref var levels = ref floorAt[Column(f.X + c.Piece.X, f.Z + c.Piece.Z)];
                if (add)
                    (levels ??= []).Add(f.Y + c.Piece.Y);
                else
                    levels!.Remove(f.Y + c.Piece.Y);
            }
            foreach (var w in edges.Walls)
                foreach (var d in Directions)
                    if (AreaBorders.Beside((w.X + c.Piece.X, w.Z + c.Piece.Z), d) is var (bx, bz) && InColumns(bx, bz))
                    {
                        ref var beside = ref wallsBeside[Column(bx, bz)];
                        if (add)
                            (beside ??= []).Add((w.Y + c.Piece.Y, w.Top + c.Piece.Y));
                        else
                            beside!.Remove((w.Y + c.Piece.Y, w.Top + c.Piece.Y));
                    }
        }

        private bool FitsPlacement(CatalogBlock block, int y) => RandomGenerator.FitsPlacement(catalog, block, y);

        private bool Push(Candidate c)
        {
            if (c.Crosses is { } crosses)
                Swap(crosses.At, crosses.Old, crosses.New);
            path.Add(c);
            footprints.Add(null);
            crossable.Add(null);
            endRows.Add(null);
            grounded += NeedsGround(c) ? 1 : 0;
            ground = null;
            times.Add(0);
            exitKmh.Add(0);
            flying.Add(false);
            metres.Add(0);
            runUps.Add(null);
            counted.Add((0, 0));
            foreach (var cell in c.Placed.Cells)
                if (!solid.TryAdd(cell, path.Count - 1))
                    shared.Add(cell);
            NoteEdges(c, add: true);
            NoteRing(c, add: true);
            return true;
        }

        /// <summary>Puts another block in place of path piece <paramref name="at"/> (a straight that becomes a crossing, issue #41).</summary>
        private void Swap(int at, Candidate from, Candidate to)
        {
            grounded += (NeedsGround(to) ? 1 : 0) - (NeedsGround(from) ? 1 : 0);
            footprints[at] = null;
            foreach (var cell in from.Placed.Cells)
                solid.Remove(cell);
            foreach (var cell in to.Placed.Cells)
                solid[cell] = at;
            path[at] = to;
        }

        private bool Pop()
        {
            footprints.RemoveAt(footprints.Count - 1);
            grounded -= NeedsGround(path[^1]) ? 1 : 0;
            ground = null;
            foreach (var cell in path[^1].Placed.Cells)
                if (solid.TryGetValue(cell, out var owner) && owner == path.Count - 1)
                    solid.Remove(cell);
                else
                    shared.Remove(cell);
            var crosses = path[^1].Crosses;
            NoteEdges(path[^1], add: false);
            NoteRing(path[^1], add: false);
            path.RemoveAt(path.Count - 1);
            crossable.RemoveAt(crossable.Count - 1);
            endRows.RemoveAt(endRows.Count - 1);
            if (crosses is { } undo)
                Swap(undo.At, undo.New, undo.Old);
            times.RemoveAt(times.Count - 1);
            exitKmh.RemoveAt(exitKmh.Count - 1);
            flying.RemoveAt(flying.Count - 1);
            metres.RemoveAt(metres.Count - 1);
            runUps.RemoveAt(runUps.Count - 1);
            counted.RemoveAt(counted.Count - 1);
            return false;
        }
    }
}
