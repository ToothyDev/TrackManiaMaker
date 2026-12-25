namespace TrackManiaMaker.Core.Generation;

/// <summary>
/// A small deterministic random number generator (xoshiro256**, seeded with SplitMix64).
/// Written out here instead of using <see cref="System.Random"/> because .NET doesn't
/// promise that a seeded <c>Random</c> gives the same numbers on every version and platform,
/// and same seed must mean same track, forever (decisions 13, 58). Only integer arithmetic.
/// </summary>
public sealed class SeededRandom
{
    private ulong s0, s1, s2, s3;

    public SeededRandom(long seed)
    {
        var x = unchecked((ulong)seed);
        s0 = SplitMix64(ref x);
        s1 = SplitMix64(ref x);
        s2 = SplitMix64(ref x);
        s3 = SplitMix64(ref x);
    }

    /// <summary>
    /// The generator's position in its sequence, to go back to later (<see cref="Restore"/>): the
    /// random generator undoes a failed ring attempt this way (task 9.17).
    /// </summary>
    public (ulong, ulong, ulong, ulong) State => (s0, s1, s2, s3);

    /// <summary>Goes back to a position taken with <see cref="State"/>.</summary>
    public void Restore((ulong, ulong, ulong, ulong) state) => (s0, s1, s2, s3) = state;

    /// <summary>The next 64 random bits.</summary>
    public ulong NextUInt64()
    {
        var result = RotateLeft(s1 * 5, 7) * 9;
        var t = s1 << 17;
        s2 ^= s0;
        s3 ^= s1;
        s1 ^= s2;
        s0 ^= s3;
        s2 ^= t;
        s3 = RotateLeft(s3, 45);
        return result;
    }

    /// <summary>A uniformly distributed integer in [0, <paramref name="maxExclusive"/>), without modulo bias.</summary>
    public int Next(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        var bound = (ulong)maxExclusive;
        // Reject the top partial range so every value is equally likely (it is shorter than the bound: only a value that high needs a look).
        ulong value;
        do value = NextUInt64();
        while (value > ulong.MaxValue - bound && value >= ulong.MaxValue - ulong.MaxValue % bound);
        return (int)(value % bound);
    }

    /// <summary>A uniformly distributed integer in [<paramref name="min"/>, <paramref name="maxExclusive"/>).</summary>
    public int Next(int min, int maxExclusive) => min + Next(maxExclusive - min);

    /// <summary>Shuffles a list in place (Fisher–Yates).</summary>
    public void Shuffle<T>(IList<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static ulong SplitMix64(ref ulong x)
    {
        x += 0x9E3779B97F4A7C15;
        var z = x;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));
}
