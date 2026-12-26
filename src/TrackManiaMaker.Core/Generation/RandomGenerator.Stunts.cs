using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Generation;

public static partial class RandomGenerator
{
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
    /// One turnaround in <see cref="TurnaroundRampRarity"/> drops the car onto a small ramp (issue #25, decision 208; 46 of the user's 181
    /// driven ones), and of those one in <see cref="TurnaroundRingRarity"/> (catch 1, 2 wide) has a ring checkpoint after it (4 of 16, 1 of 30).
    /// </summary>
    private const int TurnaroundRampRarity = 4;
    private static readonly int[] TurnaroundRingRarity = [4, 30];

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

    /// <summary>
    /// How often a gap loop driven up shows the up arrow where it fits (task L2, decision 190): the user's replays drive 25 of 50
    /// gap loops up with an arrow, nearly all where the wall under the gap is 2 or more high (17 of 20 there); the arrow fits
    /// 36 of the 64 weights of <see cref="GapClimbs"/>, so 8 in 9 of those make about half of all.
    /// </summary>
    private const int GapArrowWeight = 8, GapPlainWeight = 1;

    /// <summary>Offset of the gap loop arrows' random stream from the seed (task L2), as the rings' (task 9.17).</summary>
    private const long ArrowStream = 0x4152_524F_0000L;

    /// <summary>The straight cells a lane-swap loop's area has before and after it (task 10.7a).</summary>
    private const int MinLoopStraight = 1, MaxLoopStraight = 4;

    /// <summary>A type's <see cref="TrackType.UTurns"/> is rolled in steps of one in this many.</summary>
    private const int UTurnChances = 10_000;

    private sealed partial class Walk
    {
        /// <summary>
        /// The wall of a walled turn (task 10.5, decision 142) for a car arriving at <paramref name="kmh"/>,
        /// or null (most turns): the type's weight of the area's quarter pipe against the area's own, and
        /// only for a car fast enough for it (each radius's minimum entry speed, task 10.5f: radius 2 from ~321 km/h, 3 from
        /// ~439); the radius by how often the user's maps build each of those; the wall's height by how often they build
        /// corners of that radius that high (of those the area's walls and corners can stack).
        /// No random number is drawn for a type without the pipe. <paramref name="turnAway"/>: the car can take a turn on the
        /// floor after it (a radius-2 smooth 180° needs one). <paramref name="turnBack"/> (task 11.6, room is short): always a smooth 180° or a
        /// turnaround, whatever the type weighs the pipe.
        /// </summary>
        private (int Height, int Radius, bool UTurn, int Turnaround, int Catch)? PickWall(CatalogArea area, double kmh, bool turnAway, bool turnBack = false)
        {
            if (area.Stunt is not { } stunt)
                return null;
            var weight = WeightOf(stunt.Pipe.Id);
            if (weight <= 0 || !turnBack && !Roll(area, weight))
                return null;
            // Half the walled turns are a smooth 180° (task 10.5d), or as many as the type says (decision 235), a third of those
            // a turnaround (task 10.10) where the car is fast enough for it.
            var uturn = turnBack || (type?.UTurns is { } share ? random.Next(UTurnChances) < share / 100 * UTurnChances : random.Next(2) == 1);
            if (uturn && stunt.Top is not null && random.Next(TurnaroundRarity) == 0)
            {
                if (!FastEnough(stunt.Pipe.Id + BlockPhysics.TurnaroundSuffix, kmh))
                    return null;
                return (0, 0, true, PickWeighted(TurnaroundRows, r => r.Weight).Pipes, random.Next(2) + 1);
            }
            // A radius-2 smooth 180° needs a turn on the floor after it (its exit lane touches its entry lane, task 10.5g).
            var radii = (uturn ? UTurnRadii : WallRadii)
                .Where(r => stunt.CornersOf(r.Radius).Count > 0 && FastEnough(Areas.AreaLayouts.WallPhysicsBlock(stunt, r.Radius), kmh) && (!uturn || r.Radius != 2 || turnAway)).ToList();
            if (radii.Count == 0)
                return null;
            var radius = (radii.Count == 1 ? radii[0] : PickWeighted(radii, r => r.Weight)).Radius;
            var walls = (radius == Areas.AreaLayouts.DefaultWallRadius ? WallHeights : WallHeights2)
                .Where(w => Enumerable.Range(1, w.Height).All(h => AreaStunt.Stack(stunt.Walls, h) is not null) && AreaStunt.Stack(stunt.CornersOf(radius), w.Height) is not null).ToList();
            if (walls.Count == 0)
                return null;
            return (PickWeighted(walls, w => w.Weight).Height, radius, uturn, 0, 0);
        }

