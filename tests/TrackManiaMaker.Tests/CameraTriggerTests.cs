using GBX.NET;
using GBX.NET.Engines.Game;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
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
    /// The road wallride demo: one first-person clip covering every cell of each prefab (and the cell above), a reset clip
    /// after it that shares no cell with it; the same clips every time.
    /// </summary>
    [Fact]
    public void RoadWallride_CoversTheWholePrefab_AndResetsAfterIt()
    {
        var spec = Spec("road-wallride-demo");
        var clips = Clips(spec);

        Assert.Equal([CameraTriggers.FirstPersonClip, CameraTriggers.ResetClip], clips.Select(c => c.Name));
        var on = clips[0].Cells.ToHashSet();
        var off = clips[1].Cells.ToHashSet();
        Assert.True(clips[0].FirstPerson);
        Assert.False(clips[1].FirstPerson);
        Assert.NotEmpty(off);
        Assert.Empty(on.Intersect(off));

        var prefabCells = spec.Pieces.Select((p, i) => (p, i)).Where(x => x.p.Prefab is not null)
            .SelectMany(x =>
            {
                var (variant, _, _) = Prefabs.Find(x.p.Prefab!)!.Resolve(x.p.Params);
                return Placement.Place(variant!.Shape, x.p).Cells;
            }).ToList();
        Assert.NotEmpty(prefabCells);
        Assert.All(prefabCells.Where(c => c.Y + 1 < Stadium.Grid.SizeY), c => Assert.Contains(c with { Y = c.Y + 1 }, on));

        Assert.Equal(clips[0].Cells, Clips(spec)[0].Cells);
        Assert.Equal(clips[1].Cells, Clips(spec)[1].Cells);
    }

    /// <summary>The generated turnaround demo: every quarter pipe of its long walled corner and its turnaround is covered.</summary>
    [Fact]
    public void AreaStunts_CoverEveryQuarterPipe()
    {
        var spec = Spec("turnaround-generated-demo");
        var on = Clips(spec)[0].Cells.ToHashSet();
        var pipes = TrackBuilder.ToBlocks(spec, Stadium, Prefabs).Where(b => b.Name == "StadiumCircuitLoopStart").ToList();

        Assert.NotEmpty(pipes);
        Assert.All(pipes, p => Assert.Contains(new GridCell(p.X, p.Y + 1, p.Z), on));
    }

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
