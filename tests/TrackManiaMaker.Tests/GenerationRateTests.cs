namespace TrackManiaMaker.Tests;

/// <summary>
/// How often the generator gives up. The other tests skip seeds that find no track (<see cref="GeneratedTracks.First"/>), so a
/// generator change that makes one seed give up breaks none of them; this test fails when it gives up much more often.
/// </summary>
public class GenerationRateTests
{
    /// <summary>
    /// A 30 s fullspeed track for at least 6 of seeds 0–7 (generator 0.66.0: all 20 of seeds 0–19; fullspeed is the type that
    /// gives up most, decision 188). Seeds 0–7 are mostly made for other tests anyway (shared).
    /// </summary>
    [Fact]
    public void Fullspeed_FindsA30sTrack_ForMostSeeds()
    {
        var found = Enumerable.Range(0, 8).Count(seed => GeneratedTracks.Get(seed, 30, GeneratedTracks.Fullspeed) is not null);
        Assert.True(found >= 6, $"{found} of seeds 0–7 give a 30 s fullspeed track");
    }
}
