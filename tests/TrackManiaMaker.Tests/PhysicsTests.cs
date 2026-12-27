using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>The Stadium physics table and a way to write tracks as a chain of blocks.</summary>
public static class PhysicsTestData
{
    public static PhysicsTable Table { get; } =
        PhysicsJson.LoadForEnvironment(TestData.PathTo("data", "physics"), Stadium);

    /// <summary>
    /// A track from the start at (16, 1, 2) facing North, then each block joined to the
    /// previous one through its connector <c>entry</c> (so a curve turns one way or the other).
    /// </summary>
    public static TrackSpec Chain(params (string Block, int Entry)[] blocks)
    {
        var start = Piece("road-start", 16, 1, 2);
        var pieces = new List<SpecPiece> { start };
        var placed = Placement.Place(Stadium.Find("road-start")!, start);
        WorldConnector? entered = null;
        foreach (var (id, entryIndex) in blocks)
        {
            var exit = TrackPath.Exits(placed, entered).Single();
            var block = Stadium.Find(id)!;
            var found = false;
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var local = Placement.Place(block, 0, 0, 0, direction).Connectors[entryIndex];
                if (local.Side != Placement.Opposite(exit.Side))
                    continue;
                var piece = Piece(id, exit.Target.X - local.Cell.X, exit.Target.Y - local.Cell.Y, exit.Target.Z - local.Cell.Z, direction);
                pieces.Add(piece);
                placed = Placement.Place(block, piece);
                entered = placed.Connectors[entryIndex];
                found = true;
                break;
            }
            Assert.True(found, $"{id} can't be entered through connector {entryIndex}");
        }
        return Spec(pieces);
    }

    public static (string, int) S => ("road-straight", 0);

    public static (string, int)[] Straights(int n) => [.. Enumerable.Repeat(S, n)];

    public static SpeedProfile Simulate(TrackSpec spec, PhysicsTable? table = null) =>
        TrackPhysics.Simulate(spec, Stadium, table ?? Table) ?? throw new InvalidOperationException("not drivable");

    /// <summary>The run over the first <paramref name="pieces"/> pieces of a track (prefabs and areas too), which needs no finish; null when they don't join.</summary>
    public static SpeedProfile? SimulateStart(TrackSpec spec, int pieces)
    {
        var (blocks, variants, context) = Start(spec, pieces);
        return TrackPhysics.Simulate(blocks, context.Placed, context.Path, Table, variants);
    }

    /// <summary>The same as the generator runs it: only if <paramref name="worthIt"/>, given the metres driven on each piece, says so (else null).</summary>
    public static SpeedProfile? SimulateStartIf(TrackSpec spec, int pieces, Func<ReadOnlySpan<double>, bool> worthIt)
    {
        var (blocks, variants, context) = Start(spec, pieces);
        if (context.Path.Links.Any(l => l is null))
            return null;
        var ends = blocks.Select((_, i) => (i > 0 ? context.Path.Links[i - 1]!.Entry : (WorldConnector?)null, i < pieces - 1 ? context.Path.Links[i]!.Exit : (WorldConnector?)null)).ToList();
        return TrackPhysics.SimulateIf(worthIt, blocks, ends, Table, 0, variants, TrackPhysics.Solid(context.Placed), null);
    }

    private static (List<CatalogBlock> Blocks, List<PrefabVariant?> Variants, ValidationContext Context) Start(TrackSpec spec, int pieces)
    {
        var start = spec with { Pieces = [.. spec.Pieces.Take(pieces)] };
        var variants = start.Pieces.Select(p => p.Prefab is { } id ? TestData.Prefabs.Find(id)!.Resolve(p.Params).Variant!.Placed(p)
            : p.Area is not null ? AreaLayouts.Resolve(p, Stadium).Variant : null).ToList();
        var blocks = start.Pieces.Select((p, i) => variants[i]?.Shape ?? Stadium.Find(p.Block!)!).ToList();
        return (blocks, variants, new ValidationContext(start, Stadium, [.. blocks], variants, Table));
    }

    public static ValidationResult ValidateWithPhysics(TrackSpec spec, PhysicsTable? table = null, PrefabLibrary? prefabs = null) =>
        TrackValidator.Validate(spec, Stadium, prefabs, table ?? Table);

    /// <summary>The spec with every area step's floor (its turbos) taken off: the car stays slower.</summary>
    public static TrackSpec WithoutTurbos(this TrackSpec spec) => spec with
    {
        Pieces = [.. spec.Pieces.Select(p => p.Path is null ? p : p with { Path = [.. p.Path.Select(s => s with { Floor = null })] })],
    };

    /// <summary>
    /// The seconds that the car's real path over <paramref name="blockId"/> (its wall path: longer than the line) adds to the
    /// track's time: the time with the physics table as is, less the time without that block's wall path.
    /// </summary>
    public static double WallPathSeconds(TrackSpec spec, PrefabLibrary prefabs, string blockId)
    {
        var shortPath = Table with
        {
            Blocks = Table.Blocks.ToDictionary(b => b.Key, b => b.Key == blockId ? b.Value with { WallPath = null } : b.Value),
        };
        return ValidateWithPhysics(spec, prefabs: prefabs).Profile!.Seconds - ValidateWithPhysics(spec, shortPath, prefabs).Profile!.Seconds;
    }
}

public class PhysicsTests
{
    private static readonly (string, int) Finish = ("road-finish", 0);

    /// <summary>A climb, a crest and the way back down to the ground (all joints smooth).</summary>
    private static readonly (string, int)[] Hill =
    [
        ("road-slope-long-start", 0), ("road-slope-straight", 0), ("road-slope-crest", 0),
        ("road-slope-straight", 1), ("road-slope-long-start", 1),
    ];

