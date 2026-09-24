using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class OverlapCheckTests
{
    private static List<ValidationIssue> Overlaps(TrackSpec spec) =>
        [.. Validate(spec).Errors.Where(e => e.CheckId == "geometry.overlap")];

    [Theory]
    [InlineData("curves-test.spec.json")]
    [InlineData("slopes-test.spec.json")]
    public void TestTracks_DontOverlap(string name) => Assert.Empty(Overlaps(ReadSpec(name)));

    [Fact]
    public void TwoPiecesOnOneCell_IsAnError()
    {
        var spec = Straight(3).With(2, Piece("road-straight", 16, 1, 11));

        var error = Assert.Single(Overlaps(spec));

        Assert.Equal(2, error.PieceIndex);
        Assert.Equal(1, (int)error.Actual!["pieceIndex"]!);
        Assert.Equal(11, (int)error.Actual["z"]!);
    }

    [Fact]
    public void RoadThroughAGate_IsAnError()
    {
        // a road one level up, running through the start's gate cell
        var spec = Straight().With(1, Piece("road-straight", 16, 2, 10));

        var error = Assert.Single(Overlaps(spec));

        Assert.Equal(2, (int)error.Actual!["y"]!);
        Assert.Equal(0, (int)error.Actual["pieceIndex"]!);
    }

    [Fact]
    public void ACurveCrossingTheTrack_IsReportedOncePerPair()
    {
        // a 2 x 2 curve dropped onto two straights: one error per straight it hits
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces =
            [
                Piece("road-start", 16, 1, 10), Piece("road-straight", 16, 1, 11), Piece("road-straight", 16, 1, 12),
                Piece("road-curve-gt2", 15, 1, 11, Direction.East), Piece("road-finish", 16, 1, 13),
            ],
        };

        Assert.Equal([1, 2], Overlaps(spec).Select(e => (int)e.Actual!["pieceIndex"]!));
    }
}
