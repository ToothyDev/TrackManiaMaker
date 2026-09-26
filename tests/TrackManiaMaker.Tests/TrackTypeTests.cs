using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class TrackTypeTests
{
    private static PhysicsTable Physics => PhysicsTestData.Table;

    private static PrefabLibrary Prefabs { get; } =
        PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    private static TrackTypeLibrary Types { get; } =
        TrackTypeJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "track-types"), Stadium, Prefabs);

    private static TrackSpec Generate(string type, int seed, int seconds = 30) =>
        RandomGenerator.Generate(Stadium, Physics, seed, seconds, Prefabs, Types.Find(type));

    /// <summary>The simulated run as the validator sees it (prefab pieces included).</summary>
    private static SpeedProfile Profile(TrackSpec spec) => TrackValidator.Validate(spec, Stadium, Prefabs, Physics).Profile!;

    [Fact]
    public void StadiumTypes_Load()
    {
        Assert.Equal(["dirt", "fullspeed", "tech"], Types.Types.Keys);
        Assert.Equal(50, Types.Find("dirt")!.MinShare!.Percent);
        Assert.Equal(250, Types.Find("tech")!.MaxSpeedKmh);
        Assert.Equal(180, Types.Find("fullspeed")!.MinSpeedKmh);
        Assert.Equal(0, Types.Find("fullspeed")!.Weight("road-corner"));
    }

    [Theory]
    [InlineData("tech")]
    [InlineData("fullspeed")]
    public void TypedTracks_AreValid_AndUseOnlyTheirParts(string id)
    {
        var type = Types.Find(id)!;
        for (var seed = 0; seed < 5; seed++)
        {
            var spec = Generate(id, seed);

            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid && result.Warnings.Count == 0, $"seed {seed}: {ValidationJson.WriteString(result)}");
            Assert.All(spec.Pieces.Skip(1).SkipLast(1), p => Assert.True(type.Weight(p.Block ?? p.Prefab!) > 0, p.Block ?? p.Prefab));
            Assert.Equal(id, spec.Generator!.Options!["type"].Text);
        }
    }

    [Fact]
    public void Tech_StaysUnderItsMaxSpeed_AndIsSlowerThanFullspeed()
    {
        double Average(TrackSpec s) => Profile(s).Metres / Profile(s).Seconds;
        for (var seed = 0; seed < 5; seed++)
        {
            var tech = Profile(Generate("tech", seed));
            Assert.All(tech.Pieces, p => Assert.True(p.MaxKmh <= 250, $"seed {seed}: {p.MaxKmh} km/h"));
            Assert.True(Average(Generate("tech", seed)) < Average(Generate("fullspeed", seed)), $"seed {seed}");
        }
    }

    [Fact]
    public void Fullspeed_NeverDropsBelowItsMinSpeed_OnceReached()
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var profile = Profile(Generate("fullspeed", seed));
            var first = profile.Pieces.First(p => p.MaxKmh >= 180).PieceIndex;
            Assert.All(profile.Pieces.Skip(first + 1).SkipLast(1), p => Assert.True(p.MinKmh >= 180, $"seed {seed}, piece {p.PieceIndex}: {p.MinKmh} km/h"));
        }
    }

    /// <summary>Only the dirt type has dirt parts (user: the other types never contain drivable dirt).</summary>
    [Fact]
    public void OnlyTheDirtType_UsesDirt()
    {
        var dirt = Types.Find("dirt")!.MinShare!;
        foreach (var type in Types.Types.Values.Where(t => t.Id != "dirt"))
            Assert.All(type.Weights.Where(w => w.Value > 0 && Stadium.Find(w.Key) is not null),
                w => Assert.False(dirt.Counts(Stadium.Find(w.Key)!), $"{type.Id}: {w.Key}"));
    }

    /// <summary>At least half of a dirt track's driven distance is on dirt (task 8.3, decision 93).</summary>
    [Fact]
    public void DirtTracks_AreAtLeastHalfDirt()
    {
        var share = Types.Find("dirt")!.MinShare!;
        for (var seed = 0; seed < 3; seed++)
        {
            var spec = Generate("dirt", seed);
            var profile = Profile(spec);

            var onDirt = profile.Pieces.Where(p => share.Counts(Stadium.Find(spec.Pieces[p.PieceIndex].Block!)!)).Sum(p => p.Metres);
            Assert.True(onDirt >= 0.5 * profile.Metres, $"seed {seed}: {onDirt:0} of {profile.Metres:0} m");
        }
    }

    /// <summary>Fullspeed goes onto the platform and off it at most once each (user, decision 93).</summary>
    [Fact]
    public void Fullspeed_HasAtMostTwoPlatformTransitions()
    {
        var limit = Types.Find("fullspeed")!.MaxTransitions!;
        for (var seed = 0; seed < 3; seed++)
        {
            var spec = Generate("fullspeed", seed);
            var transitions = spec.Pieces.Count(p => p.Block is { } b && limit.IsTransition(Stadium.Find(b)!));
            Assert.True(transitions <= 2, $"seed {seed}: {transitions}");
        }
    }

    [Fact]
    public void SameSeedAndType_SameSpec() =>
        Assert.Equal(SpecJson.Write(Generate("tech", 9)), SpecJson.Write(Generate("tech", 9)));

    [Fact]
    public void Type_ChangesTheTrack() =>
        Assert.NotEqual(SpecJson.WriteString(Generate("tech", 3)), SpecJson.WriteString(Generate("fullspeed", 3)));

    [Theory]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"extra":1}}}""", "track-type.unknown-field")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":-1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":0}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1.5}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minSpeed":200,"maxSpeed":100,"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"weights":{"road-straight":1}}}}""", "track-type.missing-field")]
    [InlineData("""{"formatVersion":2,"environment":"Stadium","types":{}}""", "track-type.unsupported-version")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minShare":{"connectorTypes":[],"percent":50},"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minShare":{"connectorTypes":["a"],"percent":150},"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minShare":{"connectorTypes":["a"]},"weights":{"road-straight":1}}}}""", "track-type.missing-field")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","maxTransitions":{"connectorTypes":["a"],"count":-1},"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    public void Reader_RejectsBadFiles(string json, string checkId) =>
        Assert.Equal(checkId, Assert.Throws<TrackTypeFormatException>(() => TrackTypeJson.Read(json)).CheckId);

    [Theory]
    [InlineData("road-start")] // start and finish are always used, never weighed
    [InlineData("platform-to-road2")] // one road end: only used inside prefabs
    [InlineData("no-such-block")]
    public void UnusablePart_IsRejected(string id)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"tmm-types-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "Stadium.json"),
                """{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{""" + $"\"{id}\"" + """:1}}}}""");
            var e = Assert.Throws<TrackTypeFormatException>(() => TrackTypeJson.LoadForEnvironment(dir, Stadium, Prefabs));
            Assert.Equal("track-type.unknown-part", e.CheckId);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
