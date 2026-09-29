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

    [Fact]
    public void LoopsTestSpec_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "loops-test.spec.json")));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// Loop halves only come as the loop prefab. The loop's minimum speed is left out here: with
    /// it, random tracks almost never get fast enough for a loop (decision 91), and this test is
    /// about where loops are placed, not how fast.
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

/// <summary>Task 6.6: the wallride prefab matches the user's hand-built wallride.</summary>
public class WallridePrefabTests
{
    private static PrefabLibrary Prefabs =>
        PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), PrefabJsonTests.Stadium);

    /// <summary>The user's fixed test map holds one of each layout, at these spots (decision 66).</summary>
    [Theory]
    [InlineData("right", 180, 2, 19, Direction.North)]
    [InlineData("right", 90, 2, 11, Direction.South)]
    [InlineData("left", 90, 9, 10, Direction.North)]
    [InlineData("left", 180, 9, 1, Direction.South)]
    public void Wallride_ExpandsToTheUsersFixedBlocks(string turn, int angle, int x, int z, Direction direction)
    {
        var piece = new SpecPiece
        {
            Prefab = "wallride", X = x, Y = 1, Z = z, Direction = direction,
            Params = new Dictionary<string, ParamValue> { ["angle"] = angle, ["turn"] = turn },
        };
        var variant = Prefabs.Find("wallride")!.Resolve(piece.Params).Variant!;

        var expanded = PrefabExpansion.Expand(0, piece, variant)
            .Select(b => (b.Block.GameName, b.X, b.Y, b.Z, b.Direction.ToString())).ToList();

        var reference = TrackManiaMaker.Core.Maps.MapReader.Read(Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium-wallrides-fixed.Challenge.Gbx"))
            .Blocks.Select(b => (b.Name, b.X, b.Y, b.Z, b.Direction)).ToHashSet();
        Assert.All(expanded, b => Assert.Contains(b, reference));
        Assert.Equal(expanded.Count, expanded.Distinct().Count());
    }

    [Fact]
    public void Wallrides_UseEveryPlatformBlockOfTheFixedMap()
    {
        var platformBlocks = TrackManiaMaker.Core.Maps.MapReader.Read(Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium-wallrides-fixed.Challenge.Gbx"))
            .Blocks.Count(b => b.Name.StartsWith("StadiumPlatform"));

        Assert.Equal(platformBlocks, Prefabs.Find("wallride")!.Variants.Sum(v => v.Blocks.Count));
    }

    [Fact]
    public void Wallrides_NeverUseAThinWallOnItsOwn()
    {
        foreach (var variant in Prefabs.Find("wallride")!.Variants)
        {
            var thin = variant.Blocks.Where(b => b.Block.Id == "platform-wall-curve2-h1").ToList();
            Assert.True(thin.Count == 0 || thin.Count >= 2, "a 1-high wall only as part of a stack");
        }
    }

    [Fact]
    public void WallridesTestSpec_IsValid()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "wallrides-test.spec.json")));

        var result = TrackValidator.Validate(spec, PrefabJsonTests.Stadium, Prefabs);

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Generator_UsesWallrides_AndNeverStuntBlocksAlone()
    {
        // Seeds 60-79 (generator 0.31.0): 65, 72, 75 and 78 have a wallride.
        var pieces = Enumerable.Range(60, 20).SelectMany(seed => RandomGenerator.Generate(PrefabJsonTests.Stadium, PhysicsTestData.Table, seed, 25, Prefabs).Pieces).ToList();

        Assert.Contains(pieces, p => p.Prefab == "wallride");
        // Stunt blocks (quarter pipes, walls: fewer than 2 road ends) only ever come inside prefabs.
        Assert.DoesNotContain(pieces, p => p.Block is { } id && PrefabJsonTests.Stadium.Find(id) is { Role: BlockRole.Normal, Connectors.Count: < 2 });
    }
}
