using System.Text.Json;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// Estimates a map's copper price (decision 199): <c>base</c> plus a price per block, by game block name;
/// a block the table doesn't list costs <c>default</c>. The game's own formula is unknown; the table is fitted
/// to the prices stored in real maps (<c>tools/research/coppers/fit.py</c>), one file per environment in <c>data/coppers/</c>.
/// </summary>
public sealed class CopperPrices
{
    private readonly double basePrice;
    private readonly double defaultPrice;
    private readonly Dictionary<string, double> blocks;

    private CopperPrices(double basePrice, double defaultPrice, Dictionary<string, double> blocks)
    {
        this.basePrice = basePrice;
        this.defaultPrice = defaultPrice;
        this.blocks = blocks;
    }

    /// <summary>Reads a price table (<c>{"base": …, "default": …, "blocks": {"name": price, …}}</c>).</summary>
    public static CopperPrices Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var blocks = root.GetProperty("blocks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble(), StringComparer.Ordinal);
        return new CopperPrices(root.GetProperty("base").GetDouble(), root.GetProperty("default").GetDouble(), blocks);
    }

    /// <summary>The estimated price of a map with these blocks, in coppers.</summary>
    public int Price(IEnumerable<MapBlock> mapBlocks) =>
        (int)Math.Round(basePrice + mapBlocks.Sum(b => blocks.GetValueOrDefault(b.Name, defaultPrice)), MidpointRounding.AwayFromZero);
}
