using System.Collections.Concurrent;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// Generated tracks for the tests, each made once per test run and shared by every test class (generation is slow: a
/// fullspeed track takes up to ~50 s). A test of what the generator lays names no seed: it searches seeds 0, 1, … for a
/// track that has it (<see cref="Find"/>), on a type or prefab library that makes it common (<see cref="With"/>,
/// <see cref="Boost"/>). So a generator change that only moves a feature to other seeds breaks no test, and one that stops
/// laying it does. Deterministic: the same generator finds the same seeds.
/// </summary>
internal static class GeneratedTracks
{
    public static TrackType Fullspeed => TestData.Types.Find("fullspeed")!;

    private static readonly ConcurrentDictionary<(string Key, int Seed, int Seconds), Lazy<TrackSpec?>> Cache = new();

    /// <summary>The track of <paramref name="seed"/>, or null when the seed finds none.</summary>
    public static TrackSpec? Get(int seed, int seconds = 30, TrackType? type = null, PrefabLibrary? prefabs = null)
    {
        prefabs ??= TestData.Prefabs;
        return Cache.GetOrAdd((Key(type, prefabs), seed, seconds), _ => new Lazy<TrackSpec?>(() =>
        {
            try
            {
                return RandomGenerator.Generate(Stadium, PhysicsTestData.Table, seed, seconds, prefabs, type);
            }
            catch (GenerationException)
            {
                return null;
            }
        })).Value;
    }

    /// <summary>The first track of seeds 0, 1, … (up to <paramref name="budget"/>) that has what the test looks for.</summary>
    public static TrackSpec Find(Func<TrackSpec, bool> has, TrackType? type = null, PrefabLibrary? prefabs = null, int seconds = 30, int budget = 10)
    {
        for (var seed = 0; seed < budget; seed++)
            if (Get(seed, seconds, type, prefabs) is { } spec && has(spec))
                return spec;
        Assert.Fail($"none of seeds 0–{budget - 1} gives such a {seconds} s {type?.Id ?? "untyped"} track");
        return null!;
    }

    /// <summary>The first <paramref name="count"/> tracks seeds 0, 1, … find (seeds that find none are skipped), with their seeds.</summary>
    public static IReadOnlyList<(int Seed, TrackSpec Spec)> First(int count, TrackType? type = null, int seconds = 30, int budget = 20)
    {
        var found = new List<(int, TrackSpec)>();
        for (var seed = 0; seed < budget && found.Count < count; seed++)
            if (Get(seed, seconds, type) is { } spec)
                found.Add((seed, spec));
        Assert.True(found.Count == count, $"only {found.Count} of seeds 0–{budget - 1} give a {seconds} s {type?.Id ?? "untyped"} track");
        return found;
    }

    /// <summary><paramref name="type"/> (and each of its subtypes) with some parts weighed differently (0 drops a part).</summary>
    public static TrackType With(this TrackType type, params (string Id, int Weight)[] weights)
    {
        var all = new Dictionary<string, int>(type.Weights);
        foreach (var (id, weight) in weights)
            all[id] = weight;
        return type with { Weights = all, Subtypes = [.. type.Subtypes.Select(s => s with { Type = s.Type.With(weights) })] };
    }

    /// <summary>
    /// Fullspeed with run-ups (decision 229) to <paramref name="prefab"/> alone, the platform left for the road more often and hardly any of it
    /// required (4 to 6 of seeds 0–19 have one; with fullspeed's own share 1 to 6, in twice the time).
    /// </summary>
    public static TrackType RunUpTo(string prefab) =>
        (Fullspeed with { StartRoad = [0], MinShare = Fullspeed.MinShare! with { Percent = 10 } }).With(("pipe-into-loop", 0), ("loop-onto-pipe", 0), ("loop-onto-pipe-to-platform", 0))
            .With([.. RoadStunts.Select(id => (id, 0))]).With((prefab, 4000), ("platform-to-road", 3000));

    /// <summary>Fullspeed's other stunts on or from the road (decision 238), which would take the run-ups' place.</summary>
    private static readonly string[] RoadStunts = [.. Fullspeed.Weights.Keys.Where(id => id.StartsWith("road-lane-swap", StringComparison.Ordinal)
        || id.StartsWith("road-gap-loop", StringComparison.Ordinal) || id.StartsWith("road-wallride", StringComparison.Ordinal))];

    /// <summary>The track comes to a <paramref name="prefab"/> on a run-up: off the platform, then only straights and turbos, at most ~420 m (13 cells and the one that goes past it).</summary>
    public static bool HasRunUpTo(TrackSpec spec, string prefab) => Enumerable.Range(0, spec.Pieces.Count).Any(i =>
    {
        var start = i - 1;
        while (start > 0 && spec.Pieces[start].Block is "road-straight" or "road-turbo")
            start--;
        return spec.Pieces[i].Prefab == prefab && start < i - 1 && spec.Pieces[start].Block == "platform-to-road" && i - 1 - start <= 14;
    });

    /// <summary>The prefabs with <paramref name="ids"/> weighed 500 (against ~2–34), so untyped tracks lay them often.</summary>
    public static PrefabLibrary Boost(params string[] ids) =>
        TestData.Prefabs with { Prefabs = [.. TestData.Prefabs.Prefabs.Select(p => ids.Contains(p.Id) ? p with { Weight = 500 } : p)] };

    /// <summary>What a track depends on besides seed and time: a changed type or prefab weight is another track.</summary>
    private static string Key(TrackType? type, PrefabLibrary prefabs) =>
        (type is null ? "untyped" : $"{type.FullId}|{string.Join(",", type.StartHeights)}|{string.Join(",", type.StartRoad)}|{type.Gaps}|{type.Rings}|{type.Crossings}|{type.Bridges}|{type.UTurns}|{type.MaxTransitions?.Count}|{type.MaxTransitions?.Stay}|{type.MinShare?.Percent}|{type.MinSpeedKmh}|{type.MaxSpeedKmh}|"
            + string.Join(",", type.Weights.OrderBy(w => w.Key, StringComparer.Ordinal).Select(w => $"{w.Key}={w.Value}"))
            + string.Concat(type.Subtypes.Select(s => $"|{s.Odds} of {Key(s.Type, prefabs)}")))
        + "|" + string.Join(",", prefabs.Prefabs.Select(p => $"{p.Id}={p.Weight}"));
}
