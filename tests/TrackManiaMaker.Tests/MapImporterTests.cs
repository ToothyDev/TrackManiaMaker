using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class MapImporterTests
{
    private static string TestData(string name) => Path.Combine(AppContext.BaseDirectory, "testdata", name);

    /// <summary>
    /// One game block ("AMB") the catalog knows two ways: a straight-through interpretation
    /// (South in, North out) and a corner interpretation (South in, East out). Only the corner
    /// interpretation's exit leads to a block that continues to the finish (decision 86).
    /// </summary>
    private const string AmbiguousBlockCatalog = """
        {
          "formatVersion": 1,
          "environment": "Test",
          "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
          "connectorTypes": ["road"],
          "blocks": [
            { "id": "start", "gameName": "S", "role": "start", "cells": [{ "x": 0, "y": 0, "z": 0 }],
              "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "out" }],
              "sources": [{ "type": "user", "ref": "test" }] },
            { "id": "amb-straight", "gameName": "AMB", "role": "normal", "cells": [{ "x": 0, "y": 0, "z": 0 }],
              "connectors": [
                { "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "in" },
                { "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "out" }
              ],
              "sources": [{ "type": "user", "ref": "test" }] },
            { "id": "amb-corner", "gameName": "AMB", "role": "normal", "cells": [{ "x": 0, "y": 0, "z": 0 }],
              "connectors": [
                { "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "in" },
                { "x": 0, "y": 0, "z": 0, "side": "East", "type": "road", "flow": "out" }
              ],
              "sources": [{ "type": "user", "ref": "test" }] },
            { "id": "finish", "gameName": "F", "role": "finish", "cells": [{ "x": 0, "y": 0, "z": 0 }],
              "connectors": [{ "x": 0, "y": 0, "z": 0, "side": "West", "type": "road", "flow": "in" }],
              "sources": [{ "type": "user", "ref": "test" }] }
          ]
        }
        """;

    [Fact]
    public void GameBlockWithSeveralCatalogEntries_PicksTheOneThatReachesTheFinish()
    {
        var catalog = CatalogJson.Read(AmbiguousBlockCatalog);
        var map = new MapInfo("Ambiguous", "Test", 32, 32, 32,
        [
            new MapBlock("S", 0, 1, 0, "North"),
            new MapBlock("AMB", 0, 1, 1, "North"),
            new MapBlock("F", -1, 1, 1, "North"),
        ]);

        var spec = MapImporter.Import(map, catalog);

        Assert.Equal(["start", "amb-corner", "finish"], spec.Pieces.Select(p => p.Block));
    }

    [Fact]
    public void ReferenceMap_ImportsAsTheReferenceSpec()
    {
        var spec = MapImporter.Import(MapReader.Read(TestData("reference-stadium.Challenge.Gbx")), Stadium);

        Assert.Equal(ReadSpec("reference-stadium.spec.json"), spec with { Pieces = spec.Pieces }, SpecComparer.Instance);
    }

    [Fact]
    public void ReferenceMap_KeepsItsAuthorTime()
    {
        var map = MapReader.Read(TestData("reference-stadium.Challenge.Gbx"));

        Assert.NotNull(map.AuthorTime);
        Assert.True(map.AuthorTime > TimeSpan.Zero);
    }

    [Fact]
    public void RoadBlockMissingFromTheCatalog_IsNamed()
    {
        var catalog = Stadium with { Blocks = [.. Stadium.Blocks.Where(b => b.Id != "road-curve-gt2")] };

        var e = Assert.Throws<ImportException>(() => MapImporter.Import(MapReader.Read(TestData("reference-stadium.Challenge.Gbx")), catalog));

        Assert.Contains("after piece 2", e.Message);
        Assert.Contains("StadiumRoadMainGTCurve2", e.Message);
    }

    [Fact]
    public void MapWithoutStart_IsRejected()
    {
        var map = MapReader.Read(TestData("reference-stadium.Challenge.Gbx"));
        map = map with { Blocks = [.. map.Blocks.Where(b => b.Name != "StadiumRoadMainStartLine")] };

        var e = Assert.Throws<ImportException>(() => MapImporter.Import(map, Stadium));

        Assert.Contains("no start", e.Message);
    }

    /// <summary>
    /// A real, certified map from the user's collection (TrackMaster's 014 by tutur, author
    /// time 22.92 s), imported with <c>import</c>: only road blocks from the catalog, so the
    /// validator must accept it without errors or warnings.
    /// </summary>
    [Fact]
    public void TrackMaster014_IsValid()
    {
        var spec = ReadSpec(Path.Combine("real", "trackmaster-014.spec.json"));

        var result = Validate(spec);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
        Assert.Equal(36, spec.Pieces.Count);
        Assert.Equal(11, spec.Pieces.Count(p => p.Block == "road-corner"));
    }

    private sealed class SpecComparer : IEqualityComparer<TrackSpec>
    {
        public static readonly SpecComparer Instance = new();

        public bool Equals(TrackSpec? a, TrackSpec? b) =>
            a is not null && b is not null && a.Name == b.Name && a.Environment == b.Environment && a.Pieces.SequenceEqual(b.Pieces);

        public int GetHashCode(TrackSpec spec) => spec.Pieces.Count;
    }
}

public class RealMapImportTests
{
    [Fact]
    public void TrackMaster014_ImportsAsTheCommittedSpec()
    {
        var map = MapReader.Read(Path.Combine(AppContext.BaseDirectory, "testdata", "maps", "trackmaster-014.Challenge.Gbx"));

        var spec = MapImporter.Import(map, ValidatorTestData.Stadium);

        Assert.Equal(TimeSpan.FromMilliseconds(22920), map.AuthorTime);
        Assert.Equal(SpecJson.Write(ValidatorTestData.ReadSpec(Path.Combine("real", "trackmaster-014.spec.json"))), SpecJson.Write(spec));
    }
}
