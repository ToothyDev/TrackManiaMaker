using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class StartFinishCheckTests
{
    private static IEnumerable<string> Errors(TrackSpec spec) =>
        Validate(spec).Errors.Where(e => e.CheckId.StartsWith("track.", StringComparison.Ordinal)).Select(e => $"{e.CheckId}@{e.PieceIndex}");

    [Fact]
    public void StartThenFinish_Passes() => Assert.Empty(Errors(Straight()));

    [Fact]
    public void NoPieces_IsAnError() =>
        Assert.Equal(["track.start-first@"], Errors(new TrackSpec { Environment = "Stadium", Pieces = [] }));

    [Fact]
    public void FirstPieceNotAStart_IsAnError() =>
        Assert.Contains("track.start-first@0", Errors(Straight().With(0, Piece("road-straight", 16, 1, 10))));

    [Fact]
    public void SecondStart_IsAnError() =>
        Assert.Contains("track.extra-start@1", Errors(Straight().With(1, Piece("road-start", 16, 1, 11))));

    [Fact]
    public void LastPieceNotAFinish_IsAnError() =>
        Assert.Contains("track.finish-last@3", Errors(Straight().With(3, Piece("road-straight", 16, 1, 13))));

    [Fact]
    public void FinishInTheMiddle_IsAnError() =>
        Assert.Contains("track.finish-early@1", Errors(Straight().With(1, Piece("road-finish", 16, 1, 11))));

    [Fact]
    public void Error_SaysWhatWasExpected()
    {
        var error = Validate(Straight().With(0, Piece("road-straight", 16, 1, 10))).Errors.First(e => e.CheckId == "track.start-first");

        Assert.Equal("/pieces/0/block", error.Path);
        Assert.Equal("start", (string?)error.Expected!["role"]);
        Assert.Equal("normal", (string?)error.Actual!["role"]);
    }
}
