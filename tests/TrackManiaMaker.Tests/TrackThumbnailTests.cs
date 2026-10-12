using GBX.NET;
using GBX.NET.Engines.Game;
using SkiaSharp;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.GameData;
using TrackManiaMaker.Core.Maps;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>The map's thumbnail: the track from above with speed, height strip and label (task 14.1, decision 194).</summary>
public class TrackThumbnailTests
{
    private static readonly SKTypeface Font =
        TrackThumbnail.LoadFont(Path.Combine(AppContext.BaseDirectory, "data", "fonts", TrackThumbnail.FontFile));

    private static readonly BlockShapes Shapes = BlockShapes.Load(Path.Combine(AppContext.BaseDirectory, "data", "raw", "tmnf-blocks.json"));

    /// <summary>Start, a curve between straights, a checkpoint, finish: drawn with the given layers, with every block or without.</summary>
    private static SKBitmap Draw(ThumbnailLayers? layers = null, bool blocks = false)
    {
        var spec = Chain([S, S, ("road-curve-gt2", 0), S, ("road-checkpoint", 0), S, ("road-finish", 0)]);
        var line = TrackBuilder.Line(spec, Stadium, null, Table);
        return TrackThumbnail.Draw(line, Simulate(spec), Stadium.Grid.SizeX, layers ?? ThumbnailLayers.All, new ThumbnailText(12_340, "tech", 7), Font,
            blocks ? Blocks(spec, null) : null, Table.CellHeight, Stadium.Environment);
    }

    /// <summary>The map blocks of a track, placed in the world as the thumbnail draws them.</summary>
    private static List<ThumbnailBlock> Blocks(TrackManiaMaker.Core.Specs.TrackSpec spec, TrackManiaMaker.Core.Prefabs.PrefabLibrary? prefabs) =>
        [.. TrackBuilder.ToBlocks(spec, Stadium, prefabs).Select(b => new ThumbnailBlock(b.Name, Shapes.Place(b)!))];

    private static int Count(SKBitmap picture, SKColor color, int tolerance = 12)
    {
        var n = 0;
        foreach (var p in picture.Pixels)
            if (Math.Abs(p.Red - color.Red) <= tolerance && Math.Abs(p.Green - color.Green) <= tolerance && Math.Abs(p.Blue - color.Blue) <= tolerance)
                n++;
        return n;
    }

    [Fact]
    public void Draw_IsTheGameThumbnailSize_WithStartAndFinishMarked()
    {
        using var picture = Draw();

        Assert.Equal((256, 256), (picture.Width, picture.Height));
        Assert.True(Count(picture, SKColor.Parse("2FD15A")) > 10, "no green start dot");
        Assert.True(Count(picture, SKColor.Parse("E8333A")) > 10, "no red finish dot");
        Assert.True(Count(picture, SKColor.Parse("2E9BFF")) > 10, "no blue checkpoint dot");
    }

    [Fact]
    public void Draw_GeneratedTracks_WithEveryBlock_ShowTheirStartAndFinish()
    {
        foreach (var (seed, spec) in GeneratedTracks.First(3))
        {
            var line = TrackBuilder.Line(spec, Stadium, GeneratedTracks.Prefabs, Table);
            var profile = TrackManiaMaker.Core.Validation.TrackValidator.Validate(spec, Stadium, GeneratedTracks.Prefabs, Table).Profile;
            using var picture = TrackThumbnail.Draw(line, profile, Stadium.Grid.SizeX, ThumbnailLayers.All, new ThumbnailText(30_000, null, seed), Font,
                Blocks(spec, GeneratedTracks.Prefabs), Table.CellHeight, Stadium.Environment);

            Assert.True(Count(picture, SKColor.Parse("2FD15A")) > 10, $"seed {seed}: no green start dot");
            Assert.True(Count(picture, SKColor.Parse("E8333A")) > 10, $"seed {seed}: no red finish dot");
        }
    }

    [Fact]
    public void Draw_WithBlocks_DrawsTheRoadAsAsphalt_AndTheSpeedLineOnTop()
    {
        using var lines = Draw();
        using var blocks = Draw(blocks: true);
        using var bare = Draw(new ThumbnailLayers(Speed: false), blocks: true);

        Assert.True(Count(blocks, SKColor.Parse("5B6067"), 6) > 100, "no asphalt");
        Assert.True(Count(lines, SKColor.Parse("5B6067"), 6) < 10);
        Assert.True(Count(bare, SKColor.Parse("5B6067"), 6) > Count(blocks, SKColor.Parse("5B6067"), 6), "the speed line should cover some road");
    }

    [Fact]
    public void Draw_SameTrack_SamePicture()
    {
        using var a = Draw();
        using var b = Draw();

        Assert.Equal(TrackThumbnail.Encode(a), TrackThumbnail.Encode(b));
    }

    [Fact]
    public void Layers_LabelAndHeightStrip_DarkenTopAndBottom_OnlyWhenOn()
    {
        using var all = Draw();
        using var bare = Draw(new ThumbnailLayers(Speed: false, Profile: false, Label: false));
        static int Brightness(SKColor c) => c.Red + c.Green + c.Blue;

        // Corners: the label band (top) and the height strip (bottom) lie over the grass.
        Assert.True(Brightness(all.GetPixel(2, 2)) < Brightness(bare.GetPixel(2, 2)));
        Assert.True(Brightness(all.GetPixel(2, 253)) < Brightness(bare.GetPixel(2, 253)));
        // Without speed colours the road is light grey.
        Assert.True(Count(bare, SKColor.Parse("D9DCDF"), 4) > 100);
    }

    [Fact]
    public void Encode_StoresThePictureFlippedTopToBottom()
    {
        using var picture = new SKBitmap(256, 256, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(picture))
        {
            canvas.Clear(SKColors.Blue);
            canvas.DrawRect(SKRect.Create(0, 0, 128, 128), new SKPaint { Color = SKColors.Red }); // top left
        }

        using var stored = SKBitmap.Decode(TrackThumbnail.Encode(picture));

        Assert.Equal((256, 256), (stored.Width, stored.Height));
        Assert.True(stored.GetPixel(64, 192).Red > 200, "top left should be stored bottom left");
        Assert.True(stored.GetPixel(64, 64).Blue > 200);
        Assert.True(stored.GetPixel(192, 192).Blue > 200);
    }

    [Theory]
    [InlineData(40_800, "0:40.80")]
    [InlineData(61_234, "1:01.23")]
    public void FormatTime_AsTheGameShowsIt(int ms, string text) => Assert.Equal(text, TrackThumbnail.FormatTime(ms));

    [Fact]
    public void MapWriter_StoresTheThumbnail_OrKeepsTheTemplates()
    {
        using var picture = Draw();
        var jpeg = TrackThumbnail.Encode(picture);
        byte[] Written(byte[]? thumbnail)
        {
            var stream = new MemoryStream();
            MapWriter.Write(MapIoTests.Template, stream, "test map", DemoTrack.Create(1), uidSeed: 1, thumbnail: thumbnail);
            return Gbx.ParseNode<CGameCtnChallenge>(new MemoryStream(stream.ToArray())).Thumbnail!;
        }

        Assert.Equal(jpeg, Written(jpeg));
        Assert.Equal(Gbx.ParseNode<CGameCtnChallenge>(MapIoTests.Template).Thumbnail, Written(null));
    }
}
