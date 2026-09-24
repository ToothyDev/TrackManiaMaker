using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

public class CatalogJsonTests
{
    private static string CatalogDir => Path.Combine(AppContext.BaseDirectory, "data", "catalog");

    private static string RawBlocksPath => Path.Combine(AppContext.BaseDirectory, "data", "raw", "tmnf-blocks.json");

    private static string ReferenceSpecPath =>
        Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "reference-stadium.spec.json");

    private const string Minimal = """
        {
          "formatVersion": 1,
          "environment": "Test",
          "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
          "connectorTypes": ["road"],
          "blocks": [
            {
              "id": "road-straight",
              "gameName": "Straight",
              "role": "normal",
              "cells": [{ "x": 0, "y": 0, "z": 0 }],
              "connectors": [
                { "x": 0, "y": 0, "z": 0, "side": "South", "type": "road", "flow": "both" },
                { "x": 0, "y": 0, "z": 0, "side": "North", "type": "road", "flow": "both" }
              ],
              "sources": [{ "type": "user", "ref": "test" }]
            }
          ]
        }
        """;

    [Fact]
    public void StadiumCatalog_Loads()
    {
        var catalog = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium");

        Assert.Equal("Stadium", catalog.Environment);
        Assert.Equal(new CatalogGrid(32, 32, 32, 1), catalog.Grid);
        var straight = catalog.Find("road-straight")!;
        Assert.Equal("StadiumRoadMain", straight.GameName);
        Assert.Equal(3, straight.Variant);
        Assert.Equal(BlockRole.Start, catalog.Find("road-start")!.Role);
        Assert.Equal(ConnectorFlow.Out, catalog.Find("road-start")!.Connectors.Single().Flow);
        Assert.Equal([Incline.Down, Incline.Up], catalog.Find("road-slope-straight")!.Connectors.Select(c => c.Incline));
    }

    [Fact]
    public void ReferenceSpec_UsesOnlyCatalogBlocks()
    {
        var catalog = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium");
        var spec = SpecJson.Read(File.ReadAllBytes(ReferenceSpecPath));

        Assert.All(spec.Pieces, p => Assert.NotNull(catalog.Find(p.Block!)));
    }

    /// <summary>
    /// Every catalog block taken from the game data must match it exactly: same cells as the
    /// block's ground units, and a connector exactly where the game has a clip of that type
    /// (clip slots are North, East, South, West, decision 49); for the "smart" road block, a
    /// subset of its clips. Guards against invented data.
    /// </summary>
    [Fact]
    public void StadiumCatalog_MatchesTheGameData()
    {
        var catalog = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium");
        using var raw = JsonDocument.Parse(File.ReadAllBytes(RawBlocksPath));
        var rawBlocks = raw.RootElement.GetProperty("blocks").EnumerateArray()
            .Where(b => b.TryGetProperty("name", out _))
            .ToDictionary(b => b.GetProperty("name").GetString()!);
        Direction[] slots = [Direction.North, Direction.East, Direction.South, Direction.West];

        foreach (var block in catalog.Blocks.Where(b => b.Sources.Any(s => s.Type == "blockinfo")))
        {
            Assert.True(rawBlocks.TryGetValue(block.GameName, out var rawBlock), $"{block.GameName} is not in the game data");
            var units = rawBlock.GetProperty("groundUnits").EnumerateArray().ToList();
            if (units.Count == 0)
                units = [.. rawBlock.GetProperty("airUnits").EnumerateArray()]; // air-only block

            var rawCells = units.Select(u => new GridCell(u.GetProperty("x").GetInt32(), u.GetProperty("y").GetInt32(), u.GetProperty("z").GetInt32()));
            Assert.Equal(rawCells.Select(c => c.ToString()).Order(), block.Cells.Select(c => c.ToString()).Order());

            var rawConnectors = new List<(GridCell, Direction, string)>();
            foreach (var u in units)
            {
                var cell = new GridCell(u.GetProperty("x").GetInt32(), u.GetProperty("y").GetInt32(), u.GetProperty("z").GetInt32());
                if (!u.GetProperty("clips").TryGetProperty("all", out var all))
                    continue;
                var i = 0;
                foreach (var clip in all.EnumerateArray())
                {
                    if (clip.TryGetProperty("file", out var file))
                        rawConnectors.Add((cell, slots[i], Path.GetFileName(file.GetString()!).Split('.')[0]));
                    i++;
                }
            }
            var expected = rawConnectors.Select(c => c.ToString()).Order().ToList();
            var actual = block.Connectors.Select(c => (c.Cell, c.Side, c.Type).ToString()).Order().ToList();
            if (rawBlock.GetProperty("class").GetString() == "CGameCtnBlockInfoRoad")
                Assert.Subset(expected.ToHashSet(), actual.ToHashSet()); // "smart" road: the variant uses some of its clips (decision 50)
            else
                Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void Minimal_ReadsWithDefaults()
    {
        var block = CatalogJson.Read(Minimal).Blocks.Single();

        Assert.Equal(0, block.Variant);
        Assert.Equal(BlockPlacement.Any, block.Placement);
        Assert.Equal(4, block.Directions.Count);
        Assert.Null(block.IntendedEntry);
        Assert.Empty(block.Unconfirmed);
    }

    [Theory]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"colour\": 1", "catalog.unknown-field", "/blocks/0/colour")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"role\": \"start\"", "catalog.duplicate-field", "/blocks/0/role")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"Normal\"", "catalog.invalid-value", "/blocks/0/role")]
    [InlineData("\"id\": \"road-straight\"", "\"id\": \"Road_Straight\"", "catalog.invalid-value", "/blocks/0/id")]
    [InlineData("\"gameName\": \"Straight\",", "", "catalog.missing-field", "/blocks/0/gameName")]
    [InlineData("\"gameName\": \"Straight\"", "\"gameName\": null", "catalog.wrong-type", "/blocks/0/gameName")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"variant\": 3.0", "catalog.wrong-type", "/blocks/0/variant")]
    [InlineData("\"side\": \"South\"", "\"side\": \"south\"", "catalog.invalid-value", "/blocks/0/connectors/0/side")]
    [InlineData("\"side\": \"South\", \"type\": \"road\"", "\"side\": \"South\", \"type\": \"dirt\"", "catalog.invalid-value", "/blocks/0/connectors/0/type")]
    [InlineData("\"x\": 0, \"y\": 0, \"z\": 0, \"side\": \"North\"", "\"x\": 0, \"y\": 1, \"z\": 0, \"side\": \"North\"", "catalog.invalid-value", "/blocks/0/connectors/1")]
    [InlineData("\"flow\": \"both\" },", "\"flow\": \"sideways\" },", "catalog.invalid-value", "/blocks/0/connectors/0/flow")]
    [InlineData("\"flow\": \"both\" },", "\"flow\": \"both\", \"incline\": \"steep\" },", "catalog.invalid-value", "/blocks/0/connectors/0/incline")]
    [InlineData("\"cells\": [{ \"x\": 0, \"y\": 0, \"z\": 0 }]", "\"cells\": []", "catalog.invalid-value", "/blocks/0/cells")]
    [InlineData("\"cells\": [{ \"x\": 0, \"y\": 0, \"z\": 0 }]", "\"cells\": [{ \"x\": 0, \"y\": 0, \"z\": 0 }, { \"x\": 0, \"y\": 0, \"z\": 0 }]", "catalog.duplicate-value", "/blocks/0/cells/1")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"intendedEntry\": 2", "catalog.invalid-value", "/blocks/0/intendedEntry")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"placement\": \"water\"", "catalog.invalid-value", "/blocks/0/placement")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"directions\": [\"North\", \"North\"]", "catalog.duplicate-value", "/blocks/0/directions/1")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"unconfirmed\": [\"id\"]", "catalog.invalid-value", "/blocks/0/unconfirmed/0")]
    [InlineData("\"type\": \"user\"", "\"type\": \"forum\"", "catalog.invalid-value", "/blocks/0/sources/0/type")]
    [InlineData("\"sources\": [{ \"type\": \"user\", \"ref\": \"test\" }]", "\"sources\": []", "catalog.invalid-value", "/blocks/0/sources")]
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\", \"road\"]", "catalog.duplicate-value", "/connectorTypes/1")]
    [InlineData("\"groundY\": 1", "\"groundY\": 32", "catalog.invalid-value", "/grid/groundY")]
    [InlineData("\"formatVersion\": 1", "\"formatVersion\": 2", "catalog.unsupported-version", "/formatVersion")]
    public void FormatErrors_HaveCheckIdAndPath(string find, string replace, string checkId, string path)
    {
        Assert.Contains(find, Minimal);
        var json = Minimal.Replace(find, replace);

        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json));

        Assert.Equal(checkId, e.CheckId);
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void DuplicateBlockId_IsAnError()
    {
        using var doc = JsonDocument.Parse(Minimal);
        var block = doc.RootElement.GetProperty("blocks")[0].GetRawText();
        var json = Minimal.Replace("\"blocks\": [", $"\"blocks\": [{block},");

        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json));

        Assert.Equal("catalog.duplicate-value", e.CheckId);
        Assert.Equal("/blocks/1/id", e.Path);
        Assert.Equal("road-straight", e.BlockId);
    }

    [Fact]
    public void EnvironmentNotMatchingFileName_IsAnError()
    {
        var path = Path.Combine(Path.GetTempPath(), $"tmm-{Guid.NewGuid():N}", "Stadium.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllText(path, Minimal); // says "Test"

            var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Load(path));

            Assert.Equal("/environment", e.Path);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }
}
