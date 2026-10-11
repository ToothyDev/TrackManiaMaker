using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Tests;

/// <summary>Task 6.4: tracks with prefab pieces are validated, built and generated.</summary>
public class PrefabTrackTests
{
    private static PrefabLibrary Bend => PrefabJsonTests.BendLibrary;

    private static SpecPiece Block(string id, int x, int z, Direction direction) =>
        new() { Block = id, X = x, Y = 1, Z = z, Direction = direction };

    private static SpecPiece Prefab(string id, int x, int z, Direction direction, int? length = null) =>
        new()
        {
            Prefab = id, X = x, Y = 1, Z = z, Direction = direction,
            Params = length is { } l ? new Dictionary<string, ParamValue> { ["length"] = l } : null,
        };

    private static TrackSpec Spec(params SpecPiece[] pieces) => new() { Environment = "Stadium", Pieces = pieces };

    /// <summary>Start, straight, bend (straight + GT curve 2, turning towards −X), finish.</summary>
    private static TrackSpec Forwards => Spec(
        Block("road-start", 10, 4, Direction.North),
        Block("road-straight", 10, 5, Direction.North),
        Prefab("bend", 9, 6, Direction.North),
        Block("road-finish", 8, 8, Direction.East));

    /// <summary>The same bend driven the other way: in through its exit, out through its entry.</summary>
    private static TrackSpec Backwards => Spec(
        Block("road-start", 8, 8, Direction.West),
        Prefab("bend", 9, 6, Direction.North),
        Block("road-finish", 10, 5, Direction.South));

    [Fact]
    public void PrefabPiece_ConnectsLikeABlock()
    {
        var result = TrackValidator.Validate(Forwards, PrefabJsonTests.Stadium, Bend);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void PrefabWithBothWayEnds_CanBeDrivenBackwards()
    {
        var result = TrackValidator.Validate(Backwards, PrefabJsonTests.Stadium, Bend);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    [Fact]
    public void PrefabWithOneWayEnds_CantBeDrivenBackwards()
    {
        var spec = Backwards.With(1, Prefab("bend", 9, 5, Direction.North, length: 2));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Bend);

        Assert.Contains(result.Errors, e => e.CheckId == "geometry.connector" && e.PieceIndex == 1);
    }

    [Fact]
    public void Build_ExpandsThePrefabInDrivingOrder()
    {
        var forwards = TrackBuilder.ToBlocks(Forwards, PrefabJsonTests.Stadium, Bend);
        var backwards = TrackBuilder.ToBlocks(Backwards, PrefabJsonTests.Stadium, Bend);

        Assert.Equal(["StadiumRoadMainStartLine", "StadiumRoadMain", "StadiumRoadMain", "StadiumRoadMainGTCurve2", "StadiumRoadMainFinishLine"],
            forwards.Select(b => b.Name));
        Assert.Equal((10, 1, 6, "North"), (forwards[2].X, forwards[2].Y, forwards[2].Z, forwards[2].Direction));
        Assert.Equal((9, 1, 7, "East"), (forwards[3].X, forwards[3].Y, forwards[3].Z, forwards[3].Direction));
        Assert.Equal(["StadiumRoadMainStartLine", "StadiumRoadMainGTCurve2", "StadiumRoadMain", "StadiumRoadMainFinishLine"],
            backwards.Select(b => b.Name));
    }

    [Fact]
    public void BadParam_IsAnErrorOnTheParam()
    {
        var spec = Forwards.With(2, Prefab("bend", 9, 6, Direction.North, length: 7));

        var error = Assert.Single(TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Bend).Errors, e => e.CheckId == "spec.invalid-param");

        Assert.Equal("/pieces/2/params/length", error.Path);
    }

    [Fact]
    public void AirOnlyBlockInsideAPrefab_IsCheckedOnItsOwn()
    {
        // test-only: an air-only crest in front of a straight
        const string json = """
            {
              "formatVersion": 1,
              "environment": "Stadium",
              "prefabs": [
                {
                  "id": "crest-then-straight",
                  "variants": [
                    {
                      "blocks": [
                        { "block": "road-slope-crest", "x": 0, "y": 0, "z": 0, "direction": "North" },
                        { "block": "road-straight", "x": 0, "y": 0, "z": 1, "direction": "North" }
                      ],
                      "connectors": [
                        { "block": 0, "x": 0, "y": 0, "z": 0, "side": "South", "type": "StadiumRoadMainClip", "flow": "both", "incline": "down" },
                        { "block": 1, "x": 0, "y": 0, "z": 1, "side": "North", "type": "StadiumRoadMainClip", "flow": "both" }
                      ]
                    }
                  ],
                  "sources": [{ "type": "user", "ref": "test" }]
                }
              ]
            }
            """;
        var library = PrefabJson.Read(json, PrefabJsonTests.Stadium);
        var spec = Spec(Block("road-start", 5, 5, Direction.North), Prefab("crest-then-straight", 5, 6, Direction.North));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, library);

