using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Generation;

public static partial class RandomGenerator
{
    /// <summary>
    /// Everything <see cref="Areas.AreaLayouts.Lay"/> depends on, compared by value (the steps are records). The steps
    /// must not change once they are part of a key.
    /// </summary>
    private readonly struct LayoutKey : IEquatable<LayoutKey>
    {
        private readonly CatalogArea area;
        private readonly int width, shift, hash;
        private readonly List<AreaStep> steps;

        public LayoutKey(CatalogArea area, int width, int shift, List<AreaStep> steps)
        {
            (this.area, this.width, this.shift, this.steps) = (area, width, shift, steps);
            // (the fields that tell most layouts apart; equality compares all of them)
            var h = new HashCode();
            h.Add(width);
            h.Add(shift);
            foreach (var s in steps)
                h.Add(((int)s.Turn, s.Cells, s.Rows ?? s.Bank ?? s.Wall, s.Slope is { } way ? (int)way : -1, s.RunIn, s.RunOut, s.Across, s.Along));
            hash = h.ToHashCode();
        }

        public bool Equals(LayoutKey other)
        {
            if (hash != other.hash || !ReferenceEquals(area, other.area) || width != other.width || shift != other.shift || steps.Count != other.steps.Count)
                return false;
            for (var i = 0; i < steps.Count; i++)
                if (steps[i] != other.steps[i])
                    return false;
            return true;
        }

        public override bool Equals(object? obj) => obj is LayoutKey other && Equals(other);

        public override int GetHashCode() => hash;
    }

