using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Building;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Terrain;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Issue #37 (decision 221): the dirt ground under the blocks that need it.</summary>
public class TerrainTests
{
    private static readonly CatalogTerrain Terrain = Stadium.Terrain!;
    private static readonly HashSet<string> GroundNames = [Terrain.Flat, Terrain.Border, Terrain.Hill];

    private static List<MapBlock> Ground(TrackSpec spec) =>
        [.. TrackBuilder.ToBlocks(spec, Stadium, TestData.Prefabs).Where(b => GroundNames.Contains(b.Name))];

    private static List<ValidationIssue> TerrainErrors(params SpecPiece[] pieces) =>
        [.. TrackValidator.Validate(Spec(pieces), Stadium, TestData.Prefabs).Errors.Where(e => e.CheckId.StartsWith("terrain."))];

    /// <summary>The tiles of the user's own maps (decision 221), as seen from a lone patch: a corner, a side, …</summary>
    [Fact]
    public void LonePiece_GetsAPatchWithABorderAllRound()
    {
        var ground = Ground(Spec(Piece("dirt-turbo", 10, 1, 10))).ToDictionary(b => (b.X - 10, b.Z - 10));

        Assert.Equal(9, ground.Count);
        Assert.All(ground.Values, b => Assert.True(b.Y == 0 && b.IsGround));
        Assert.Equal(Terrain.Flat, ground[(0, 0)].Name);
        Assert.All(ground.Where(b => b.Key != (0, 0)), b => Assert.Equal(Terrain.Border, b.Value.Name));
        (int, string) Tile(int x, int z) => (ground[(x, z)].Variant, ground[(x, z)].Direction);
        // North = +z, East = -x.
        Assert.Equal([(5, "North"), (5, "East"), (5, "South"), (5, "West")], [Tile(0, 1), Tile(-1, 0), Tile(0, -1), Tile(1, 0)]);
        Assert.Equal([(9, "North"), (9, "East"), (9, "South"), (9, "West")], [Tile(-1, 1), Tile(-1, -1), Tile(1, -1), Tile(1, 1)]);
    }

    [Fact]
    public void EveryShapeHasATile_AndTurnsWithIt()
    {
        foreach (var low in Enumerable.Range(1, 255).Select(TerrainShape.Reduce).Distinct())
            Assert.Equal(Terrain.Tiles[low].Variant, Terrain.Tiles[TerrainShape.Turn(low, 1)].Variant);
        Assert.Equal(46, Terrain.Tiles.Count);
    }

    [Fact]
    public void PlainDirtRoad_StaysOnTheGrass()
    {
        Assert.Empty(Ground(Spec(Piece("dirt-straight", 10, 1, 10), Piece("dirt-corner", 10, 1, 11), Piece("dirt-to-road", 20, 1, 10))));
    }

    /// <summary>Up a hill, along and down: one step up under it, falling off to the border and the grass around.</summary>
    [Fact]
    public void Hill_StandsUnderItsBlocks()
    {
        var spec = Spec(Piece("dirt-hill-slope2", 10, 1, 10), Piece("dirt-fence-straight", 10, 3, 12), Piece("dirt-hill-slope2", 10, 1, 13, Direction.South));
        Assert.Empty(TerrainErrors([.. spec.Pieces]));

        var ground = Ground(spec).ToDictionary(b => (b.X, b.Z));
        Assert.Equal([(Terrain.Border, 0), (Terrain.Hill, 2), (Terrain.Flat, 2), (Terrain.Flat, 2), (Terrain.Flat, 2), (Terrain.Hill, 2), (Terrain.Border, 0)],
            Enumerable.Range(9, 7).Select(z => (ground[(10, z)].Name, ground[(10, z)].Y)));
        Assert.Equal([(Terrain.Hill, 2), (Terrain.Border, 0)], new[] { 11, 12 }.Select(x => (ground[(x, 12)].Name, ground[(x, 12)].Y)));
        Assert.False(ground.ContainsKey((13, 12)));
        // The road up there stands on the ground too.
        Assert.All(TrackBuilder.ToBlocks(spec, Stadium), b => Assert.True(b.IsGround, b.Name));
    }

