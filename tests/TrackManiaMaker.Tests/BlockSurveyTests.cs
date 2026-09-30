using System.Text;
using System.Text.Json;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Replays;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

public class BlockSurveyTests
{
    /// <summary>
    /// "T": a 1-cell classic block with a clip on its North and South ends.
    /// "R": a 1-cell "smart" road block (class Road) with a clip on all 4 ends.
    /// </summary>
    private static BlockShapes Shapes => BlockShapes.Read(Encoding.UTF8.GetBytes("""
        {
          "blocks": [
            {
              "name": "T",
              "class": "CGameCtnBlockInfoClassic",
              "groundUnits": [
                { "x": 0, "y": 0, "z": 0, "clips": { "all": [
                    { "file": "Clip/TClip.TMEDClip.Gbx" },
                    {},
                    { "file": "Clip/TClip.TMEDClip.Gbx" },
                    {}
                ] } }
              ]
            },
            {
              "name": "R",
              "class": "CGameCtnBlockInfoRoad",
              "groundUnits": [
                { "x": 0, "y": 0, "z": 0, "clips": { "all": [
                    { "file": "Clip/RClip.TMEDClip.Gbx" },
                    { "file": "Clip/RClip.TMEDClip.Gbx" },
                    { "file": "Clip/RClip.TMEDClip.Gbx" },
                    { "file": "Clip/RClip.TMEDClip.Gbx" }
                ] } }
              ]
            }
          ]
        }
        """));

    [Fact]
    public void MapSurvey_CountsBlocksClipPairsRoadVariantsAndJoins()
    {
        // T - R - T along +Z, all facing North: R joins T on both its North and South ends.
        var map = new MapInfo("Bridge", "Stadium", 32, 32, 32,
        [
            new MapBlock("T", 5, 1, 0, "North"),
            new MapBlock("R", 5, 1, 1, "North"),
            new MapBlock("T", 5, 1, 2, "North"),
        ]);

        var result = BlockSurvey.Run(Shapes, "Stadium", [map], []);

        Assert.Equal(1, result.Maps);
        var pair = Assert.Single(result.ClipPairs);
        Assert.Equal("RClip", pair.A);
        Assert.Equal("TClip", pair.B);
        Assert.Equal(2, pair.Count); // both joints (T-R and R-T) are the same clip kinds

        var t = result.Blocks.Single(b => b.Name == "T");
        Assert.Equal(1, t.Maps);
        Assert.Equal(2, t.Placed);
        var north = t.Ends.Single(e => e.Side == Direction.North);
        var join = Assert.Single(north.Joins);
        Assert.Equal("R", join.Block);

        var r = result.Blocks.Single(b => b.Name == "R");
        Assert.Equal(1, r.Maps);
        Assert.Equal(1, r.Placed);
        var variant = Assert.Single(r.RoadVariants);
        Assert.Equal(0, variant.Variant);
        Assert.Equal(1, variant.Count);
        var sides = Assert.Single(variant.Sides);
        Assert.Equal("NS", sides.Sides);
        Assert.Equal(1, sides.Count);
    }

    private static MapInfo CrossingMap => new("Crossing", "Stadium", 32, 32, 32,
    [
        new MapBlock("T", 19, 1, 16, "North"),
        new MapBlock("T", 19, 1, 17, "North"),
    ]);

    /// <summary>x is the middle of cell 19 (32 m wide); y is 8 m (block y = 1) plus the car's height above the road.</summary>
    private static CarSample Sample(double time, double z, double vy = 0) =>
        new(time, new Vec3(19.5 * 32, 8 + BlockSurvey.CarHeight, z), new Vec3(0, vy, 30), Gas: 1, Brake: 0, Steer: 0);

    [Fact]
    public void ReplaySurvey_FlatCrossing_GivesOutInAndZeroHeightAndGrade()
    {
        var replay = new ReplayInfo(CrossingMap, "Driver", TimeSpan.FromSeconds(1), [], 0.1,
            [Sample(0, 543), Sample(0.1, 546)]);

        var result = BlockSurvey.Run(Shapes, "Stadium", [], [replay]);

        var t = result.Blocks.Single(b => b.Name == "T");
        var north = t.Ends.Single(e => e.Side == Direction.North); // the first block's exit
        var south = t.Ends.Single(e => e.Side == Direction.South); // the second block's entry

        Assert.Equal(1, north.Out);
        Assert.Equal(1, south.In);
        Assert.Equal(0, north.Height!.Value, 2);
        Assert.Equal(0, south.Height!.Value, 2);
        Assert.Equal(0, north.Grade!.Value, 2);
        Assert.Equal(0, south.Grade!.Value, 2);
    }

    [Fact]
    public void ReplaySurvey_ClimbingCrossing_GivesGradeSeenDrivingOut()
    {
        var replay = new ReplayInfo(CrossingMap, "Driver", TimeSpan.FromSeconds(1), [], 0.1,
            [Sample(0, 543, vy: 7.5), Sample(0.1, 546, vy: 7.5)]);

        var result = BlockSurvey.Run(Shapes, "Stadium", [], [replay]);

        var t = result.Blocks.Single(b => b.Name == "T");
        var north = t.Ends.Single(e => e.Side == Direction.North);
        var south = t.Ends.Single(e => e.Side == Direction.South);

        Assert.Equal(0.25, north.Grade!.Value, 3);
        Assert.Equal(-0.25, south.Grade!.Value, 3);
    }

    [Fact]
    public void ReplaySurvey_SamplesAfterRaceTimePlusBuffer_AreIgnored()
    {
        // RaceTime is 0.1 s, so the cutoff is 0.15 s; the third sample (0.3 s) must not count.
        var replay = new ReplayInfo(CrossingMap, "Driver", TimeSpan.FromSeconds(0.1), [], 0.1,
            [Sample(0, 543), Sample(0.1, 546), Sample(0.3, 546)]);

        var result = BlockSurvey.Run(Shapes, "Stadium", [], [replay]);

        var t = result.Blocks.Single(b => b.Name == "T");
        Assert.Equal(2, t.Samples);
        var north = t.Ends.Single(e => e.Side == Direction.North);
        Assert.Equal(1, north.Out);
    }

    [Fact]
    public void Write_IsDeterministicAndValidJsonWithAFormatVersion()
    {
        var map = new MapInfo("Bridge", "Stadium", 32, 32, 32,
        [
            new MapBlock("T", 5, 1, 0, "North"),
            new MapBlock("R", 5, 1, 1, "North"),
            new MapBlock("T", 5, 1, 2, "North"),
        ]);
        var result = BlockSurvey.Run(Shapes, "Stadium", [map], []);

        var first = BlockSurveyJson.Write(result);
        var second = BlockSurveyJson.Write(result);

        Assert.Equal(first, second);
        using var doc = JsonDocument.Parse(first);
        Assert.True(doc.RootElement.TryGetProperty("formatVersion", out _));
    }
}
