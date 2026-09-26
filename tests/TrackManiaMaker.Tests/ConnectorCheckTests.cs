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
    public void InclineMismatch_IsOnlyAWarning()
    {
        // long slope start (ends climbing) straight into a valley (starts descending), then a flat finish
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

        Assert.True(result.Valid, ValidationJson.WriteString(result));
        Assert.Equal([3, 4], result.Warnings.Where(w => w.CheckId == "geometry.incline").Select(w => w.PieceIndex!.Value));
        Assert.Equal("up", (string?)result.Warnings[0].Expected!["incline"]);
        Assert.Equal("down", (string?)result.Warnings[0].Actual!["incline"]);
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
}