    [Fact]
    public void TerrainBorder_IsTheWayOutOfAPatch()
    {
        // Dirt at its South end, grass at its North end: the plain road beyond it stays on the grass.
        var spec = Spec(Piece("dirt-fence-straight", 10, 1, 10), Piece("dirt-terrain-border", 10, 1, 11), Piece("dirt-straight", 10, 1, 12));
        Assert.Empty(TerrainErrors([.. spec.Pieces]));
        var ground = Ground(spec);
        Assert.Equal(Terrain.Border, Assert.Single(ground, b => (b.X, b.Z) == (10, 11)).Name);
        Assert.DoesNotContain(ground, b => (b.X, b.Z) == (10, 12));

        // Without it the patch grows under the road that would stand on its border.
        ground = Ground(Spec(Piece("dirt-fence-straight", 10, 1, 10), Piece("dirt-straight", 10, 1, 11), Piece("dirt-straight", 10, 1, 12)));
        Assert.All(new[] { 10, 11, 12 }, z => Assert.Equal(Terrain.Flat, ground.Single(b => (b.X, b.Z) == (10, z)).Name));
    }

    [Fact]
    public void OpenDirtRoadEnd_OnDirt_GetsTheDirtCap()
    {
        var caps = TrackBuilder.ToBlocks(Spec(Piece("dirt-to-road", 10, 1, 10), Piece("dirt-turbo", 12, 1, 10)), Stadium).Where(b => b.IsClip).ToList();

        // The patch is a cell wide round the turbo: its own ends face the border and get none; the grass ends get the grass cap or none.
        Assert.DoesNotContain(caps, b => b.X == 12);

        // On a bigger patch the end faces flat dirt.
        caps = [.. TrackBuilder.ToBlocks(Spec(Piece("dirt-turbo", 10, 1, 10), Piece("dirt-turbo", 10, 1, 12)), Stadium).Where(b => b.IsClip)];
        var cap = Assert.Single(caps);
        Assert.Equal((Terrain.Clip, 10, 1, 11, true), (cap.Name, cap.X, cap.Y, cap.Z, cap.IsGround));
    }

    [Fact]
    public void Validator_NamesThePieceTheGroundFailsFor()
    {
        var edge = Assert.Single(TerrainErrors(Piece("dirt-turbo", 0, 1, 10)));
        Assert.Equal(("terrain.map-edge", 0), (edge.CheckId, edge.PieceIndex));

        var odd = Assert.Single(TerrainErrors(Piece("dirt-straight", 10, 1, 10), Piece("dirt-turbo", 20, 2, 10)));
        Assert.Equal(("terrain.height", 1), (odd.CheckId, odd.PieceIndex));

        // Flat ground two steps up means its neighbours are up there too, so the piece beside it can't be at ground level.
        var height = Assert.Single(TerrainErrors(Piece("dirt-turbo", 10, 1, 10), Piece("dirt-turbo", 11, 5, 10)));
        Assert.Equal(("terrain.height", 0), (height.CheckId, height.PieceIndex));
        Assert.Equal(4, (int)height.Delta!["groundY"]!);

        // Beyond the way out there is grass, not another patch.
        var shape = Assert.Single(TerrainErrors(Piece("dirt-terrain-border", 10, 1, 10), Piece("dirt-turbo", 10, 1, 11)));
        Assert.Equal(("terrain.shape", 0), (shape.CheckId, shape.PieceIndex));

        var overlap = Assert.Single(TerrainErrors(Piece("dirt-turbo", 10, 5, 10), Piece("road-straight", 11, 2, 10)));
        Assert.Equal(("terrain.overlap", 1), (overlap.CheckId, overlap.PieceIndex));
    }

