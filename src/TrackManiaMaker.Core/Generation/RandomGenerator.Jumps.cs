using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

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
            double g = physics.Gravity, cellWidth = physics.CellWidth, drag = physics.AirDrag?.Value ?? 0;
            var margin = physics.Margins.JumpSpeed.Value;
            var steepest = physics.Margins.LandingAngle.Value + JumpEstimateSlack;
            var exits = TrackPath.Exits(last.Placed, last.Entry).ToList();
            // After a ring (task 9.17) the car is still on the flight from the piece before it.
            var from = Takeoff(last);
            var speed = from.Kmh / PhysicsTable.KmhPerMs;
            // The quick estimate's answer per road end left, gap, landing level and kind of road end landed on: the
            // same for every piece and spot tried with those.
            // (0 = not asked yet, 1 = reached, 2 = not; by road end left, kind of road end, gap and level)
            const int Levels = MaxDropLevels + MaxClimbLevels + 1, Spots = (MaxGapCells + 1) * Levels;
            var reached = new List<byte[]?>();
            // (an area's layout is given by its number in drawn: it is only laid out when the search gets to a landing on it, decision 201)
            var options = new List<(CatalogBlock? Block, PrefabVariant? Variant, int Drawn, Direction Direction, WorldConnector Entry, WorldConnector Exit, GridCell Target, int Dy)>();
            foreach (var part in order)
            {
                options.Clear();
                var drawn = part.Area is { } area
                    ? DrawLayouts(area, exitKmh[^1], exits.Any(e => catalog.IntoAir(e.Type) || catalog.Fits(e.Type, area.ConnectorType)), straightOnly: true, entryY: MaxOrUnbounded(exits.Select(e => e.Cell.Y)))
                    : [];
                List<(CatalogBlock? Block, PrefabVariant? Variant, int Drawn)> shapes = part.Area is null
                    ? [.. part.Shapes.Select(s => ((CatalogBlock?)s.Shape, s.Variant, -1))]
                    : [.. Enumerable.Range(0, drawn.Count).Select(j => ((CatalogBlock?)null, (PrefabVariant?)null, j))];
                foreach (var (block, variant, number) in shapes)
                for (var x = 0; x < exits.Count; x++)
                {
                    var exit = exits[x];
                    // (a launching block throws the car up when left through its upper road end, decision 105)
                    var (takeoff, h0, g0, before) = from.Exit is { } origin
                        ? (origin, from.H0, from.G0, Cells(origin, exit) * cellWidth)
                        : (exit, TakeoffEnd(last, exit).H0, TakeoffEnd(last, exit).G0, 0.0);
                    // (off a plain road end the landing is the same kind of road; off a lip, or a ring after one, any)
                    var air = catalog.IntoAir(takeoff.Type);
                    var lip = catalog.IntoAir(exit.Type);
                    var facing = Placement.Opposite(exit.Side);
                    foreach (var (direction, entry, kind) in block is null ? AreaLandings(part.Area!) : Landings(block, variant))
                    {
                        if (entry.Side != facing || (!air && !catalog.Fits(takeoff.Type, entry.Type)))
                            continue;
                        var slot = kind * exits.Count + x;
                        while (reached.Count <= slot)
                            reached.Add(null);
                        var known = reached[slot] ??= new byte[Spots];
                        var target = exit.Target;
                        for (var k = 0; k <= MaxGapCells; k++, target = Placement.Neighbour(target, exit.Side))
                        for (var dy = -MaxDropLevels; dy <= MaxClimbLevels; dy++)
                        {
                            if (k == 0 && dy == 0 && !lip)
                                continue;
                            ref var reaches = ref known[k * Levels + dy + MaxDropLevels];
                            if (reaches == 0)
                                reaches = Reaches(k, entry with { Cell = target with { Y = target.Y + dy } }) ? (byte)1 : (byte)2;
                            if (reaches == 1)
                                options.Add((block, variant, number, direction, entry, exit, target, dy));
                        }
                    }

                    // The quick estimate: reached at the margin's share of the speed, and the car comes
                    // down on the entry's road about as steeply as a clean landing allows.
                    bool Reaches(int cells, WorldConnector entry)
                    {
                        var d = before + cells * cellWidth;
                        var h1 = DrivingLine.EndHeight(entry, physics);
                        if (speed * margin < SpeedSimulation.JumpSpeed(h0, g0, d, h1, g, drag) - 1e-9)
                            return false;
                        // Where it comes down to the entry's height, and how steeply.
                        var air = AirPath.Of(speed, g0, physics);
                        var x = Math.Max(air.Down(h1 - h0), d);
                        var slope = air.VerticalSpeed(x) / air.HorizontalSpeed(x);
                        var angle = (PortableMath.Atan(-slope) - PortableMath.Atan(DrivingLine.EndGrade(entry, physics))) * 180 / Math.PI;
                        return angle <= steepest;
                    }

                }
                random.Shuffle(options);
                // (a landing is only placed when it is asked for: most are never looked at)
                for (var i = 0; i < options.Count; i++)
                {
                    var (block, variant, number, direction, entry, exit, target, dy) = options[i];
                    // The cell the landing is entered in is off the map or taken: it can't fit (as Fits would find, with more work).
                    var entered = new GridCell(target.X, target.Y + dy, target.Z);
                    if ((!InMap(entered) || solid.ContainsKey(entered)) && !entersOutside.Contains(entry))
                        continue;
                    AreaLayout? layout = null;
                    if (block is null)
                    {
                        if (!ReachFits(part.Area!, drawn[number], exit, entered))
                            continue;
                        var (width, steps, shift) = drawn[number];
                        layout = LayOut(part.Area!, width, steps, shift);
                        if (layout is null)
                            continue;
                        (block, variant) = (layout.Shape, layout.Variant);
                        entry = Place(block, 0, 0, 0, direction).Connectors[entry.Index];
                    }
                    var piece = PieceOf(part, block, variant, layout, target.X - entry.Cell.X, target.Y + dy - entry.Cell.Y, target.Z - entry.Cell.Z, direction);
                    var placed = Place(block, piece.X, piece.Y, piece.Z, piece.Direction);
                    yield return Shaped(block, variant, layout, piece, placed, placed.Connectors[entry.Index], jump: true);
                }
            }
        }

        private readonly List<(string Type, Incline Incline)> endKinds = [];

        // Road ends that lie in a cell their shape doesn't fill (none in today's data): the entered cell says nothing about those.
        private readonly HashSet<WorldConnector> entersOutside = new(ReferenceEqualityComparer.Instance);

        // Each block's, prefab variant's and area's landings (by reference: the variant, or the block without one).
        private readonly Dictionary<object, List<(Direction Direction, WorldConnector Entry, int Kind)>> landings = new(ReferenceEqualityComparer.Instance);

        /// <summary>The ways a jump can land on a block or prefab variant, wherever it lies (<see cref="LandingsOf"/>), worked out once.</summary>
        private List<(Direction Direction, WorldConnector Entry, int Kind)> Landings(CatalogBlock block, PrefabVariant? variant)
        {
            if (!landings.TryGetValue((object?)variant ?? block, out var found))
                landings[(object?)variant ?? block] = found = LandingsOf(block, variant);
            return found;
        }

        /// <summary>
        /// The ways a jump can land on a straight layout of <paramref name="area"/>, whatever its steps: turned each way, through
        /// its entry (its cell, which depends on the layout, is left at the origin).
        /// </summary>
        private List<(Direction Direction, WorldConnector Entry, int Kind)> AreaLandings(CatalogArea area)
        {
            if (!landings.TryGetValue(area, out var found))
                landings[area] = found = [.. Directions.Select(d => (d,
                    new WorldConnector(0, new GridCell(0, 0, 0), Placement.Turn(Direction.South, (int)d), area.ConnectorType, ConnectorFlow.In, Incline.Flat),
                    KindOf(area.ConnectorType, Incline.Flat)))];
            return found;
        }

        /// <summary>The number of a kind of road end (type and incline): all the flight estimate reads of it.</summary>
        private int KindOf(string type, Incline incline)
        {
            var kind = endKinds.IndexOf((type, incline));
            if (kind < 0)
            {
                kind = endKinds.Count;
                endKinds.Add((type, incline));
            }
            return kind;
        }

        /// <summary>
        /// The ways a jump can land on a shape, wherever it lies: turned each way, each road end (of the shape at the origin)
        /// it can be entered by with the road running straight on from there, or the finish.
        /// </summary>
        private List<(Direction Direction, WorldConnector Entry, int Kind)> LandingsOf(CatalogBlock block, PrefabVariant? variant)
        {
            var found = new List<(Direction, WorldConnector, int)>();
            foreach (var direction in block.Directions)
            {
                var atOrigin = Place(block, 0, 0, 0, direction);
                foreach (var entry in atOrigin.Connectors)
                {
                    if (!Enterable(block, entry))
                        continue;
                    var shape = new Candidate(block, variant, new SpecPiece { X = 0, Y = 0, Z = 0, Direction = direction }, atOrigin, entry);
                    if (Straight(shape) || block.Role == BlockRole.Finish)
                    {
                        if (!atOrigin.Cells.Contains(entry.Cell))
                            entersOutside.Add(entry);
                        found.Add((direction, entry, KindOf(entry.Type, entry.Incline)));
                    }
                }
            }
            return found;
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
            var exit = ExitTo(origin, last);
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
            GridCell.FlatDistance(a.Target, b.Target);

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
                                    var rel = h0 + AirPath.Of(speed * share, g0, physics).Height(d) - opening;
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
