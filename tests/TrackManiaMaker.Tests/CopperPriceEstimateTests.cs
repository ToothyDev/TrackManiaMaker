using System.Xml.Linq;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Tests;

/// <summary>The estimated copper price of a map (decision 199; an estimate, the game's formula is unknown).</summary>
public class CopperPriceEstimateTests
{
    private static readonly CopperPriceEstimate Stadium = CopperPriceEstimate.Load(TestData.PathTo("data", "coppers", "Stadium.json"));

    [Theory]
    [InlineData("data", "templates", "Stadium.Challenge.Gbx")]
    [InlineData("testdata", "reference-stadium.Challenge.Gbx", null)]
    [InlineData("testdata", "reference-stadium-straight.Challenge.Gbx", null)]
    public void Estimate_IsCloseToThePriceTheGameStoredInUserMadeMaps(string dir, string file, string? file2)
    {
        var map = MapReader.Read(file2 is null ? TestData.PathTo(dir, file) : TestData.PathTo(dir, file, file2));

        Assert.NotNull(map.Cost);
        Assert.InRange(Stadium.Estimate(map.Blocks), map.Cost.Value * 0.95, map.Cost.Value * 1.05);
    }

    [Fact]
    public void Estimate_GrowsWithTheBlocks_AndTerrainIsFree()
    {
        MapBlock Block(string name) => new(name, 3, 1, 3, "North");
        var road = Stadium.Estimate([Block("StadiumRoadMain")]);

        Assert.True(Stadium.Estimate([Block("StadiumRoadMain"), Block("StadiumRoadMain")]) > road);
        Assert.Equal(road, Stadium.Estimate([Block("StadiumRoadMain"), Block("StadiumGrass")]));
        Assert.True(Stadium.Estimate([Block("NotARealBlock")]) > Stadium.Estimate([]), "an unlisted block costs the default");
    }

    [Fact]
    public void MapWriter_WritesTheEstimatedPrice_IntoTheMapAndItsHeader()
    {
        var blocks = DemoTrack.Create(25);
        var stream = new MemoryStream();
        MapWriter.Write(MapIoTests.Template, stream, "test map", blocks, uidSeed: 1, coppers: Stadium);

        stream.Position = 0;
        var map = GBX.NET.Gbx.ParseNode<GBX.NET.Engines.Game.CGameCtnChallenge>(stream);
        var price = Stadium.Estimate(blocks);
        Assert.NotEqual(MapReader.Read(MapIoTests.Template).Cost, price);
        Assert.Equal(price, map.Cost);
        Assert.Equal(price.ToString(), (string?)XElement.Parse(map.Xml!).Element("desc")!.Attribute("price"));
    }
}
