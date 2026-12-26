using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// Street bumps (task 9.21, decision 133): the road dips across the block (the physics table's
/// <c>dip</c>), so the car hops out of it at speed, judged by the crest flights as any other.
/// </summary>
public class BumpTests
{
    private static readonly string[] StreetBumps = ["road-bump", "road-bump-slope", "road-bump-tilt"];

    [Fact]
    public void StreetBumps_DipAsMeasured_AndAreGenerated()
    {
        Assert.All(StreetBumps, id =>
        {
            Assert.Equal(1.83, Table.Blocks[id].Dip!.Value);
            Assert.True(Stadium.Find(id)!.Weight > 0);
        });
    }

    /// <summary>Real drives meet a street bump about once in 20 (decision 219): the types that list them do so far below any other part, but for obstacle (below) and the two that aren't like real tracks (decision 233).</summary>
    [Fact]
    public void StreetBumps_AreTheRarestPartsOfTheirTypes()
    {
        var listed = TestData.Types.Types.Values.Where(t => t.Id is not ("amplified" or "chaos" or "obstacle") && StreetBumps.Any(id => t.Weight(id) > 0)).ToList();
        Assert.Equal(["fullspeed", "tech"], listed.Select(t => t.Id).Order(StringComparer.Ordinal));
        Assert.All(listed, t => Assert.True(
            StreetBumps.Sum(t.Weight) * 10 <= t.Weights.Where(w => w.Value > 0 && !StreetBumps.Contains(w.Key)).Min(w => w.Value), t.Id));
    }

    /// <summary>Nadeo's 8 Obstacle tracks have one street bump, a flat one (decision 233): one per 27 km. It is on a hazards track, so that subtype lays them, in about one 30 s track of three (one Obstacle track in 10); every other obstacle is likelier.</summary>
    [Fact]
    public void StreetBumps_InObstacle_AreTheRarestObstacle()
    {
        var obstacle = TestData.Types.Find("obstacle/hazards")!;
        Assert.Equal("road-bump", Assert.Single(StreetBumps, id => obstacle.Weight(id) > 0));
        var others = obstacle.Weights.Where(w => w.Value > 0 && (w.Key.Contains("hole") || w.Key.Contains("ramp") || w.Key.Contains("stretch"))).ToList();
        Assert.All(others, w => Assert.True(obstacle.Weight("road-bump") < w.Value, w.Key));
    }

    [Fact]
    public void TypedTracks_LayStreetBumps()
    {
        var tech = TestData.Types.Find("tech")!.With(("road-bump", 1000), ("road-bump-slope", 1000));
        GeneratedTracks.Find(t => t.Pieces.Any(p => StreetBumps.Contains(p.Block)), tech);
    }

    [Fact]
    public void SlopedBump_IsASlopeStraight_SlopedAtBothEnds()
    {
        // User, session 39: the flat bump's piece, sloped; it sits "mid climb" (their replay matches).
        var slope = Stadium.Find("road-slope-straight")!;
        var bump = Stadium.Find("road-bump-slope")!;
        Assert.Equal(slope.Connectors.Select(c => (c.Side, c.Cell, c.Incline)), bump.Connectors.Select(c => (c.Side, c.Cell, c.Incline)));
    }

    [Fact]
    public void Line_DipsAcrossTheBump_DeepestInTheMiddle()
    {
        var spec = Chain(S, S, ("road-bump", 0), S, S, ("road-finish", 0));
        var blocks = spec.Pieces.Select(p => Stadium.Find(p.Block!)!).ToList();
        var placed = blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i])).ToList();
        var path = TrackPath.Follow(placed, Stadium.IntoAir);
        var line = DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], Table);

        var bump = line.Points.Where(p => p.Piece == 3).ToList();
        var road = line.Points[line.FirstPoint[2]].Height;
        Assert.Equal(road, bump[0].Height, 6);
        Assert.Equal(road, line.Points[line.FirstPoint[4]].Height, 6);
        var lowest = bump.MinBy(p => p.Height);
        Assert.Equal(road - 1.83, lowest.Height, 1);
        Assert.InRange(lowest.S - bump[0].S, 14, 18);
        // The road bends up out of the dip and back to flat: a crest the car can fly off.
        Assert.Contains(bump, p => p.Curvature < 0 && p.Grade > 0.1);
    }

    [Fact]
    public void BumpTest_IsValid_AndEveryBumpThrowsTheCar()
    {
        var spec = ReadSpec("bump-test.spec.json");
        var result = ValidateWithPhysics(spec);

        AssertValid(result);
        var bumps = spec.Pieces.Select((p, i) => (p, i)).Where(x => StreetBumps.Contains(x.p.Block)).Select(x => x.i).ToList();
        Assert.Equal(4, bumps.Count);
        Assert.All(bumps, i => Assert.Contains(result.Profile!.Flights, f => f.TakeoffPiece == i));

        // Without the dips the flat bumps are plain road: no hop there.
        var flat = Table with { Blocks = Table.Blocks.Where(b => b.Value.Dip is null).ToDictionary() };
        var plain = ValidateWithPhysics(spec, flat);
        Assert.DoesNotContain(plain.Profile!.Flights, f => f.TakeoffPiece == bumps[0] || f.TakeoffPiece == bumps[1]);
    }

    [Fact]
    public void PlatformBumps_AreNeverGenerated()
    {
        // User, session 39: in real maps they are decoration or "do not drive here" blocks.
        Assert.Null(Stadium.Blocks.FirstOrDefault(b => b.GameName.StartsWith("StadiumCircuitBumpUp", StringComparison.Ordinal)));
        var coverage = File.ReadAllText(TestData.PathTo("data", "catalog", "Stadium.coverage.json"));
        Assert.Contains("{\"gameName\": \"StadiumCircuitBumpUp\", \"reason\": \"user\"", coverage);
        Assert.Contains("{\"gameName\": \"StadiumCircuitBumpUp2\", \"reason\": \"user\"", coverage);
    }
}