    [Fact]
    public void Hills_AreInTheWayOfFlights()
    {
        var catalog = Stadium;
        var spec = Spec(Piece("dirt-turbo", 10, 3, 10));
        var blocks = spec.Pieces.Select(p => catalog.Find(p.Block!)).ToList();
        var ground = TerrainLayer.Solve(spec, catalog, blocks, [null], [Placement.Place(blocks[0]!, spec.Pieces[0])])!;

        var solid = ground.Solid().ToList();
        Assert.Contains((new GridCell(10, 1, 10), 0), solid);
        Assert.Contains((new GridCell(11, 2, 11), 0), solid);
        Assert.DoesNotContain(solid, c => c.Cell.Y < 1 || c.Cell.Y > 2 || c.Cell.X > 11);
    }

    public static TheoryData<string, string, string> CatalogErrors => new()
    {
        { "step", "catalog.invalid-value", "/terrain/step" },
        { "missing tile", "catalog.invalid-value", "/terrain/tiles" },
        { "tile twice", "catalog.duplicate-value", "/terrain/tiles/14/low" },
        { "clip type", "catalog.invalid-value", "/terrain/clipConnectorTypes/0" },
        { "no terrain", "catalog.missing-field", "/terrain" },
        { "flat with low", "catalog.invalid-value", "/blocks/B/terrain/cells/0" },
        { "other column", "catalog.invalid-value", "/blocks/B/terrain/cells/0" },
        { "beside low", "catalog.invalid-value", "/blocks/B/terrain/cells/0/low" },
        { "bare hill", "catalog.invalid-value", "/blocks/B/terrain/bareGround" },
    };

    [Theory]
    [MemberData(nameof(CatalogErrors))]
    public void CatalogFormatErrors(string change, string checkId, string path)
    {
        var json = JsonNode.Parse(File.ReadAllText(TestData.PathTo("data", "catalog", "Stadium.json")))!.AsObject();
        var terrain = json["terrain"]!;
        var at = 0;
        JsonNode Block(string id)
        {
            at = json["blocks"]!.AsArray().ToList().FindIndex(b => (string)b!["id"]! == id);
            return json["blocks"]![at]!["terrain"]!;
        }
        switch (change)
        {
            case "step": terrain["step"] = 0; break;
            case "missing tile": terrain["tiles"]!.AsArray().RemoveAt(3); break;
            case "tile twice": terrain["tiles"]!.AsArray().Add(terrain["tiles"]![5]!.DeepClone()); break;
            case "clip type": terrain["clipConnectorTypes"]![0] = "nothing"; break;
            case "no terrain": json.Remove("terrain"); break;
            case "flat with low": Block("dirt-turbo")["cells"]![0]!["low"] = new JsonArray("North"); break;
            case "other column": Block("dirt-turbo")["cells"]![0]!["x"] = 4; break;
            case "beside low": Block("dirt-hill-slope")["cells"]![0]!["low"] = new JsonArray("South", "SouthEast"); break;
            case "bare hill": Block("dirt-hill-slope")["bareGround"] = true; break;
        }

        var e = Assert.Throws<CatalogFormatException>(() => CatalogJson.Read(json.ToJsonString()));

        Assert.Equal((checkId, path.Replace("B", at.ToString())), (e.CheckId, e.Path));
    }