    [Fact]
    public void StadiumTable_Loads()
    {
        var t = PhysicsTestData.Table;

        Assert.Equal("Stadium", t.Environment);
        Assert.Equal(32, t.CellWidth.Value);
        Assert.Equal(8, t.CellHeight.Value);
        Assert.Equal("measured", t.Gravity.Source);
        Assert.Equal(0, t.Acceleration.Points[0].SpeedKmh);
        Assert.All(t.Acceleration.Points.Where(p => p.SpeedKmh > 700), p => Assert.Equal("estimate", p.Source));
    }

    [Fact]
    public void Curve_IsInterpolatedAndFlatBeyondTheEnds()
    {
        var curve = new PhysicsCurve([new CurvePoint(0, 10, "estimate"), new CurvePoint(100, 0, "estimate")]);

        Assert.Equal(10, curve.At(-5));
        Assert.Equal(5, curve.At(50), 9);
        Assert.Equal(0, curve.At(500));
    }

    [Fact]
    public void StraightTrack_Accelerates_AndItsLengthIsTheRoad()
    {
        var profile = PhysicsTestData.Simulate(PhysicsTestData.Chain([.. PhysicsTestData.Straights(10), Finish]));

        var t = PhysicsTestData.Table;
        Assert.InRange(profile.Metres, t.StartRun + 10 * 32 + t.FinishRun - 1, t.StartRun + 10 * 32 + t.FinishRun + 1);
        Assert.Empty(profile.Problems);
        Assert.Empty(profile.Flights);
        for (var i = 1; i < profile.Pieces.Count; i++)
            Assert.True(profile.Pieces[i].EntryKmh > profile.Pieces[i - 1].EntryKmh);
        // 15.8 m/s² at the start: 100 km/h takes a little under 2 s, 350 m about 7.5 s.
        Assert.InRange(profile.Seconds, 6.5, 9);
    }

