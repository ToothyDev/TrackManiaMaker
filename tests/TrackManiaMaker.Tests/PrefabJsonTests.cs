using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class PrefabJsonTests
{
    private static string DataDir(string name) => TestData.PathTo("data", name);

    /// <summary>
    /// A test-only arrangement of real catalog blocks (not a real prefab, decision 63):
    /// 1 or 2 straights driving North, then a GT curve 2 turning towards −X.
    /// </summary>
    internal const string Bend = """
        {
          "formatVersion": 1,
          "environment": "Stadium",
          "prefabs": [
            {
              "id": "bend",
              "params": [{ "name": "length", "options": [1, 2], "default": 1 }],
              "variants": [
                {
                  "when": { "length": 1 },
                  "blocks": [
                    { "block": "road-straight", "x": 1, "y": 0, "z": 0, "direction": "North" },
                    { "block": "road-curve-gt2", "x": 0, "y": 0, "z": 1, "direction": "East" }
                  ],
                  "connectors": [
                    { "block": 0, "x": 1, "y": 0, "z": 0, "side": "South", "type": "StadiumRoadMainClip", "flow": "both" },
                    { "block": 1, "x": 0, "y": 0, "z": 2, "side": "East", "type": "StadiumRoadMainClip", "flow": "both" }
                  ]
                },
                {
                  "when": { "length": 2 },
                  "blocks": [
                    { "block": "road-straight", "x": 1, "y": 0, "z": 0, "direction": "North" },
                    { "block": "road-straight", "x": 1, "y": 0, "z": 1, "direction": "North" },
                    { "block": "road-curve-gt2", "x": 0, "y": 0, "z": 2, "direction": "East" }
                  ],
                  "connectors": [
                    { "block": 0, "x": 1, "y": 0, "z": 0, "side": "South", "type": "StadiumRoadMainClip", "flow": "in" },
                    { "block": 2, "x": 0, "y": 0, "z": 3, "side": "East", "type": "StadiumRoadMainClip", "flow": "out" }
                  ]
                }
              ],
              "sources": [{ "type": "user", "ref": "test" }]
            }
          ]
        }
        """;

    internal static PrefabLibrary BendLibrary => PrefabJson.Read(Bend, Stadium);

    [Fact]
    public void StadiumPrefabs_Load()
    {
        var library = PrefabJson.LoadForEnvironment(DataDir("prefabs"), Stadium);

        Assert.Equal("Stadium", library.Environment);
    }

    [Fact]
    public void Bend_HasTheShapeOfOneBigBlock()
    {
        var bend = BendLibrary.Find("bend")!;
        var shape = bend.Variants[0].Shape;

        Assert.Equal("bend", shape.Id);
        Assert.Equal(5, shape.Cells.Count);
        Assert.Equal(new GridCell(1, 0, 0), shape.Connectors[0].Cell);
        Assert.Equal(Direction.South, shape.Connectors[0].Side);
        Assert.Equal(new GridCell(0, 0, 2), shape.Connectors[1].Cell);
        Assert.Equal(Direction.East, shape.Connectors[1].Side);
        Assert.Equal([0, 1], bend.Variants[0].ConnectorBlocks);
        Assert.Equal(4, shape.Directions.Count);
        Assert.Equal("test", shape.Sources[0].Ref);
    }

    [Fact]
    public void Resolve_UsesDefaultsAndPicksTheVariant()
    {
        var bend = BendLibrary.Find("bend")!;

        Assert.Same(bend.Variants[0], bend.Resolve(null).Variant);
        Assert.Same(bend.Variants[1], bend.Resolve(new Dictionary<string, ParamValue> { ["length"] = 2 }).Variant);
    }

    [Theory]
    [InlineData("radius", "has no parameter 'radius'")]
    [InlineData("length", "is not an option")]
    public void Resolve_BadParams_SayWhy(string name, string message)
    {
        var bend = BendLibrary.Find("bend")!;
        ParamValue value = name == "length" ? 3 : 1;

        var (variant, error, param) = bend.Resolve(new Dictionary<string, ParamValue> { [name] = value });

        Assert.Null(variant);
        Assert.Contains(message, error);
        Assert.Equal(name, param);
    }

    [Theory]
    // a prefab is several blocks; start/finish/checkpoints stay single pieces
    [InlineData("{ \"block\": \"road-straight\", \"x\": 1, \"y\": 0, \"z\": 0, \"direction\": \"North\" },", "", "prefab.invalid-value", "/prefabs/0/variants/0/blocks")]
    [InlineData("\"road-straight\"", "\"road-checkpoint\"", "prefab.invalid-value", "/prefabs/0/variants/0/blocks/0/block")]
    [InlineData("\"road-straight\"", "\"road-nope\"", "prefab.unknown-block", "/prefabs/0/variants/0/blocks/0/block")]
    public void BadBlock_IsAnError(string find, string replace, string checkId, string path)
    {
        var e = Assert.Throws<PrefabFormatException>(() => PrefabJson.Read(ReplaceFirst(Bend, find, replace), Stadium));

        Assert.Equal(checkId, e.CheckId);
        Assert.Equal(path, e.Path);
    }

    [Theory]
    [InlineData("\"z\": 1, \"direction\": \"East\" }\n", "\"z\": 0, \"direction\": \"East\" }\n", "prefab.overlap")]
    [InlineData("{ \"block\": \"road-straight\", \"x\": 1,", "{ \"block\": \"road-straight\", \"x\": 3,", "prefab.invalid-value")]
    [InlineData("\"x\": 0, \"y\": 0, \"z\": 1, \"direction\": \"East\"", "\"x\": 1, \"y\": 0, \"z\": 1, \"direction\": \"East\"", "prefab.not-normalised")]
    [InlineData("\"side\": \"South\", \"type\": \"StadiumRoadMainClip\", \"flow\": \"both\"", "\"side\": \"South\", \"type\": \"StadiumRoadMainClip\", \"flow\": \"both\", \"incline\": \"up\"", "prefab.invalid-value")]
    [InlineData("{ \"block\": 1, \"x\": 0, \"y\": 0, \"z\": 2,", "{ \"block\": 0, \"x\": 0, \"y\": 0, \"z\": 2,", "prefab.invalid-value")]
    [InlineData("\"options\": [1, 2], \"default\"", "\"options\": [1, 2], \"weights\": [1], \"default\"", "prefab.invalid-value")]
    [InlineData("\"options\": [1, 2], \"default\"", "\"options\": [1, 2], \"weights\": [1, 0], \"default\"", "prefab.invalid-value")]
    [InlineData("\"options\": [1, 2]", "\"options\": [1, 2, 3]", "prefab.missing-variant")]
    [InlineData("\"options\": [1, 2]", "\"options\": [1, \"2\"]", "prefab.invalid-value")]
    [InlineData("\"default\": 1", "\"default\": 5", "prefab.invalid-value")]
    [InlineData("\"when\": { \"length\": 2 }", "\"when\": { \"length\": 1 }", "prefab.duplicate-value")]
    [InlineData("\"when\": { \"length\": 2 }", "\"when\": { \"size\": 2 }", "prefab.unknown-field")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"road-straight\"", "prefab.duplicate-value")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"colour\": \"red\"", "prefab.unknown-field")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"approach\": { \"straightCells\": 0 }", "prefab.invalid-value")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"approach\": { \"straightCells\": 2, \"curveParam\": \"length\" }", "prefab.invalid-value")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"approach\": { \"straightCells\": 2, \"speed\": 1 }", "prefab.unknown-field")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"approach\": { \"straightCells\": 2, \"tightCornersOnly\": 1 }", "prefab.wrong-type")]
    [InlineData("\"id\": \"bend\"", "\"id\": \"bend\", \"departure\": { \"straightCells\": -1 }", "prefab.invalid-value")]
    [InlineData("\"sources\": [{ \"type\": \"user\", \"ref\": \"test\" }]", "\"sources\": []", "prefab.invalid-value")]
    [InlineData("\"environment\": \"Stadium\"", "\"environment\": \"Desert\"", "prefab.invalid-value")]
    public void BrokenFile_IsAnError(string find, string replace, string checkId)
    {
        Assert.Contains(find, Bend);
        var json = ReplaceFirst(Bend, find, replace);

        var e = Assert.Throws<PrefabFormatException>(() => PrefabJson.Read(json, Stadium));

        Assert.Equal(checkId, e.CheckId);
    }

    [Fact]
    public void WrongNumberOfRoadEnds_IsAnError()
    {
        const string exit = "{ \"block\": 1, \"x\": 0, \"y\": 0, \"z\": 2, \"side\": \"East\", \"type\": \"StadiumRoadMainClip\", \"flow\": \"both\" }";
        var json = ReplaceFirst(Bend, exit, exit + ", " + exit);

        var e = Assert.Throws<PrefabFormatException>(() => PrefabJson.Read(json, Stadium));

        Assert.Equal("/prefabs/0/variants/0/connectors", e.Path);
    }

    [Fact]
    public void NoParams_MeansOneVariantWithoutWhen()
    {
        var json = ReplaceFirst(Bend, "\"params\": [{ \"name\": \"length\", \"options\": [1, 2], \"default\": 1 }],", "");

        var e = Assert.Throws<PrefabFormatException>(() => PrefabJson.Read(json, Stadium));

        Assert.Equal("/prefabs/0/variants/0/when", e.Path);
    }

    private static string ReplaceFirst(string text, string find, string replace)
    {
        var i = text.IndexOf(find, StringComparison.Ordinal);
        return text[..i] + replace + text[(i + find.Length)..];
    }
}

