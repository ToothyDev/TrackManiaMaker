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

    /// <summary>Generated tracks, made once per test run: fullspeed tracks take long to generate (task 11.1).</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), Lazy<TrackSpec>> Generated = new();

    private static TrackSpec Generate(string type, int seed, int seconds = 30) =>
        Generated.GetOrAdd((type, seed, seconds), _ => new Lazy<TrackSpec>(() =>
            RandomGenerator.Generate(Stadium, Physics, seed, seconds, Prefabs, Types.Find(type)))).Value;

    /// <summary>Seeds the fullspeed tests use: seeds that give a 30 s track (generator 0.66.0, decision 191: each lays walled turns, a row of quarter pipes and a pipe loop; 8 and 51 single-cell turbos, 51 full-width ones, 43 deeper ones). Other tests' seeds: 0 a banked hairpin; 3 and 66 a gap loop up, 485 one down; 5 a radius-2 walled corner and a checkpoint in an area; 35 a radius-2 smooth 180°; 69 a lane-swap loop climbing 9; 6 a sloped turn; 18 a road loop; 1 and 7 a turnaround.</summary>
    private static readonly int[] FullspeedSeeds = [8, 51, 43];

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
        Assert.True(Types.Find("fullspeed")!.Weight("platform-area") > 0);
        Assert.Equal(2, Types.Find("fullspeed")!.StartHeight);
        Assert.Null(Types.Find("fullspeed")!.MinShare!.Parts); // walled turns are part of the areas (task 10.5)
    }

    [Theory]
    [InlineData("tech")]
    [InlineData("fullspeed")]
    public void TypedTracks_AreValid_AndUseOnlyTheirParts(string id)
    {
        var type = Types.Find(id)!;
        foreach (var seed in id == "fullspeed" ? FullspeedSeeds : [0, 1, 2, 3, 4])
        {
            var spec = Generate(id, seed);

            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid && result.Warnings.Count == 0, $"seed {seed}: {ValidationJson.WriteString(result)}");
            Assert.All(spec.Pieces.Skip(1).SkipLast(1), p => Assert.True(type.Weight(p.Block ?? p.Prefab ?? p.Area!) > 0, p.Block ?? p.Prefab ?? p.Area));
            Assert.Equal(id, spec.Generator!.Options!["type"].Text);
        }
    }

    [Fact]
    public void Tech_StaysUnderItsMaxSpeed_AndIsSlowerThanFullspeed()
    {
        double Average(TrackSpec s) => Profile(s).Metres / Profile(s).Seconds;
        foreach (var seed in FullspeedSeeds)
        {
            var tech = Profile(Generate("tech", seed));
            Assert.All(tech.Pieces, p => Assert.True(p.MaxKmh <= 250, $"seed {seed}: {p.MaxKmh} km/h"));
            Assert.True(Average(Generate("tech", seed)) < Average(Generate("fullspeed", seed)), $"seed {seed}");
        }
    }

    [Fact]
    public void Fullspeed_NeverDropsBelowItsMinSpeed_OnceReached()
    {
        foreach (var seed in FullspeedSeeds)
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

    /// <summary>
    /// Fullspeed goes onto the platform and off it at most twice each (decisions 93, 108), and
    /// the last time off it launches into the finish (task 8.14).
    /// </summary>
    [Fact]
    public void Fullspeed_FewPlatformTransitions_TheLastIntoTheFinish()
    {
        var limit = Types.Find("fullspeed")!.MaxTransitions!;
        Assert.Equal(4, limit.Count);
        Assert.True(limit.LastIntoFinish);
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var transitions = spec.Pieces.Select((p, k) => (p, k)).Where(x => x.p.Block is { } b && limit.IsTransition(Stadium.Find(b)!)).Select(x => x.k).ToList();
            Assert.True(transitions.Count <= 4, $"seed {seed}: {transitions.Count}");
            Assert.Equal(spec.Pieces.Count - 2, transitions[^1]);
        }
    }

    /// <summary>
    /// Fullspeed lays wide platform areas and drives at least 65 % of its distance on the
    /// platform or wallrides (task 8.5, decision 94); areas are the most driven part.
    /// </summary>
    [Fact]
    public void Fullspeed_IsMostlyPlatformAreas()
    {
        var share = Types.Find("fullspeed")!.MinShare!;
        Assert.Equal(65, share.Percent);
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            bool Counts(SpecPiece p) => p.Area is not null || (p.Block is { } b && share.Counts(Stadium.Find(b)!)) || share.Parts?.Contains(p.Prefab!) == true;
            var counted = result.Profile!.Pieces.Where(p => Counts(spec.Pieces[p.PieceIndex])).Sum(p => p.Metres);
            Assert.True(counted >= 0.65 * result.Profile.Metres, $"seed {seed}: {counted:0} of {result.Profile.Metres:0} m");
            var onAreas = result.Profile.Pieces.Where(p => spec.Pieces[p.PieceIndex].Area is not null).Sum(p => p.Metres);
            Assert.True(onAreas >= 0.3 * result.Profile.Metres, $"seed {seed}: {onAreas:0} m on areas");
        }
    }

    /// <summary>Untyped tracks and the other types never lay areas (no weight for them).</summary>
    [Fact]
    public void OnlyFullspeed_LaysAreas()
    {
        Assert.DoesNotContain(Generate("tech", 3).Pieces, p => p.Area is not null);
        Assert.DoesNotContain(RandomGenerator.Generate(Stadium, Physics, 3, 30, Prefabs).Pieces, p => p.Area is not null);
    }

    /// <summary>A fresh run against the one in <see cref="Generated"/>: the cache alone would compare a track with itself.</summary>
    [Fact]
    public void SameSeedAndType_SameSpec() =>
        Assert.Equal(SpecJson.Write(Generate("tech", 9)), SpecJson.Write(RandomGenerator.Generate(Stadium, Physics, 9, 30, Prefabs, Types.Find("tech"))));

    [Fact]
    public void Type_ChangesTheTrack() =>
        Assert.NotEqual(SpecJson.WriteString(Generate("tech", 1)), SpecJson.WriteString(Generate("fullspeed", 1)));

    /// <summary>Fullspeed slopes span whole areas (decision 101): a sloped area step, never a one-cell slope piece.</summary>
    [Fact]
    public void Fullspeed_SlopesOnlyAcrossAreas()
    {
        // No quick seed lays a sloped area since decision 105 (fast down slopes take off); the
        // layout of sloped areas is tested on hand-made specs (AreaTests).
        foreach (var seed in FullspeedSeeds)
            Assert.DoesNotContain(Generate("fullspeed", seed).Pieces, p => p.Block is "circuit-slope-start" or "circuit-slope-straight" or "circuit-slope-end");
    }

    /// <summary>Fullspeed checkpoints on the platform sit inside areas (decision 104), never as one-cell necks between them.</summary>
    [Fact]
    public void Fullspeed_PlatformCheckpointsOnlyInsideAreas()
    {
        // Seed 5 (generator 0.66.0, 30 s) has checkpoints inside areas.
        var spec = Generate("fullspeed", 5);
        Assert.True(spec.Pieces.Sum(p => p.Path?.Count(s => s.Checkpoint is not null) ?? 0) >= 1);
        foreach (var seed in FullspeedSeeds)
            Assert.DoesNotContain(Generate("fullspeed", seed).Pieces, p => p.Block == "platform-checkpoint");
        Assert.True(TrackValidator.Validate(spec, Stadium, Prefabs, Physics).Valid);
    }

    /// <summary>Fullspeed lays flat turbos as real maps do (decision 122): single cells on the line and full-width strips, some rows deep.</summary>
    [Fact]
    public void Fullspeed_LaysSingleAndFullWidthTurbos()
    {
        var strips = FullspeedSeeds.SelectMany(seed => Generate("fullspeed", seed).Pieces)
            .SelectMany(p => p.Path ?? []).Where(s => s.Turn == AreaTurn.Straight && s.Floor is not null).ToList();

        Assert.Contains(strips, s => s.Across == 1);
        Assert.Contains(strips, s => s.Across is null);
        Assert.Contains(strips, s => s.Cells > 1);
        Assert.All(strips, s => Assert.InRange(s.Cells, 1, 5));
    }

    /// <summary>Fullspeed banks some area hairpins (decision 110): seed 0 has one (generator 0.66.0), a hairpin of two turns the same way.</summary>
    [Fact]
    public void Fullspeed_BanksSomeHairpins()
    {
        var spec = Generate("fullspeed", 0);

        var banked = spec.Pieces.Where(p => p.Path?.Any(s => s.Bank is not null) == true).ToList();
        Assert.NotEmpty(banked);
        foreach (var piece in banked)
        {
            var turn = piece.Path!.First(s => s.Bank is not null);
            Assert.Equal(2, piece.Path!.Count(s => s.Turn == turn.Turn));
        }
    }

    /// <summary>
    /// Fullspeed lays walled turns (task 10.5, decision 142): every test seed has some, corners and a
    /// smooth 180° (task 10.5d, decision 147), radius 2 for both (tasks 10.5f and 10.5g, decisions 153 and 154), and the tracks are valid
    /// (so each walled turn is entered fast enough for its radius).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysWalledTurns()
    {
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var walled = spec.Pieces.Where(p => p.Path?.Any(s => s.Wall is not null && s.Pipe is null) == true).ToList();
            Assert.NotEmpty(walled);
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid, ValidationJson.WriteString(result));
        }
        var steps = Generate("fullspeed", 5).Pieces.SelectMany(p => p.Path ?? []).ToList();
        Assert.Contains(steps, s => s.Wall is not null && s.UTurn is null && s.Radius == 2);
        // A radius-2 smooth 180° on a 1-wide area, which turns away from its entry lane after it (task 10.5g; seed 35, generator 0.66.0).
        var spec30 = Generate("fullspeed", 35);
        Assert.True(TrackValidator.Validate(spec30, Stadium, Prefabs, Physics).Valid);
        var uturn = Assert.Single(spec30.Pieces, p => p.Path?.Any(s => s.UTurn == true && s.Radius == 2) == true);
        Assert.Equal(1, uturn.Width);
        var path = uturn.Path!.ToList();
        var u = path.FindIndex(s => s.UTurn == true);
        Assert.Contains(path.Skip(u + 1), s => s.Turn != AreaTurn.Straight && s.Turn != path[u].Turn);
        // The joined U-turn (two walled turns with a wall between) is no longer generated.
        Assert.All(FullspeedSeeds, seed => Assert.DoesNotContain(Generate("fullspeed", seed).Pieces, p => p.Path?.Count(s => s.Wall is not null && s.Pipe is null && s.UTurn is null) > 1));
    }

    /// <summary>
    /// Fullspeed lays rows of quarter pipes beside some straights (task 10.6, decision 155): every test seed has some, each
    /// on a flat straight step of an area without a walled turn, on the outside of a turn next to it (or in a straight area);
    /// the tracks are valid.
    /// </summary>
    [Fact]
    public void Fullspeed_LaysPipeRows()
    {
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var piped = spec.Pieces.Where(p => p.Path?.Any(s => s.Pipe is not null) == true).ToList();
            Assert.NotEmpty(piped);
            foreach (var piece in piped)
            {
                var path = piece.Path!.ToList();
                Assert.DoesNotContain(path, s => s.Wall is not null && s.Pipe is null);
                var i = path.FindIndex(s => s.Pipe is not null);
                Assert.Equal(AreaTurn.Straight, path[i].Turn);
                Assert.Null(path[i].Slope);
                var turns = new[] { i - 1, i + 1 }.Where(j => j >= 0 && j < path.Count && path[j].Turn != AreaTurn.Straight).Select(j => path[j].Turn).ToList();
                if (path.Any(s => s.Turn != AreaTurn.Straight))
                    Assert.Contains(turns, t => (t == AreaTurn.Left ? AreaSide.Right : AreaSide.Left) == path[i].Pipe);
            }
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid, ValidationJson.WriteString(result));
        }
    }

    /// <summary>
    /// Fullspeed lays pipe loops (lane-swap, task 10.7a, decision 156, or gap, task 10.7b): every test seed has one, in a 1-wide area of straights
    /// only, a straight before and after it; the tracks are valid (so each loop is entered fast enough).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysPipeLoops()
    {
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var looped = spec.Pieces.Where(p => p.Path?.Any(s => s.Loop is not null) == true).ToList();
            Assert.NotEmpty(looped);
            foreach (var piece in looped)
            {
                Assert.Equal(1, piece.Width);
                var path = piece.Path!.ToList();
                Assert.All(path, s => Assert.Equal(AreaTurn.Straight, s.Turn));
                var i = path.FindIndex(s => s.Loop is not null);
                Assert.InRange(i, 1, path.Count - 2);
                Assert.Equal(Core.Areas.AreaLayouts.LoopCells, path[i].Cells);
            }
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid, ValidationJson.WriteString(result));
        }
        Assert.Contains(FullspeedSeeds.SelectMany(seed => Generate("fullspeed", seed).Pieces).SelectMany(p => p.Path ?? []), s => s.Climb is not null);
    }

    /// <summary>
    /// Fullspeed lays gap loops too (task 10.7b, decision 157): seeds 3 and 66 (generator 0.66.0) have one each, a 2-cell straight step of a
    /// 1-wide straight area climbing 5 to 8, a straight before and after it; the tracks are valid (so entered fast enough).
    /// Seed 3's climbs 6 and shows the up arrow (task L2, decision 190; generator 0.66.0), seed 66's climbs 5 (no room for one).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysGapLoops()
    {
        foreach (var seed in new[] { 3, 66 })
        {
            var spec = Generate("fullspeed", seed);
            var piece = Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.Loop == AreaLoop.Gap) == true);
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(s => s.Loop == AreaLoop.Gap);
            Assert.InRange(i, 1, path.Count - 2);
            Assert.Equal(Core.Areas.AreaLayouts.LoopCells, path[i].Cells);
            Assert.InRange(path[i].Climb!.Value, 5, 8);
            Assert.Equal(seed == 3 ? true : null, path[i].Arrow);
            Assert.True(TrackValidator.Validate(spec, Stadium, Prefabs, Physics).Valid);
        }
    }

    /// <summary>
    /// Fullspeed drives some gap loops down (task 10.7c, decision 158), where the area lies high enough: seed 485 (generator 0.66.0, decision 191: the only seed in 0–599 swept with one; 0.64.0: seed 79, the only one in 0–199) has one,
    /// a 2-cell straight step of a 1-wide straight area dropping 4 to 7, a straight before and after it; valid.
    /// </summary>
    [Fact]
    public void Fullspeed_LaysGapLoopsDown()
    {
        foreach (var seed in new[] { 485 })
        {
            var spec = Generate("fullspeed", seed);
            var piece = Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.Loop == AreaLoop.Gap && s.Climb < 0) == true);
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(s => s.Loop == AreaLoop.Gap);
            Assert.InRange(i, 1, path.Count - 2);
            Assert.InRange(path[i].Climb!.Value, -7, -4);
            Assert.True(TrackValidator.Validate(spec, Stadium, Prefabs, Physics).Valid);
        }
    }

    /// <summary>
    /// Fullspeed lays lane-swap loops climbing high (task 10.7e, decision 160): seed 69 (generator 0.66.0) climbs 9 (0.64.0: climbs of 6–10 in 9 of seeds 0–399; 0.66.0: 6–10 in 5 of seeds 0–399),
    /// entered fast enough for the loop end's <c>climb</c> physics (the tracks are valid).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysHighClimbingLaneSwaps()
    {
        foreach (var (seed, climb) in new[] { (69, 9) })
        {
            var spec = Generate("fullspeed", seed);
            Assert.Contains(spec.Pieces.SelectMany(p => p.Path ?? []), s => s.Loop is AreaLoop.Left or AreaLoop.Right && s.Climb == climb);
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid, ValidationJson.WriteString(result));
        }
    }

    /// <summary>
    /// Fullspeed lays road loops (task 10.3, decision 165; generator 0.58.0, seeds 0–159: 15 in 9 of 147 tracks): seed 18 (generator
    /// 0.66.0) has one, entered fast enough and with room to settle after any landing before it (the track is valid). The old seed 10
    /// track, a loop 3 pieces after a launch that lands 29 m before it, is refused since decision 183.
    /// </summary>
    [Fact]
    public void Fullspeed_LaysRoadLoops()
    {
        var spec = Generate("fullspeed", 18);

        Assert.Single(spec.Pieces, p => p.Prefab == "loop");
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>Fullspeed slopes some area turns (task 8.16, decision 113): seed 6 (generator 0.66.0) has one, and the track is valid.</summary>
    [Fact]
    public void Fullspeed_SlopesSomeTurns()
    {
        var spec = Generate("fullspeed", 6);

        var sloped = Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.Slope is not null && s.Turn != AreaTurn.Straight) == true);
        var turn = sloped.Path!.First(s => s.Slope is not null);
        Assert.InRange(turn.Rows!.Value, 2, 3);
        var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
        Assert.True(result.Valid, ValidationJson.WriteString(result));
    }

    /// <summary>
    /// Fullspeed lays turnarounds (task 10.10, decision 172): seeds 1 and 7 (generator 0.66.0) have one each, on a 1-wide area: a flat straight in
    /// longer than the straight back (the area ends with the lane back), always with its checkpoint; valid (so entered fast enough).
    /// (Seed 21, the generated demo, lost its track to decision 183: its jump landed right before a road loop.)
    /// </summary>
    [Fact]
    public void Fullspeed_LaysTurnarounds()
    {
        foreach (var seed in new[] { 1, 7 })
        {
            var spec = Generate("fullspeed", seed);
            var piece = Assert.Single(spec.Pieces, p => p.Path?.Any(s => s.Turnaround is not null) == true);
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(s => s.Turnaround is not null);
            Assert.Equal(i + 2, path.Count);
            Assert.True(path[i - 1].Cells > path[i + 1].Cells);
            Assert.NotNull(path[i].Checkpoint);
            var result = TrackValidator.Validate(spec, Stadium, Prefabs, Physics);
            Assert.True(result.Valid, ValidationJson.WriteString(result));
        }
    }

    [Theory]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"extra":1}}}""", "track-type.unknown-field")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":-1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"maxTransitions":{"connectorTypes":["platform-surface"],"count":2,"lastIntoFinish":1}}}}""", "track-type.invalid-value")]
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
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","startHeight":-1,"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minShare":{"connectorTypes":["a"],"percent":50,"parts":[]},"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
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
