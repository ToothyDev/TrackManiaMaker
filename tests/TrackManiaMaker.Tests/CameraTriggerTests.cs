using GBX.NET;
using GBX.NET.Engines.Game;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>First person through the stunts (task 10.11, decision 173).</summary>
public class CameraTriggerTests
{
    private static TrackSpec Spec(string name) =>
        SpecJson.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "testdata", "specs", name + ".spec.json")));

    private static PrefabLibrary Prefabs => PrefabJson.LoadForEnvironment(Path.Combine(AppContext.BaseDirectory, "data", "prefabs"), Stadium);

    private static IReadOnlyList<CameraClip> Clips(TrackSpec spec) => TrackBuilder.CameraClips(spec, Stadium, Prefabs, PhysicsTestData.Table);

    /// <summary>
    /// The road wallride demo (decisions 174, 175): first person on top of each wallride's first row of quarter pipes (the
    /// whole row, 5–9 pipes) and on its run-up, as the user's maps lay it; a reset after it, at least a cell away; the same every time.
    /// </summary>
    [Fact]
    public void RoadWallride_FirstPersonOnTheEntryRow_ResetAfterIt()
    {
        var spec = Spec("road-wallride-demo");
        var clips = Clips(spec);

        Assert.Equal([CameraTriggers.FirstPersonClip, CameraTriggers.ResetClip], clips.Select(c => c.Name));
        Assert.True(clips[0].FirstPerson);
        Assert.False(clips[1].FirstPerson);
        var pipes = TrackBuilder.ToBlocks(spec, Stadium, Prefabs).Where(b => b.Name == "StadiumPlatformLoopStart")
            .Select(b => new GridCell(b.X, b.Y + 1, b.Z)).ToHashSet();
        var on = clips[0].Cells;
        var prefabs = spec.Pieces.Count(p => p.Prefab is not null);
        Assert.InRange(on.Count(pipes.Contains), 5 * prefabs, 9 * prefabs);
        Assert.InRange(on.Count(c => !pipes.Contains(c)), 2 * prefabs, 8 * prefabs); // the run-ups (decision 175)
        Assert.NotEmpty(clips[1].Cells);
        Assert.All(clips[1].Cells, r => Assert.DoesNotContain(on, c => Math.Abs(c.X - r.X) <= 1 && Math.Abs(c.Y - r.Y) <= 1 && Math.Abs(c.Z - r.Z) <= 1));

        Assert.Equal(clips[0].Cells, Clips(spec)[0].Cells);
        Assert.Equal(clips[1].Cells, Clips(spec)[1].Cells);
    }

    /// <summary>
    /// The generated turnaround demo: the walled corner's whole run-in row of quarter pipes (11, along x = 31) and the
    /// turnaround's row are first person; its two road loops (no quarter pipes) get a strip at their entrance.
    /// </summary>
    [Fact]
    public void AreaStunts_CoverTheirEntryRows()
    {
        var spec = Spec("turnaround-generated-demo");
        var on = Clips(spec)[0].Cells.ToHashSet();
        var pipes = TrackBuilder.ToBlocks(spec, Stadium, Prefabs).Where(b => b.Name == "StadiumCircuitLoopStart")
            .Select(b => new GridCell(b.X, b.Y + 1, b.Z)).ToList();

        var runIn = pipes.Where(p => p.X == 31).ToList();
        Assert.Equal(11, runIn.Count);
        Assert.All(runIn, p => Assert.Contains(p, on));
        Assert.True(pipes.Count(on.Contains) > runIn.Count, "the turnaround's row");
        Assert.Contains(on, c => !pipes.Contains(c));
    }

    /// <summary>
    /// The pipe loop demo (decision 175): no reset cell lies in a loop's column (where the car flies mid-loop: the user's first
    /// test hit one there), every loop's entry pipe is first person.
    /// </summary>
    [Fact]
    public void PipeLoops_ResetsStayOutOfTheLoops()
    {
        var spec = Spec("pipe-loop-variants-demo");
        var clips = Clips(spec);
        var blocks = TrackBuilder.ToBlocks(spec, Stadium, Prefabs);
        var loopColumns = blocks.Where(b => b.Name is "StadiumPlatformLoopEnd" or "StadiumPlatformLoopStart").Select(b => (b.X, b.Z)).ToHashSet();

        Assert.NotEmpty(clips[1].Cells);
        Assert.All(clips[1].Cells, c => Assert.DoesNotContain((c.X, c.Z), loopColumns));
        Assert.True(clips[0].Cells.Count(c => loopColumns.Contains((c.X, c.Z))) >= spec.Pieces.Count(p => p.Prefab is not null));
    }

    /// <summary>
    /// The pipe row demo (task 10.6): rows of quarter pipes beside straights are no stunt (the user: the car only touches them at
    /// a curve's apex), so the track gets no clips.
    /// </summary>
    [Fact]
    public void PipeRows_BesideAStraight_AreNoStunt() => Assert.Empty(Clips(Spec("pipe-row-demo")));

    /// <summary>A track without stunts gets no clips.</summary>
    [Fact]
    public void PlainTrack_HasNoClips() => Assert.Empty(Clips(Spec("curves-test")));

    /// <summary>The map stores them as the user's maps do: an in-car game camera on a track that keeps playing, an empty reset.</summary>
    [Fact]
    public void MapWriter_WritesTheClips()
    {
        var clips = new[]
        {
            new CameraClip(CameraTriggers.FirstPersonClip, true, [new GridCell(3, 2, 4), new GridCell(3, 3, 4)]),
            new CameraClip(CameraTriggers.ResetClip, false, [new GridCell(3, 2, 6)]),
        };
        var stream = new MemoryStream();
        MapWriter.Write(MapIoTests.Template, stream, "test map", [new MapBlock("StadiumRoadMainStartLine", 3, 1, 3, "North", false, 0, 0)], uidSeed: 1, clips);
        stream.Position = 0;

        var group = Gbx.ParseNode<CGameCtnChallenge>(stream).ClipGroupInGame!;
        Assert.Equal(2, group.Clips.Count);
        var camera = Assert.IsType<CGameCtnMediaBlockCameraGame>(Assert.Single(Assert.Single(group.Clips[0].Clip.Tracks).Blocks));
        Assert.Equal("Internal", camera.GameCamId);
        Assert.True(group.Clips[0].Clip.Tracks[0].IsKeepPlaying);
        Assert.Equal([new Int3(3, 2, 4), new Int3(3, 3, 4)], group.Clips[0].Trigger.Coords);
        Assert.Empty(group.Clips[1].Clip.Tracks);
        Assert.Equal(CameraTriggers.ResetClip, group.Clips[1].Clip.Name);
    }
}
