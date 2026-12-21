namespace TrackManiaMaker.Tests;

/// <summary>
/// How often the generator gives up. The other tests skip seeds that find no track (<see cref="GeneratedTracks.First"/>), so a
/// generator change that makes one seed give up breaks none of them; these tests fail.
/// </summary>
public class GenerationRateTests
{
    /// <summary>
    /// A 30 s fullspeed track for every one of seeds 0–7 (fullspeed is the type hardest to find, decision 188).
    /// Seeds 0–7 are mostly made for other tests anyway (shared).
    /// </summary>
    [Fact]
    public void Fullspeed_FindsA30sTrack_ForEverySeed() => AllFound(8, 30);

    /// <summary>From 45 s on the quick start spots find next to nothing: the patient ones do (decisions 203 and 204).</summary>
    [Theory]
    [InlineData(2, 45)]
    [InlineData(1, 120)]
    public void Fullspeed_FindsALongTrack_ForEverySeed(int seeds, int seconds) => AllFound(seeds, seconds);

    private static void AllFound(int seeds, int seconds)
    {
        var without = Enumerable.Range(0, seeds).Where(seed => GeneratedTracks.Get(seed, seconds, GeneratedTracks.Fullspeed) is null).ToList();
        Assert.True(without.Count == 0, $"no {seconds} s fullspeed track for seeds {string.Join(", ", without)}");
    }
}
