using System.Xml.Linq;
using GBX.NET;
using GBX.NET.Engines.Game;
using TmEssentials;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// Writes TMNF maps by taking an existing map of the same environment as template
/// (GBX.NET cannot create a TMNF map from nothing) and replacing its blocks.
/// </summary>
public static class MapWriter
{
    /// <summary>Name written as map author, so generated maps are not attributed to the template's author.</summary>
    public const string AuthorName = AppInfo.Name;

    /// <summary>
    /// Writes a map with exactly <paramref name="blocks"/> to <paramref name="output"/>.
    /// The map has no password and carries <paramref name="medals"/>; without them it is unvalidated (no medal times).
    /// <paramref name="uidSeed"/> makes the map UID deterministic. <paramref name="thumbnail"/> = the JPEG the map browser shows
    /// (<see cref="TrackThumbnail.Encode"/>); null keeps the template's. <paramref name="coppers"/> gives the map an
    /// estimated copper price (decision 199; the game's formula is unknown); null keeps the template's price.
    /// </summary>
    public static void Write(string templatePath, Stream output, string mapName, IEnumerable<MapBlock> blocks, int uidSeed,
        IReadOnlyList<CameraClip>? clips = null, MedalTimes? medals = null, byte[]? thumbnail = null, CopperPriceEstimate? coppers = null) =>
        Write(File.ReadAllBytes(templatePath), output, mapName, blocks, uidSeed, clips, medals, thumbnail, coppers);

    /// <inheritdoc cref="Write(string, Stream, string, IEnumerable{MapBlock}, int, IReadOnlyList{CameraClip}?, MedalTimes?, byte[], CopperPriceEstimate?)"/>
    public static void Write(byte[] template, Stream output, string mapName, IEnumerable<MapBlock> blocks, int uidSeed,
        IReadOnlyList<CameraClip>? clips = null, MedalTimes? medals = null, byte[]? thumbnail = null, CopperPriceEstimate? coppers = null)
    {
        blocks = blocks.ToList();
        GbxSetup.Ensure();
        using var templateFile = new MemoryStream(template);
        var gbx = Gbx.Parse<CGameCtnChallenge>(templateFile);
        var map = gbx.Node;

        map.RemoveAllBlocks();
        foreach (var b in blocks)
        {
            var direction = Enum.Parse<Direction>(b.Direction);
            var block = map.PlaceBlock(b.Name, new Int3(b.X, b.Y, b.Z), direction, b.IsGround, b.Variant, b.SubVariant);
            if (b.Skin is { } skin)
                Skin(block, skin);
            if (b.IsClip)
                block.Flags |= ClipFlag;
        }

        if (clips is { Count: > 0 })
            map.ClipGroupInGame = ClipGroup(clips);

        map.MapName = mapName;
        map.AuthorLogin = AuthorName;
        map.AuthorNickname = AuthorName;
        map.BronzeTime = Time(medals?.Bronze);
        map.SilverTime = Time(medals?.Silver);
        map.GoldTime = Time(medals?.Gold);
        map.AuthorTime = Time(medals?.Author);
        map.AuthorScore = medals?.Author ?? Unvalidated; // a race map's author score is its author time
        if (thumbnail is not null)
            map.Thumbnail = thumbnail;
        if (coppers is not null)
            map.Cost = coppers.Estimate(blocks); // an estimate, see CopperPriceEstimate
        map.RemovePassword();
        map.GenerateMapUid(uidSeed); // also recomputes the checksum (CRC32)
        map.Xml = UpdateHeaderXml(map.Xml, map, medals);

        gbx.Save(output);
    }

    /// <summary>What the game stores as medal times and author score of a map nobody has validated.</summary>
    private const int Unvalidated = -1;

    private static TimeInt32? Time(int? milliseconds) => milliseconds is { } ms ? TimeInt32.FromMilliseconds(ms) : null;

    /// <summary>The block flag the editor sets on a clip block, the cap of an open road end (decision 189: flags 0x2FC0 = this + sub-variant 63).</summary>
    private const int ClipFlag = 0x2000;

    /// <summary>
    /// Gives a block its skin as the editor stores one of the game's own (task 10.7f, decision 164, read from the user's maps):
    /// the skin flag (0x8000), author "Nadeo", and a skin node with only chunk 002 (no text, the file, an empty parent).
    /// </summary>
    private static void Skin(CGameCtnBlock block, string file)
    {
        var skin = new CGameCtnBlockSkin { Text = "", PackDesc = new PackDesc(file, null, ""), ParentPackDesc = new PackDesc("", null, "") };
        skin.CreateChunk<CGameCtnBlockSkin.Chunk03059002>();
        block.Skin = skin;
        block.Author = "Nadeo";
        block.Flags |= 0x8000;
    }

