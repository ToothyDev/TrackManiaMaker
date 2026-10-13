using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrackManiaMaker.Cli;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Tests;

/// <summary>Shared helpers for validator tests: the Stadium catalog and specs written as piece lists.</summary>
public static class ValidatorTestData
{
    public static BlockCatalog Stadium { get; } =
        CatalogJson.LoadForEnvironment(TestData.PathTo("data", "catalog"), "Stadium");

    public static TrackSpec ReadSpec(string name) =>
        SpecJson.Read(File.ReadAllBytes(TestData.PathTo("testdata", "specs", name)));

    public static TrackSpec Spec(params IEnumerable<SpecPiece> pieces) => new() { Environment = "Stadium", Pieces = [.. pieces] };

    public static SpecPiece Piece(string block, int x, int y, int z, Direction direction = Direction.North) =>
        new() { Block = block, X = x, Y = y, Z = z, Direction = direction };

    /// <summary>start, n straights, finish along +Z from (16, 1, 10).</summary>
    public static TrackSpec Straight(int straights = 2)
    {
        var pieces = new List<SpecPiece> { Piece("road-start", 16, 1, 10) };
        for (var i = 1; i <= straights; i++)
            pieces.Add(Piece("road-straight", 16, 1, 10 + i));
        pieces.Add(Piece("road-finish", 16, 1, 11 + straights));
        return Spec(pieces);
    }

    public static ValidationResult Validate(TrackSpec spec) => TrackValidator.Validate(spec, Stadium);

    /// <summary>The errors with <paramref name="checkId"/>.</summary>
    public static List<ValidationIssue> ErrorsOf(this ValidationResult result, string checkId) => [.. result.Errors.Where(e => e.CheckId == checkId)];

    /// <summary>Fails with the validator's JSON unless the track is valid (and, with <paramref name="noWarnings"/>, has no warnings).</summary>
    public static void AssertValid(ValidationResult result, bool noWarnings = false, string? context = null) =>
        Assert.True(result.Valid && (!noWarnings || result.Warnings.Count == 0), context + ValidationJson.WriteString(result));

    public static TrackSpec With(this TrackSpec spec, int index, SpecPiece piece)
    {
        var pieces = spec.Pieces.ToList();
        pieces[index] = piece;
        return spec with { Pieces = pieces };
    }
}

public class ValidatorTests
{
    [Theory]
    [InlineData("reference-stadium.spec.json")]
    [InlineData("curves-test.spec.json")]
    [InlineData("slopes-test.spec.json")]
    [InlineData("gt-curves-test.spec.json")]
    public void TestedSpecs_AreValid(string name)
    {
        var result = ValidatorTestData.Validate(ValidatorTestData.ReadSpec(name));

        ValidatorTestData.AssertValid(result);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void UnknownBlock_IsAnError()
    {
        var spec = ValidatorTestData.Straight().With(1, ValidatorTestData.Piece("road-loop", 16, 1, 11));

        var error = Assert.Single(ValidatorTestData.Validate(spec).Errors, e => e.CheckId == "spec.unknown-block");

        Assert.Equal(1, error.PieceIndex);
        Assert.Equal("/pieces/1/block", error.Path);
    }

    [Fact]
    public void UnknownPrefab_IsAnError()
    {
        var spec = ValidatorTestData.Straight().With(1, new SpecPiece { Prefab = "curve", X = 16, Y = 1, Z = 11, Direction = Direction.North });

        Assert.Contains(ValidatorTestData.Validate(spec).Errors, e => e.CheckId == "spec.unknown-prefab" && e.PieceIndex == 1 && e.Path == "/pieces/1/prefab");
    }

    [Fact]
    public void WrongEnvironment_IsAnError()
    {
        var result = ValidatorTestData.Validate(ValidatorTestData.Straight() with { Environment = "Desert" });

        Assert.Equal("spec.environment", Assert.Single(result.Errors).CheckId);
    }

    [Fact]
    public void Json_HasTheDocumentedShape()
    {
        var result = new ValidationResult(
            [new ValidationIssue("geometry.connector", "Piece 4 does not start where piece 3 ends.", 4, "/pieces/4",
                new JsonObject { ["x"] = 16 }, new JsonObject { ["x"] = 17 }, new JsonObject { ["x"] = 1 })],
            [new ValidationIssue("track.orientation", "Backwards.", 2, "/pieces/2")]);

        var json = ValidationJson.WriteString(result);

        Assert.Equal(json, ValidationJson.WriteString(result));
        Assert.EndsWith("}\n", json);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("valid").GetBoolean());
        var error = root.GetProperty("errors")[0];
        Assert.Equal(["pieceIndex", "path", "checkId", "message", "expected", "actual", "delta"], error.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, error.GetProperty("delta").GetProperty("x").GetInt32());
        Assert.Equal("track.orientation", root.GetProperty("warnings")[0].GetProperty("checkId").GetString());
    }

    private static (int ExitCode, string Output) RunValidate(string specPath)
    {
        var output = new StringWriter();
        var exitCode = CliApp.BuildRootCommand().Parse(["validate", specPath])
            .Invoke(new InvocationConfiguration { Output = output, Error = new StringWriter() });
        return (exitCode, output.ToString());
    }

    [Fact]
    public void ValidateCommand_ValidSpec_PrintsValidJson()
    {
        var (exitCode, output) = RunValidate(TestData.PathTo("testdata", "specs", "curves-test.spec.json"));

        Assert.Equal(0, exitCode);
        Assert.True(JsonDocument.Parse(output).RootElement.GetProperty("valid").GetBoolean());
    }

    [Theory]
    [InlineData("""{ "formatVersion": 1, "environment": "Stadium", "pieces": [], "colour": 1 }""", "spec.unknown-field")]
    [InlineData("""{ "formatVersion": 1, "environment": "Desert", "pieces": [] }""", "spec.unknown-environment")]
    public void ValidateCommand_BadSpec_PrintsErrorsAsJson(string spec, string checkId)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tmm-{Guid.NewGuid():N}.spec.json");
        try
        {
            File.WriteAllText(path, spec);

            var (exitCode, output) = RunValidate(path);

            Assert.Equal(CliApp.InvalidTrackExitCode, exitCode);
            var errors = JsonDocument.Parse(output).RootElement.GetProperty("errors");
            Assert.Equal(checkId, errors[0].GetProperty("checkId").GetString());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
