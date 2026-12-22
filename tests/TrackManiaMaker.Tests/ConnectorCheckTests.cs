using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class ConnectorCheckTests
{
    private static ValidationIssue Single(ValidationResult result, string checkId, int? pieceIndex = null) =>
        Assert.Single(result.Errors.Concat(result.Warnings), e => e.CheckId == checkId && (pieceIndex is null || e.PieceIndex == pieceIndex));

    [Fact]
    public void ConnectedStraight_Passes() => Assert.True(Validate(Straight()).Valid);

    [Fact]
    public void Gap_IsAnError_WithDelta()
    {
        // piece 2 one cell too far: the road from piece 1 leads into (16, 1, 12)
        var spec = Straight(3).With(2, Piece("road-straight", 16, 1, 13));

        var result = Validate(spec);
        var error = Single(result, "geometry.connector", 2);

        Assert.Equal(2, result.Errors.Count(e => e.CheckId == "geometry.connector")); // piece 2 no longer fits piece 1, nor piece 3 piece 2
        Assert.Equal("/pieces/2", error.Path);
        Assert.Equal(12, (int)error.Expected!["z"]!);
        Assert.Equal("South", (string?)error.Expected["side"]);
        Assert.Equal(13, (int)error.Actual!["z"]!);
        Assert.Equal(1, (int)error.Delta!["z"]!);
    }

    [Fact]
    public void WrongHeight_IsAnError_WithDeltaY()
    {
        var spec = Straight().With(2, Piece("road-straight", 16, 2, 12));

        var result = Validate(spec);
        var error = Single(result, "geometry.connector", 2);
        var after = Single(result, "geometry.connector", 3);

        Assert.Equal(1, (int)error.Delta!["y"]!);
        Assert.False(error.Delta.ContainsKey("z"));
        Assert.Equal(-1, (int)after.Delta!["y"]!); // the finish is one level below where piece 2 ends
    }

    [Fact]
    public void TurnedTheWrongWay_IsAnError()
    {
        // A straight turned East runs across the road: its ends face East/West.
        var spec = Straight().With(1, Piece("road-straight", 16, 1, 11, Direction.East));

        var result = Validate(spec);

        Assert.Contains(result.Errors, e => e.CheckId == "geometry.connector" && e.PieceIndex == 1);
    }

    [Fact]
    public void CurveEnteredFromEitherEnd_Connects()
    {
        // reference map: right turn; the same curve turned West is a left turn (curves test)
        Assert.True(Validate(ReadSpec("reference-stadium.spec.json")).Valid);
        Assert.True(Validate(ReadSpec("curves-test.spec.json")).Valid);
    }

    [Fact]
    public void InclineMismatch_IsAnError()
    {
        // long slope start (ends climbing) straight into a valley (starts descending), then a flat
        // finish: rough joints without a transition piece (decision 100, user: "just forbid them")
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces =
            [
                Piece("road-start", 16, 1, 10), Piece("road-straight", 16, 1, 11),
                Piece("road-slope-long-start", 16, 1, 12), Piece("road-slope-valley", 16, 1, 14),
                Piece("road-finish", 16, 2, 15),
            ],
        };

        var result = Validate(spec);

        Assert.False(result.Valid);
        var rough = result.ErrorsOf("geometry.incline");
        Assert.Equal([3, 4], rough.Select(e => e.PieceIndex!.Value));
        Assert.Equal("up", (string?)rough[0].Expected!["incline"]);
        Assert.Equal("down", (string?)rough[0].Actual!["incline"]);
    }

    [Fact]
    public void DifferentConnectorTypes_AreAnError()
    {
        var catalog = CatalogJson.Read("""
            {
              "formatVersion": 1, "environment": "Stadium",
              "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
              "connectorTypes": ["road", "dirt"],
              "blocks": [
                { "id": "start", "gameName": "S", "role": "start", "cells": [{ "x": 0, "y": 0, "z": 0 }],
                  "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "out" }],
                  "sources": [{ "type": "user", "ref": "test" }] },
                { "id": "finish", "gameName": "F", "role": "finish", "cells": [{ "x": 0, "y": 0, "z": 0 }],
                  "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "South", "type": "dirt", "flow": "in" }],
                  "sources": [{ "type": "user", "ref": "test" }] }
              ]
            }
            """);
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [Piece("start", 5, 1, 5), Piece("finish", 5, 1, 6)] };

        var error = Single(TrackValidator.Validate(spec, catalog), "geometry.connector-type");

        Assert.Equal(1, error.PieceIndex);
        Assert.Equal("road", (string?)error.Expected!["type"]);
        Assert.Equal("dirt", (string?)error.Actual!["type"]);
    }

    private static BlockCatalog PairedCatalog(string finishConnectorType)
    {
        var json = $$"""
            {
              "formatVersion": 1, "environment": "Stadium",
              "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
              "connectorTypes": ["L", "R"],
              "connectorPairs": [["L", "R"]],
              "blocks": [
                { "id": "start", "gameName": "S", "role": "start", "cells": [{ "x": 0, "y": 0, "z": 0 }],
                  "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "North", "type": "L", "flow": "out" }],
                  "sources": [{ "type": "user", "ref": "test" }] },
                { "id": "finish", "gameName": "F", "role": "finish", "cells": [{ "x": 0, "y": 0, "z": 0 }],
                  "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "South", "type": "{{finishConnectorType}}", "flow": "in" }],
                  "sources": [{ "type": "user", "ref": "test" }] }
              ]
            }
            """;
        return CatalogJson.Read(json);
    }

    [Fact]
    public void PairedConnectorTypes_Fit()
    {
        var catalog = PairedCatalog("R"); // "L" meets "R": a paired road end (decision 84)
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [Piece("start", 5, 1, 5), Piece("finish", 5, 1, 6)] };

        var result = TrackValidator.Validate(spec, catalog);

        Assert.DoesNotContain(result.Errors, e => e.CheckId == "geometry.connector-type");
    }

    [Fact]
    public void TwoEndsOfAPairedType_DoNotFitEachOther()
    {
        var catalog = PairedCatalog("L"); // both ends "L": a paired type doesn't meet itself
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [Piece("start", 5, 1, 5), Piece("finish", 5, 1, 6)] };

        var error = Single(TrackValidator.Validate(spec, catalog), "geometry.connector-type");

        Assert.Equal("L", (string?)error.Expected!["type"]);
        Assert.Equal("L", (string?)error.Actual!["type"]);
    }

    /// <summary>
    /// Banked platform (decision 99): off a platform slope onto the bank, along it through a
    /// banked turbo and checkpoint. A bank end with the high side on its left meets one with it
    /// on its right; the turbo banked the other way round fits neither neighbour.
    /// </summary>
    [Theory]
    [InlineData("circuit-turbo-left", true)]
    [InlineData("circuit-turbo-right", false)]
    public void BankedPlatform_JoinsLeftToRight(string turbo, bool fits)
    {
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces =
            [
                Piece("circuit-slope-turn-low-west", 16, 5, 10), Piece("circuit-bank-straight", 17, 5, 10),
                Piece(turbo, 18, 5, 10, Direction.West), Piece("platform-checkpoint-left", 19, 5, 10, Direction.West),
                Piece("circuit-bank-straight", 20, 5, 10),
            ],
        };

        var types = Validate(spec).Errors.Where(e => e.CheckId.StartsWith("geometry.connector")).Select(e => (e.CheckId, e.PieceIndex)).ToList();

        Assert.Equal(fits ? [] : [("geometry.connector-type", (int?)2), ("geometry.connector-type", 3)], types);
    }

    /// <summary>
    /// The in-game test map for banked platform (decision 99) is valid, physics included (the hop
    /// over the last crest lands on the track), and has no rough joints: flat platform to a slope needs the slope start/end piece
    /// between (user: a bare joint is "quite bumpy and a no go").
    /// </summary>
    [Fact]
    public void BankedPlatformTest_IsValid()
    {
        var result = TrackValidator.Validate(ReadSpec("banked-platform-test.spec.json"), Stadium, physics: PhysicsTestData.Table);

        AssertValid(result);
        Assert.All(result.Profile!.Flights, f => Assert.NotNull(f.LandingPiece));
        Assert.Empty(result.Warnings);
    }

    /// <summary>
    /// The in-game test map for the thin platform slopes (task 9.13, decision 129): up and down
    /// start → 2 straights → end, whose low ends lie on the cell beneath the block. Valid with
    /// physics (every hop lands on the track) and no rough joints.
    /// </summary>
    [Fact]
    public void ThinSlopeTest_IsValid()
    {
        var result = TrackValidator.Validate(ReadSpec("thin-slope-test.spec.json"), Stadium, physics: PhysicsTestData.Table);

        AssertValid(result);
        // (the last platform-to-road leads right onto the finish: a hop of half a metre over the line)
        Assert.All(result.Profile!.Flights, f => Assert.True(f.LandingPiece is not null || f.Height < 1));
        Assert.Empty(result.Warnings);
    }
}