        /// <summary>Whether a car arriving at <paramref name="kmh"/> is fast enough for a block (its minimum entry speed, with the margin).</summary>
        private bool FastEnough(string blockId, double kmh) =>
            physics.Blocks.GetValueOrDefault(blockId)?.MinEntrySpeed is not { } entry || kmh >= entry * physics.Margins.MinSpeed.Value;

        /// <summary>
        /// A pipe loop for a straight area a car enters at <paramref name="kmh"/>, or null (most). A lane-swap loop (task 10.7a,
        /// decision 156) as before: the type's weight of the area's loop end against the area's own, only for a car fast enough
        /// for it (its minimum entry speed), the side at random, its climb by <see cref="LoopClimbs"/> (those it is fast enough for). Else a gap loop (task
        /// 10.7b, decision 157): the type's weight of the area's gap loop exit pipe against <see cref="GapLoopRarity"/> times
        /// the area's own, driven down (task 10.7c, decision 158) by <see cref="GapDownWeight"/> against <see cref="GapUpWeight"/>,
        /// likewise only fast enough, its climb by <see cref="GapClimbs"/> or <see cref="GapDrops"/> (those the area's walls stack to).
        /// A gap loop driven up shows the up arrow by <see cref="GapArrowWeight"/> against <see cref="GapPlainWeight"/> where it fits
        /// (task L2, decision 190), from its own random stream (a track is laid out as without arrows). No random number is drawn for a kind of loop the type doesn't weigh.
        /// </summary>
        private (AreaLoop Kind, int Climb, bool Arrow)? PickLoop(CatalogArea area, double kmh, int entryY)
        {
            if (area.Stunt is not { Top: { } top } stunt)
                return null;
            bool Fast(string id) => FastEnough(id, kmh);
            var laneWeight = WeightOf(top.Id);
            if (laneWeight > 0 && Roll(area, laneWeight))
            {
                if (!Fast(top.Id))
                    return null;
                var side = random.Next(2) == 0 ? AreaLoop.Left : AreaLoop.Right;
                // A high climb needs more speed (task 10.7e, decision 160): only those the car is fast enough for.
                // The search keeps high climbs readily (they take time), so they weigh a third (decision 161).
                var climbs = LoopClimbs.Where(c => (c.Climb == 0 || AreaStunt.Stack(stunt.Walls, Math.Abs(c.Climb)) is not null)
                    && Fast(Areas.AreaLayouts.LoopPhysicsBlock(top.Id, c.Climb)))
                    .Select(c => (c.Climb, Weight: c.Climb >= Areas.AreaLayouts.HighLoopClimb ? c.Weight : c.Weight * HighClimbRarity)).ToList();
                return (side, PickWeighted(climbs, c => c.Weight).Climb, false);
            }
            var gapWeight = stunt.Gap is { } gapParts ? WeightOf(gapParts.Pipe.Id) : 0;
            if (gapWeight <= 0)
                return null;
            // Driven down (task 10.7c) only where the drop fits (its lower floor at least a level above the ground) and the car
            // is fast enough for it; there gap loops aren't made rarer (few areas lie that high).
            var drops = stunt.Gap!.Ramp is null ? [] : GapDrops.Where(c => entryY + c.Climb > catalog.Grid.GroundY
                && Areas.AreaLayouts.GapDownWallBelow(stunt, -c.Climb) is var below && below >= 0
                && (below == 0 || AreaStunt.Stack(stunt.Walls, below) is not null)).ToList();
            var downFits = drops.Count > 0 && Fast(Areas.AreaLayouts.GapPhysicsBlock(stunt, down: true));
            if (!Roll(area, gapWeight, downFits ? GapDownRarity : GapLoopRarity))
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
            var gapClimb = PickWeighted(gapClimbs, c => c.Weight).Climb;
            var arrow = Areas.AreaLayouts.GapArrowFits(stunt, gapClimb) && arrows.Next(GapArrowWeight + GapPlainWeight) < GapArrowWeight;
            return (AreaLoop.Gap, gapClimb, arrow);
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
            var weight = WeightOf(stunt.Pipe.Id);
            if (weight <= 0 || !Roll(area, weight, PipeRowRarity))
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
            var wall = PickWeighted(walls, w => w.Weight).Height;
            return (step, side ?? (random.Next(2) == 0 ? AreaSide.Left : AreaSide.Right), wall);
        }

