using GBX.NET;
using GBX.NET.Engines.Game;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// An in-game camera clip (task 10.11, decision 173): <see cref="FirstPerson"/> = the camera switches to the car's inside
/// view when the car enters one of <see cref="Cells"/> (and stays so), else it is a reset clip (no tracks) that ends it.
/// </summary>
public sealed record CameraClip(string Name, bool FirstPerson, IReadOnlyList<Catalog.GridCell> Cells)
{
    /// <summary>The game camera the user's maps switch to (TMNF's in-car view).</summary>
    public const string FirstPersonCamera = "Internal";

    /// <summary>The first-person clip's length, as most of the user's maps make it (its track keeps playing after it).</summary>
    public const float FirstPersonSeconds = 3;
}

/// <summary>
/// One block as stored in a map file: game block name, grid coordinate, rotation
/// (North/East/South/West), ground flag and the variant numbers the game stores with it, and the skin (the game file of
/// the picture it shows, e.g. a sign's arrow, task 10.7f), if any.
/// </summary>
public sealed record MapBlock(
    string Name,
    int X,
    int Y,
    int Z,
    string Direction,
    bool IsGround = false,
    byte Variant = 0,
    byte SubVariant = 0,
    string? Skin = null,
    bool IsClip = false);

/// <summary>
/// The parts of a map file we care about; blocks are in file order. <see cref="AuthorTime"/>
/// is the time the author validated the map with (null if the map has none). <see cref="Cost"/> is
/// the copper price stored in the map (decision 36), <see cref="Uid"/> its map UID.
/// </summary>
public sealed record MapInfo(
    string Name,
    string Environment,
    int SizeX,
    int SizeY,
    int SizeZ,
    IReadOnlyList<MapBlock> Blocks,
    TimeSpan? AuthorTime = null,
    int? Cost = null,
    string? Uid = null);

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

    internal static MapInfo ToInfo(CGameCtnChallenge map)
    {
        var blocks = map.GetBlocks()
            .Select(b => new MapBlock(
                b.Name, b.Coord.X, b.Coord.Y, b.Coord.Z, b.Direction.ToString(),
                b.IsGround, b.Variant, b.SubVariant, b.Skin?.PackDesc?.FilePath is { Length: > 0 } skin ? skin : null, b.IsClip))
            .ToList();
        var size = map.Size;
        var authorTime = map.ChallengeParameters?.AuthorTime?.TotalMilliseconds is { } ms and > 0
            ? TimeSpan.FromMilliseconds(ms)
            : (TimeSpan?)null;
        return new MapInfo(map.MapName, map.GetEnvironment(), size.X, size.Y, size.Z, blocks, authorTime, map.Cost, map.MapUid);
    }
}