        var error = Assert.Single(result.Errors, e => e.CheckId == "geometry.placement");
        Assert.Equal(1, error.PieceIndex);
        Assert.Equal(0, error.BlockIndex);
        Assert.Contains("\"blockIndex\": 0", ValidationJson.WriteString(result));
    }

    [Fact]
    public void Generator_PlacesPrefabs()
    {
        // Among the whole catalog's weighted blocks (decision 85) the test prefab needs a high weight to come up often.
        var bend = Bend with { Prefabs = [.. Bend.Prefabs.Select(p => p with { Weight = 500 })] };
        var specs = Enumerable.Range(0, 10).Select(seed => RandomGenerator.Generate(PrefabJsonTests.Stadium, PhysicsTestData.Table, seed, 20, bend)).ToList();

        var prefabPieces = specs.SelectMany(s => s.Pieces).Where(p => p.Prefab is not null).ToList();
        Assert.Contains(prefabPieces, p => p.Params is null || p.Params["length"] == 1);
        Assert.Contains(prefabPieces, p => p.Params is not null && p.Params["length"] == 2);
        // With the physics the generator used: without it the validator doesn't follow jumps (task 9.5).
        Assert.All(specs, s => Assert.True(TrackValidator.Validate(s, PrefabJsonTests.Stadium, bend, PhysicsTestData.Table).Valid));
    }
}

