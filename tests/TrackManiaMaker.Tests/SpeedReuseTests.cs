using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// The speed simulation reuses the last run on the same thread (task 11.5, decision 186): what it takes over must come out
/// exactly as worked out afresh.
/// </summary>
public class SpeedReuseTests
{
    private static PhysicsTable Physics => PhysicsTestData.Table;

    /// <summary>
    /// Track beginnings simulated one after another as the generator does (a piece more, a different last piece, back
    /// again, another track), each the same as when simulated on a thread with nothing to reuse.
    /// </summary>
    [Fact]
    public void Simulate_ReusingLastRuns_SameAsAfresh()
    {
        var tracks = Enumerable.Range(0, 4).Select(seed => RandomGenerator.Generate(Stadium, Physics, seed, 30)).ToList();
        // The same with roulettes, which are run three times (decision 220): in turn with the others, so they start and stop.
        tracks.AddRange(tracks.Select(t => t with { Pieces = [.. t.Pieces.Select((p, i) => p.Block == "road-straight" && i % 3 == 0 ? p with { Block = "road-turbo-roulette" } : p)] }).ToList());
        Assert.Contains(tracks, t => t.Pieces.Any(p => p.Block == "road-turbo-roulette"));
        var order = new List<TrackSpec>();
        foreach (var track in tracks)
            for (var k = 2; k <= track.Pieces.Count; k++)
            {
                order.Add(Take(track, k));
                order.Add(Take(track, Math.Max(2, k - 3)));
                order.Add(Take(track, k));
                if (k % 7 == 0)
                    order.Add(Take(tracks[(tracks.IndexOf(track) + 1) % tracks.Count], k));
            }

        var reused = OnNewThread(() => order.Select(Simulate).ToList());
        var simulated = 0;
        for (var i = 0; i < order.Count; i++)
        {
            var afresh = OnNewThread(() => Simulate(order[i]));
            Same(afresh, reused[i]);
            simulated += afresh is null ? 0 : 1;
        }
        Assert.True(simulated > order.Count / 2, $"{simulated} of {order.Count} simulated");
    }

    private static TrackSpec Take(TrackSpec track, int pieces) => track with { Pieces = [.. track.Pieces.Take(pieces)] };

    private static SpeedProfile? Simulate(TrackSpec spec) => TrackPhysics.Simulate(spec, Stadium, Physics);

    private static T OnNewThread<T>(Func<T> work)
    {
        T result = default!;
        var thread = new Thread(() => result = work());
        thread.Start();
        thread.Join();
        return result;
    }

    private static void Same(SpeedProfile? expected, SpeedProfile? actual)
    {
        if (expected is null || actual is null)
        {
            Assert.Equal(expected is null, actual is null);
            return;
        }
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Seconds), BitConverter.DoubleToInt64Bits(actual.Seconds));
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected.Metres), BitConverter.DoubleToInt64Bits(actual.Metres));
        Assert.Equal(expected.Pieces, actual.Pieces);
        Assert.Equal(expected.Flights, actual.Flights);
        Assert.Equal(expected.Problems, actual.Problems);
    }
}