public class PrefabExpansionTests
{
    private static SpecPiece Piece(int x, int y, int z, Direction direction) =>
        new() { Prefab = "bend", X = x, Y = y, Z = z, Direction = direction };

    [Fact]
    public void FacingNorth_BlocksKeepTheirPlaces()
    {
        var variant = PrefabJsonTests.BendLibrary.Find("bend")!.Variants[0];

        var blocks = PrefabExpansion.Expand(3, Piece(10, 1, 5, Direction.North), variant);

        Assert.Equal(new ExpandedBlock(3, 0, variant.Blocks[0].Block, 11, 1, 5, Direction.North), blocks[0]);
        Assert.Equal(new ExpandedBlock(3, 1, variant.Blocks[1].Block, 10, 1, 6, Direction.East), blocks[1]);
    }

    [Fact]
    public void FacingEast_TheWholePrefabTurns()
    {
        var variant = PrefabJsonTests.BendLibrary.Find("bend")!.Variants[0];

        var blocks = PrefabExpansion.Expand(0, Piece(10, 1, 5, Direction.East), variant);

        Assert.Equal((12, 1, 6, Direction.East), (blocks[0].X, blocks[0].Y, blocks[0].Z, blocks[0].Direction));
        Assert.Equal((10, 1, 5, Direction.South), (blocks[1].X, blocks[1].Y, blocks[1].Z, blocks[1].Direction));
    }

