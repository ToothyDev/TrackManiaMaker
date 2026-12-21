using System.Text.Json;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// An <b>estimate</b> of a map's copper price (decision 199), not the game's formula, which is unknown:
/// <c>base</c> plus a price per block, by game block name; a block the table doesn't list costs <c>default</c>.
/// The table is fitted to the prices stored in real maps (<c>tools/research/coppers/fit.py</c>; typically within
/// ~4 %, sometimes 10 %+ off), one file per environment in <c>data/coppers/</c>.
/// </summary>
public sealed class CopperPriceEstimate
{
    private readonly double basePrice;
    private readonly double defaultPrice;
    private readonly Dictionary<string, double> blocks;

    private CopperPriceEstimate(double basePrice, double defaultPrice, Dictionary<string, double> blocks)
    {
        this.basePrice = basePrice;
        this.defaultPrice = defaultPrice;
        this.blocks = blocks;
    }

    /// <summary>Reads a price table (<c>{"base": …, "default": …, "blocks": {"name": price, …}}</c>).</summary>
    public static CopperPriceEstimate Load(string path) => Read(File.ReadAllBytes(path));

    public static CopperPriceEstimate Read(ReadOnlyMemory<byte> utf8Json)
    {
        using var doc = JsonDocument.Parse(utf8Json);
        var root = doc.RootElement;
        var blocks = root.GetProperty("blocks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble(), StringComparer.Ordinal);
        return new CopperPriceEstimate(root.GetProperty("base").GetDouble(), root.GetProperty("default").GetDouble(), blocks);
    }

    /// <summary>The estimated price of a map with these blocks, in coppers (not what the game would compute exactly).</summary>
    public int Estimate(IEnumerable<MapBlock> mapBlocks) =>
        (int)Math.Round(basePrice + mapBlocks.Sum(b => blocks.GetValueOrDefault(b.Name, defaultPrice)), MidpointRounding.AwayFromZero);
}