    [Theory]
    [InlineData("road-curve-gt2", 48)]
    [InlineData("road-corner", 16)]
    public void WithoutSmoothing_CurvesTurnOnTheirCentreLine(string curve, double radius)
    {
        // (without the measured speeds of the GT curves, decision 211, which replace the formula)
        var table = PhysicsTestData.Table with
        {
            LineSmoothing = new PhysicsValue(0, "estimate"),
            Blocks = PhysicsTestData.Table.Blocks.Where(b => b.Key != curve).ToDictionary(),
        };
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(3), (curve, 0), .. PhysicsTestData.Straights(3), Finish]);

        var profile = PhysicsTestData.Simulate(spec, table);

        var limit = table.Margins.CurveSpeed * SpeedSimulation.CurveSpeed(table.CornerGrip, radius) * 3.6;
        Assert.Equal(limit, profile.Pieces[4].LimitKmh, 0);
        Assert.True(profile.Pieces[4].MinKmh <= limit + SpeedSimulation.ToleranceKmh);
    }

    /// <summary>Decision 223: a dirt curve is judged by dirt's own grip, the road before and after it by the road's.</summary>
    [Fact]
    public void DirtCurve_IsTakenAtDirtGrip()
    {
        var table = PhysicsTestData.Table with { LineSmoothing = new PhysicsValue(0, "estimate") };
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(3), ("dirt-to-road", 0), ("dirt-curve-gt2", 0), ("dirt-to-road", 1), Finish]);

        var profile = PhysicsTestData.Simulate(spec, table);

        double Limit(PhysicsCurve grip) => table.Margins.CurveSpeed * SpeedSimulation.CurveSpeed(grip, 48) * 3.6;
        var curve = profile.Pieces[5];
        Assert.Equal(Limit(table.CornerGripOn("dirt-curve-gt2")), curve.LimitKmh, 0);
        Assert.True(curve.LimitKmh < Limit(table.CornerGrip) - 10);
        Assert.True(curve.MinKmh <= curve.LimitKmh + SpeedSimulation.ToleranceKmh);
    }

    /// <summary>Decision 223: the car speeds up less on dirt, and on nothing else.</summary>
    [Fact]
    public void Dirt_AcceleratesLessThanRoad()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(2), ("dirt-to-road", 0), .. Enumerable.Repeat(("dirt-straight", 0), 5), ("dirt-to-road", 1), Finish]);
        var asRoad = PhysicsTestData.Table with { Materials = new Dictionary<string, MaterialPhysics>() };

        var (dirt, road) = (PhysicsTestData.Simulate(spec), PhysicsTestData.Simulate(spec, asRoad));

        Assert.Equal(road.Pieces[2].ExitKmh, dirt.Pieces[2].ExitKmh, 6);
        double Gain(SpeedProfile p) => Math.Pow(p.Pieces[8].ExitKmh, 2) - Math.Pow(p.Pieces[4].EntryKmh, 2);
        Assert.InRange(Gain(dirt) / Gain(road), 0.85, 0.95);
        Assert.True(dirt.Seconds > road.Seconds);
    }

    /// <summary>Decision 223: a car cornering hard on dirt slides and loses speed: it leaves the curve slower, on a straight nothing changes.</summary>
    [Fact]
    public void DirtCurve_CostsAcceleration()
    {
        var dirt = PhysicsTestData.Table.Materials["dirt-straight"];
        var table = PhysicsTestData.Table with { LineSmoothing = new PhysicsValue(0, "estimate") };
        var noLoss = table with { Materials = table.Materials.ToDictionary(m => m.Key, _ => dirt with { CorneringLoss = null }) };
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(3), ("dirt-to-road", 0), ("dirt-straight", 0), ("dirt-curve-gt2", 0), ("dirt-to-road", 1), Finish]);

        var (with, without) = (PhysicsTestData.Simulate(spec, table), PhysicsTestData.Simulate(spec, noLoss));

        Assert.Equal(without.Pieces[5].ExitKmh, with.Pieces[5].ExitKmh, 6);
        Assert.True(with.Seconds > without.Seconds);
        Assert.Equal(0, dirt.CorneringLoss!.At(0.4));
        Assert.True(dirt.CorneringLoss.At(0.9) > dirt.CorneringLoss.At(0.6));
    }

    /// <summary>Decision 223: every dirt block has dirt's numbers, except the one whose road is nearly all asphalt.</summary>
    [Fact]
    public void EveryDirtBlock_HasDirtsNumbers() =>
        Assert.Equal(
            Stadium.Blocks.Where(b => b.GameName.StartsWith("StadiumRoadDirt", StringComparison.Ordinal) && b.Id != "dirt-high-to-road").Select(b => b.Id).Order(StringComparer.Ordinal),
            PhysicsTestData.Table.Materials.Keys);

    /// <summary>Decision 211: on a racing line the GT curves go faster than the grip formula on their centre line says.</summary>
    [Theory]
    [InlineData("road-curve-gt2")]
    [InlineData("road-curve-gt3")]
    [InlineData("road-curve-gt4")]
    [InlineData("road-curve-gt5")]
    public void GtCurves_AreTakenAtTheirMeasuredSpeed(string curve)
    {
        var table = PhysicsTestData.Table;
        var formula = table with { Blocks = table.Blocks.Where(b => b.Key != curve).ToDictionary() };
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(3), (curve, 0), .. PhysicsTestData.Straights(3), Finish]);

        var limits = PhysicsTestData.Simulate(spec).Pieces;
        var before = PhysicsTestData.Simulate(spec, formula).Pieces;

        Assert.Equal(table.Margins.CurveSpeed * table.Blocks[curve].MaxSpeed!.Value, limits[4].LimitKmh, 1);
        Assert.True(limits[4].LimitKmh > before[4].LimitKmh + 20, $"{limits[4].LimitKmh}, formula {before[4].LimitKmh}");
        // The road around it is never slower for it.
        Assert.All(limits.Zip(before), p => Assert.True(p.First.LimitKmh >= p.Second.LimitKmh - 0.1, $"piece {p.First.PieceIndex}"));
    }

    /// <summary>Decision 211: from 500 km/h the car drifts, so grip stops growing; the speed limit still grows with the radius.</summary>
    [Fact]
    public void Grip_StopsGrowingWhereTheCarDrifts()
    {
        var grip = PhysicsTestData.Table.CornerGrip;

        Assert.True(grip.At(500) <= 110 && grip.At(650) <= grip.At(500) && grip.At(900) <= grip.At(500));
        var speeds = Enumerable.Range(1, 80).Select(r => (Radius: r * 10.0, V: SpeedSimulation.CurveSpeed(grip, r * 10.0))).ToList();
        Assert.All(speeds, s => Assert.Equal(s.V * s.V / s.Radius, grip.At(s.V * 3.6), 2));
        Assert.All(speeds.Zip(speeds.Skip(1)), p => Assert.True(p.Second.V > p.First.V));
    }

    [Fact]
    public void RacingLine_TakesCurvesFasterThanTheCentreLine()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(3), ("road-corner", 0), .. PhysicsTestData.Straights(3), Finish]);
        var centre = PhysicsTestData.Table with { LineSmoothing = new PhysicsValue(0, "estimate") };

        Assert.True(PhysicsTestData.Simulate(spec).Pieces[4].LimitKmh > PhysicsTestData.Simulate(spec, centre).Pieces[4].LimitKmh + 20);
    }

    [Fact]
    public void Slope_ClimbsOneLevelAtTheTableGrade()
    {
        var spec = PhysicsTestData.Chain([S2, ("road-slope-long-start", 0), ("road-slope-long-end", 0), S2, Finish]);

        var profile = PhysicsTestData.Simulate(spec);

        // Climbing costs speed compared with the same track kept flat.
        var flat = PhysicsTestData.Simulate(PhysicsTestData.Chain([.. PhysicsTestData.Straights(6), Finish]));
        Assert.True(profile.Seconds > flat.Seconds);
        Assert.Empty(profile.Problems);
    }

    private static (string, int) S2 => PhysicsTestData.S;

    [Fact]
    public void Crest_LaunchesTheCar()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(6), .. Hill, .. PhysicsTestData.Straights(6), Finish]);

        var profile = PhysicsTestData.Simulate(spec);

        var flight = Assert.Single(profile.Flights);
        Assert.Equal(9, flight.TakeoffPiece); // the crest
        Assert.True(flight.Metres > 32);
        Assert.Null(flight.CurveHit);
        Assert.Empty(profile.Problems);
    }

    /// <summary>Decision 216: a crest the car would fly off so far that it lands too steeply is braked for, no more than needed.</summary>
    [Fact]
    public void Crest_TheCarWouldLandTooSteeplyAfter_IsBrakedFor()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(12), .. Hill, .. PhysicsTestData.Straights(8), Finish]);
        var steep = Assert.Single(PhysicsTestData.Simulate(spec, WithSteepest(null)).Flights);
        var limit = steep.LandingAngle - 3;

        var profile = PhysicsTestData.Simulate(spec, WithSteepest(limit));

        Assert.Empty(profile.Problems);
        Assert.All(profile.Flights, f => Assert.InRange(f.LandingAngle, 0, limit));
        var crest = profile.Pieces[steep.TakeoffPiece].MinKmh;
        Assert.InRange(crest, steep.SpeedKmh / 2, steep.SpeedKmh - 1);
    }

    /// <summary>Decision 216: a launch is taken at full speed (decision 108), so one that lands too steeply (here on the foot of a climb) is an error.</summary>
    [Fact]
    public void LaunchOntoAClimb_LandsTooSteeply()
    {
        var spec = PlatformRun(8, [.. PhysicsTestData.Straights(1), .. Hill, .. PhysicsTestData.Straights(3)]);
        var flight = Assert.Single(PhysicsTestData.Simulate(spec, WithSteepest(null)).Flights, f => f.TakeoffPiece == 14);

        var result = PhysicsTestData.ValidateWithPhysics(spec, WithSteepest(flight.LandingAngle - 1));

        var error = Assert.Single(result.Errors, e => e.CheckId == "physics.landing-angle");
        Assert.Equal(14, error.PieceIndex);
        Assert.Equal(1, error.Delta!["degrees"]!.GetValue<double>(), 0.11);
        Assert.DoesNotContain(PhysicsTestData.ValidateWithPhysics(spec, WithSteepest(flight.LandingAngle + 1)).Errors, e => e.CheckId == "physics.landing-angle");
    }

    /// <summary>Decision 230: a launch that hits the foot of a climb too hard is an error of its own; the same hit on level road is none.</summary>
    [Fact]
    public void LaunchOntoAClimb_HitsItTooHard()
    {
        var spec = PlatformRun(8, [.. PhysicsTestData.Straights(1), .. Hill, .. PhysicsTestData.Straights(3)]);
        var flight = Assert.Single(PhysicsTestData.Simulate(spec, WithHardestUphill(null)).Flights, f => f.TakeoffPiece == 14);
        Assert.True(flight.Uphill);

        var result = PhysicsTestData.ValidateWithPhysics(spec, WithHardestUphill(flight.IntoRoad - 1));

        var error = Assert.Single(result.Errors, e => e.CheckId == "physics.uphill-landing");
        Assert.Equal(14, error.PieceIndex);
        Assert.Equal(1, error.Delta!["ms"]!.GetValue<double>(), 0.11);
        Assert.DoesNotContain(PhysicsTestData.ValidateWithPhysics(spec, WithHardestUphill(flight.IntoRoad + 1)).Errors, e => e.CheckId == "physics.uphill-landing");

        var level = PlatformRun(8, [.. PhysicsTestData.Straights(12)]);
        var onLevel = Assert.Single(PhysicsTestData.Simulate(level, WithHardestUphill(0.1)).Flights, f => f.TakeoffPiece == 14);
        Assert.True(onLevel.IntoRoad > 0.1);
        Assert.False(onLevel.Uphill);
        Assert.DoesNotContain(PhysicsTestData.ValidateWithPhysics(level, WithHardestUphill(0.1)).Errors, e => e.CheckId == "physics.uphill-landing");
    }

    /// <summary>Decision 230: a crest whose flight would hit the next climb too hard is braked for, no more than needed.</summary>
    [Fact]
    public void Crest_TheCarWouldHitTheNextClimbTooHardAfter_IsBrakedFor()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(12), .. Hill, .. PhysicsTestData.Straights(1), .. Hill, .. PhysicsTestData.Straights(8), Finish]);
        var free = PhysicsTestData.Simulate(spec, WithHardestUphill(null)).Flights.First(f => f.Uphill);
        var hardest = free.IntoRoad - 3;

        var profile = PhysicsTestData.Simulate(spec, WithHardestUphill(hardest));

        Assert.DoesNotContain(profile.Problems, p => p.Kind == "uphill-landing");
        Assert.All(profile.Flights.Where(f => f.Uphill), f => Assert.InRange(f.IntoRoad, 0, hardest));
        Assert.InRange(profile.Pieces[free.TakeoffPiece].MinKmh, free.SpeedKmh / 2, free.SpeedKmh - 1);
    }

    private static PhysicsTable WithHardestUphill(double? ms) => PhysicsTestData.Table with
    {
        Margins = PhysicsTestData.Table.Margins with { FlightLandingAngle = null, UphillLandingSpeed = ms is { } m ? new PhysicsValue(m, "estimate") : null },
    };

    private static PhysicsTable WithSteepest(double? degrees) => PhysicsTestData.Table with
    {
        Margins = PhysicsTestData.Table.Margins with { FlightLandingAngle = degrees is { } d ? new PhysicsValue(d, "estimate") : null },
    };

    [Fact]
    public void SlowCrest_IsNoFlight()
    {
        var spec = PhysicsTestData.Chain([.. Hill, .. PhysicsTestData.Straights(2), Finish]);
        var slow = PhysicsTestData.Table with
        {
            Acceleration = new PhysicsCurve([new CurvePoint(0, 15.8, "estimate"), new CurvePoint(80, 15, "estimate"), new CurvePoint(100, -20, "estimate")]),
        };

        Assert.Empty(PhysicsTestData.Simulate(spec, slow).Flights);
    }

    [Fact]
    public void CurveRightAfterACrest_IsALandingError()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(12), .. Hill, ("road-curve-gt2", 0), .. PhysicsTestData.Straights(2), Finish]);

        var result = PhysicsTestData.ValidateWithPhysics(spec);

        var error = Assert.Single(result.Errors);
        Assert.Equal("physics.landing", error.CheckId);
        Assert.Equal(15, error.PieceIndex);
        Assert.Equal(18, error.Actual!["curvePiece"]!.GetValue<int>());
        Assert.True(error.Delta!["metres"]!.GetValue<double>() > 0);
    }

    /// <summary>
    /// A crest flight (not a launch) that would land too fast for what follows: the driver brakes
    /// before the crest, not in the air (task 8.14), by as much as the drop adds (task 7.9).
    /// `min-speed-test` (in-game: "nothing I couldn't take") flies off a slope end at piece 21
    /// into a valley and a banked corner. Since banked corners' top speeds reach onto the road
    /// before them (task 7.9) the car is much faster there, and flies off a tilt transition
    /// (piece 71) over the GT5 curve behind it at 331 km/h — tilt transitions throw most cars
    /// into the air in the replays, so the test expects that one landing error (the turbos before
    /// tight turns fail since task 9.9, see <see cref="TurboRightBeforeATightTurn_IsACurveSpeedError"/>). Since decision 183 the
    /// crests at pieces 21 (406 km/h) and 32 (273 km/h) also land too close to the curves after them for a car that
    /// touches down 7–9° sideways (a 1-in-4 takeoff) to settle. Two folds in its road (sloped holes against flat road, decision 234) are
    /// repaired in the spec; a third crest landed badly only because of one.
    /// </summary>
    [Fact]
    public void CrestFlight_TheDriverBrakesBeforeIt()
    {
        var spec = ReadSpec("min-speed-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        Assert.Equal([21, 32, 71], result.Errors.Where(e => e.CheckId != "physics.curve-speed").Select(e => Assert.IsType<int>(e.PieceIndex))
            .Order().ToList());
        Assert.All(result.Errors.Where(e => e.CheckId != "physics.curve-speed"), e => Assert.Equal("physics.landing", e.CheckId));
        var pieces = result.Profile!.Pieces;
        Assert.True(pieces[20].MinKmh < pieces[20].EntryKmh - 30, "brakes in the curve before the crest");
        Assert.All(result.Profile.Flights, f => Assert.Null(f.SpeedHit));
    }

    /// <summary>
    /// Decision 235: a stunt's wall holds the car on the stunt, not in a corner of the road beside it. Both tracks are of
    /// generator 0.92.0, whose car took the corner at 420 (before the loop) and 315 km/h (after it), as if on a straight.
    /// </summary>
    [Theory]
    [InlineData("corner-before-loop.spec.json", 10)]
    [InlineData("corner-after-loop.spec.json", 18)]
    public void TightCornerBesideALoop_HasItsGripLimit(string file, int corner)
    {
        var spec = ReadSpec(file);
        Assert.Equal("road-corner", spec.Pieces[corner].Block);

        var result = ValidateWithPhysics(spec, prefabs: TestData.Prefabs);

        Assert.InRange(result.Profile!.Pieces[corner].LimitKmh, 90, 170);
    }

    /// <summary>
    /// Decision 235: the car can't brake for the corner between turbos in front of the loop, so the track is refused. Nor can it
    /// for the curve right after the loop (piece 14, decision 237).
    /// </summary>
    [Fact]
    public void TooFastIntoACornerBeforeALoop_IsACurveSpeedError()
    {
        var errors = ValidateWithPhysics(ReadSpec("corner-before-loop.spec.json"), prefabs: TestData.Prefabs).Errors;

        Assert.Equal([(10, "physics.curve-speed"), (14, "physics.curve-speed")], errors.Select(e => (Assert.IsType<int>(e.PieceIndex), e.CheckId)));
    }

    /// <summary>
    /// Decision 237: the car doesn't brake on a stunt. The driver may slow down before the loop, but not below the speed it needs, so
    /// the car leaves it far too fast for the corner behind it (it used to brake from 360 to 110 km/h upside down).
    /// </summary>
    [Fact]
    public void TightCornerRightAfterALoop_IsACurveSpeedError()
    {
        var result = ValidateWithPhysics(ReadSpec("corner-after-loop.spec.json"), prefabs: TestData.Prefabs);

        var error = Assert.Single(result.Errors);
        Assert.Equal((18, "physics.curve-speed"), (error.PieceIndex, error.CheckId));
        var loop = result.Profile!.Pieces[17];
        Assert.InRange(loop.ExitKmh / loop.EntryKmh, 0.75, 1);
        // (with nothing behind the loop the car goes in at full speed)
        var spec = ReadSpec("corner-after-loop.spec.json");
        var free = SimulateStart(spec, 18)!;
        Assert.True(loop.EntryKmh < free.Pieces[17].EntryKmh - 1);
    }

    /// <summary>Decision 237: whatever follows, the car keeps its measured share of the speed on every loop and pipe loop the generator lays.</summary>
    [Fact]
    public void GeneratedLoops_AreNeverBrakedOn()
    {
        var prefabs = GeneratedTracks.Boost("loop", "road-lane-swap-loop");
        var rides = 0;
        for (var seed = 0; seed < 8; seed++)
        {
            if (GeneratedTracks.Get(seed, prefabs: prefabs) is not { } spec)
                continue;
            var pieces = ValidateWithPhysics(spec, prefabs: prefabs).Profile!.Pieces;
            for (var i = 0; i < spec.Pieces.Count; i++)
                if (spec.Pieces[i].Prefab is "loop" or "road-lane-swap-loop")
                {
                    rides++;
                    Assert.True(pieces[i].ExitKmh > 0.7 * pieces[i].EntryKmh, $"seed {seed}, piece {i}: {pieces[i].EntryKmh} → {pieces[i].ExitKmh}");
                }
        }
        Assert.True(rides >= 3, $"only {rides} loops");
    }

    /// <summary>Decision 237: a car too fast for what comes next isn't slowed by stacking loops; at most two stunts follow one another.</summary>
    [Fact]
    public void GeneratedStunts_AreAtMostTwoInARow()
    {
        var type = TestData.Types.Find("speed")!.With(("loop", 2000));
        foreach (var (seed, spec) in GeneratedTracks.First(8, type))
            for (var i = 2; i < spec.Pieces.Count; i++)
                Assert.False(spec.Pieces.Skip(i - 2).Take(3).All(p => p.Prefab is not null), $"seed {seed}: three stunts up to piece {i}");
    }

    /// <summary>
    /// Task 9.9, decision 126: braking doesn't cancel a turbo's boost. In `min-speed-test` the
    /// user hit the wall in the corner (piece 5) right after a turbo (piece 4) even while braking;
    /// the model used to brake on the turbo from 190 to 143 km/h and pass it.
    /// </summary>
    [Fact]
    public void TurboRightBeforeATightTurn_IsACurveSpeedError()
    {
        var spec = ReadSpec("min-speed-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs);

        var error = Assert.Single(result.Errors, e => e.PieceIndex == 5);
        Assert.Equal("physics.curve-speed", error.CheckId);
        var pieces = result.Profile!.Pieces;
        Assert.True(pieces[4].ExitKmh > pieces[4].EntryKmh, $"the boost beats the braking: {pieces[4].EntryKmh} → {pieces[4].ExitKmh}");
    }

    /// <summary>
    /// Task 9.22, decision 134: a banked roulette fits wherever the banked turbo of the same shape
    /// does and boosts like the flat roulette. `min-speed-test` with its banked turbo (piece 18)
    /// swapped for the roulette: the same checks fail, and the car leaves piece 18 faster.
    /// </summary>
    [Fact]
    public void BankedRoulette_FitsLikeTheBankedTurboAndBoostsMore()
    {
        var spec = ReadSpec("min-speed-test.spec.json");
        Assert.Equal("road-turbo-right", spec.Pieces[18].Block);
        var roulette = spec with { Pieces = [.. spec.Pieces.Select((p, i) => i == 18 ? p with { Block = "road-turbo-roulette-right" } : p)] };
        var physics = PhysicsTestData.Table;

        var turbo = TrackValidator.Validate(spec, Stadium, FixedWallridePrefabs, physics);
        var result = TrackValidator.Validate(roulette, Stadium, FixedWallridePrefabs, physics);

        Assert.Equal(turbo.Errors.Where(e => !e.CheckId.StartsWith("physics.")).Select(e => (e.CheckId, e.PieceIndex)),
            result.Errors.Where(e => !e.CheckId.StartsWith("physics.")).Select(e => (e.CheckId, e.PieceIndex)));
        Assert.True(result.Profile!.Pieces[18].ExitKmh > turbo.Profile!.Pieces[18].ExitKmh,
            $"{result.Profile.Pieces[18].ExitKmh} vs {turbo.Profile.Pieces[18].ExitKmh}");
        foreach (var id in (string[])["road-turbo-roulette-right", "road-turbo-roulette-left"])
            foreach (var boost in Enum.GetValues<BoostCase>())
                Assert.Equal(physics.Blocks["road-turbo-roulette"].TurboAt(boost), physics.Blocks[id].TurboAt(boost));
    }

    /// <summary>The table with every roulette always boosting as in one case (so it doesn't vary).</summary>
    private static PhysicsTable RoulettesAt(BoostCase boost, PhysicsTable table) => table with
    {
        Blocks = table.Blocks.ToDictionary(b => b.Key, b => b.Value.TurboWeakest is null ? b.Value
            : b.Value with { Turbo = new PhysicsValue(b.Value.TurboAt(boost)!.Value, "estimate"), TurboWeakest = null, TurboStrongest = null }),
    };

    private static PhysicsTable With(PhysicsTable table, string id, BlockPhysics block) =>
        table with { Blocks = table.Blocks.Where(b => b.Key != id).Append(new(id, block)).ToDictionary() };

    /// <summary>Issue #36, decision 220: what must be reached must be reached with the roulette at its weakest; the speeds and the time stay the typical run's.</summary>
    [Fact]
    public void Roulette_AtItsWeakest_MustStillReachAMinimumSpeed()
    {
        var spec = Chain([.. Straights(3), ("road-turbo-roulette", 0), .. Straights(2), ("road-checkpoint", 0), .. Straights(3), Finish]);
        double Entry(BoostCase boost) => PhysicsTestData.Simulate(spec, RoulettesAt(boost, Table)).Pieces[7].EntryKmh;
        var (weakest, typical) = (Entry(BoostCase.Weakest), Entry(BoostCase.Typical));
        Assert.True(weakest < typical - 5 && typical < Entry(BoostCase.Strongest) - 5);
        PhysicsTable Needing(double kmh) => With(Table, "road-checkpoint", new BlockPhysics(MinEntrySpeed: new PhysicsValue(kmh / Table.Margins.MinSpeed, "estimate")));

        var result = ValidateWithPhysics(spec, Needing((weakest + typical) / 2));

        var error = Assert.Single(result.Errors);
        Assert.Equal(("physics.min-speed", 7, "weakest"), (error.CheckId, error.PieceIndex, (string?)error.Actual!["boost"]));
        Assert.Contains("weakest", error.Message);
        Assert.Equal(typical, result.Profile!.Pieces[7].EntryKmh);
        Assert.Empty(ValidateWithPhysics(spec, Needing(weakest - 2)).Errors);
        // Too slow in every run: one error, the typical run's.
        error = Assert.Single(ValidateWithPhysics(spec, Needing(typical + 200)).Errors);
        Assert.Null(error.Actual!["boost"]);
    }

    /// <summary>Issue #36, decision 220: a corner must still be taken after the roulette at its strongest.</summary>
    [Fact]
    public void Roulette_AtItsStrongest_MustNotCarryTheCarIntoACornerTooFast()
    {
        var spec = Chain([S, ("road-turbo-roulette", 0), ("road-curve-gt2", 0), .. Straights(3), Finish]);
        // (the slowest corner the car can still take after the roulette, km/h)
        double Slowest(BoostCase boost) => Enumerable.Range(50, 400).First(kmh => PhysicsTestData.Simulate(spec, Corner(RoulettesAt(boost, Table), kmh)).Problems.Count == 0);
        PhysicsTable Corner(PhysicsTable table, double kmh) => With(table, "road-curve-gt2", new BlockPhysics(MaxSpeed: new PhysicsValue(kmh, "estimate")));
        var (typical, strongest) = (Slowest(BoostCase.Typical), Slowest(BoostCase.Strongest));
        Assert.True(typical < strongest - 3, $"{typical} vs {strongest}");

        var problem = Assert.Single(PhysicsTestData.Simulate(spec, Corner(Table, (typical + strongest) / 2)).Problems);

        Assert.Equal(("curve-speed", 3, BoostCase.Strongest), (problem.Kind, problem.PieceIndex, problem.Boost));
        Assert.Empty(PhysicsTestData.Simulate(spec, Corner(Table, strongest)).Problems);
    }

    /// <summary>
    /// Task 7.9: the racing line bends on the road before a banked corner already; there the
    /// corner's measured top speed applies, not the flat grip formula (in the replays drivers are
    /// as fast on the block before a banked corner as in it). In `min-speed-test` the car used to
    /// brake to 141 and 155 km/h before the tilt corners at pieces 13 and 25 (limits 305, 375).
    /// </summary>
    [Fact]
    public void RoadBeforeABankedCorner_GetsTheCornersTopSpeed()
    {
        var spec = ReadSpec("min-speed-test.spec.json");

        var pieces = ValidateWithPhysics(spec, prefabs: FixedWallridePrefabs).Profile!.Pieces;

        Assert.Equal(pieces[13].LimitKmh, pieces[12].LimitKmh, 1);
        Assert.Equal(pieces[25].LimitKmh, pieces[24].LimitKmh, 1);
        Assert.True(pieces[12].MinKmh > 250 && pieces[24].MinKmh > 300, $"{pieces[12].MinKmh}, {pieces[24].MinKmh}");
    }

    [Fact]
    public void HighFlightOverAGate_IsAnError()
    {
        var spec = PhysicsTestData.Chain([.. PhysicsTestData.Straights(4), .. Hill, ("road-checkpoint", 0), .. PhysicsTestData.Straights(2), Finish]);
        // Weaker gravity: the car flies past the whole checkpoint instead of landing in it.
        var lowGate = PhysicsTestData.Table with { GateHeight = new PhysicsValue(0.1, "estimate"), Gravity = new PhysicsValue(14, "estimate") };

        Assert.True(PhysicsTestData.ValidateWithPhysics(spec).Valid);
        var error = Assert.Single(PhysicsTestData.ValidateWithPhysics(spec, lowGate).Errors);
        Assert.Equal("physics.gate-overflight", error.CheckId);
        Assert.Equal(10, error.Actual!["gatePiece"]!.GetValue<int>());
    }

    [Fact]
    public void BlockEnteredTooSlowly_IsAMinSpeedError()
    {
        var spec = PhysicsTestData.Chain([S2, ("road-checkpoint", 0), .. PhysicsTestData.Straights(2), Finish]);
        var table = PhysicsTestData.Table with
        {
            Blocks = new Dictionary<string, BlockPhysics> { ["road-checkpoint"] = new(MinEntrySpeed: new PhysicsValue(300, "estimate")) },
        };

        var error = Assert.Single(PhysicsTestData.ValidateWithPhysics(spec, table).Errors);

        Assert.Equal("physics.min-speed", error.CheckId);
        Assert.Equal(2, error.PieceIndex);
        Assert.Equal(330, error.Expected!["minKmh"]!.GetValue<double>(), 1);
    }

    [Fact]
    public void ClimbTooSteepForTheEngine_IsStuck()
    {
        var spec = PhysicsTestData.Chain([("road-slope-base2", 0), S2, Finish]);
        var weak = PhysicsTestData.Table with { Acceleration = new PhysicsCurve([new CurvePoint(0, 1, "estimate")]) };

        Assert.Contains(PhysicsTestData.ValidateWithPhysics(spec, weak).Errors, e => e.CheckId == "physics.stuck" && e.PieceIndex == 1);
    }

    /// <summary>The calibration map (task 7.7): the crest after the long run-up launches the car over the hill.</summary>
    [Fact]
    public void PhysicsTestMap_FliesOverTheHill()
    {
        var spec = ReadSpec("physics-test.spec.json");

        var flight = Assert.Single(PhysicsTestData.Simulate(spec).Flights);

        Assert.Equal("road-slope-crest", spec.Pieces[flight.TakeoffPiece].Block);
        Assert.Equal("road-straight", spec.Pieces[flight.LandingPiece!.Value].Block);
    }

    [Fact]
    public void MeasuredNumbers_ChangeTheResult_WithoutCodeChanges()
    {
        var spec = ReadSpec(Path.Combine("real", "trackmaster-014.spec.json"));
        var grippier = PhysicsTestData.Table with { CornerGrip = new PhysicsCurve([new CurvePoint(0, 150, "measured", "a replay")]) };

        Assert.True(PhysicsTestData.Simulate(spec, grippier).Seconds < PhysicsTestData.Simulate(spec).Seconds - 1);
    }

    [Fact]
    public void Simulation_IsDeterministic()
    {
        var spec = ReadSpec("slopes-test.spec.json");

        var blocks = spec.Pieces.Select(p => p.Block!).ToList();

        Assert.Equal(SpeedProfileJson.Write(PhysicsTestData.Simulate(spec), blocks), SpeedProfileJson.Write(PhysicsTestData.Simulate(spec), blocks));
        Assert.Equal(PhysicsTestData.Simulate(spec), PhysicsTestData.Simulate(spec), new ProfileComparer());
    }

    /// <summary>
    /// The user's certified map (TrackMaster's 014, author time 22.92 s) passes the physics
    /// checks, and the estimated time for a careful driver (90 % of the grip limit) is a bit
    /// slower than the author's, not faster and not far off (decision 75).
    /// </summary>
    [Fact]
    public void TrackMaster014_PassesPhysics_WithATimeNearTheAuthorTime()
    {
        var result = PhysicsTestData.ValidateWithPhysics(ReadSpec(Path.Combine("real", "trackmaster-014.spec.json")));

        AssertValid(result);
        Assert.InRange(result.Profile!.Seconds, 22.92, 22.92 * 1.25);
    }

    [Theory]
    [InlineData("reference-stadium.spec.json")]
    [InlineData("curves-test.spec.json")]
    [InlineData("slopes-test.spec.json")]
    [InlineData("physics-test.spec.json")]
    public void TestSpecs_PassPhysics(string name)
    {
        var result = PhysicsTestData.ValidateWithPhysics(ReadSpec(name));

        AssertValid(result);
        Assert.Empty(result.Warnings);
    }

    private sealed class ProfileComparer : IEqualityComparer<SpeedProfile>
    {
        public bool Equals(SpeedProfile? a, SpeedProfile? b) =>
            a is not null && b is not null && a.Seconds == b.Seconds && a.Pieces.SequenceEqual(b.Pieces) && a.Flights.SequenceEqual(b.Flights);

        public int GetHashCode(SpeedProfile p) => p.Pieces.Count;
    }

    /// <summary>Up a slope, road → platform (turbos to get fast) → road again; <paramref name="after"/> follow the second platform-to-road.</summary>
    private static TrackSpec PlatformRun(int turbos, params (string, int)[] after) =>
        PhysicsTestData.Chain([("road-slope-long-start", 0), ("road-slope-long-end", 0), .. PhysicsTestData.Straights(2), ("platform-to-road", 1), .. Enumerable.Repeat(("circuit-turbo", 0), turbos), ("platform-to-road", 0), .. after, Finish]);

    /// <summary>Decision 105: leaving platform-to-road through its road end launches the car; entering it from the road doesn't.</summary>
    [Fact]
    public void PlatformToRoad_LaunchesTheCar_OnlyTowardsTheRoad()
    {
        var spec = PlatformRun(8, PhysicsTestData.Straights(12));
        var launchPiece = 5 + 8 + 1;

        var profile = PhysicsTestData.Simulate(spec);

        var flight = Assert.Single(profile.Flights);
        Assert.Equal(launchPiece, flight.TakeoffPiece);
        Assert.True(flight.SpeedKmh > 300, $"{flight.SpeedKmh} km/h");
        // length ≈ 2 v² × grade / gravity (the fit behind the launch grade)
        var v = flight.SpeedKmh / PhysicsTable.KmhPerMs;
        var expected = 2 * v * v * PhysicsTestData.Table.Blocks["platform-to-road"].Launch!.Value / PhysicsTestData.Table.Gravity;
        Assert.InRange(flight.Metres, 0.8 * expected, 1.2 * expected);
        Assert.True(PhysicsTestData.ValidateWithPhysics(spec).Valid);

        // Entered from the road (the first platform-to-road), nothing takes off.
        Assert.DoesNotContain(profile.Flights, f => f.TakeoffPiece == 4);
    }

    [Fact]
    public void CurveRightAfterPlatformToRoad_IsALandingError_WhenFast()
    {
        var launchPiece = 5 + 8 + 1;
        var error = Assert.Single(PhysicsTestData.ValidateWithPhysics(PlatformRun(8, [("road-curve-gt3", 0), .. PhysicsTestData.Straights(2)])).Errors);
        Assert.Equal("physics.landing", error.CheckId);
        Assert.Equal(launchPiece, error.PieceIndex);
        Assert.Equal(launchPiece + 1, error.Actual!["curvePiece"]!.GetValue<int>());

        // Without the launch the model's smooth rise to the road only bumps the car there (the bug of 8.13);
        // the last turbos' boost still carries it into the curve too fast (task 9.9), but nothing flies.
        var noLaunch = PhysicsTestData.Table with { Blocks = PhysicsTestData.Table.Blocks.Where(b => b.Key != "platform-to-road").ToDictionary() };
        Assert.DoesNotContain(PhysicsTestData.ValidateWithPhysics(PlatformRun(8, [("road-curve-gt3", 0), .. PhysicsTestData.Straights(2)]), noLaunch).Errors,
            e => e.CheckId == "physics.landing");

        // Slow (no turbos, no straights before the short platform): only a bump, the curve is fine.
        Assert.True(PhysicsTestData.ValidateWithPhysics(PhysicsTestData.Chain([("road-slope-long-start", 0), ("road-slope-long-end", 0),
            ("platform-to-road", 1), ("platform-to-road", 0), ("road-curve-gt3", 0), .. PhysicsTestData.Straights(2), Finish])).Valid);
    }
}
