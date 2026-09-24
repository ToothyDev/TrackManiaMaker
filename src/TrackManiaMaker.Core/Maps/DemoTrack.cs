namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// Hard-coded demo track for the map-writing round trip (task 1.3): start, N straight
/// road blocks, finish, in one line on the ground. Block names come from a real TMNF
/// map (decision 30); the catalog replaces this in Phase 3.
/// </summary>
public static class DemoTrack
{
    public const string StartBlock = "StadiumRoadMainStartLine";
    public const string RoadBlock = "StadiumRoadMain";
    public const string FinishBlock = "StadiumRoadMainFinishLine";

    /// <summary>Ground height of Stadium road blocks in the reference map (y = 1; y = 0 is below ground).</summary>
    public const int GroundY = 1;

    /// <summary>Blocks from start to finish along +Z, all facing North, centred on the 32×32 map.</summary>
    public static IReadOnlyList<MapBlock> Create(int straights, int mapSizeX = 32, int mapSizeZ = 32)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(straights);
        var length = straights + 2;
        if (length > mapSizeZ)
            throw new ArgumentOutOfRangeException(nameof(straights), $"Track of {length} blocks does not fit a map {mapSizeZ} blocks deep.");

        var x = mapSizeX / 2;
        var z0 = (mapSizeZ - length) / 2;
        var blocks = new List<MapBlock>(length);
        for (var i = 0; i < length; i++)
        {
            var name = i == 0 ? StartBlock : i == length - 1 ? FinishBlock : RoadBlock;
            blocks.Add(new MapBlock(name, x, GroundY, z0 + i, "North", IsGround: true));
        }
        return blocks;
    }
}
