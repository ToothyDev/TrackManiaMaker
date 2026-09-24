using GBX.NET;
using GBX.NET.Engines.Game;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Tests;

public class MapIoTests
{
    /// <summary>TMNF 2.11.25 Stadium map from GBX.NET's test files (see data/templates/README.md).</summary>
    public static readonly string Template =
        Path.Combine(AppContext.BaseDirectory, "data", "templates", "Stadium.Challenge.Gbx");

    [Fact]
    public void Read_TemplateMap_ListsRealBlocks()
    {
        var map = MapReader.Read(Template);

        Assert.Equal("Stadium", map.Environment);
        Assert.Equal((32, 32, 32), (map.SizeX, map.SizeY, map.SizeZ));
        Assert.Equal(49, map.Blocks.Count);
        Assert.Equal(new MapBlock("StadiumRoadMainStartLine", 18, 2, 15, "North"), map.Blocks[2]);
        Assert.Equal(new MapBlock("StadiumRoadMainCheckpoint", 17, 1, 17, "North", IsGround: true), map.Blocks[7]);
        Assert.Contains(map.Blocks, b => b.Name == "StadiumRoadMainFinishLine");
    }

    [Fact]
    public void Write_ThenRead_GivesSameBlocks()
    {
        var blocks = DemoTrack.Create(straights: 3);

        var info = MapReader.Read(new MemoryStream(WriteToBytes(blocks)));

        Assert.Equal(blocks, info.Blocks);
        Assert.Equal("Stadium", info.Environment);
        Assert.Equal("test map", info.Name);
    }

    [Fact]
    public void Write_IsDeterministic()
    {
        var blocks = DemoTrack.Create(straights: 5);

        Assert.Equal(WriteToBytes(blocks), WriteToBytes(blocks));
    }

    [Fact]
    public void Write_ResetsTemplateOwnershipAndMedals()
    {
        var map = Gbx.ParseNode<CGameCtnChallenge>(new MemoryStream(WriteToBytes(DemoTrack.Create(1))));
        var template = Gbx.ParseNode<CGameCtnChallenge>(Template);

        Assert.NotNull(template.HashedPassword);
        Assert.Null(map.HashedPassword);
        Assert.Null(map.AuthorTime);
        Assert.Equal(MapWriter.AuthorName, map.AuthorLogin);
        Assert.NotEqual(template.MapUid, map.MapUid);
    }

    [Fact]
    public void Write_UpdatesHeaderXml()
    {
        var map = Gbx.ParseNode<CGameCtnChallenge>(new MemoryStream(WriteToBytes(DemoTrack.Create(1))));

        var header = System.Xml.Linq.XElement.Parse(map.Xml!);
        var ident = header.Element("ident")!;
        Assert.Equal(map.MapUid, (string?)ident.Attribute("uid"));
        Assert.Equal("test map", (string?)ident.Attribute("name"));
        Assert.Equal(MapWriter.AuthorName, (string?)ident.Attribute("author"));
        Assert.Equal("Stadium", (string?)header.Element("desc")!.Attribute("envir"));
        Assert.Equal("-1", (string?)header.Element("times")!.Attribute("authortime"));
    }

    [Fact]
    public void DemoTrack_IsStartStraightsFinishInALine()
    {
        var blocks = DemoTrack.Create(straights: 3);

        Assert.Equal(
            [DemoTrack.StartBlock, DemoTrack.RoadBlock, DemoTrack.RoadBlock, DemoTrack.RoadBlock, DemoTrack.FinishBlock],
            blocks.Select(b => b.Name));
        Assert.All(blocks, b => Assert.Equal((16, DemoTrack.GroundY, "North"), (b.X, b.Y, b.Direction)));
        Assert.Equal(Enumerable.Range(blocks[0].Z, 5), blocks.Select(b => b.Z));
    }

    [Fact]
    public void DemoTrack_TooLong_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DemoTrack.Create(straights: 31));

    private static byte[] WriteToBytes(IEnumerable<MapBlock> blocks)
    {
        var stream = new MemoryStream();
        MapWriter.Write(Template, stream, "test map", blocks, uidSeed: 1);
        return stream.ToArray();
    }
}