    [Theory]
    [InlineData("dirt-wave1", 1)]
    [InlineData("dirt-wave2", 2)]
    [InlineData("dirt-hill-wave", 1)]
    public void WavyRoad_RisesInHumps(string id, int humps)
    {
        var physics = Table.Blocks[id];
        Assert.Equal(humps, (int)(physics.Humps?.Value ?? 1));
        var hill = id == "dirt-hill-wave" ? 2 : 1;
        var spec = Spec(Piece("dirt-straight", 10, 1, 10), Piece(id, 10, 1, 11), Piece("dirt-straight", 10, 1, 11 + hill));
        var blocks = spec.Pieces.Select(p => Stadium.Find(p.Block!)!).ToList();
        var path = TrackPath.Follow([.. blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i]))], Stadium.IntoAir);
        var line = DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], Table);

        var wave = line.Points.Where(p => p.Piece == 1).ToList();
        var road = wave[0].Height;
        Assert.Equal(road + physics.Hump!.Value, wave.Max(p => p.Height), 0.05);
        Assert.Equal(road, wave.Min(p => p.Height), 6);
        Assert.Equal(humps, wave.Zip(wave.Skip(1), wave.Skip(2)).Count(p => p.First.Height < p.Second.Height && p.Second.Height >= p.Third.Height));
    }

    // ---------------------------------------------------------------- generated tracks

    private static TrackType Dirt => TestData.Types.Find("dirt")!;

    [Fact]
    public void GeneratedDirt_StandsOnWhatItNeeds()
    {
        foreach (var (seed, spec) in GeneratedTracks.First(6, Dirt))
        {
            var built = TrackBuilder.ToBlocks(spec, Stadium, TestData.Prefabs);
            var ground = built.Where(b => GroundNames.Contains(b.Name)).ToDictionary(b => (b.X, b.Y, b.Z), b => b.Name);
            foreach (var piece in spec.Pieces.Where(p => p.Block is not null))
            {
                var block = Stadium.Find(piece.Block!)!;
                var toWorld = Placement.Transform(block.Cells, piece.X, piece.Y, piece.Z, piece.Direction);
                foreach (var need in block.Terrain?.Cells ?? [])
                {
                    var c = toWorld(need.Cell);
                    var name = need.Surface switch { TerrainSurface.Flat => Terrain.Flat, TerrainSurface.Border => Terrain.Border, _ => Terrain.Hill };
                    var found = ground.GetValueOrDefault((c.X, c.Y, c.Z));
                    Assert.True(found == name || found is null && block.Terrain!.BareGround && piece.Y == Stadium.Grid.GroundY,
                        $"seed {seed}: {piece.Block} at ({c.X}, {c.Y}, {c.Z}) is on {found ?? "nothing"}, not {name}");
                }
            }
        }
    }

    [Fact]
    public void GeneratedDirt_HasHillsWavesAndWaysOut_AndPlainRoadOnGrass()
    {
        static bool Has(TrackSpec s, string id) => s.Pieces.Any(p => p.Block == id);
        GeneratedTracks.Find(s => Has(s, "dirt-hill-slope2") && s.Pieces.Any(p => p.Y >= 3 && p.Block!.StartsWith("dirt-")), Dirt);
        GeneratedTracks.Find(s => Has(s, "dirt-wave1") || Has(s, "dirt-wave2"), Dirt);
        GeneratedTracks.Find(s => Has(s, "dirt-hill-wave"), Dirt.With(("dirt-hill-wave", 800)));
        var out_ = GeneratedTracks.Find(s => Has(s, "dirt-terrain-border"), Dirt);
        var flat = Ground(out_).Select(b => (b.X, b.Z)).ToHashSet();
        Assert.Contains(out_.Pieces, p => p.Block is "dirt-straight" or "dirt-corner" && !flat.Contains((p.X, p.Z)));
    }

    /// <summary>Road is laid across dirt patches, but only for short stretches, as in Nadeo's tracks (decision 236).</summary>
    [Theory]
    [InlineData("race/dirt")]
    [InlineData("speed/dirt")]
    public void GeneratedRoad_LeavesTheDirtSoon(string type)
    {
        foreach (var (seed, spec) in GeneratedTracks.First(5, TestData.Types.Find(type)))
        {
            var flat = Ground(spec).Where(b => b.Name == Terrain.Flat).Select(b => (b.X, b.Y + 1, b.Z)).ToHashSet();
            var metres = 0.0;
            foreach (var run in ValidateWithPhysics(spec, prefabs: TestData.Prefabs).Profile!.Pieces)
            {
                var piece = spec.Pieces[run.PieceIndex];
                var block = piece.Block is { } id ? Stadium.Find(id)! : null;
                var onDirt = block is { Terrain: null }
                    && Placement.Place(block, piece).Cells.Any(c => flat.Contains((c.X, c.Y, c.Z)));
                metres = onDirt ? metres + run.Metres : 0;
                Assert.True(metres <= RandomGenerator.MaxRoadOnTerrainMetres, $"seed {seed}: {metres:0} m of road on dirt up to piece {run.PieceIndex}");
            }
        }
    }
}
