using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Generation;

public static partial class RandomGenerator
{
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

    private sealed partial class Walk
    {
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
    }
}
