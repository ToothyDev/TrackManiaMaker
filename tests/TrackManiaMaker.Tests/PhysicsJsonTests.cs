using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Physics;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class PhysicsJsonTests
{
    private static string StadiumJson => File.ReadAllText(TestData.PathTo("data", "physics", "Stadium.json"));

    /// <summary>The Stadium table with one change made to its JSON.</summary>
    private static PhysicsFormatException Broken(Action<JsonObject> change)
    {
        var json = JsonNode.Parse(StadiumJson)!.AsObject();
        change(json);
        return Assert.Throws<PhysicsFormatException>(() => PhysicsJson.Read(json.ToJsonString()));
    }

    [Fact]
    public void StadiumTable_EveryValueHasAKnownSource()
    {
        var t = PhysicsJson.Read(StadiumJson);

        PhysicsValue[] values = [t.CellWidth, t.CellHeight, t.Gravity, t.SlopeGrade, t.MaxSpeed,
            t.LineOffset, t.LineSmoothing, t.StartRun, t.FinishRun, t.BumpHeight, t.GateHeight,
            t.Margins.CurveSpeed, t.Margins.MinSpeed, t.Margins.LandingClearance];
        Assert.All(values, v => Assert.Contains(v.Source, PhysicsJson.Sources));
        Assert.All(t.Acceleration.Points.Concat(t.Braking.Points).Concat(t.CornerGrip.Points), p => Assert.Contains(p.Source, PhysicsJson.Sources));
    }

    [Fact]
    public void UnknownField_IsAnError()
    {
        var e = Broken(j => j["gravityy"] = 1);

        Assert.Equal("physics.unknown-field", e.CheckId);
        Assert.Equal("/gravityy", e.Path);
    }

    [Fact]
    public void MissingValue_IsAnError()
    {
        var e = Broken(j => j.Remove("braking"));

        Assert.Equal("physics.missing-field", e.CheckId);
        Assert.Equal("/braking", e.Path);
    }

    [Fact]
    public void UnknownSource_IsAnError()
    {
        var e = Broken(j => j["gravity"]!["source"] = "guess");

        Assert.Equal("physics.invalid-value", e.CheckId);
        Assert.Equal("/gravity/source", e.Path);
    }

    [Fact]
    public void Material_WithoutNumbersOrWithABlockTwice_IsAnError()
    {
        var bare = Broken(j => j["materials"]!["dirt"] = new JsonObject { ["blocks"] = new JsonArray("dirt-straight") });
        Assert.Equal(("physics.missing-field", "/materials/dirt"), (bare.CheckId, bare.Path));

        var twice = Broken(j => j["materials"]!["dirt"]!["blocks"] = new JsonArray("dirt-straight", "dirt-straight"));
        Assert.Equal(("physics.invalid-value", "/materials/dirt/blocks/1"), (twice.CheckId, twice.Path));
    }

    [Fact]
    public void Material_LossPointsGoByShareOfGrip()
    {
        var e = Broken(j => j["materials"]!["dirt"]!["corneringLoss"]!["points"]![0] = new JsonObject { ["speed"] = 0, ["value"] = 0, ["source"] = "estimate" });
        Assert.Equal(("physics.unknown-field", "/materials/dirt/corneringLoss/points/0/speed"), (e.CheckId, e.Path));
    }

    [Fact]
    public void Material_OfAnUnknownBlock_IsAnError()
    {
        var json = JsonNode.Parse(StadiumJson)!.AsObject();
        json["materials"]!["dirt"]!["blocks"] = new JsonArray("dirt-nonsense");
        var e = Assert.Throws<PhysicsFormatException>(() => PhysicsJson.ReadForEnvironment(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()), Stadium));

        Assert.Equal(("physics.unknown-block", "/materials/dirt/blocks"), (e.CheckId, e.Path));
    }

    [Fact]
    public void ImpossibleNumber_IsAnError()
    {
        Assert.Equal("/gravity/value", Broken(j => j["gravity"]!["value"] = -24).Path);
        Assert.Equal("/margins/curveSpeed/value", Broken(j => j["margins"]!["curveSpeed"]!["value"] = 1.5).Path);
    }

    [Fact]
    public void CurveSpeeds_MustGoUp()
    {
        var e = Broken(j => j["acceleration"]!["points"]![2]!["speed"] = 10);

        Assert.Equal("/acceleration/points/2/speed", e.Path);
    }

    [Fact]
    public void RingOpening_NeedsBothBounds()
    {
        // (task 9.17) a ring's opening: ringBelow and ringAbove come together.
        var e = Broken(j => j["blocks"]!["checkpoint-ring"]!.AsObject().Remove("ringAbove"));

        Assert.Equal("physics.missing-field", e.CheckId);
        var ring = PhysicsJson.Read(StadiumJson).Blocks["checkpoint-ring"];
        Assert.Equal(6.8, ring.RingBelow!.Value);
        Assert.Equal(4.7, ring.RingAbove!.Value);
    }

    [Fact]
    public void Landing_IsRead_AndARideLandingNeedsBothValues()
    {
        // (decision 183) how cars land: the table's spins and settling, a tilt block's own spin, a gap loop's exit landing.
        var table = PhysicsJson.Read(StadiumJson);
        Assert.Equal((0.11, 7.0, 0.3), (table.Landing!.RoadSpin.Value, table.Landing.SettlePerDegree.Value, table.Landing.HitShare.Value));
        Assert.Equal(0.33, table.Blocks["tilt-transition2-left"].TakeoffSpin!.Value);
        Assert.Equal(8 + 7 * 20 + 2 * 3.0, table.Landing.Settle(8, slip: 35, hit: 3), 6);

        var e = Broken(j => j["blocks"]!["platform-quarter-pipe"]!.AsObject().Remove("exitImpact"));

        Assert.Equal("physics.missing-field", e.CheckId);
        Assert.Equal("/blocks/platform-quarter-pipe", e.Path);
    }

    [Fact]
    public void TurboRange_NeedsAllThreeValues_InOrder()
    {
        // (issue #36, decision 220) a roulette's weakest, typical and strongest boost.
        var roulette = PhysicsJson.Read(StadiumJson).Blocks["road-turbo-roulette"];
        Assert.Equal((1.0, 1.25, 1.5), (roulette.TurboWeakest!.Value, roulette.Turbo!.Value, roulette.TurboStrongest!.Value));

        foreach (var field in (string[])["turbo", "turboWeakest", "turboStrongest"])
            Assert.Equal("physics.missing-field", Broken(j => j["blocks"]!["road-turbo-roulette"]!.AsObject().Remove(field)).CheckId);
        var e = Broken(j => j["blocks"]!["road-turbo-roulette"]!["turboStrongest"]!["value"] = 1.2);

        Assert.Equal(("physics.invalid-value", "/blocks/road-turbo-roulette"), (e.CheckId, e.Path));
    }

    [Fact]
    public void WallClimb_NeedsAWallPath()
    {
        // (task 10.7j) wallClimb grows a block's wallPath, so it needs one.
        var e = Broken(j => j["blocks"]!["platform-loop-end"]!.AsObject().Remove("wallPath"));

        Assert.Equal("physics.missing-field", e.CheckId);
        Assert.Equal("/blocks/platform-loop-end", e.Path);
    }

    [Fact]
    public void BlockNotInTheCatalog_IsAnError()
    {
        var json = JsonNode.Parse(StadiumJson)!.AsObject();
        json["blocks"] = new JsonObject { ["road-loop"] = new JsonObject { ["minEntrySpeed"] = new JsonObject { ["value"] = 200, ["source"] = "estimate" } } };
        var dir = Directory.CreateTempSubdirectory();
        File.WriteAllText(Path.Combine(dir.FullName, "Stadium.json"), json.ToJsonString());

        var e = Assert.Throws<PhysicsFormatException>(() => PhysicsJson.LoadForEnvironment(dir.FullName, Stadium));

        Assert.Equal("physics.unknown-block", e.CheckId);
        dir.Delete(recursive: true);
    }
}
