using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Shared helpers for the platform area tests: laying an area out and reading what it holds.</summary>
internal static class AreaTestData
{
    public static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    /// <summary>The layout of <paramref name="path"/> on a platform area <paramref name="width"/> wide; a path that can't be laid fails the test with the reason.</summary>
    public static AreaLayout Lay(int width, params AreaStep[] path) => LayShifted(width, 0, path);

    /// <summary><see cref="Lay"/> with the band shifted by <paramref name="shift"/> cells.</summary>
    public static AreaLayout LayShifted(int width, int shift, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path, shift);
        Assert.True(layout is not null, error);
        return layout;
    }

    /// <summary>Why <paramref name="path"/> can't be laid on a platform area <paramref name="width"/> wide.</summary>
    public static string? Error(int width, params AreaStep[] path) => AreaLayouts.Lay(Platform, width, path).Error;

    /// <summary>The blocks of the layout with <paramref name="id"/>.</summary>
    public static List<PrefabBlock> Blocks(AreaLayout layout, string id) => [.. layout.Variant.Blocks.Where(b => b.Block.Id == id)];

    /// <summary>Where the layout's blocks with <paramref name="id"/> stand, in order.</summary>
    public static List<(int X, int Y, int Z, Direction Direction)> Placed(AreaLayout layout, string id) =>
        [.. layout.Variant.Blocks.Where(b => b.Block.Id == id).Select(b => (b.X, b.Y, b.Z, b.Direction)).Order()];
}
