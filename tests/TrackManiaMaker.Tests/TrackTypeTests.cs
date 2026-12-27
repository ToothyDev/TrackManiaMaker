using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class TrackTypeTests
{
    private static PhysicsTable Physics => PhysicsTestData.Table;

    private static TrackType Fullspeed => GeneratedTracks.Fullspeed;

    /// <summary>A generated track (shared by all tests, <see cref="GeneratedTracks"/>); the seed must find one.</summary>
    private static TrackSpec Generate(string type, int seed, int seconds = 30) =>
        GeneratedTracks.Get(seed, seconds, Types.Find(type)) ?? throw new InvalidOperationException($"{type} seed {seed} finds no {seconds} s track");

    /// <summary>
    /// Seeds the fullspeed rules are checked on: the first three that give a 30 s track (no hand-picked seeds, so a generator
    /// change can't make one fail by giving up on it). What fullspeed lays is tested by searching (<see cref="GeneratedTracks.Find"/>).
    /// </summary>
    private static IEnumerable<int> FullspeedSeeds => Seeds("fullspeed", 3);

    /// <summary>The first <paramref name="count"/> seeds that give a 30 s track of <paramref name="type"/> (seeds that give up skipped).</summary>
    private static IEnumerable<int> Seeds(string type, int count) => GeneratedTracks.First(count, Types.Find(type)).Select(t => t.Seed);

    private static IEnumerable<TrackSpec> FullspeedSample => FullspeedSeeds.Select(seed => Generate("fullspeed", seed));

    private static IEnumerable<AreaStep> Steps(TrackSpec spec) => spec.Pieces.SelectMany(p => p.Path ?? []);

    private static void AssertValid(TrackSpec spec) => ValidatorTestData.AssertValid(ValidateWithPhysics(spec, prefabs: Prefabs));

    /// <summary>The simulated run as the validator sees it (prefab pieces included).</summary>
    private static SpeedProfile Profile(TrackSpec spec) => ValidateWithPhysics(spec, prefabs: Prefabs).Profile!;

    [Fact]
    public void StadiumTypes_Load()
    {
        Assert.Equal(["amplified", "chaos", "dirt", "fullspeed", "obstacle", "race", "speed", "tech"], Types.Types.Keys);
        Assert.Equal(50, Types.Find("dirt")!.MinShare!.Percent);
        Assert.Equal(330, Types.Find("tech")!.MaxSpeedKmh);
        Assert.Equal(180, Types.Find("fullspeed")!.MinSpeedKmh);
        Assert.Equal(0, Types.Find("fullspeed")!.Weight("road-corner"));
        Assert.True(Types.Find("fullspeed")!.Weight("platform-area") > 0);
        Assert.True(Types.Find("fullspeed")!.StartHeights.Count > 1);
        Assert.True(Types.Find("fullspeed")!.StartRoad.Count > 1);
        Assert.True(Types.Find("tech")!.StartHeights.Count > 1);
        Assert.Contains("road-wallride", Types.Find("fullspeed")!.MinShare!.Parts!); // a road's wallrides count as the areas' own do (decision 238)
        Assert.True(Types.Find("fullspeed")!.UTurns > 50);
        Assert.Null(Types.Find("race")!.UTurns);
    }

    [Theory]
    [InlineData("tech")]
    [InlineData("fullspeed")]
    [InlineData("amplified")]
    [InlineData("chaos")]
    [MemberData(nameof(Subtypes))]
    public void TypedTracks_AreValid_AndUseOnlyTheirParts(string id)
    {
        var type = Types.Find(id)!;
        foreach (var seed in Seeds(id, id == "tech" ? 5 : type.Subtype is null ? 3 : 2))
        {
            var spec = Generate(id, seed);

            var result = ValidateWithPhysics(spec, prefabs: Prefabs);
            ValidatorTestData.AssertValid(result, noWarnings: true, context: $"seed {seed}: ");
            // Ring checkpoints come with the type's share of jumps (decision 132), crossings from the straight they replace (225), not from its weights.
            Assert.All(spec.Pieces.Skip(1).SkipLast(1), p => Assert.True(type.Weight(p.Block ?? p.Prefab ?? p.Area!) > 0
                || p.Block is { } b && Stadium.IsRing(Stadium.Find(b)!) && type.Rings > 0
                || p.Block is not null && spec.Pieces.Count(o => o.Block is not null && (o.X, o.Y, o.Z) == (p.X, p.Y, p.Z)) == 2, p.Block ?? p.Prefab ?? p.Area));
            Assert.Equal(id, spec.Generator!.Options!["type"].Text);
        }
    }

    [Fact]
    public void Tech_StaysUnderItsMaxSpeed_AndIsSlowerThanFullspeed()
    {
        double Average(TrackSpec s) => Profile(s).Metres / Profile(s).Seconds;
        // Seeds where both types give a track: a seed one of them gives up on has nothing to compare.
        foreach (var seed in FullspeedSeeds.Where(s => GeneratedTracks.Get(s, 30, Types.Find("tech")) is not null))
        {
            var tech = Profile(Generate("tech", seed));
            Assert.All(tech.Pieces, p => Assert.True(p.MaxKmh <= 330, $"seed {seed}: {p.MaxKmh} km/h"));
            Assert.True(Average(Generate("tech", seed)) < Average(Generate("fullspeed", seed)), $"seed {seed}");
        }
    }

    [Theory]
    [InlineData("fullspeed")]
    [InlineData("speed")]
    public void FastTypes_NeverDropBelowTheirMinSpeed_OnceReached(string id)
    {
        foreach (var seed in Seeds(id, 3))
        {
            var profile = Profile(Generate(id, seed));
            var first = profile.Pieces.First(p => p.MaxKmh >= 180).PieceIndex;
            Assert.All(profile.Pieces.Skip(first + 1).SkipLast(1), p => Assert.True(p.MinKmh >= 180, $"seed {seed}, piece {p.PieceIndex}: {p.MinKmh} km/h"));
        }
    }

    /// <summary>
    /// Only the dirt type and the dirt subtypes of race and speed (decision 236) have dirt parts, and the two types that take
    /// everything (user: the other types never contain drivable dirt).
    /// </summary>
    [Fact]
    public void OnlyDirtTypes_UseDirt()
    {
        var dirt = Types.Find("dirt")!.MinShare!;
        foreach (var type in Types.Types.Values.SelectMany(t => t.Subtypes.Select(s => s.Type).Prepend(t)).Where(t => t.Subtype != "dirt" && t.Id is not ("dirt" or "amplified" or "chaos")))
            Assert.All(type.Weights.Where(w => w.Value > 0 && Stadium.Find(w.Key) is not null),
                w => Assert.False(dirt.Counts(Stadium.Find(w.Key)!), $"{type.FullId}: {w.Key}"));
    }

    /// <summary>At least half of a dirt track's driven distance is on dirt (task 8.3, decision 93).</summary>
    [Fact]
    public void DirtTracks_AreAtLeastHalfDirt()
    {
        var share = Types.Find("dirt")!.MinShare!;
        foreach (var seed in Seeds("dirt", 3))
        {
            var spec = Generate("dirt", seed);
            var profile = Profile(spec);

            var onDirt = profile.Pieces.Where(p => share.Counts(Stadium.Find(spec.Pieces[p.PieceIndex].Block!)!)).Sum(p => p.Metres);
            Assert.True(onDirt >= 0.5 * profile.Metres, $"seed {seed}: {onDirt:0} of {profile.Metres:0} m");
        }
    }

    /// <summary>
    /// The types after Nadeo's tracks and the two wild ones never hop onto the platform and straight off it (<c>stay</c>, decision
    /// 233), and keep to their number of transitions.
    /// </summary>
    [Theory]
    [InlineData("race/platform")]
    [InlineData("speed/stunts")]
    [InlineData("obstacle/platform")]
    [InlineData("amplified")]
    [InlineData("chaos")]
    public void PlatformStints_AreNeverJustAHop(string id)
    {
        var limit = Types.Find(id)!.MaxTransitions!;
        Assert.True(limit.Stay);
        bool Transition(SpecPiece p) => p.Block is { } b && limit.IsTransition(Stadium.Find(b)!);
        // The way onto the platform weighed up, so every type takes it (amplified hardly does) and would hop.
        var tracks = GeneratedTracks.First(4, Types.Find(id)!.With(("platform-to-road", 5000))).Select(t => t.Spec).ToList();
        Assert.Contains(tracks, t => t.Pieces.Any(Transition));
        foreach (var spec in tracks)
        {
            Assert.InRange(spec.Pieces.Count(Transition), 0, limit.Count);
            Assert.DoesNotContain(spec.Pieces.Zip(spec.Pieces.Skip(1)), p => Transition(p.First) && Transition(p.Second));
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
    /// platform or wallrides (task 8.5, decision 94), prefabs that begin or end on it included; areas are the most driven part.
    /// </summary>
    [Fact]
    public void Fullspeed_IsMostlyPlatformAreas()
    {
        var share = Types.Find("fullspeed")!.MinShare!;
        Assert.Equal(65, share.Percent);
        foreach (var seed in FullspeedSeeds)
        {
            var spec = Generate("fullspeed", seed);
            var result = ValidateWithPhysics(spec, prefabs: Prefabs);
            bool Counts(SpecPiece p) => p.Area is not null || (p.Block is { } b && share.Counts(Stadium.Find(b)!))
                || (p.Prefab is { } id && share.Counts(Prefabs.Find(id)!.Resolve(p.Params).Variant!.Shape));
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
        Assert.DoesNotContain(Generate("tech", Seeds("tech", 1).First()).Pieces, p => p.Area is not null);
        Assert.DoesNotContain(GeneratedTracks.First(1).Single().Spec.Pieces, p => p.Area is not null);
    }

    /// <summary>A fresh run against the one in <see cref="GeneratedTracks"/>: the cache alone would compare a track with itself.</summary>
    [Fact]
    public void SameSeedAndType_SameSpec()
    {
        var seed = Seeds("tech", 1).First();
        Assert.Equal(SpecJson.Write(Generate("tech", seed)), SpecJson.Write(RandomGenerator.Generate(Stadium, Physics, seed, 30, Prefabs, Types.Find("tech"))));
    }

    [Fact]
    public void Type_ChangesTheTrack()
    {
        var seed = FullspeedSeeds.First(s => GeneratedTracks.Get(s, 30, Types.Find("tech")) is not null);
        Assert.NotEqual(SpecJson.WriteString(Generate("tech", seed)), SpecJson.WriteString(Generate("fullspeed", seed)));
    }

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
        var spec = GeneratedTracks.Find(t => Steps(t).Any(s => s.Checkpoint is not null), Fullspeed);
        AssertValid(spec);
        Assert.All(FullspeedSample.Append(spec), t => Assert.DoesNotContain(t.Pieces, p => p.Block == "platform-checkpoint"));
    }

    /// <summary>Fullspeed lays flat turbos as real maps do (decision 122): single cells on the line and full-width strips, some rows deep.</summary>
    [Fact]
    public void Fullspeed_LaysSingleAndFullWidthTurbos()
    {
        static IEnumerable<AreaStep> Strips(TrackSpec t) => Steps(t).Where(s => s.Turn == AreaTurn.Straight && s.Floor is not null);

        Assert.All(FullspeedSample.SelectMany(Strips), s => Assert.InRange(s.Cells, 1, 5));
        GeneratedTracks.Find(t => Strips(t).Any(s => s.Across == 1), Fullspeed);
        GeneratedTracks.Find(t => Strips(t).Any(s => s.Across is null), Fullspeed, budget: 20);
        GeneratedTracks.Find(t => Strips(t).Any(s => s.Cells > 1), Fullspeed, budget: 20);
    }

    /// <summary>Fullspeed banks some area hairpins (decision 110): each a hairpin of two turns the same way.</summary>
    [Fact]
    public void Fullspeed_BanksSomeHairpins()
    {
        var spec = GeneratedTracks.Find(t => Steps(t).Any(s => s.Bank is not null), Fullspeed);

        Assert.All(spec.Pieces.Where(p => p.Path?.Any(s => s.Bank is not null) == true), piece =>
        {
            var turn = piece.Path!.First(s => s.Bank is not null);
            Assert.Equal(2, piece.Path!.Count(s => s.Turn == turn.Turn));
        });
    }

    /// <summary>
    /// Fullspeed lays walled turns (task 10.5, decision 142): corners and smooth 180° (task 10.5d, decision 147), radius 2 for both
    /// (tasks 10.5f and 10.5g, decisions 153 and 154), and the tracks are valid (so each walled turn is entered fast enough for its
    /// radius). A radius-2 smooth 180° is rare (its car must be fast and the area turn away after it): searched on fullspeed with
    /// walled turns made common (the quarter pipe weighed like the area: 1 of seeds 0–9 has one).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysWalledTurns()
    {
        static bool Walled(AreaStep s) => s.Wall is not null && s.Pipe is null;
        AssertValid(GeneratedTracks.Find(t => Steps(t).Any(Walled), Fullspeed));
        AssertValid(GeneratedTracks.Find(t => Steps(t).Any(s => s.Wall is not null && s.UTurn is null && s.Radius == 2), Fullspeed));
        // The joined U-turn (two walled turns with a wall between) is no longer generated.
        Assert.All(FullspeedSample, t => Assert.DoesNotContain(t.Pieces, p => p.Path?.Count(Walled) > 1));

        // A radius-2 smooth 180° on a 1-wide area, which turns away from its entry lane after it (task 10.5g).
        static bool TightUTurn(SpecPiece p) => p.Path?.Any(s => s.UTurn == true && s.Radius == 2) == true;
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(TightUTurn), Fullspeed.With(("circuit-quarter-pipe", 3000)), budget: 20);
        AssertValid(spec);
        Assert.All(spec.Pieces.Where(TightUTurn), uturn =>
        {
            Assert.Equal(1, uturn.Width);
            var path = uturn.Path!.ToList();
            var u = path.FindIndex(s => s.UTurn == true);
            Assert.Contains(path.Skip(u + 1), s => s.Turn != AreaTurn.Straight && s.Turn != path[u].Turn);
        });
    }

    /// <summary>
    /// A type's share of U-turns (decision 238): at 100 % no walled turn is a plain corner, at 0 % corners are laid.
    /// </summary>
    [Fact]
    public void UTurns_SayHowManyWalledTurnsTurnBack()
    {
        static bool Corner(AreaStep s) => s is { Wall: not null, Pipe: null, UTurn: null };
        Assert.All(GeneratedTracks.First(6, Fullspeed with { UTurns = 100 }), t => Assert.DoesNotContain(Steps(t.Spec), Corner));
        AssertValid(GeneratedTracks.Find(t => Steps(t).Any(Corner), Fullspeed with { UTurns = 0 }));
    }

    /// <summary>
    /// Fullspeed lays rows of quarter pipes beside some straights (task 10.6, decision 155): each on a flat straight step of an
    /// area without a walled turn, on the outside of a turn next to it (or in a straight area); the tracks are valid.
    /// </summary>
    [Fact]
    public void Fullspeed_LaysPipeRows()
    {
        static bool Piped(SpecPiece p) => p.Path?.Any(s => s.Pipe is not null) == true;
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(Piped), Fullspeed);

        Assert.All(FullspeedSample.Append(spec).SelectMany(t => t.Pieces.Where(Piped)), piece =>
        {
            var path = piece.Path!.ToList();
            Assert.DoesNotContain(path, s => s.Wall is not null && s.Pipe is null);
            var i = path.FindIndex(s => s.Pipe is not null);
            Assert.Equal(AreaTurn.Straight, path[i].Turn);
            Assert.Null(path[i].Slope);
            var turns = new[] { i - 1, i + 1 }.Where(j => j >= 0 && j < path.Count && path[j].Turn != AreaTurn.Straight).Select(j => path[j].Turn).ToList();
            if (path.Any(s => s.Turn != AreaTurn.Straight))
                Assert.Contains(turns, t => (t == AreaTurn.Left ? AreaSide.Right : AreaSide.Left) == path[i].Pipe);
        });
        AssertValid(spec);
    }

    /// <summary>
    /// Fullspeed lays pipe loops (lane-swap, task 10.7a, decision 156, or gap, task 10.7b): each in a 1-wide area of straights
    /// only, a straight before and after it, some climbing; the tracks are valid (so each loop is entered fast enough).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysPipeLoops()
    {
        static bool Looped(SpecPiece p) => p.Path?.Any(s => s.Loop is not null) == true;
        var spec = GeneratedTracks.Find(t => t.Pieces.Any(Looped), Fullspeed);
        var climbing = GeneratedTracks.Find(t => Steps(t).Any(s => s.Loop is not null && s.Climb is not null), Fullspeed, budget: 20);

        Assert.All(FullspeedSample.Append(spec).Append(climbing).SelectMany(t => t.Pieces.Where(Looped)), piece =>
        {
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            Assert.All(path, s => Assert.Equal(AreaTurn.Straight, s.Turn));
            var i = path.FindIndex(s => s.Loop is not null);
            Assert.InRange(i, 1, path.Count - 2);
            Assert.Equal(Core.Areas.AreaLayouts.LoopCells, path[i].Cells);
        });
        AssertValid(spec);
        AssertValid(climbing);
    }

    /// <summary>Fullspeed with gap loops made common: no lane-swap loops or pipe rows, the gap loop's pipe weighed three times the area itself.</summary>
    private static TrackType GapLoops => Fullspeed.With(("platform-loop-end", 0), ("circuit-quarter-pipe", 0), ("platform-quarter-pipe", 10000));

    /// <summary>
    /// Fullspeed lays gap loops too (task 10.7b, decision 157): a 2-cell straight step of a 1-wide straight area climbing 5 to 8,
    /// a straight before and after it; the tracks are valid (so entered fast enough). Some show the up arrow (task L2, decision
    /// 190), only where there is room for one. Searched with gap loops made common (<see cref="GapLoops"/>: 13 of seeds 0–19 have one, 7 with the arrow).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysGapLoops()
    {
        static bool Up(AreaStep s) => s.Loop == AreaLoop.Gap && s.Climb > 0;
        var spec = GeneratedTracks.Find(t => Steps(t).Any(s => Up(s) && s.Arrow == true), GapLoops);

        Assert.All(spec.Pieces.Where(p => p.Path?.Any(Up) == true), piece =>
        {
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(Up);
            Assert.InRange(i, 1, path.Count - 2);
            Assert.Equal(Core.Areas.AreaLayouts.LoopCells, path[i].Cells);
            Assert.InRange(path[i].Climb!.Value, 5, 8);
            if (path[i].Arrow == true)
                Assert.True(Core.Areas.AreaLayouts.GapArrowFits(Stadium.FindArea(piece.Area!)!.Stunt!, path[i].Climb!.Value));
        });
        AssertValid(spec);
    }

    /// <summary>
    /// Fullspeed drives some gap loops down (task 10.7c, decision 158), where the area lies high enough: a 2-cell straight step of a
    /// 1-wide straight area dropping 4 to 7, a straight before and after it; valid. Rare in real fullspeed tracks (one seed in
    /// 0–599, generator 0.66.0), so searched with gap loops made common (<see cref="GapLoops"/>) and started 8 levels up (areas
    /// must lie high enough to drop): 6 of seeds 0–9 have one.
    /// </summary>
    [Fact]
    public void Fullspeed_LaysGapLoopsDown()
    {
        static bool Down(AreaStep s) => s.Loop == AreaLoop.Gap && s.Climb < 0;
        var spec = GeneratedTracks.Find(t => Steps(t).Any(Down), GapLoops with { StartHeights = [8] });

        Assert.All(spec.Pieces.Where(p => p.Path?.Any(Down) == true), piece =>
        {
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(Down);
            Assert.InRange(i, 1, path.Count - 2);
            Assert.InRange(path[i].Climb!.Value, -7, -4);
        });
        AssertValid(spec);
    }

    /// <summary>
    /// Fullspeed lays road loops (task 10.3, decision 165): it weighs the loop. Not searched for: few fullspeed tracks have a fast
    /// enough road stretch for one (3 of 20 seeds even with the loop weighed 200), and each takes seconds to make. What a loop
    /// needs is tested on hand-made tracks (entered fast enough: <see cref="LoopPrefabTests.LoopDemo_TooSlow_IsOnePhysicsErrorPerLoop"/>;
    /// room to settle after a landing: <see cref="LoopPrefabTests.JumpLandingRightBeforeALoop_IsRefused"/>), the generator laying
    /// them by <see cref="LoopPrefabTests.UntypedTrack_GetsRoadLoops"/>.
    /// </summary>
    [Fact]
    public void Fullspeed_WeighsRoadLoops() =>
        Assert.True(Fullspeed.Weight("loop") > 0);

    /// <summary>Fullspeed slopes some area turns (task 8.16, decision 113), 2 or 3 rows deep, and the track is valid. Rare (1 seed in 7), so the slopes are weighed up (39 of 40 seeds).</summary>
    [Fact]
    public void Fullspeed_SlopesSomeTurns()
    {
        static bool SlopedTurn(AreaStep s) => s.Slope is not null && s.Turn != AreaTurn.Straight;
        var spec = GeneratedTracks.Find(t => Steps(t).Any(SlopedTurn), Fullspeed.With(("circuit-slope-straight", 4000)));

        Assert.All(spec.Pieces.Where(p => p.Path?.Any(SlopedTurn) == true), sloped =>
            Assert.InRange(sloped.Path!.First(s => s.Slope is not null).Rows!.Value, 2, 3));
        AssertValid(spec);
    }

    /// <summary>
    /// Fullspeed lays turnarounds (task 10.10, decision 172), on a 1-wide area: a flat straight in longer than the straight back
    /// (the area ends with the lane back), always with its checkpoint; valid (so entered fast enough).
    /// </summary>
    [Fact]
    public void Fullspeed_LaysTurnarounds()
    {
        var spec = GeneratedTracks.Find(t => Steps(t).Any(s => s.Turnaround is not null), Fullspeed);

        Assert.All(spec.Pieces.Where(p => p.Path?.Any(s => s.Turnaround is not null) == true), piece =>
        {
            Assert.Equal(1, piece.Width);
            var path = piece.Path!.ToList();
            var i = path.FindIndex(s => s.Turnaround is not null);
            Assert.Equal(i + 2, path.Count);
            Assert.True(path[i - 1].Cells > path[i + 1].Cells);
            Assert.NotNull(path[i].Checkpoint);
        });
        AssertValid(spec);
    }

    [Fact]
    public void Reader_TakesOneStartChoice_OrSeveral()
    {
        var type = TrackTypeJson.Read("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","startHeight":3,"startRoad":[0,0,120],"weights":{"road-straight":1}}}}"""u8.ToArray()).Find("t")!;
        Assert.Equal([3], type.StartHeights);
        Assert.Equal([0, 0, 120], type.StartRoad);
    }

    /// <summary>Fullspeed tracks don't all open alike (issue #44, decision 206): some drive road before the platform, from several heights.</summary>
    [Fact]
    public void FullspeedTracks_OpenDifferently()
    {
        var tracks = GeneratedTracks.First(8, GeneratedTracks.Fullspeed).Select(t => t.Spec.Pieces).ToList();
        static string Id(SpecPiece p) => p.Prefab ?? p.Block ?? p.Area!;
        Assert.True(tracks.Select(p => string.Join(" ", p.Skip(1).Take(3).Select(Id))).Distinct().Count() >= 4);
        Assert.True(tracks.Select(p => p[0].Y).Distinct().Count() >= 2);
    }

    /// <summary>With no start road every spot goes for the platform first; with some, it drives road before it.</summary>
    [Fact]
    public void StartRoad_ComesBeforeThePlatform()
    {
        var share = GeneratedTracks.Fullspeed.MinShare!;
        double RoadFirst(TrackSpec spec) => Profile(spec).Pieces.Skip(1)
            .TakeWhile(p => !share.Counts(ShapeOf(spec.Pieces[p.PieceIndex]))).Sum(p => p.Metres);
        CatalogBlock ShapeOf(SpecPiece p) => Stadium.Blocks.FirstOrDefault(b => b.Id == p.Block) ?? Stadium.Blocks.First(b => b.Id == "platform-to-road");

        var straightOn = GeneratedTracks.First(1, GeneratedTracks.Fullspeed with { StartRoad = [] })[0].Spec;
        Assert.Equal(0, RoadFirst(straightOn));
        GeneratedTracks.Find(t => RoadFirst(t) >= 160, GeneratedTracks.Fullspeed with { StartRoad = [160] });
    }

    [Theory]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"extra":1}}}""", "track-type.unknown-field")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":-1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"maxTransitions":{"connectorTypes":["platform-surface"],"count":2,"lastIntoFinish":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":1},"maxTransitions":{"connectorTypes":["platform-surface"],"count":2,"stay":"yes"}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{"road-straight":10001}}}}""", "track-type.invalid-value")]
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
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","startHeight":[2,-1],"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","startHeight":[],"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","startRoad":-1,"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minShare":{"connectorTypes":["a"],"percent":50,"parts":[]},"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","crossings":101,"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","uTurns":101,"weights":{"road-straight":1}}}}""", "track-type.invalid-value")]
    public void Reader_RejectsBadFiles(string json, string checkId) =>
        Assert.Equal(checkId, Assert.Throws<TrackTypeFormatException>(() => TrackTypeJson.Read(json)).CheckId);

    [Theory]
    [InlineData("road-start")] // start and finish are always used, never weighed
    [InlineData("dirt-high-bridge-low")] // half a bridge: only laid where the track crosses itself (decision 225)
    [InlineData("platform-to-road2")] // one road end: only used inside prefabs
    [InlineData("no-such-block")]
    public void UnusablePart_IsRejected(string id)
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("Stadium.json"),
            """{"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","weights":{""" + $"\"{id}\"" + """:1}}}}""");
        var e = Assert.Throws<TrackTypeFormatException>(() => TrackTypeJson.LoadForEnvironment(dir.Path, Stadium, Prefabs));
        Assert.Equal("track-type.unknown-part", e.CheckId);
    }

    /// <summary>Every subtype there is, as <c>--type</c> takes it ("race/banked").</summary>
    public static TheoryData<string> Subtypes => [.. Types.Types.Values.SelectMany(t => t.Subtypes).Select(s => s.Type.FullId)];

    /// <summary>The types after Nadeo's tracks have the kinds of track found there, in Nadeo's proportions (issue #108, decision 236); no other type has any.</summary>
    [Fact]
    public void NadeoTypes_HaveSubtypes()
    {
        string Kinds(string id) => string.Join(" ", Types.Find(id)!.Subtypes.Select(s => $"{s.Type.Subtype}:{s.Odds}"));
        Assert.Equal("banked:6 dirt:8 hills:3 platform:9", Kinds("race"));
        Assert.Equal("dirt:3 no-stunts:3 stunts:2", Kinds("speed"));
        Assert.Equal("hazards:2 platform:2 stunts:4", Kinds("obstacle"));
        Assert.All(["tech", "fullspeed", "dirt", "amplified", "chaos"], id => Assert.Empty(Types.Find(id)!.Subtypes));
    }

    /// <summary>The seed picks each subtype about as often as its odds say.</summary>
    [Fact]
    public void Seeds_PickSubtypesByTheirOdds()
    {
        var race = Types.Find("race")!;
        var picked = Enumerable.Range(0, 2600).Select(seed => race.PickSubtype(new SeededRandom(seed)).Subtype!).CountBy(s => s).ToDictionary();
        Assert.All(race.Subtypes, s => Assert.InRange(picked[s.Type.Subtype!], 80 * s.Odds, 120 * s.Odds));
        Assert.Same(Fullspeed, Fullspeed.PickSubtype(new SeededRandom(0)));
    }

    /// <summary>A seed's track is the one it makes when its subtype is asked for; the spec says which it was, and whether it was asked for.</summary>
    [Fact]
    public void PickedSubtype_MakesTheSameTrackAsTheChosenOne()
    {
        var (seed, picked) = GeneratedTracks.First(1, Types.Find("race")).Single();
        Assert.Equal("race", picked.StyleId);
        Assert.StartsWith("race/", picked.FullStyleId);
        var chosen = Generate(picked.FullStyleId!, seed);
        Assert.Equal(picked.FullStyleId, chosen.StyleId);
        Assert.Equal(picked.FullStyleId, chosen.FullStyleId);
        Assert.Equal(SpecJson.WriteString(picked with { Generator = null }), SpecJson.WriteString(chosen with { Generator = null }));
    }

    /// <summary>Each subtype's tracks are what sets it apart in Nadeo's (decision 236): what every one has, and what none has.</summary>
    [Fact]
    public void Subtypes_AreWhatTheirNamesSay()
    {
        var platform = Types.Find("fullspeed")!.MinShare!;
        var dirt = Types.Find("dirt")!.MinShare!;
        bool Platform(SpecPiece p) => p.Area is not null || p.Block is { } b && platform.Counts(Stadium.Find(b)!);
        bool Dirt(SpecPiece p) => p.Block is { } b && dirt.Counts(Stadium.Find(b)!);
        bool Banked(SpecPiece p) => p.Block?.StartsWith("tilt") == true;
        bool Hazard(SpecPiece p) => p.Block is { } b && (b.Contains("hole") || b.Contains("ramp") || b.Contains("stretch"));
        bool Stunt(SpecPiece p) => p.Prefab is not null || p.Path?.Any(s => s.Wall is not null || s.Pipe is not null || s.Loop is not null || s.Turnaround is not null) == true;
        IEnumerable<TrackSpec> Tracks(string id) => GeneratedTracks.First(3, Types.Find(id)).Select(t => t.Spec);
        void Has(string id, Func<SpecPiece, bool> what, int atLeast = 1) => Assert.All(Tracks(id), t => Assert.True(t.Pieces.Count(what) >= atLeast, id));
        void HasNo(string id, Func<SpecPiece, bool> what) => Assert.All(Tracks(id), t => Assert.DoesNotContain(t.Pieces, p => what(p)));
        // Only what the weights make usual, not certain.
        void MostlyHas(string id, Func<SpecPiece, bool> what, int atLeast) => Assert.True(Tracks(id).Count(t => t.Pieces.Count(what) >= atLeast) >= 2, id);

        Has("race/platform", Platform);
        MostlyHas("race/banked", Banked, 4);
        HasNo("race/banked", Platform);
        HasNo("race/hills", p => Platform(p) || Banked(p));
        Has("race/dirt", Dirt, 3);
        Has("speed/no-stunts", Platform);
        HasNo("speed/no-stunts", Stunt);
        Has("speed/stunts", Platform);
        MostlyHas("speed/stunts", Stunt, 2);
        Has("speed/dirt", Platform);
        Has("speed/dirt", Dirt, 3);
        MostlyHas("obstacle/stunts", Stunt, 3);
        MostlyHas("obstacle/hazards", Hazard, 4);
        HasNo("obstacle/hazards", p => Platform(p) || Stunt(p));
        Has("obstacle/platform", Platform);
        HasNo("obstacle/platform", Stunt);
    }

    /// <summary>The dirt subtypes keep to their share and number of dirt stretches, and never hop onto the dirt and straight off it.</summary>
    [Theory]
    [InlineData("race/dirt")]
    [InlineData("speed/dirt")]
    public void DirtSubtypes_KeepTheRulesOfBothSurfaces(string id)
    {
        var type = Types.Find(id)!;
        Assert.Equal(2, type.AllTransitions.Count());
        foreach (var (_, spec) in GeneratedTracks.First(3, type))
        {
            var profile = Profile(spec);
            Assert.All(type.AllShares, share => Assert.True(
                profile.Pieces.Where(p => share.Counts(ShapeOf(spec.Pieces[p.PieceIndex]))).Sum(p => p.Metres) * 100 >= share.Percent * profile.Metres));
            Assert.All(type.AllTransitions, limit =>
            {
                bool Transition(SpecPiece p) => p.Block is { } b && limit.IsTransition(Stadium.Find(b)!);
                Assert.InRange(spec.Pieces.Count(Transition), 0, limit.Count);
                Assert.DoesNotContain(spec.Pieces.Zip(spec.Pieces.Skip(1)), p => Transition(p.First) && Transition(p.Second));
            });
        }

        // An area counts as platform; a stunt's shape is its prefab's.
        static CatalogBlock ShapeOf(SpecPiece p) => p.Prefab is { } prefab ? Prefabs.Find(prefab)!.Resolve(p.Params).Variant!.Shape
            : Stadium.Find(p.Block ?? "circuit-turbo")!;
    }

    private const string WithSubtypes = """
        {"formatVersion":1,"environment":"Stadium","types":{"t":{"description":"d","minSpeed":90,"gaps":5,"startHeight":[2,4],
          "maxTransitions":[{"connectorTypes":["a"],"count":2},{"connectorTypes":["b"],"count":4,"stay":true}],
          "weights":{"road-straight":10,"road-corner":5},
          "subtypes":{"plain":{"odds":1,"description":"p"},
            "own":{"odds":3,"description":"o","minSpeed":50,"gaps":0,"startHeight":0,"maxTransitions":{"connectorTypes":["c"],"count":1},"weights":{"road-corner":0,"loop":7}}}}}}
        """;

    [Fact]
    public void Reader_SubtypesChangeOnlyWhatTheyList()
    {
        var types = TrackTypeJson.Read(WithSubtypes);
        var (type, plain, own) = (types.Find("t")!, types.Find("t/plain")!, types.Find("t/own")!);
        Assert.Equal(["own", "plain"], type.Subtypes.Select(s => s.Type.Subtype));
        Assert.Equal([3, 1], type.Subtypes.Select(s => s.Odds));
        Assert.Null(types.Find("t/none"));
        Assert.Null(types.Find("none/plain"));

        Assert.Equal(("t", "t/plain", "p"), (plain.Id, plain.FullId, plain.Description));
        Assert.Equal(type.Weights, plain.Weights);
        Assert.Equal((90, 5), (plain.MinSpeedKmh, plain.Gaps));
        Assert.Equal([2, 4], plain.StartHeights);
        Assert.Equal([2, 4], plain.AllTransitions.Select(t => t.Count));

        Assert.Equal([("loop", 7), ("road-corner", 0), ("road-straight", 10)], own.Weights.Select(w => (w.Key, w.Value)));
        Assert.Equal((50, 0), (own.MinSpeedKmh, own.Gaps));
        Assert.Equal([0], own.StartHeights);
        Assert.Equal([1], own.AllTransitions.Select(t => t.Count));
    }

    [Theory]
    [InlineData("\"odds\":1,", "", "track-type.missing-field", "/types/t/subtypes/plain/odds")]
    [InlineData("\"odds\":1,", "\"odds\":0,", "track-type.invalid-value", "/types/t/subtypes/plain/odds")]
    [InlineData("\"odds\":1,", "\"odds\":1,\"subtypes\":{},", "track-type.unknown-field", "/types/t/subtypes/plain/subtypes")]
    [InlineData("\"minSpeed\":50", "\"maxSpeed\":50", "track-type.invalid-value", "/types/t/subtypes/own/minSpeed")]
    [InlineData("\"road-corner\":0,", "\"road-corner\":-1,", "track-type.invalid-value", "/types/t/subtypes/own/weights/road-corner")]
    [InlineData("\"stay\":true", "\"lastIntoFinish\":true", "track-type.invalid-value", "/types/t/maxTransitions")]
    [InlineData("\"types\":{\"t\"", "\"types\":{\"t/u\"", "track-type.invalid-value", "/types/t/u")]
    public void Reader_RejectsBadSubtypes(string from, string to, string checkId, string path)
    {
        Assert.Contains(from, WithSubtypes);
        var e = Assert.Throws<TrackTypeFormatException>(() => TrackTypeJson.Read(WithSubtypes.Replace(from, to)));
        Assert.Equal((checkId, path), (e.CheckId, e.Path));
    }
}
