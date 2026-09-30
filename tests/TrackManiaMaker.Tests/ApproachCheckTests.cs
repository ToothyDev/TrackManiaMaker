using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using TrackManiaMaker.Core.Validation.Checks;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class ApproachCheckTests
{
    // The old fixed wallride prefab (decision 66) was removed from the data (task 10.5, decision 142);
    // it stays in test data as the prefab these rules were made for, so the rules stay tested.
    private static PrefabLibrary Prefabs { get; } =
        PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "testdata", "prefabs"), Stadium);

    private static ValidationResult Validate(string specFile) =>
        TrackValidator.Validate(SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", specFile))), Stadium, Prefabs, PhysicsTestData.Table);

    /// <summary>The user's in-game test: right curves straight into a left-turning wallride were "barely" drivable.</summary>
    [Fact]
    public void RightCurveIntoLeftWallride_IsAnError()
    {
        var error = Assert.Single(Validate("wallride-bad-approach.spec.json").Errors);

        Assert.Equal("track.approach", error.CheckId);
        Assert.Equal(4, error.PieceIndex);
        Assert.Equal("right", error.Actual!["curve"]?.ToString());
    }

    /// <summary>The second test: a left wallride's short exit straight into a right curve was "clunky".</summary>
    [Fact]
    public void LeftWallrideIntoRightCurve_IsAnError()
    {
        var error = Assert.Single(Validate("wallride-bad-departure.spec.json").Errors);

        Assert.Equal("track.departure", error.CheckId);
        Assert.Equal(15, error.PieceIndex);
        Assert.Equal("right", error.Actual!["curve"]?.ToString());
    }

    /// <summary>
    /// The in-game-tested wallride layouts keep passing the approach and departure rules. (The
    /// spec has no turbo roulettes before its wallrides, which the user needed in the game, so
    /// the physics rightly finds them too slow, decision 91.)
    /// </summary>
    [Fact]
    public void WallridesTestMap_StillPasses() =>
        Assert.DoesNotContain(Validate("wallrides-test.spec.json").Errors, e => e.CheckId is "track.approach" or "track.departure");

    [Fact]
    public void StadiumWallride_NeedsItsApproach() =>
        Assert.All(Prefabs.Find("wallride")!.Variants, v =>
        {
            Assert.Equal((2, v.When["turn"].Text), v.Approach);
            Assert.Equal((2, v.When["turn"].Text), v.Departure);
        });

    // A piece heading North: entered on its South side.
    private static WorldConnector In => new(0, new GridCell(0, 0, 0), Direction.South, "road", ConnectorFlow.Both, Incline.Flat);
    private static (WorldConnector, WorldConnector)? Piece(Direction exitSide) =>
        (In, new WorldConnector(1, new GridCell(0, 0, 0), exitSide, "road", ConnectorFlow.Both, Incline.Flat));
    private static readonly (WorldConnector, WorldConnector)? Straight = Piece(Direction.North);
    private static readonly (WorldConnector, WorldConnector)? Left = Piece(Direction.West);
    private static readonly (WorldConnector, WorldConnector)? Right = Piece(Direction.East);

    public static TheoryData<string, bool> Approaches => new()
    {
        { "left", true },               // the curve throws the car the wallride's way
        { "right", false },             // the other way: no room to line up
        { "straight straight", true },  // enough straight road
        { "straight left", true },      // the same-way curve may be a bit further back
        { "straight right", false },
        { "straight start", false },    // too little road after the start (or a prefab)
        { "start", false },             // right after the start
        { "straight", true },           // then the finish (or, while generating, nothing yet)
    };

    [Theory]
    [MemberData(nameof(Approaches))]
    public void Evaluate_LeftWallride(string before, bool ok)
    {
        var pieces = before.Split(' ').Select(p => p switch { "left" => Left, "right" => Right, "straight" => Straight, _ => null });

        Assert.Equal(ok, ApproachCheck.Evaluate((2, "left"), pieces).Ok);
    }
}
