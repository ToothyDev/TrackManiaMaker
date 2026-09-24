using GBX.NET;
using GBX.NET.Engines.Game;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// One block as stored in a map file: game block name, grid coordinate, rotation
/// (North/East/South/West), ground flag and the variant numbers the game stores with it.
/// </summary>
public sealed record MapBlock(
    string Name,
    int X,
    int Y,
    int Z,
    string Direction,
    bool IsGround = false,
    byte Variant = 0,
    byte SubVariant = 0);

/// <summary>The parts of a map file we care about; blocks are in file order.</summary>
public sealed record MapInfo(
    string Name,
    string Environment,
    int SizeX,
    int SizeY,
    int SizeZ,
    IReadOnlyList<MapBlock> Blocks);

/// <summary>Reads TMNF map files (.Challenge.Gbx) via GBX.NET.</summary>
public static class MapReader
{
    /// <summary>Loads a map file and lists its blocks in the order they are stored.</summary>
    public static MapInfo Read(string path)
    {
        GbxSetup.Ensure();
        return ToInfo(Gbx.ParseNode<CGameCtnChallenge>(path));
    }

    /// <summary>Loads a map from a stream and lists its blocks in the order they are stored.</summary>
    public static MapInfo Read(Stream stream)
    {
        GbxSetup.Ensure();
        return ToInfo(Gbx.ParseNode<CGameCtnChallenge>(stream));
    }

    private static MapInfo ToInfo(CGameCtnChallenge map)
    {
        var blocks = map.GetBlocks()
            .Select(b => new MapBlock(
                b.Name, b.Coord.X, b.Coord.Y, b.Coord.Z, b.Direction.ToString(),
                b.IsGround, b.Variant, b.SubVariant))
            .ToList();
        var size = map.Size;
        return new MapInfo(map.MapName, map.GetEnvironment(), size.X, size.Y, size.Z, blocks);
    }
}
