using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class BoundsCheckTests
{
    private static List<ValidationIssue> Errors(TrackSpec spec, string checkId) =>
        [.. Validate(spec).Errors.Where(e => e.CheckId == checkId)];

    /// <summary>The straight test track moved so the start sits at (x, y, z).</summary>
    private static TrackSpec StraightAt(int x, int y, int z) => Straight() with
    {
        Pieces = [.. Straight().Pieces.Select(p => p with { X = x, Y = y, Z = p.Z - 10 + z })],
    };

    [Fact]
    public void InsideTheMap_Passes() => Assert.Empty(Errors(StraightAt(0, 1, 0), "geometry.out-of-bounds"));

    [Fact]
    public void PastTheMapEdge_IsAnError_WithDelta()
    {
        // start at z 29: the finish ends up at z 32, one past the last row (31)
        var error = Assert.Single(Errors(StraightAt(5, 1, 29), "geometry.out-of-bounds"));

        Assert.Equal(3, error.PieceIndex);
        Assert.Equal(32, (int)error.Actual!["z"]!);
        Assert.Equal(1, (int)error.Delta!["z"]!);
    }

    [Fact]
    public void NegativeCoordinate_IsAnError() =>
        Assert.Equal(4, Errors(StraightAt(-1, 1, 5), "geometry.out-of-bounds").Count);

    [Fact]
    public void BelowTheGround_IsAnError()
    {
        // a valley whose ends are at ground level dips one level below the ground
        var spec = Straight().With(1, Piece("road-slope-valley", 16, 0, 11));

        var error = Assert.Single(Errors(spec, "geometry.out-of-bounds"));

        Assert.Equal(1, error.PieceIndex);
        Assert.Equal(-1, (int)error.Delta!["y"]!);
    }

    [Fact]
    public void GateAboveTheTopLevel_IsAnError()
    {
        // start/finish gates cover the level above the road
        var error = Errors(StraightAt(5, 31, 5), "geometry.out-of-bounds");

        Assert.Equal([0, 3], error.Select(e => e.PieceIndex!.Value));
    }

    [Fact]
    public void AirOnlyBlockOnTheGround_IsAnError()
    {
        var spec = Straight().With(1, Piece("road-slope-crest", 16, 1, 11));

        var error = Assert.Single(Errors(spec, "geometry.placement"));

        Assert.Equal("/pieces/1/y", error.Path);
    }

    [Fact]
    public void GroundOnlyBlockInTheAir_IsAnError()
    {
        var catalog = CatalogJson.Read("""
            {
              "formatVersion": 1, "environment": "Stadium",
              "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
              "connectorTypes": ["road"],
              "blocks": [
                { "id": "start", "gameName": "S", "role": "start", "placement": "ground", "directions": ["North"],
                  "cells": [{ "x": 0, "y": 0, "z": 0 }],
                  "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "out" }],
                  "sources": [{ "type": "user", "ref": "test" }] }
              ]
            }
            """);
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [Piece("start", 5, 3, 5, Direction.East)] };

        var errors = TrackValidator.Validate(spec, catalog).Errors;

        var placement = Assert.Single(errors, e => e.CheckId == "geometry.placement");
        Assert.Equal(2, (int)placement.Delta!["y"]!);
        Assert.Single(errors, e => e.CheckId == "geometry.direction" && e.Path == "/pieces/0/direction");
    }
}