    /// <summary>
    /// The map's in-game clips (task 10.11, decision 173), built as the user's maps store them (MediaTracker, chunk ids as
    /// read from them): each clip with its trigger cells, no condition; a first-person clip has one track ("keep playing",
    /// so the camera stays after its 3 s) with a game-camera block set to the car's inside view, a reset clip no track.
    /// </summary>
    private static CGameCtnMediaClipGroup ClipGroup(IReadOnlyList<CameraClip> clips)
    {
        var group = new CGameCtnMediaClipGroup { Clips = [] };
        group.CreateChunk<CGameCtnMediaClipGroup.Chunk0307A003>();
        foreach (var c in clips)
        {
            var clip = new CGameCtnMediaClip { Name = c.Name, Tracks = [], LocalPlayerClipEntIndex = -1 };
            clip.CreateChunk<CGameCtnMediaClip.Chunk03079004>();
            clip.CreateChunk<CGameCtnMediaClip.Chunk03079005>();
            clip.CreateChunk<CGameCtnMediaClip.Chunk03079007>();
            if (c.FirstPerson)
            {
                var camera = new CGameCtnMediaBlockCameraGame
                {
                    Start = TimeSingle.Zero,
                    End = TimeSingle.FromSeconds(CameraClip.FirstPersonSeconds),
                    GameCamId = CameraClip.FirstPersonCamera,
                    CamFov = 90,
                    CamNearClipPlane = -1,
                    CamFarClipPlane = -1,
                };
                camera.CreateChunk<CGameCtnMediaBlockCameraGame.Chunk03084003>();
                var track = new CGameCtnMediaTrack { Name = "Camera", Blocks = [camera], IsKeepPlaying = true };
                track.CreateChunk<CGameCtnMediaTrack.Chunk03078001>();
                track.CreateChunk<CGameCtnMediaTrack.Chunk03078004>();
                clip.Tracks.Add(track);
            }
            var trigger = new CGameCtnMediaClipGroup.Trigger
            {
                Coords = [.. c.Cells.Select(cell => new Int3(cell.X, cell.Y, cell.Z))],
                U01 = -1,
                U02 = -1,
                U03 = -1,
                U04 = 0,
                Condition = CGameCtnMediaClipGroup.ECondition.None,
                ConditionValue = 0,
            };
            group.Clips.Add(new CGameCtnMediaClipGroup.ClipTrigger(clip, trigger));
        }
        return group;
    }

    /// <inheritdoc cref="Write(string, Stream, string, IEnumerable{MapBlock}, int, IReadOnlyList{CameraClip}?, MedalTimes?, byte[], CopperPriceEstimate?)"/>
    public static void Write(string templatePath, string outputPath, string mapName, IEnumerable<MapBlock> blocks, int uidSeed,
        IReadOnlyList<CameraClip>? clips = null, MedalTimes? medals = null, byte[]? thumbnail = null, CopperPriceEstimate? coppers = null)
    {
        using var file = File.Create(outputPath);
        Write(templatePath, file, mapName, blocks, uidSeed, clips, medals, thumbnail, coppers);
    }

    /// <summary>
    /// The header XML is the summary the game's map browser shows. We edit the template's
    /// XML instead of using GBX.NET's <c>CreateHeaderXml</c>, which writes malformed XML
    /// for TMF in GBX.NET 2.4.5 (decision 31). Unvalidated maps store -1 as medal times.
    /// </summary>
    private static string UpdateHeaderXml(string? templateXml, CGameCtnChallenge map, MedalTimes? medals)
    {
        if (string.IsNullOrEmpty(templateXml))
            throw new InvalidDataException("Template map has no header XML.");

        var header = XElement.Parse(templateXml);
        var ident = header.Element("ident") ?? throw new InvalidDataException("Template header XML has no <ident>.");
        ident.SetAttributeValue("uid", map.MapUid);
        ident.SetAttributeValue("name", map.MapName);
        ident.SetAttributeValue("author", map.AuthorLogin);

        var times = header.Element("times") ?? throw new InvalidDataException("Template header XML has no <times>.");
        times.SetAttributeValue("bronze", medals?.Bronze ?? Unvalidated);
        times.SetAttributeValue("silver", medals?.Silver ?? Unvalidated);
        times.SetAttributeValue("gold", medals?.Gold ?? Unvalidated);
        times.SetAttributeValue("authortime", medals?.Author ?? Unvalidated);
        times.SetAttributeValue("authorscore", map.AuthorScore);

        var desc = header.Element("desc") ?? throw new InvalidDataException("Template header XML has no <desc>.");
        desc.SetAttributeValue("price", map.Cost);

        return header.ToString(SaveOptions.DisableFormatting);
    }
}
