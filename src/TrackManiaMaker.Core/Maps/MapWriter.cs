using System.Xml.Linq;
using GBX.NET;
using GBX.NET.Engines.Game;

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
    /// The result is unvalidated (no medal times) and has no password.
    /// <paramref name="uidSeed"/> makes the map UID deterministic.
    /// </summary>
    public static void Write(string templatePath, Stream output, string mapName, IEnumerable<MapBlock> blocks, int uidSeed)
    {
        GbxSetup.Ensure();
        var gbx = Gbx.Parse<CGameCtnChallenge>(templatePath);
        var map = gbx.Node;

        map.RemoveAllBlocks();
        foreach (var b in blocks)
        {
            var direction = Enum.Parse<Direction>(b.Direction);
            var block = map.PlaceBlock(b.Name, new Int3(b.X, b.Y, b.Z), direction, b.IsGround, b.Variant, b.SubVariant);
            if (b.Skin is { } skin)
                Skin(block, skin);
        }

        map.MapName = mapName;
        map.AuthorLogin = AuthorName;
        map.AuthorNickname = AuthorName;
        map.BronzeTime = null;
        map.SilverTime = null;
        map.GoldTime = null;
        map.AuthorTime = null;
        map.AuthorScore = -1; // what the game stores for an unvalidated map
        map.RemovePassword();
        map.GenerateMapUid(uidSeed); // also recomputes the checksum (CRC32)
        map.Xml = UpdateHeaderXml(map.Xml, map);

        gbx.Save(output);
    }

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

    /// <inheritdoc cref="Write(string, Stream, string, IEnumerable{MapBlock}, int)"/>
    public static void Write(string templatePath, string outputPath, string mapName, IEnumerable<MapBlock> blocks, int uidSeed)
    {
        using var file = File.Create(outputPath);
        Write(templatePath, file, mapName, blocks, uidSeed);
    }

    /// <summary>
    /// The header XML is the summary the game's map browser shows. We edit the template's
    /// XML instead of using GBX.NET's <c>CreateHeaderXml</c>, which writes malformed XML
    /// for TMF in GBX.NET 2.4.5 (decision 31). Unvalidated maps store -1 as medal times.
    /// </summary>
    private static string UpdateHeaderXml(string? templateXml, CGameCtnChallenge map)
    {
        if (string.IsNullOrEmpty(templateXml))
            throw new InvalidDataException("Template map has no header XML.");

        var header = XElement.Parse(templateXml);
        var ident = header.Element("ident") ?? throw new InvalidDataException("Template header XML has no <ident>.");
        ident.SetAttributeValue("uid", map.MapUid);
        ident.SetAttributeValue("name", map.MapName);
        ident.SetAttributeValue("author", map.AuthorLogin);

        var times = header.Element("times") ?? throw new InvalidDataException("Template header XML has no <times>.");
        foreach (var medal in new[] { "bronze", "silver", "gold", "authortime" })
            times.SetAttributeValue(medal, -1);
        times.SetAttributeValue("authorscore", map.AuthorScore);

        return header.ToString(SaveOptions.DisableFormatting);
    }
}
