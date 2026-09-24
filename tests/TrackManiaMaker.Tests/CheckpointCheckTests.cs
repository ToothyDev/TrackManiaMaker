using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class CheckpointCheckTests
{
    /// <summary>start, straight, checkpoint, straight, finish along +Z.</summary>
    private static TrackSpec WithCheckpoint() => Straight(3).With(2, Piece("road-checkpoint", 16, 1, 12));

    private static List<ValidationIssue> Unreachable(TrackSpec spec) =>
        [.. Validate(spec).Errors.Where(e => e.CheckId == "track.checkpoint-unreachable")];

    [Fact]
    public void CheckpointOnTheLine_Passes() => Assert.True(Validate(WithCheckpoint()).Valid);

    [Fact]
    public void BreakBeforeTheCheckpoint_IsAnError()
    {
        // lift the straight before the checkpoint: breaks between pieces 0-1 and 1-2
        var spec = WithCheckpoint().With(1, Piece("road-straight", 16, 3, 11));

        var error = Assert.Single(Unreachable(spec));

        Assert.Equal(2, error.PieceIndex);
        Assert.Equal(1, (int)error.Actual!["breakAfterPiece"]!); // the nearest break before it
        Assert.Contains("before it", error.Message);
    }

    [Fact]
    public void BreakAfterTheCheckpoint_IsAnError()
    {
        var spec = WithCheckpoint().With(3, Piece("road-straight", 16, 3, 13));

        var error = Assert.Single(Unreachable(spec));

        Assert.Equal(2, (int)error.Actual!["breakAfterPiece"]!);
        Assert.Contains("after it", error.Message);
    }

    [Fact]
    public void DetachedFinish_CutsOffEveryCheckpoint()
    {
        // two checkpoints, then a finish far away: one road break, both checkpoints unreachable
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces =
            [
                Piece("road-start", 16, 1, 10), Piece("road-checkpoint", 16, 1, 11), Piece("road-straight", 16, 1, 12),
                Piece("road-checkpoint", 16, 1, 13), Piece("road-finish", 16, 1, 20),
            ],
        };

        Assert.Equal([1, 3], Unreachable(spec).Select(e => e.PieceIndex!.Value));
        Assert.Single(Validate(spec).Errors, e => e.CheckId == "geometry.connector");
    }
}

public class CheckpointOrientationTests
{
    [Fact]
    public void CheckpointDrivenBackwards_IsAWarning()
    {
        // same track, checkpoint turned around: still connects, but backwards
        var spec = Straight(3).With(2, Piece("road-checkpoint", 16, 1, 12, Direction.South));

        var result = Validate(spec);

        Assert.True(result.Valid);
        var warning = Assert.Single(result.Warnings);
        Assert.Equal("track.orientation", warning.CheckId);
        Assert.Equal("/pieces/2/direction", warning.Path);
    }

    [Fact]
    public void CheckpointDrivenTheIntendedWay_HasNoWarning() =>
        Assert.Empty(Validate(Straight(3).With(2, Piece("road-checkpoint", 16, 1, 12))).Warnings);
}
