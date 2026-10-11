using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// Ring checkpoints (task 9.17, decision 132): a ring hung in the air is a checkpoint piece between a
/// jump's takeoff and its landing; the car flies through it, and the physics checks that the flight
/// passes through its opening.
/// </summary>
public class RingTests
{
    /// <summary>
    /// Start at (16, 3, 0) facing North, 14 straights, a low ramp at z 15 (piece 15), a ring at
    /// (16, <paramref name="ringY"/>, <paramref name="ringZ"/>) (piece 16), then road one level up from
    /// z 18 and the finish: the low-ramp jump of <see cref="JumpTests"/>, two levels up (an air-only
    /// ring can't stand on the ground, decision 47).
    /// </summary>
    private static TrackSpec RingJump(int ringY, int ringZ = 17)
    {
        var pieces = new List<SpecPiece> { Piece("road-start", 16, 3, 0) };
        for (var z = 1; z < 15; z++)
            pieces.Add(Piece("road-straight", 16, 3, z));
        pieces.Add(Piece("road-ramp-low", 16, 3, 15, Direction.South));
        pieces.Add(Piece("checkpoint-ring", 16, ringY, ringZ));
        for (var z = 18; z < 24; z++)
            pieces.Add(Piece("road-straight", 16, 4, z));
        pieces.Add(Piece("road-finish", 16, 4, 24));
        return new TrackSpec { Environment = "Stadium", Pieces = pieces };
    }

    [Fact]
    public void Catalog_RingIsFlownThrough()
    {
        var ring = Stadium.Find("checkpoint-ring")!;
        Assert.True(Stadium.IsRing(ring));
        Assert.All(ring.Connectors, c => Assert.True(Stadium.IntoAir(c.Type)));
        Assert.False(Stadium.IsRing(Stadium.Find("road-checkpoint")!));
        Assert.False(Stadium.IsRing(Stadium.Find("platform-checkpoint")!));
        Assert.False(Stadium.IntoAir("StadiumRoadMainClip"));
    }

    [Fact]
    public void TrackTypes_TryARingOnATenthOfTheirJumps()
    {
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);
        var types = TrackTypeJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "track-types"), Stadium, prefabs);

        Assert.All(types.Types.Values, t => Assert.Equal(10, t.Rings));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(17)]
    public void Ring_OnTheFlight_IsPassed_InOneJump(int ringZ)
    {
        var result = ValidateWithPhysics(RingJump(ringY: 2, ringZ));

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        // One flight from the lip over the ring onto the road beyond it.
        var jump = Assert.Single(result.Profile!.Flights, f => f.Jump);
        Assert.Equal(15, jump.TakeoffPiece);
        Assert.True(jump.LandingPiece > 16);
        Assert.Null(jump.RingMissed);
    }

    [Theory]
    [InlineData(3, 16, -5.5)]
    [InlineData(4, 16, -13.5)]
    [InlineData(3, 17, -0.2)]
    public void Ring_TooHigh_TheCarPassesBelowIt(int ringY, int ringZ, double offset)
    {
        var result = ValidateWithPhysics(RingJump(ringY, ringZ));

        var error = Assert.Single(result.Errors);
        Assert.Equal("physics.jump-ring", error.CheckId);
        Assert.Equal(16, error.PieceIndex);
        Assert.Equal(15, (int)error.Actual!["takeoffPiece"]!);
        Assert.Equal(offset, (double)error.Actual["offsetMetres"]!, 1);
    }

    [Fact]
    public void Ring_InAJump_Test_TooLow_TheCarPassesAboveIt()
    {
        // jump-test's low road ramp (piece 12, 421 km/h): a ring on the cell after its lip.
        var original = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "jump-test.spec.json")));
        TrackSpec WithRing(int y) => new() { Environment = original.Environment, Pieces = [.. original.Pieces.Take(13), Piece("checkpoint-ring", 22, y, 12), .. original.Pieces.Skip(13)] };

        // (jump-test's landings are refused since decision 183: the curves come before the car has settled; not this test's subject)
        static IEnumerable<ValidationIssue> Rings(ValidationResult r) => r.Errors.Where(e => e.CheckId != "physics.landing");
        var error = Assert.Single(Rings(ValidateWithPhysics(WithRing(3))));

        Assert.Equal("physics.jump-ring", error.CheckId);
        Assert.Equal(13, error.PieceIndex);
        Assert.True((double)error.Actual!["offsetMetres"]! > 0);

        var passed = ValidateWithPhysics(WithRing(4));
        Assert.Empty(Rings(passed));
    }

    [Fact]
    public void RingTestSpec_BothJumpsFlyThroughTheirRings()
    {
        // jump-test with a ring on each jump (the in-game demo, session 38).
        var spec = SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "ring-test.spec.json")));

        var result = ValidateWithPhysics(spec);

        // Only its landings are refused (decision 183: as jump-test's, the curves come before the car has settled).
        Assert.All(result.Errors, e => Assert.Equal("physics.landing", e.CheckId));
        Assert.Equal([6, 14], spec.Pieces.Select((p, i) => (p, i)).Where(a => a.p.Block == "checkpoint-ring").Select(a => a.i));
        Assert.Equal([5, 13], result.Profile!.Flights.Where(f => f.Jump).Select(f => f.TakeoffPiece));
    }

    [Fact]
    public void Ring_DrivenOntoFromTheRoad_IsNoJoint()
    {
        // Right against the ramp's foot on its level: the ring's opening fits no road end.
        var pieces = new List<SpecPiece> { Piece("road-start", 16, 3, 0) };
        for (var z = 1; z < 5; z++)
            pieces.Add(Piece("road-straight", 16, 3, z));
        pieces.Add(Piece("checkpoint-ring", 16, 1, 5));
        pieces.Add(Piece("road-finish", 16, 3, 6));

        var result = ValidateWithPhysics(new TrackSpec { Environment = "Stadium", Pieces = pieces });

        Assert.False(result.Valid);
        Assert.Contains(result.Errors, e => e.CheckId.StartsWith("geometry.") && e.PieceIndex == 5);
    }

    [Fact]
    public void Generator_LaysARing_OnAJump()
    {
        // Tech with many jumps, every one through a ring (the real types: 10 % of jumps, decision 132),
        // started 3 levels up (a ring can't stand on the ground, so jumps there get none).
        var prefabs = PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);
        var tech = TrackTypeJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "track-types"), Stadium, prefabs).Find("tech")!;
        var weights = new Dictionary<string, int>(tech.Weights) { ["road-ramp-low"] = 6, ["road-ramp"] = 3 };
        var type = tech with { Gaps = 40, Rings = 100, StartHeight = 3, Weights = weights };

        // (seed 59, generator 0.64.0, the only one in seeds 0–199 whose ring sits on a jump; before: 103, and 18 until
        // decision 183, whose jump landed too close to a curve to settle)
        var spec = RandomGenerator.Generate(Stadium, Table, 59, 30, prefabs, type);

        var ring = spec.Pieces.ToList().FindIndex(p => p.Block == "checkpoint-ring");
        Assert.True(ring > 0);
        var result = TrackValidator.Validate(spec, Stadium, prefabs, Table);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
        var jump = Assert.Single(result.Profile!.Flights, f => f.TakeoffPiece == ring - 1 && f.Jump);
        Assert.True(jump.LandingPiece > ring);
    }
}
