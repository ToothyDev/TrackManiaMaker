using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

/// <summary>
/// Whether the generator still makes the same tracks: a fingerprint of a few generated specs (every type, the first seeds that
/// give a track; all made for other tests anyway) against <c>snapshots/generated-tracks.json</c>. The other tests don't care which
/// track a seed gives; this one does, so a refactor meant to keep the tracks (e.g. task 11.3) shows whether it did, and tracks that
/// change without a new <see cref="RandomGenerator.Version"/> break decision 13. After a deliberate change, refresh it:
/// <c>UPDATE_SNAPSHOTS=1 dotnet test --filter GeneratedTrackSnapshotTests</c>.
/// </summary>
public class GeneratedTrackSnapshotTests
{
    private const string Refresh = "UPDATE_SNAPSHOTS=1 dotnet test --filter GeneratedTrackSnapshotTests";

    [Fact]
    public void GeneratedTracks_MatchTheSnapshot()
    {
        var path = SnapshotPath();
        var current = Fingerprints();
        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, Json(current));
            return;
        }

        Assert.True(File.Exists(path), $"No snapshot yet: make it with {Refresh}");
        using var stored = JsonDocument.Parse(File.ReadAllText(path));
        var version = stored.RootElement.GetProperty("generatorVersion").GetString();
        var tracks = stored.RootElement.GetProperty("tracks").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString());
        var changed = current.Where(t => tracks.GetValueOrDefault(t.Key) != t.Value).Select(t => t.Key).ToList();
        if (changed.Count == 0)
            return;
        Assert.Fail(version == RandomGenerator.Version
            ? $"Generated tracks changed without a new generator version (decision 13): {string.Join(", ", changed)}. If that is meant, " +
              $"raise RandomGenerator.Version, then refresh with {Refresh}"
            : $"Generator {version} → {RandomGenerator.Version}: the snapshot is from the old version ({changed.Count} tracks differ); refresh with {Refresh}");
    }

    /// <summary>Each track's spec, hashed (the first 16 hex digits of its SHA-256), with its piece count to read at a glance.</summary>
    private static SortedDictionary<string, string> Fingerprints()
    {
        var specs = new List<(string Name, TrackSpec Spec)>();
        foreach (var (seed, spec) in GeneratedTracks.First(2))
            specs.Add(($"untyped 30 s seed {seed}", spec));
        foreach (var (type, count) in new[] { ("tech", 2), ("dirt", 1), ("fullspeed", 2), ("race", 1), ("speed", 1), ("obstacle", 1), ("amplified", 1), ("chaos", 1) })
            foreach (var (seed, spec) in GeneratedTracks.First(count, TestData.Types.Find(type)))
                specs.Add(($"{type} 30 s seed {seed}", spec));
        // The seed's pick is in the tracks above; here each subtype asked for (issue #108).
        foreach (var type in TestData.Types.Types.Values.SelectMany(t => t.Subtypes).Select(s => s.Type))
            foreach (var (seed, spec) in GeneratedTracks.First(1, type))
                specs.Add(($"{type.FullId} 30 s seed {seed}", spec));
        return new(specs.ToDictionary(s => s.Name,
            s => $"{Convert.ToHexStringLower(SHA256.HashData(SpecJson.Write(s.Spec)))[..16]} ({s.Spec.Pieces.Count} pieces)"), StringComparer.Ordinal);
    }

    private static string Json(SortedDictionary<string, string> tracks) =>
        JsonSerializer.Serialize(new { generatorVersion = RandomGenerator.Version, tracks }, new JsonSerializerOptions { WriteIndented = true }) + "\n";

    /// <summary>The snapshot in the source tree (not the build output), so a refresh lands where git sees it.</summary>
    private static string SnapshotPath([CallerFilePath] string source = "") =>
        Path.Combine(Path.GetDirectoryName(source)!, "snapshots", "generated-tracks.json");
}
