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

    /// <summary>At 45 s the quick start spots find next to nothing: the patient ones, which cut the track back, do (decision 203).</summary>
    [Fact]
    public void Fullspeed_FindsA45sTrack_ForEverySeed() => AllFound(2, 45);

    private static void AllFound(int seeds, int seconds)
    {
        var without = Enumerable.Range(0, seeds).Where(seed => GeneratedTracks.Get(seed, seconds, GeneratedTracks.Fullspeed) is null).ToList();
        Assert.True(without.Count == 0, $"no {seconds} s fullspeed track for seeds {string.Join(", ", without)}");
    }
}
