using GBX.NET;
using GBX.NET.Engines.Game;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Tests;

public class MapIoTests
{
    public static readonly string Template =
        Path.Combine(AppContext.BaseDirectory, "data", "templates", "Stadium.Challenge.Gbx");

    /// <summary>User-made TMNF 2.11.25 map: start, 2 straights, curve, checkpoint, finish (task 1.1).</summary>
    public static readonly string Reference =
        Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium.Challenge.Gbx");

    /// <summary>User-made map: start, 3 straights, finish in one line (decision 35).</summary>
    public static readonly string ReferenceStraight =
        Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium-straight.Challenge.Gbx");

    [Fact]
    public void Read_ReferenceMap_ListsExactBlocks()
    {
        var map = MapReader.Read(Reference);

        Assert.Equal("TMMakerTest", map.Name);
        Assert.Equal("Stadium", map.Environment);
        Assert.Equal((32, 32, 32), (map.SizeX, map.SizeY, map.SizeZ));
        Assert.Equal(
            [
                new MapBlock("StadiumRoadMainStartLine", 19, 1, 16, "North", true),
                new MapBlock("StadiumRoadMain", 19, 1, 17, "North", true, 3, 3),
                new MapBlock("StadiumRoadMainGTCurve2", 18, 1, 19, "East", true),
                new MapBlock("StadiumRoadMain", 19, 1, 18, "North", true, 3, 2),
                new MapBlock("StadiumRoadMainCheckpoint", 17, 1, 20, "East", true),
                new MapBlock("StadiumRoadMainFinishLine", 16, 1, 20, "East", true),
            ],
            map.Blocks);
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

    /// <summary>
    /// A block's skin (task 10.7f, decision 164) is written as the editor stores the game's own: the skin flag, author Nadeo,
    /// a skin node with chunk 002 only; and read back.
    /// </summary>
    [Fact]
    public void Write_ThenRead_KeepsSkins()
    {
        const string arrow = @"Skins\Any\Advertisement\SignRight.bik";
        MapBlock[] blocks = [.. DemoTrack.Create(straights: 1), new MapBlock("StadiumPlatformWallPub2", 5, 5, 5, "South", Skin: arrow)];

        var bytes = WriteToBytes(blocks);

        Assert.Equal(blocks, MapReader.Read(new MemoryStream(bytes)).Blocks);
        var sign = Gbx.ParseNode<CGameCtnChallenge>(new MemoryStream(bytes)).GetBlocks().Single(b => b.Name == "StadiumPlatformWallPub2");
        Assert.Equal((0x8000, "Nadeo", ""), (sign.Flags & 0x8000, sign.Author, sign.Skin!.ParentPackDesc!.FilePath));
        Assert.Equal([0x03059002u], sign.Skin.Chunks.Select(c => c.Id));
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
    public void DemoTrack_MatchesUsersHandBuiltStraight()
    {
        var manual = MapReader.Read(ReferenceStraight).Blocks;
        var demo = DemoTrack.Create(straights: 3);

        // Same blocks, shapes and directions; only the position on the map differs.
        var (dx, dz) = (manual[0].X - demo[0].X, manual[0].Z - demo[0].Z);
        Assert.Equal(manual, demo.Select(b => b with { X = b.X + dx, Z = b.Z + dz }));
    }

    [Fact]
    public void Write_ReferenceBlocks_RoundTripsExactly()
    {
        var reference = MapReader.Read(Reference).Blocks;

        Assert.Equal(reference, MapReader.Read(new MemoryStream(WriteToBytes(reference))).Blocks);
    }

    [Fact]
    public void DemoTrack_TooLong_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DemoTrack.Create(straights: 31));

    [Fact]
    public void ClipBlock_IsWrittenAsTheEditorStoresIt()
    {
        // The editor's cap on an open road end (decision 189): flags 0x2FC0, read back as clip with sub-variant 63.
        var clip = new MapBlock("StadiumGrassClip", 16, 9, 18, "North", SubVariant: 63, IsClip: true);

        var read = MapReader.Read(new MemoryStream(WriteToBytes([clip]))).Blocks;

        Assert.Equal(clip, Assert.Single(read));
    }

    [Theory]
    // Author time → gold, silver, bronze as the user's maps have them (decision 193).
    [InlineData(50.98, 50980, 55000, 62000, 77000)]
    [InlineData(28.33, 28330, 31000, 34000, 43000)]
    [InlineData(57.58, 57580, 62000, 70000, 87000)]
    [InlineData(50.0, 50000, 54000, 61000, 76000)] // whole products still go up a second
    [InlineData(12.3456, 12350, 14000, 15000, 19000)] // author time to the hundredth
    public void MedalTimes_SpaceMedalsAsTheEditorDoes(double seconds, int author, int gold, int silver, int bronze) =>
        Assert.Equal(new MedalTimes(author, gold, silver, bronze), MedalTimes.FromAuthorTime(seconds));

    [Fact]
    public void Write_WithMedals_StoresThemInMapAndHeader()
    {
        var medals = MedalTimes.FromAuthorTime(28.33);
        var map = Gbx.ParseNode<CGameCtnChallenge>(new MemoryStream(WriteToBytes(DemoTrack.Create(1), medals)));

        Assert.Equal(28330, map.AuthorTime?.TotalMilliseconds);
        Assert.Equal(31000, map.GoldTime?.TotalMilliseconds);
        Assert.Equal(34000, map.SilverTime?.TotalMilliseconds);
        Assert.Equal(43000, map.BronzeTime?.TotalMilliseconds);
        Assert.Equal(28330, map.AuthorScore);
        Assert.Equal(TimeSpan.FromMilliseconds(28330), MapReader.Read(new MemoryStream(WriteToBytes(DemoTrack.Create(1), medals))).AuthorTime);
        var times = System.Xml.Linq.XElement.Parse(map.Xml!).Element("times")!;
        Assert.Equal(["43000", "34000", "31000", "28330", "28330"],
            new[] { "bronze", "silver", "gold", "authortime", "authorscore" }.Select(a => (string?)times.Attribute(a)));
    }

    private static byte[] WriteToBytes(IEnumerable<MapBlock> blocks, MedalTimes? medals = null)
    {
        var stream = new MemoryStream();
        MapWriter.Write(Template, stream, "test map", blocks, uidSeed: 1, medals: medals);
        return stream.ToArray();
    }
}
