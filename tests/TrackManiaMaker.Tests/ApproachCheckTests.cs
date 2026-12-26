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
    private static ValidationResult Validate(string specFile) =>
        PhysicsTestData.ValidateWithPhysics(ReadSpec(specFile), prefabs: TestData.FixedWallridePrefabs);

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
        Assert.All(TestData.FixedWallridePrefabs.Find("wallride")!.Variants, v =>
        {
            Assert.Equal(new ApproachRule(2, v.When["turn"].Text), v.Approach);
            Assert.Equal(new ApproachRule(2, v.When["turn"].Text), v.Departure);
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

        Assert.Equal(ok, ApproachCheck.Evaluate(new(2, "left"), pieces).Ok);
    }

    private static readonly (WorldConnector, WorldConnector)? Wide =
        (In, new WorldConnector(1, new GridCell(1, 0, 1), Direction.East, "road", ConnectorFlow.Both, Incline.Flat));
    private static readonly (WorldConnector, WorldConnector)? Banked =
        (In with { Type = "tilt-left" }, new WorldConnector(1, new GridCell(0, 0, 0), Direction.East, "tilt-right", ConnectorFlow.Both, Incline.Flat));

    /// <summary>A rule for tight corners only (decision 235): nothing else in front of the stunt matters.</summary>
    [Theory]
    [InlineData("tight", false)]
    [InlineData("straight straight tight", false)]
    [InlineData("straight straight straight tight", true)]
    [InlineData("wide tight", true)]
    [InlineData("banked", true)]
    [InlineData("straight start", true)] // or a prefab
    [InlineData("start", true)]
    public void Evaluate_TightCornersOnly(string before, bool ok)
    {
        var pieces = before.Split(' ').Select(p => p switch { "tight" => Right, "wide" => Wide, "banked" => Banked, "straight" => Straight, _ => null });

        Assert.Equal(ok, ApproachCheck.Evaluate(new(3, null, TightCornersOnly: true), pieces).Ok);
    }

    /// <summary>Every stunt entered from a road has the rule; those entered from a platform don't (not measured).</summary>
    [Fact]
    public void RoadStunts_NeedRoomAfterATightCorner() =>
        Assert.All(TestData.Prefabs.Prefabs, p => Assert.All(p.Variants, v =>
            Assert.Equal(p.Id.EndsWith("-from-platform") ? null : new ApproachRule(3, null, TightCornersOnly: true), v.Approach)));
}