/// <summary>Task 6.5: the loop prefab matches the user's hand-built loops.</summary>
public class LoopPrefabTests
{
    private static PrefabLibrary Prefabs =>
        PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), PrefabJsonTests.Stadium);

    [Theory]
    [InlineData("left", 19, 15, "StadiumLoopLeft")]
    [InlineData("right", 19, 20, "StadiumLoopRight")]
    public void Loop_ExpandsToTheReferenceMapsBlocks(string side, int x, int z, string gameName)
    {
        var piece = new SpecPiece
        {
            Prefab = "loop", X = x, Y = 1, Z = z, Direction = Direction.North,
            Params = new Dictionary<string, ParamValue> { ["side"] = side },
        };
        var variant = Prefabs.Find("loop")!.Resolve(piece.Params).Variant!;

        var expanded = PrefabExpansion.Expand(0, piece, variant)
            .Select(b => (b.Block.GameName, b.X, b.Y, b.Z, b.Direction.ToString()));

        var reference = TrackManiaMaker.Core.Maps.MapReader.Read(Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium-loops.Challenge.Gbx"))
            .Blocks.Where(b => b.Name == gameName).Select(b => (b.Name, b.X, b.Y, b.Z, b.Direction));
        Assert.Equal(reference.ToHashSet(), expanded.ToHashSet());
    }

    /// <summary>
    /// The loop's line (task 10.3, decision 165) is the loop seen from above, as the user's replays drive it: from the middle
    /// of the entry's road end across to the exit's, a radius ahead and then a radius behind them, all of it the loop's ride
    /// on its half (no flat curve to brake for).
    /// </summary>
    [Theory]
    [InlineData("left", 0.5, 4.5, "road-loop-left-half")]
    [InlineData("right", 4.5, 0.5, "road-loop-right-half")]
    public void Loop_RidesTheReplaysLine(string side, double entryX, double exitX, string half)
    {
        var variant = Prefabs.Find("loop")!.Resolve(new Dictionary<string, ParamValue> { ["side"] = side }).Variant!;

        var line = variant.Line!;
        Assert.Equal((entryX, 2.0), line[0]);
        Assert.Equal(exitX, line[^1].X, 9);
        Assert.Equal(2.0, line[^1].Z, 9);
        Assert.Equal(2 + RoadLoops.Radius, line.Max(p => p.Z), 2);
        Assert.Equal(2 - RoadLoops.Radius, line.Min(p => p.Z), 2);
        Assert.Equal((0, line.Count - 1, half), Assert.Single(variant.LineWalls!));
    }

    /// <summary>
    /// The demo (a run-up with three turbos, a loop to the left, a turbo, a loop to the right) is valid: the car doesn't
    /// brake for its loops, and rides each as the replays (decisions 165, 166): 293 m, 0.89 of its entry speed kept, 1.07 × the time.
    /// </summary>
    [Fact]
    public void LoopDemo_IsValid_AndRidesItsLoopsAsTheReplays()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-loop-demo.spec.json")));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs, PhysicsTestData.Table);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var pieces = result.Profile!.Pieces;
        foreach (var i in new[] { 9, 15 })
        {
            Assert.Equal("loop", spec.Pieces[i].Prefab);
            Assert.True(pieces[i].EntryKmh >= pieces[i - 1].ExitKmh - 1, $"braked before loop {i}");
            Assert.InRange(pieces[i].Metres, 290, 296);
            Assert.InRange(pieces[i].ExitKmh / pieces[i].EntryKmh, 0.88, 0.90);
        }
        // 1.07 × the even speed loss's time (decision 166): the user drove them in 2.70 and 2.52 s, entering a little slower.
        Assert.InRange(pieces[9].Seconds, 2.55, 2.65);
        Assert.InRange(pieces[15].Seconds, 2.37, 2.47);
        var blocks = TrackBuilder.ToBlocks(spec, PrefabJsonTests.Stadium, Prefabs);
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumLoopLeft"));
        Assert.Equal(2, blocks.Count(b => b.Name == "StadiumLoopRight"));
    }

    /// <summary>Without its turbos the car reaches neither loop fast enough (278 km/h × 1.1): one error each.</summary>
    [Fact]
    public void LoopDemo_TooSlow_IsOnePhysicsErrorPerLoop()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "road-loop-demo.spec.json")));
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p.Block == "road-turbo" ? p with { Block = "road-straight" } : p)] };

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs, PhysicsTestData.Table);

        var errors = result.Errors.Where(e => e.CheckId == "physics.min-speed").ToList();
        Assert.Equal([9, 15], errors.Select(e => e.PieceIndex));
        Assert.All(errors, e => Assert.Contains("305.8", e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// 60 s untyped tracks get road loops again (task 10.3, decision 165), about as often as road wallrides (task 10.3a,
    /// decision 167; generator 0.60.0, seeds 0–199: 40 loops in 35 tracks to 47 road wallrides; 0.62.0, decision 183: 44 loops,
    /// 43 road wallrides, 7 seeds find no track; 0.64.0, decision 188: 65 loops in 49 tracks, 52 road wallrides, every seed finds one;
    /// 0.65.0, decision 189: 58 loops in 47 tracks, 40 road wallrides): seed 11 has one, 43 two;
    /// each entered fast enough (the tracks are valid).
    /// </summary>
    [Theory]
    [InlineData(11, 1)]
    [InlineData(43, 2)]
    public void UntypedTrack_GetsRoadLoops(int seed, int loops)
    {
        var spec = RandomGenerator.Generate(PrefabJsonTests.Stadium, PhysicsTestData.Table, seed, 60, Prefabs);

        Assert.Equal(loops, spec.Pieces.Count(p => p.Prefab == "loop"));
        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs, PhysicsTestData.Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>
    /// "Random fullspeed 21", the generated turnaround demo (generator 0.61.0; decision 183): the platform-to-road throws the car over two tilt transitions and it
    /// lands at the foot of a road loop (the user's replay: 14.6° sideways on its upswing, 490 km/h in, 255 at the top, 0.73
    /// kept). Taking off onto a tilt transition the car spins, lands about 14.5° sideways and needs 121 m to settle: refused.
    /// </summary>
    [Fact]
    public void JumpLandingRightBeforeALoop_IsRefused()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "turnaround-generated-demo.spec.json")));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs, PhysicsTestData.Table);

        var error = Assert.Single(result.Errors);
        Assert.Equal((6, "physics.landing"), (error.PieceIndex, error.CheckId));
        var flight = result.Profile!.Flights.First(f => f.TakeoffPiece == 6);
        Assert.Equal((9, true), (flight.CurveHit, flight.StuntHit));
        Assert.InRange(flight.Slip, 13, 16);
        Assert.InRange(flight.CurveRoom, 100, 140);
        Assert.InRange(flight.CurveGap, 0, 30);
    }

    [Fact]
    public void LoopsTestSpec_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "loops-test.spec.json")));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// Loop halves only come as the loop prefab. The loop's minimum speed is left out here: this
    /// test is about where loops are placed, not how fast (and with it, few short tracks get one).
    /// </summary>
    [Fact]
    public void LoopHalves_AreNotPlacedAlone()
    {
        var physics = PhysicsTestData.Table with
        {
            Blocks = PhysicsTestData.Table.Blocks.Where(b => !b.Key.StartsWith("road-loop-", StringComparison.Ordinal)).ToDictionary(),
        };
        // Seeds 60-79 (generator 0.31.0): 65, 72, 75 and 78 have a wallride.
        var pieces = Enumerable.Range(60, 20).SelectMany(seed => RandomGenerator.Generate(PrefabJsonTests.Stadium, physics, seed, 25, Prefabs).Pieces).ToList();

        Assert.DoesNotContain(pieces, p => p.Block is "road-loop-left-half" or "road-loop-right-half");
        Assert.Contains(pieces, p => p.Prefab == "loop");
    }
}
