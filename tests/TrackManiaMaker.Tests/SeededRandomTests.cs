using TrackManiaMaker.Core.Generation;

namespace TrackManiaMaker.Tests;

public class SeededRandomTests
{
    [Fact]
    public void SameSeed_SameNumbers()
    {
        var a = new SeededRandom(42);
        var b = new SeededRandom(42);

        Assert.Equal(Enumerable.Range(0, 100).Select(_ => a.NextUInt64()), Enumerable.Range(0, 100).Select(_ => b.NextUInt64()));
    }

    [Fact]
    public void DifferentSeeds_DifferentNumbers() =>
        Assert.NotEqual(new SeededRandom(1).NextUInt64(), new SeededRandom(2).NextUInt64());

    /// <summary>
    /// Pinned output: if this changes, every seed gives a different track (then the
    /// generator version must go up, decision 13).
    /// </summary>
    [Fact]
    public void Sequence_IsPinned()
    {
        var random = new SeededRandom(12345);

        Assert.Equal(PinnedValues, Enumerable.Range(0, 5).Select(_ => random.NextUInt64()).ToArray());
    }

    private static readonly ulong[] PinnedValues = [13720838825685603483UL, 2398916695208396998UL, 17770384849984869256UL, 891717726879801395UL, 10241316046318454344UL];

    [Fact]
    public void Next_StaysInRange_AndHitsEveryValue()
    {
        var random = new SeededRandom(7);
        var seen = new int[6];

        for (var i = 0; i < 6000; i++)
            seen[random.Next(6)]++;

        Assert.All(seen, count => Assert.InRange(count, 850, 1150));
    }

    [Fact]
    public void NextWithMin_StaysInRange()
    {
        var random = new SeededRandom(3);

        Assert.All(Enumerable.Range(0, 1000).Select(_ => random.Next(-3, 4)), v => Assert.InRange(v, -3, 3));
    }

    [Fact]
    public void Shuffle_IsAPermutation_AndDeterministic()
    {
        int[] a = [.. Enumerable.Range(0, 20)];
        int[] b = [.. Enumerable.Range(0, 20)];

        new SeededRandom(9).Shuffle(a);
        new SeededRandom(9).Shuffle(b);

        Assert.Equal(a, b);
        Assert.Equal(Enumerable.Range(0, 20), a.Order());
        Assert.NotEqual(Enumerable.Range(0, 20), a);
    }
}