        /// <summary>
        /// A turnaround (task 10.10, decisions 169–172) coming back on the <paramref name="turn"/> side, with a row of
        /// <paramref name="row"/> pipes, a catch <paramref name="catchWidth"/> wide and its checkpoint, on a 1-wide band. The lane in
        /// is long enough for the row (a 2-wide catch's stands beside it) and for the car's move onto the row; the lane back for
        /// the row (a 1-wide catch's) or the checkpoint and one more cell. The area ends there, its lane back shorter than its lane
        /// in, so the next piece starts beside the lane in and the track leads away from there (as the user's maps: a drop, a jump,
        /// another wall; a turn away on the floor inside the area at full speed made it too big to fit, decision 172).
        /// Now and then a small ramp at the checkpoint (issue #25, decision 208), or in front of a ring checkpoint where the car is
        /// fast enough for it (<paramref name="kmh"/>) and the ring stands off the ground (the area is entered at <paramref name="entryY"/>).
        /// </summary>
        private void TurnaroundSteps(List<AreaStep> steps, CatalogArea area, int row, int catchWidth, AreaTurn turn, double kmh, int entryY)
        {
            var back = catchWidth == 2 ? Areas.AreaLayouts.TurnaroundGate + 1 + random.Next(4) : row + 1 + random.Next(3);
            var lead = (int)Math.Ceiling(catchWidth == 2 ? Areas.AreaLayouts.TurnaroundLeave : Areas.AreaLayouts.TurnaroundLeaveFar);
            var hop = area.Stunt!.Hop;
            var ramp = hop is not null && random.Next(TurnaroundRampRarity) == 0;
            var ring = ramp && random.Next(TurnaroundRingRarity[catchWidth - 1]) == 0
                && entryY - hop!.RingBelow > catalog.Grid.GroundY && FastEnough(area.Stunt.Pipe.Id + BlockPhysics.TurnaroundRingSuffix, kmh);
            if (ramp && catchWidth == 2)
                back = Math.Max(back, Areas.AreaLayouts.TurnaroundRampRoom);
            steps.Add(new AreaStep(AreaTurn.Straight, Math.Max(Math.Max(row, lead), back + 2) + random.Next(3)));
            steps.Add(new AreaStep(turn, Areas.AreaLayouts.TurnaroundSize, Checkpoint: ring ? hop!.Ring.Id : area.Checkpoints.FirstOrDefault(b => WeightOf(b.Id) > 0)?.Id ?? area.Checkpoints.FirstOrDefault()?.Id,
                Turnaround: row, Catch: catchWidth == 2 ? null : catchWidth, Ramp: ramp ? true : null));
            steps.Add(new AreaStep(AreaTurn.Straight, back));
        }

        /// <summary>
        /// A walled corner turning <paramref name="turn"/> with its quarter pipes along the straights before
        /// and after it, or (half the time) a smooth 180° wallride turning that way: two corner walls side by
        /// side, no wall between them (task 10.5d; the user: "this is better" than two corners joined by a wall,
        /// which the generator no longer lays). The corner is as tight as the band allows; a smooth 180° is its corner walls' size.
        /// </summary>
        private void WalledSteps(List<AreaStep> steps, int wall, int radius, bool uturn, int width, AreaTurn turn, bool shortest = false)
        {
            // A free row steps down one level per pipe to a bare one (task 10.5d): its run reaches that far
            // past its full-height part (a corner's row also holds the 1–2 pipes beside the turn itself);
            // where room is short (task 11.6), the shortest full-height part real maps have.
            int Run() => wall + (shortest ? MinFullWall : random.Next(MinFullWall, MaxFullWall + 1)) - (uturn ? 0 : 1);
            var (runIn, runOut) = (Run(), Run());
            var custom = radius == Areas.AreaLayouts.DefaultWallRadius ? (int?)null : radius;
            steps.Add(new AreaStep(AreaTurn.Straight, runIn));
            steps.Add(uturn
                ? new AreaStep(turn, radius, Wall: wall, RunIn: runIn, RunOut: runOut, UTurn: true, Radius: custom)
                : new AreaStep(turn, width + 1, Wall: wall, RunIn: runIn, RunOut: runOut, Radius: custom));
            // The car drifts back into its lane after the wall (task 10.5d step 4): the straight after it gives it room.
            steps.Add(new AreaStep(AreaTurn.Straight, Math.Max(runOut, Areas.AreaLayouts.WalledRoom)));
        }
    }
}