    private sealed partial class Walk
    {
        /// <summary>
        /// A few random layouts of <paramref name="area"/>, drawn but not laid out (<see cref="LayOut"/>), for a car arriving at
        /// <paramref name="kmh"/>: a width by the area's weights; straight on (2–6 cells), or a
        /// quarter turn (sometimes two) with a little straight before and after, its size the
        /// smallest the car can take without braking, or a bit wider.
        /// </summary>
        /// <param name="lay">False: only draw them (the walk's random numbers stay the same), return none.</param>
        /// <param name="straightOnly">Return only those a jump can land on (<see cref="Straight"/>: no turn, no
        /// checkpoint); the others are still drawn.</param>
        /// <param name="entryY">The level the area is entered at (the road end before it): a gap loop is driven down only where its drop fits above the ground.</param>
        /// <param name="ahead">Cells from the road end the area starts at to the map's edge (task 11.6): fewer than a turn on the
        /// floor and the run after a walled turn need, and half the layouts are drawn as a smooth 180° or a turnaround
        /// (<see cref="PickWall"/>), its walls run as short as real maps run them.</param>
        /// <param name="braking">How much slower (km/h) than the entry speed a patient spot's flat turns may make the car (<see cref="PatientBraking"/>).</param>
        private List<(int Width, List<AreaStep> Steps, int Shift)> DrawLayouts(CatalogArea area, double kmh, bool lay, bool straightOnly = false, int entryY = int.MaxValue,
            int ahead = int.MaxValue, double braking = 0)
        {
            var fit = TurnFit(patient ? Math.Max(Math.Min(kmh, PatientTurnKmh) + AreaSpeedHeadroomKmh, kmh - braking) : kmh + AreaSpeedHeadroomKmh);
            var cramped = ahead < (fit ?? MaxTurnCells) + Areas.AreaLayouts.WalledRoom;
            var widthBefore = WidthBefore();
            // A stunt's lanes are 1–2 cells wide: none right after a wide area, unless the car must turn back (decision 213).
            var wide = widthBefore > UsualWidth(area) + WidthStep;
            var wanted = new List<(int Width, List<AreaStep> Steps, int Shift)>();
            for (var k = 0; k < AreaLayoutsPerPick; k++)
            {
                var width = PickWidth(area, widthBefore);
                var steps = new List<AreaStep>();
                var banked = false;
                var turnBack = cramped && k % 2 == 0;
                var kind = turnBack ? 1 + random.Next(2) : random.Next(3);
                var turn = kind == 1 ? AreaTurn.Left : AreaTurn.Right;
                // A walled turn (task 10.5): a corner ridden on the wall, or a U-turn of two; no grip
                // limit there, so also when the car is too fast for a turn on the floor.
                var wall = kind != 0 && (!wide || turnBack) ? PickWall(area, kmh, turnAway: fit is not null, turnBack) : null;
                var straightArea = wall is null && (kind == 0 || fit is null);
                // A pipe loop (lane-swap, task 10.7a, or gap, task 10.7b) in a straight area: its lanes are 1 cell wide.
                var loop = straightArea && !wide ? PickLoop(area, kmh, entryY) : null;
                // A turnaround's area ends with its lane back, shorter than its lane in: nothing is added after it (task 10.10).
                var turnaround = wall is { Turnaround: > 0 };
                if (loop is { } pipeLoop)
                {
                    width = 1;
                    steps.Add(new AreaStep(AreaTurn.Straight, random.Next(MinLoopStraight, MaxLoopStraight + 1)));
                    steps.Add(new AreaStep(AreaTurn.Straight, Areas.AreaLayouts.LoopCells, Loop: pipeLoop.Kind, Climb: pipeLoop.Climb == 0 ? null : pipeLoop.Climb,
                        Arrow: pipeLoop.Arrow ? true : null));
                    steps.Add(new AreaStep(AreaTurn.Straight, random.Next(MinLoopStraight, MaxLoopStraight + 1)));
                }
                else if (wall is { Turnaround: > 0 } around)
                {
                    width = 1;
                    TurnaroundSteps(steps, area, around.Turnaround, around.Catch, turn, kmh, entryY);
                }
                else if (wall is not null)
                {
                    // Walled turns run along lanes 2 cells wide (decision 145); a radius-2 smooth 180°'s are 1 wide (task 10.5g).
                    width = wall.Value.UTurn && wall.Value.Radius == 2 ? 1 : Areas.AreaLayouts.WalledWidth;
                    WalledSteps(steps, wall.Value.Height, wall.Value.Radius, wall.Value.UTurn, width, turn, shortest: turnBack);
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
                    // A banked turn (decision 110) is a hairpin, its outside banked where the two quarter turns meet, the
                    // line crossing the bank as it turns, or a curve, banked where it ends or starts (decision 231), the
                    // line's move off or onto the bank bending no tighter than the turn. The line runs low on the bank,
                    // a turbo or checkpoint on the first slope straight, the band centred on it (decision 214).
                    // No braking for it, unlike a patient spot's flat turns: sized for the speed the car reaches in it.
                    var bankFit = TurnFit(kmh + BankSpeedHeadroomKmh);
                    banked = PickBank(area) && bankFit is not null;
                    var bank = banked;
                    var (turbo, gate) = bank ? PickOnBank(area, turn) : (null, null);
                    int? rows = null, runIn = null, runOut = null;
                    if (bank)
                    {
                        size = bankFit!.Value + BankWidening[random.Next(BankWidening.Length)];
                        rows = (turbo ?? gate) is null ? PickCount(BankLineRows) : 1;
                        rows = Math.Min(Areas.AreaLayouts.MaxSideRows, rows.Value + 1 + (width - 1) / 2);
                        var shape = PickCount(BankShapes);
                        var run = LaneChangeCells(Areas.AreaLayouts.BankClear(rows.Value), Math.Max(size, width + 1));
                        (runIn, runOut) = (shape == 3 ? run : null, shape == 2 ? run : null);
                    }
                    var hairpin = bank && (runIn ?? runOut) is null;
                    var (across, along) = turbo is null ? (null, null) : BankTurboShape(rows!.Value);
                    steps.Add(new AreaStep(turn, Math.Max(size, width + 1), Floor: turbo, Checkpoint: gate, Bank: rows, Across: across, Along: along,
                        RunIn: runIn, RunOut: runOut));
                    AddStraight(steps, random.Next(3));
                    if (hairpin || (!bank && random.Next(4) == 0))
                    {
                        steps.Add(new AreaStep(hairpin ? turn : random.Next(2) == 0 ? AreaTurn.Left : AreaTurn.Right, Math.Max(hairpin ? size : size + random.Next(3), width + 1)));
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
                        AddAfterTurns(steps, StripStep(strip, width, SingleStripRows.Length));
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
                        steps[first] = steps[first] with { Cells = Math.Max(Math.Max(steps[first].Cells, width + rows + 2), crest), Slope = way, Rows = rows };
                    }
                    else
                    {
                        var slope = straight || turning
                            ? new AreaStep(AreaTurn.Straight, random.Next(MinSlopeRows, MaxSlopeRows + 1), Slope: way)
                            : Sideways(width, fit, way);
                        AddStep(steps, slope, anywhere: !turning);
                    }
                }
                // A checkpoint on the line (decision 104), as often as the type weighs the checkpoint
                // blocks against the area: anywhere in a straight area, else after the turns.
                if (loop is null && !turnaround && Pick(area.Checkpoints, area) is { } checkpoint)
                {
                    AddStep(steps, new AreaStep(AreaTurn.Straight, 1, Checkpoint: checkpoint), anywhere: straightArea);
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
                // A banked turn's is centred: at the band's edge drivers would pass its turbo or checkpoint on the inside (decision 214).
                foreach (var shift in banked ? [0] : new[] { 0, min, max }.Distinct())
                    wanted.Add((width, steps, shift));
            }
            return wanted;
        }

        /// <summary>
        /// The layout of <paramref name="steps"/>, or null when it can't be laid out. A banked turbo too long for the
        /// line's stay in its row gets shorter (decision 123). Kept in <c>laidOut</c>, which every start spot's search
        /// shares: laying out uses no random numbers, so it doesn't matter which one lays it out first. Not split over
        /// the machine's cores: the searches of the other start spots keep those busy (decision 201).
        /// </summary>
        private AreaLayout? LayOut(CatalogArea area, int width, List<AreaStep> steps, int shift)
        {
            for (var tried = steps; ;)
            {
                var key = new LayoutKey(area, width, shift, tried);
                if (!laidOut.TryGetValue(key, out var layout))
                    layout = laidOut.GetOrAdd(key, Areas.AreaLayouts.Lay(area, width, tried, shift).Layout);
                if (layout is not null || tried.FindIndex(s => s.Along > 1) is not (>= 0 and var i))
                    return layout;
                tried = [.. tried];
                tried[i] = tried[i] with { Along = tried[i].Along - 1 == 1 ? null : tried[i].Along - 1 };
            }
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
            return new AreaStep(AreaTurn.Straight, PickCount(rowWeights, maxRows), strip, Across: across < width ? across : null);
        }

        /// <summary>
        /// A strip block for one layout of <paramref name="area"/>, or null (most layouts): the
        /// strips' type weights against the area's own, e.g. a turbo 300 to an area 3000 → one in 10.
        /// </summary>
        private string? PickStrip(CatalogArea area) => Pick(area.Strips, area);

        /// <summary>
        /// One of <paramref name="blocks"/> (an area's strips or checkpoints) for one layout of
        /// <paramref name="area"/>, or null: their type weights against the area's own.
        /// </summary>
        private string? Pick(IReadOnlyList<CatalogBlock> blocks, CatalogArea area)
        {
            // As TryPickAgainst over the blocks with a weight above 0, without the lists.
            var total = 0;
            foreach (var b in blocks)
                if (WeightOf(b.Id) is var w and > 0)
                    total += w;
            if (total == 0)
                return null;
            var pick = random.Next(Math.Max(total, WeightOf(area.Id)));
            foreach (var b in blocks)
                if (WeightOf(b.Id) is var w and > 0)
                {
                    if (pick < w)
                        return b.Id;
                    pick -= w;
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
            var weight = new[] { slope.Start, slope.Straight, slope.End }.Sum(b => WeightOf(b.Id));
            if (weight == 0 || !Roll(area, weight))
                return null;
            return random.Next(2) == 0 ? AreaSlopeWay.Up : AreaSlopeWay.Down;
        }

        /// <summary>
        /// Whether one turn of a layout of <paramref name="area"/> is banked (most aren't): the
        /// type's weight of the bank's top wall against the area's own (decision 110).
        /// </summary>
        private bool PickBank(CatalogArea area)
        {
            if (area.Slope?.Border.Top is not { } top)
                return false;
            var weight = WeightOf(top.Id);
            return weight > 0 && Roll(area, weight);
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
            // As TryPickAgainst over the turbos, then the checkpoints, that tilt the right way and have a weight above 0.
            var total = 0;
            for (var pass = 0; pass < 2; pass++)
                foreach (var b in pass == 0 ? bank.Turbos : bank.Checkpoints)
                    if (WeightOf(b.Id) is var w and > 0 && Areas.AreaLayouts.BankDirection(bank, b, uphill, Direction.North) is not null)
                        total += w;
            if (total == 0)
                return (null, null);
            var pick = random.Next(Math.Max(total, WeightOf(top.Id)));
            for (var pass = 0; pass < 2; pass++)
                foreach (var b in pass == 0 ? bank.Turbos : bank.Checkpoints)
                    if (WeightOf(b.Id) is var w and > 0 && Areas.AreaLayouts.BankDirection(bank, b, uphill, Direction.North) is not null)
                    {
                        if (pick < w)
                            return pass == 1 ? (null, b.Id) : (b.Id, null);
                        pick -= w;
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
            var along = PickCount(allRows ? AllRowsBankAlong : OneRowBankAlong);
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

        private static void AddStraight(List<AreaStep> steps, int cells)
        {
            if (cells > 0)
                steps.Add(new AreaStep(AreaTurn.Straight, cells));
        }

        /// <summary><paramref name="step"/> anywhere among the <paramref name="steps"/> (a straight area), else after the turns, with up to a cell of straight after it.</summary>
        private void AddStep(List<AreaStep> steps, AreaStep step, bool anywhere)
        {
            if (anywhere)
                steps.Insert(random.Next(steps.Count + 1), step);
            else
                AddAfterTurns(steps, step);
        }

        private void AddAfterTurns(List<AreaStep> steps, AreaStep step)
        {
            steps.Add(step);
            AddStraight(steps, random.Next(2));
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

        /// <summary>
        /// A width drawn by the area's weights, at most <see cref="WidthStep"/> from the area before it
        /// (<paramref name="before"/>; null = the track's first, any width); from a narrower one (a stunt's lanes) also
        /// straight back up to the usual width (decision 213).
        /// </summary>
        private int PickWidth(CatalogArea area, int? before)
        {
            if (before is not { } width)
                return PickWeighted(area.WidthWeights, w => w.Value).Key;
            var most = Math.Max(width + WidthStep, UsualWidth(area));
            return PickWeighted(area.WidthWeights.Where(w => w.Key >= width - WidthStep && w.Key <= most), w => w.Value).Key;
        }

        /// <summary>The width of the last area on the track so far, whatever lies after it; null = none yet.</summary>
        private int? WidthBefore() => path.FindLast(c => c.Layout is not null)?.Layout!.Width;

        /// <summary>The width <paramref name="area"/> is drawn at most often.</summary>
        private static int UsualWidth(CatalogArea area) => area.WidthWeights.MaxBy(w => w.Value).Key;

        /// <summary>The track type's weight of a block, prefab or area (0: the type doesn't list it, or there is no type).</summary>
        private int WeightOf(string id) => type?.Weight(id) ?? 0;

        /// <summary>
        /// Whether a part of <paramref name="weight"/> is drawn against <paramref name="area"/>'s own weight (times
        /// <paramref name="rarity"/>), e.g. a turbo 300 to an area 3000 → one in 10.
        /// </summary>
        private bool Roll(CatalogArea area, int weight, int rarity = 1) => random.Next(rarity * Math.Max(weight, WeightOf(area.Id))) < weight;

        /// <summary>One of <paramref name="items"/>, each drawn in proportion to its weight (integers only, so the same everywhere); one random number.</summary>
        private T PickWeighted<T>(IEnumerable<T> items, Func<T, int> weight)
        {
            var pick = random.Next(items.Sum(weight));
            foreach (var item in items)
            {
                if (pick < weight(item))
                    return item;
                pick -= weight(item);
            }
            throw new InvalidOperationException("Unreachable: the weights add up.");
        }

        /// <summary>A count from 1, drawn by <paramref name="weights"/> (the first for 1, …); only the first <paramref name="most"/> count.</summary>
        private int PickCount(int[] weights, int most = int.MaxValue)
        {
            var n = Math.Min(most, weights.Length);
            var total = 0;
            for (var i = 0; i < n; i++)
                total += weights[i];
            var pick = random.Next(total);
            for (var i = 0; i < n; i++)
            {
                if (pick < weights[i])
                    return i + 1;
                pick -= weights[i];
            }
            throw new InvalidOperationException("Unreachable: the weights add up.");
        }

        /// <summary>
        /// One of <paramref name="items"/> by their weights against <paramref name="against"/> (the weight of what they stand
        /// for, as the area's own): a draw beyond them picks none. No random number is drawn without items.
        /// </summary>
        private bool TryPickAgainst<T>(List<T> items, Func<T, int> weight, int against, out T picked)
        {
            picked = default!;
            var total = items.Sum(weight);
            if (total == 0)
                return false;
            var pick = random.Next(Math.Max(total, against));
            foreach (var item in items)
            {
                if (pick < weight(item))
                {
                    picked = item;
                    return true;
                }
                pick -= weight(item);
            }
            return false;
        }
    }
}
