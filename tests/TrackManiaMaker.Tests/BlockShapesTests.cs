using System.Text;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Tests;

public class BlockShapesTests
{
    private static BlockShapes Read(string json) => BlockShapes.Read(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Read_ParsesNameClassWayPointTypeAndUnits()
    {
        var shapes = Read("""
            {
              "blocks": [
                {
                  "name": "Finish",
                  "class": "CGameCtnBlockInfoClassic",
                  "wayPointType": "Finish",
                  "groundUnits": [ { "x": 0, "y": 0, "z": 0, "clips": { "all": [{}, {}, {}, {}] } } ],
                  "airUnits": []
                }
              ]
            }
            """);

        var shape = shapes.Find("Finish")!;
        Assert.Equal("Finish", shape.Name);
        Assert.Equal("CGameCtnBlockInfoClassic", shape.ClassName);
        Assert.Equal("Finish", shape.WayPointType);
        Assert.Single(shape.GroundUnits);
        Assert.Empty(shape.AirUnits);
        Assert.Null(shapes.Find("Missing"));
    }

    [Fact]
    public void IsSmartRoad_OnlyForTheRoadClass()
    {
        var shapes = Read("""
            {
              "blocks": [
                { "name": "Road", "class": "CGameCtnBlockInfoRoad", "groundUnits": [] },
                { "name": "Classic", "class": "CGameCtnBlockInfoClassic", "groundUnits": [] }
              ]
            }
            """);

        Assert.True(shapes.Find("Road")!.IsSmartRoad);
        Assert.False(shapes.Find("Classic")!.IsSmartRoad);
    }

    [Fact]
    public void Units_FallsBackToTheOtherList_WhenEmpty()
    {
        var shapes = Read("""
            {
              "blocks": [
                {
                  "name": "AirOnly",
                  "class": "CGameCtnBlockInfoClassic",
                  "airUnits": [ { "x": 0, "y": 0, "z": 0, "clips": { "all": [{}, {}, {}, {}] } } ]
                }
              ]
            }
            """);
        var shape = shapes.Find("AirOnly")!;

        Assert.Empty(shape.GroundUnits);
        Assert.Single(shape.AirUnits);
        Assert.Same(shape.AirUnits, shape.Units(ground: true)); // no ground units: falls back to air
        Assert.Same(shape.AirUnits, shape.Units(ground: false));
    }

    [Fact]
    public void Place_UnknownBlock_ReturnsNull()
    {
        var shapes = Read("""{ "blocks": [] }""");

        Assert.Null(shapes.Place(new MapBlock("Nope", 0, 1, 0, "North")));
        Assert.Null(shapes.Find("Nope"));
    }

    /// <summary>
    /// docs/catalog-format.md, "Check against the reference map": the GT curve is stored at
    /// (18, 1, 19) facing East. The East connector on local cell (0,0) ends up on world cell
    /// (19, 19), side South; the North connector on local cell (1,1) ends up on world cell
    /// (18, 20), side East.
    /// </summary>
    [Fact]
    public void Place_TwoByTwoBlockFacingEast_MatchesTheReferenceMapWorkedExample()
    {
        var shapes = Read("""
            {
              "blocks": [
                {
                  "name": "StadiumRoadMainGTCurve2",
                  "class": "CGameCtnBlockInfoClassic",
                  "groundUnits": [
                    { "x": 0, "y": 0, "z": 0, "clips": { "all": [ {}, { "file": "Clip/StadiumRoadMainClip.TMEDClip.Gbx" }, {}, {} ] } },
                    { "x": 1, "y": 0, "z": 0, "clips": { "all": [ {}, {}, {}, {} ] } },
                    { "x": 0, "y": 0, "z": 1, "clips": { "all": [ {}, {}, {}, {} ] } },
                    { "x": 1, "y": 0, "z": 1, "clips": { "all": [ { "file": "Clip/StadiumRoadMainClip.TMEDClip.Gbx" }, {}, {}, {} ] } }
                  ]
                }
              ]
            }
            """);

        var placed = shapes.Place(new MapBlock("StadiumRoadMainGTCurve2", 18, 1, 19, "East", IsGround: true));

        Assert.NotNull(placed);
        Assert.Equal(4, placed!.Count);
        var eastCorner = placed.Single(u => u.Unit.Cell == new GridCell(0, 0, 0));
        Assert.Equal(new GridCell(19, 1, 19), eastCorner.World);
        Assert.Equal("StadiumRoadMainClip", eastCorner.WorldClips[2]); // South

        var northCorner = placed.Single(u => u.Unit.Cell == new GridCell(1, 0, 1));
        Assert.Equal(new GridCell(18, 1, 20), northCorner.World);
        Assert.Equal("StadiumRoadMainClip", northCorner.WorldClips[1]); // East
    }

    [Theory]
    [InlineData("North", "ClipN", "ClipE", "ClipS", "ClipW")]
    [InlineData("East", "ClipW", "ClipN", "ClipE", "ClipS")]
    [InlineData("South", "ClipS", "ClipW", "ClipN", "ClipE")]
    [InlineData("West", "ClipE", "ClipS", "ClipW", "ClipN")]
    public void Place_RotatesClipsByDirection(string direction, string worldNorth, string worldEast, string worldSouth, string worldWest)
    {
        var shapes = Read("""
            {
              "blocks": [
                {
                  "name": "Rotor",
                  "class": "CGameCtnBlockInfoClassic",
                  "groundUnits": [
                    { "x": 0, "y": 0, "z": 0, "clips": { "all": [
                        { "file": "Clip/ClipN.TMEDClip.Gbx" },
                        { "file": "Clip/ClipE.TMEDClip.Gbx" },
                        { "file": "Clip/ClipS.TMEDClip.Gbx" },
                        { "file": "Clip/ClipW.TMEDClip.Gbx" }
                    ] } }
                  ]
                }
              ]
            }
            """);

        var placed = shapes.Place(new MapBlock("Rotor", 5, 1, 5, direction, IsGround: true));

        var unit = Assert.Single(placed!);
        Assert.Equal(new GridCell(5, 1, 5), unit.World);
        Assert.Equal([worldNorth, worldEast, worldSouth, worldWest], unit.WorldClips);
    }
}
