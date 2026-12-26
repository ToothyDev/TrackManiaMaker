using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

public class CatalogJsonTests
{
    private static string CatalogDir => TestData.PathTo("data", "catalog");

    private static string RawBlocksPath => TestData.PathTo("data", "raw", "tmnf-blocks.json");
    private static string SurveyPath => TestData.PathTo("data", "raw", "stadium-survey.json");

    private static string ReferenceSpecPath =>
        TestData.PathTo("testdata", "specs", "reference-stadium.spec.json");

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

    /// <summary>Task 8.6: an area's border names three known pieces, each one cell across and no taller than floor + clearance.</summary>
    [Theory]
    [InlineData("wall", 1, null, null)]
    [InlineData("no-such-block", 1, "innerCorner", "Unknown block")]
    [InlineData("wall", 0, "straight", "at most the floor plus its clearance")]
    public void AreaBorder_IsChecked(string corner, int clearance, string? field, string? error)
    {
        const string wall = """{ "id": "wall", "gameName": "Wall", "role": "normal", "cells": [{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 1, "z": 0 }], "connectors": [], "sources": [{ "type": "user", "ref": "test" }] },""";
        var areas = $$"""
            , "areas": [{ "id": "floor", "floor": "road-straight", "connectorType": "road", "clearance": {{clearance}},
                          "border": { "straight": "wall", "innerCorner": "{{corner}}", "outerCorner": "wall" },
                          "widthWeights": { "3": 1 }, "sources": [{ "type": "user", "ref": "test" }] }] }
            """;
        var json = Minimal.Replace("\"blocks\": [", "\"blocks\": [" + wall).TrimEnd()[..^1] + areas;
        if (error is null)
        {
            Assert.Equal("wall", CatalogJson.Read(json).FindArea("floor")!.Border!.InnerCorner.Id);
            return;
        }
        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json));
        Assert.Equal("/areas/0/border/" + field, e.Path);
        Assert.Contains(error, e.Message);
    }

    /// <summary>Task 8.10: the smoother border pieces: the diagonal pair together, curves with where they fit.</summary>
    [Theory]
    [InlineData("\"diagIn\": \"wall\", \"diagOut\": \"wall\"", null, null)]
    [InlineData("\"diagIn\": \"wall\"", "", "come as a pair")]
    [InlineData("\"curves\": [{ \"block\": \"wall\", \"floor\": [{ \"x\": 0, \"z\": 1 }], \"open\": [] }]", null, null)]
    [InlineData("\"curves\": [{ \"block\": \"wall\", \"floor\": [{ \"x\": 0, \"z\": 0 }], \"open\": [] }]", "/curves/0/floor/0", "a cell of 'wall' itself")]
    [InlineData("\"curves\": [{ \"block\": \"wall\", \"floor\": [{ \"x\": 0, \"z\": 1 }], \"open\": [{ \"x\": 0, \"z\": 1 }] }]", "/curves/0/open", "as floor and as open")]
    public void AreaBorder_SmootherPieces_AreChecked(string fields, string? path, string? error)
    {
        const string wall = """{ "id": "wall", "gameName": "Wall", "role": "normal", "cells": [{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 1, "z": 0 }], "connectors": [], "sources": [{ "type": "user", "ref": "test" }] },""";
        var areas = $$"""
            , "areas": [{ "id": "floor", "floor": "road-straight", "connectorType": "road", "clearance": 1,
                          "border": { "straight": "wall", "innerCorner": "wall", "outerCorner": "wall", {{fields}} },
                          "widthWeights": { "3": 1 }, "sources": [{ "type": "user", "ref": "test" }] }] }
            """;
        var json = Minimal.Replace("\"blocks\": [", "\"blocks\": [" + wall).TrimEnd()[..^1] + areas;
        if (error is null)
        {
            Assert.NotNull(CatalogJson.Read(json).FindArea("floor")!.Border);
            return;
        }
        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json));
        Assert.Equal("/areas/0/border" + path, e.Path);
        Assert.Contains(error, e.Message);
    }

    /// <summary>
    /// Task 10.2 (decision 141): an area's stunt parts are known blocks without road ends; the pipe,
    /// walls, top and signs one column each, corners the same height in every column, no part twice, no two
    /// walls or corners of one height (task 10.5b), at least one wall.
    /// </summary>
    [Theory]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"], \"top\": \"wall2\", \"corners\": [\"corner\"]", null, null)]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\", \"wall2\"], \"signs\": [\"sign\"]", null, null)]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\", \"sign\"]", "/walls", "each height once")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"], \"signs\": [\"corner\"]", "/signs/0", "one cell across")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"]", null, null)]
    [InlineData("\"pipe\": \"no-such-block\", \"walls\": [\"wall\"]", "/pipe", "Unknown block")]
    [InlineData("\"pipe\": \"road-straight\", \"walls\": [\"wall\"]", "/pipe", "has no road ends")]
    [InlineData("\"pipe\": \"corner\", \"walls\": [\"wall\"]", "/pipe", "one cell across")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"floating\"]", "/walls/0", "from level 0 to its top")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": []", "/walls", null)]
    [InlineData("\"pipe\": \"pipe\"", "/walls", null)]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\", \"wall\"]", "/walls/1", "listed twice")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"], \"top\": \"pipe\"", "/top", "listed twice")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"], \"corners\": [\"corner\", \"corner2\"]", "/corners", "each height once")]
    [InlineData("\"pipe\": \"pipe\", \"walls\": [\"wall\"], \"ramp\": \"wall\"", "/ramp", null)]
    public void AreaStunt_IsChecked(string fields, string? path, string? error)
    {
        static string Block(string id, string cells) =>
            $$"""{ "id": "{{id}}", "gameName": "{{id}}", "role": "normal", "cells": [{{cells}}], "connectors": [], "sources": [{ "type": "user", "ref": "test" }] },""";
        var parts = Block("pipe", """{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 1, "z": 0 }, { "x": 0, "y": 2, "z": 0 }""")
            + Block("wall", """{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 1, "z": 0 }""")
            + Block("wall2", """{ "x": 0, "y": 0, "z": 0 }""")
            + Block("sign", """{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 1, "z": 0 }""")
            + Block("floating", """{ "x": 0, "y": 0, "z": 0 }, { "x": 0, "y": 2, "z": 0 }""")
            + Block("corner", """{ "x": 0, "y": 0, "z": 0 }, { "x": 1, "y": 0, "z": 0 }, { "x": 1, "y": 0, "z": 1 }""")
            + Block("corner2", """{ "x": 0, "y": 0, "z": 0 }, { "x": 1, "y": 0, "z": 0 }""");
        var areas = $$"""
            , "areas": [{ "id": "floor", "floor": "road-straight", "connectorType": "road",
                          "stunt": { {{fields}} },
                          "widthWeights": { "3": 1 }, "sources": [{ "type": "user", "ref": "test" }] }] }
            """;
        var json = Minimal.Replace("\"blocks\": [", "\"blocks\": [" + parts).TrimEnd()[..^1] + areas;
        if (path is null)
        {
            var stunt = CatalogJson.Read(json).FindArea("floor")!.Stunt!;
            Assert.Equal("pipe", stunt.Pipe.Id);
            Assert.Equal(3, stunt.WallLevel);
            return;
        }
        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json));
        Assert.Equal("/areas/0/stunt" + path, e.Path);
        if (error is not null)
            Assert.Contains(error, e.Message);
    }

    /// <summary>
    /// Task 10.2 (decision 141): the Stadium platform area's stunt parts, as measured in the user's maps:
    /// the circuit quarter pipe (5 high), walls 1/2/4 high and the loop end stacked on it, curved
    /// corners 1/2/4 high over 5 of 3 × 3 cells; the advert wall is a sign (task 10.5b, decision 144).
    /// </summary>
    /// <summary>
    /// A block on a slope is sloped at its ends as the plain piece it is made of (decision 234): the hole slope was flat at the top, so it
    /// was laid against flat road, with a fold in the road (the user's test drive).
    /// </summary>
    [Theory]
    [InlineData("road-hole-slope", "road-slope-straight")]
    [InlineData("road-hole-pillar-slope", "road-slope-straight")]
    [InlineData("road-bump-slope", "road-slope-straight")]
    [InlineData("road-stretch-slope", "road-slope-straight")]
    [InlineData("road-turbo-up", "road-slope-straight")]
    [InlineData("road-turbo-down", "road-slope-straight")]
    [InlineData("road-turbo-roulette-up", "road-slope-straight")]
    [InlineData("road-turbo-roulette-down", "road-slope-straight")]
    [InlineData("road-checkpoint-up", "road-slope-straight")]
    [InlineData("road-checkpoint-down", "road-slope-straight")]
    [InlineData("road-diag-2x2-slope-mirror", "road-diag-2x2-slope")]
    [InlineData("road-diag-3x2-slope-mirror", "road-diag-3x2-slope")]
    [InlineData("road-diag-4x3-slope-mirror", "road-diag-4x3-slope")]
    public void SlopedBlocks_AreSlopedAtTheirEndsAsTheirTwin(string id, string twin)
    {
        static IEnumerable<(int, Incline)> Ends(string id) => ValidatorTestData.Stadium.Find(id)!.Connectors.Select(c => (c.Cell.Y, c.Incline)).Order();
        Assert.Equal(Ends(twin), Ends(id));
    }

    [Fact]
    public void StadiumCatalog_HasThePlatformStuntParts()
    {
        var stunt = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium").FindArea("platform-area")!.Stunt!;

        Assert.Equal("StadiumCircuitLoopStart", stunt.Pipe.GameName);
        Assert.Equal(5, stunt.WallLevel);
        Assert.Equal([1, 2, 4], stunt.Walls.Select(AreaStunt.Height));
        Assert.Equal(["platform-wall-pub-h2"], stunt.Signs.Select(b => b.Id));
        Assert.Equal("StadiumPlatformLoopEnd", stunt.Top!.GameName);
        Assert.Equal(4, AreaStunt.Height(stunt.Top));
        // Corner walls of radius 3 and 2 (task 10.5f): an L of 5 and of 3 cells, 1, 2 and 4 high each.
        Assert.Equal([1, 2, 4], stunt.CornersOf(3).Select(AreaStunt.Height));
        Assert.All(stunt.CornersOf(3), c => Assert.Equal(5, c.Cells.Select(u => (u.X, u.Z)).Distinct().Count()));
        Assert.Equal([1, 2, 4], stunt.CornersOf(2).Select(AreaStunt.Height));
        Assert.All(stunt.CornersOf(2), c => Assert.Equal(3, c.Cells.Select(u => (u.X, u.Z)).Distinct().Count()));
        Assert.Equal(stunt.Corners.Count, stunt.CornersOf(3).Count + stunt.CornersOf(2).Count);
    }

    /// <summary>
    /// Task 9.14 (user, decision 137): every Stadium block of the game data is in the catalog,
    /// excluded with a reason (decoration, terrain, …), or pending with the task that adds it —
    /// and no block is two of those. Of the smart road blocks the catalog has, every variant is
    /// catalogued or listed as unused with a note. Every catalogued block the generator never
    /// picks on its own (weight 0 or none) says why in its description, unless the generator
    /// places it another way (start, finish, area borders, ring checkpoints).
    /// </summary>
    [Fact]
    public void EveryBlockOfTheGame_IsCatalogued_Excluded_OrPending()
    {
        var stadium = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium");
        var catalog = stadium.Blocks.Select(b => b.GameName).ToHashSet();
        using var coverage = JsonDocument.Parse(File.ReadAllText(Path.Combine(CatalogDir, "Stadium.coverage.json")));
        using var survey = JsonDocument.Parse(File.ReadAllText(SurveyPath));
        using var game = JsonDocument.Parse(File.ReadAllText(RawBlocksPath));
        var gameBlocks = game.RootElement.GetProperty("blocks").EnumerateArray().ToDictionary(b => b.GetProperty("name").GetString()!, b => b.GetProperty("class").GetString()!);
        List<string> Names(string list) => [.. coverage.RootElement.GetProperty(list).EnumerateArray().Select(e => e.GetProperty("gameName").GetString()!)];
        var excluded = Names("excluded");
        var pending = Names("pending");
        string[] reasons = ["decoration", "support", "terrain", "multilap", "user", "no-model"];

        Assert.All(coverage.RootElement.GetProperty("excluded").EnumerateArray(), e =>
        {
            Assert.Contains(e.GetProperty("reason").GetString(), reasons);
            Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("note").GetString()));
        });
        Assert.All(coverage.RootElement.GetProperty("pending").EnumerateArray(), e => Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("task").GetString())));
        var listed = excluded.Concat(pending).ToList();
        Assert.Equal(listed.Count, listed.Distinct().Count());
        Assert.All(listed, n => Assert.Contains(n, gameBlocks.Keys));
        Assert.All(listed, n => Assert.DoesNotContain(n, catalog));
        foreach (var block in gameBlocks.Keys)
            Assert.True(catalog.Contains(block) || listed.Contains(block), $"{block} is in the game data but neither in the catalog nor in Stadium.coverage.json");
        foreach (var block in survey.RootElement.GetProperty("blocks").EnumerateArray().Select(b => b.GetProperty("name").GetString()!))
            Assert.Contains(block, gameBlocks.Keys);

        var unused = coverage.RootElement.GetProperty("unusedVariants").EnumerateArray().ToDictionary(
            e => e.GetProperty("gameName").GetString()!,
            e => (Variants: e.GetProperty("variants").EnumerateArray().Select(v => v.GetInt32()).ToHashSet(), Note: e.GetProperty("note").GetString()));
        Assert.All(unused.Values, u => Assert.False(string.IsNullOrWhiteSpace(u.Note)));
        foreach (var smart in catalog.Where(n => gameBlocks[n] == "CGameCtnBlockInfoRoad"))
        {
            var catalogued = stadium.Blocks.Where(b => b.GameName == smart).Select(b => b.Variant).ToHashSet();
            var left = unused.TryGetValue(smart, out var u) ? u.Variants : [];
            Assert.Empty(catalogued.Intersect(left));
            Assert.All(Enumerable.Range(0, 6), v => Assert.True(catalogued.Contains(v) || left.Contains(v), $"{smart} variant {v}: neither catalogued nor unused"));
        }

        string[] placedOtherwise = ["road-start", "road-finish", "checkpoint-ring"];
        foreach (var block in stadium.Blocks.Where(b => b.Weight == 0 && !placedOtherwise.Contains(b.Id) && !b.Id.StartsWith("circuit-border-")))
            Assert.True((block.Description ?? "").Contains("Not generated") || (block.Description ?? "").Contains("prefab"), $"{block.Id}: weight 0 but its description doesn't say why");
    }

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
    /// Every catalog block taken from the game data must match it: same cells as the block's
    /// ground units, and a clip connector exactly where the game has a clip of that type (clip
    /// slots are North, East, South, West, decision 49). A block uses all its clips, except a
    /// "smart" road block (its variant uses some, decision 50) and a block the catalog splits
    /// into several entries (junctions, decision 87), whose entries together use them all.
    /// Connectors of other types (the platform surface) must be backed by road ends measured in
    /// replays (data/raw/stadium-survey.json). Guards against invented data.
    /// </summary>
    [Fact]
    public void StadiumCatalog_MatchesTheGameData()
    {
        var catalog = CatalogJson.LoadForEnvironment(CatalogDir, "Stadium");
        using var raw = JsonDocument.Parse(File.ReadAllBytes(RawBlocksPath));
        var rawBlocks = raw.RootElement.GetProperty("blocks").EnumerateArray()
            .Where(b => b.TryGetProperty("name", out _))
            .ToDictionary(b => b.GetProperty("name").GetString()!);
        using var survey = JsonDocument.Parse(File.ReadAllBytes(SurveyPath));
        var measured = survey.RootElement.GetProperty("blocks").EnumerateArray()
            .ToDictionary(b => b.GetProperty("name").GetString()!, b => b.GetProperty("ends").EnumerateArray().ToList());
        Direction[] slots = [Direction.North, Direction.East, Direction.South, Direction.West];
        var clipTypes = new HashSet<string>();
        var usedClips = new Dictionary<(string, int), HashSet<string>>();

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
            clipTypes.UnionWith(rawConnectors.Select(c => c.Item3));
            var expected = rawConnectors.Select(c => c.ToString()).ToHashSet();
            var clipConnectors = block.Connectors.Where(c => rawConnectors.Any(r => r.Item3 == c.Type) || c.Type.StartsWith("Stadium")).ToList();
            var actual = clipConnectors.Select(c => (c.Cell, c.Side, c.Type).ToString()).ToHashSet();
            Assert.Subset(expected, actual);
            if (rawBlock.GetProperty("class").GetString() != "CGameCtnBlockInfoRoad")
            {
                var key = (block.GameName, block.Variant);
                (usedClips.TryGetValue(key, out var used) ? used : usedClips[key] = []).UnionWith(actual);
                usedClips[key].Add("expected:" + string.Join("|", expected.Order()));
            }

            // Blocks the user vouches for (a regular platform block, slanted; decision 99) need no minimum of crossings.
            var needed = block.Sources.Any(s => s.Type == "user" && s.Note?.Contains("decision 99") == true) ? 0 : 12;
            foreach (var c in block.Connectors.Except(clipConnectors))
            {
                // Measured at the cell's side, or one level up with the surface below that cell's floor;
                // a bank end (decision 99) anywhere up the side, crossings summed over the levels.
                var ends = measured[block.GameName].Where(e => !e.TryGetProperty("clip", out _) && e.GetProperty("side").GetString() == c.Side.ToString()
                    && e.GetProperty("x").GetInt32() == c.Cell.X && e.GetProperty("z").GetInt32() == c.Cell.Z).ToList();
                static int Crossings(JsonElement e) => e.GetProperty("in").GetInt32() + e.GetProperty("out").GetInt32() - e.GetProperty("airborne").GetInt32();
                // A ramp's lip (task 9.5): cars leave through it, at the cell's side or one level up.
                var backed = catalog.IntoAir(c.Type)
                    ? ends.Any(e => e.GetProperty("y").GetInt32() - c.Cell.Y is 0 or 1 && e.GetProperty("out").GetInt32() >= 12)
                    : c.Type.StartsWith("platform-bank-")
                    ? ends.Sum(Crossings) >= needed
                    : needed == 0 || ends.Any(e => (e.GetProperty("y").GetInt32() == c.Cell.Y || (e.GetProperty("y").GetInt32() == c.Cell.Y + 1 && e.GetProperty("height").GetDouble() < 0))
                        && Crossings(e) >= needed);
                Assert.True(backed, $"{block.Id}: road end {c.Cell} {c.Side} ({c.Type}) is not measured in the survey");
            }
        }

        foreach (var (key, used) in usedClips)
        {
            var expected = used.Single(u => u.StartsWith("expected:"))["expected:".Length..].Split('|', StringSplitOptions.RemoveEmptyEntries);
            Assert.True(expected.All(used.Contains), $"{key}: the catalog uses only some of the game's clips");
        }
        Assert.DoesNotContain(catalog.ConnectorTypes, t => t.StartsWith("Stadium") && !clipTypes.Contains(t));
    }

    [Fact]
    public void Minimal_ReadsWithDefaults()
    {
        var catalog = CatalogJson.Read(Minimal);
        var block = catalog.Blocks.Single();

        Assert.Equal(0, block.Variant);
        Assert.Equal(BlockPlacement.Any, block.Placement);
        Assert.Equal(4, block.Directions.Count);
        Assert.Null(block.IntendedEntry);
        Assert.Empty(block.Unconfirmed);
        Assert.Equal(1, block.Weight);
        Assert.Empty(catalog.ConnectorPairs);
    }

    [Fact]
    public void Weight_CanBeSetOnABlock()
    {
        var json = Minimal.Replace("\"role\": \"normal\"", "\"role\": \"normal\", \"weight\": 3");

        Assert.Equal(3, CatalogJson.Read(json).Blocks.Single().Weight);
    }

    [Fact]
    public void Connector_MayBeOnTheCellBeneathTheBlock()
    {
        // A surface starting in the top of the cell below the block (the thin platform slopes, decision 129).
        var json = Minimal.Replace("\"x\": 0, \"y\": 0, \"z\": 0, \"side\": \"North\"", "\"x\": 0, \"y\": -1, \"z\": 0, \"side\": \"North\"");

        Assert.Equal(new GridCell(0, -1, 0), CatalogJson.Read(json).Blocks.Single().Connectors[1].Cell);
    }

    [Fact]
    public void SurveySourceType_IsAllowed()
    {
        var json = Minimal.Replace("\"type\": \"user\"", "\"type\": \"survey\"");

        Assert.Equal("survey", CatalogJson.Read(json).Blocks.Single().Sources.Single().Type);
    }

    [Fact]
    public void ConnectorPairs_LetPairedTypesFitEachOtherButNotThemselves()
    {
        var catalog = CatalogJson.Read("""
            {
              "formatVersion": 1,
              "environment": "Test",
              "grid": { "sizeX": 32, "sizeY": 32, "sizeZ": 32, "groundY": 1 },
              "connectorTypes": ["road", "left", "right"],
              "connectorPairs": [["left", "right"]],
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
            """);

        Assert.Equal([("left", "right")], catalog.ConnectorPairs);
        Assert.True(catalog.Fits("left", "right"));
        Assert.True(catalog.Fits("right", "left"));
        Assert.False(catalog.Fits("left", "left"));
        Assert.False(catalog.Fits("right", "right"));
        Assert.True(catalog.Fits("road", "road")); // unpaired type: fits only itself
        Assert.False(catalog.Fits("road", "left"));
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
    [InlineData("\"x\": 0, \"y\": 0, \"z\": 0, \"side\": \"North\"", "\"x\": 0, \"y\": -2, \"z\": 0, \"side\": \"North\"", "catalog.invalid-value", "/blocks/0/connectors/1")]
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
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\"], \"connectorPairs\": [[\"road\", \"dirt\"]]", "catalog.invalid-value", "/connectorPairs/0")]
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\"], \"connectorPairs\": [[\"road\", \"road\"]]", "catalog.invalid-value", "/connectorPairs/0")]
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\"], \"connectorPairs\": [[\"road\"]]", "catalog.invalid-value", "/connectorPairs/0")]
    [InlineData("\"connectorTypes\": [\"road\"]",
        "\"connectorTypes\": [\"road\", \"dirt\", \"ice\"], \"connectorPairs\": [[\"road\", \"dirt\"], [\"road\", \"ice\"]]",
        "catalog.duplicate-value", "/connectorPairs/1")]
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\"], \"openEndClip\": { \"block\": \"Cap\", \"connectorTypes\": [\"dirt\"] }",
        "catalog.invalid-value", "/openEndClip/connectorTypes/0")]
    [InlineData("\"connectorTypes\": [\"road\"]", "\"connectorTypes\": [\"road\"], \"openEndClip\": { \"connectorTypes\": [\"road\"] }",
        "catalog.missing-field", "/openEndClip/block")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"weight\": -1", "catalog.invalid-value", "/blocks/0/weight")]
    [InlineData("\"role\": \"normal\"", "\"role\": \"normal\", \"groundLooks\": 0", "catalog.invalid-value", "/blocks/0/groundLooks")]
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
        using var dir = new TempDir();
        var path = dir.File("Stadium.json");
        File.WriteAllText(path, Minimal); // says "Test"

        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Load(path));

        Assert.Equal("/environment", e.Path);
    }
}