    [Theory]
    [InlineData(Direction.North)]
    [InlineData(Direction.East)]
    [InlineData(Direction.South)]
    [InlineData(Direction.West)]
    public void ExpandedBlocks_CoverExactlyThePrefabsCells(Direction direction)
    {
        foreach (var variant in PrefabJsonTests.BendLibrary.Find("bend")!.Variants)
        {
            var piece = Piece(7, 2, 9, direction);
            var prefabCells = Placement.Place(variant.Shape, piece).Cells.ToHashSet();

            var blockCells = PrefabExpansion.Expand(0, piece, variant)
                .SelectMany(b => Placement.Place(b.Block, b.X, b.Y, b.Z, b.Direction).Cells)
                .ToList();

            Assert.Equal(prefabCells.Count, blockCells.Count);
            Assert.True(prefabCells.SetEquals(blockCells));
        }
    }

    [Fact]
    public void Reversed_ListsTheBlocksLastToFirst()
    {
        var variant = PrefabJsonTests.BendLibrary.Find("bend")!.Variants[1];

        var blocks = PrefabExpansion.Expand(0, Piece(0, 1, 0, Direction.North), variant, reversed: true);

        Assert.Equal([2, 1, 0], blocks.Select(b => b.BlockIndex!.Value));
    }
}
