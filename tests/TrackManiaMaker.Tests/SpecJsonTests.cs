using System.Text;
using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Tests;

public class SpecJsonTests
{
    private static readonly string ReferenceSpecPath =
        Path.Combine(AppContext.BaseDirectory, "testdata", "specs", "reference-stadium.spec.json");

    private static readonly string ReferenceMapPath =
        Path.Combine(AppContext.BaseDirectory, "testdata", "reference-stadium.Challenge.Gbx");

    private static TrackSpec FullSpec() => new()
    {
        Name = "Tëst $o<b>",
        Environment = "Stadium",
        TrackType = "tech",
        Generator = new SpecGenerator
        {
            Name = "random",
            Version = "0.3.0",
            Seed = 12345,
            Options = new Dictionary<string, ParamValue> { ["length"] = 6, ["mode"] = "fast" },
        },
        Pieces =
        [
            new SpecPiece { Prefab = "start", X = 10, Y = 1, Z = 4, Direction = Direction.North },
            new SpecPiece
            {
                Prefab = "curve", X = 9, Y = 3, Z = -2, Direction = Direction.West,
                // Deliberately not alphabetical: the writer must sort.
                Params = new Dictionary<string, ParamValue> { ["radius"] = 2, ["kind"] = "gt" },
            },
            new SpecPiece { Block = "road-finish", X = 2, Y = 1, Z = 9, Direction = Direction.South },
        ],
    };

    [Fact]
    public void ReferenceSpec_RoundTripsByteIdentical()
    {
        var bytes = File.ReadAllBytes(ReferenceSpecPath);
        Assert.Equal(bytes, SpecJson.Write(SpecJson.Read(bytes)));
    }

    [Fact]
    public void ReferenceSpec_MatchesTheBlocksOfTheReferenceMap()
    {
        var spec = SpecJson.Read(File.ReadAllBytes(ReferenceSpecPath));
        var map = MapReader.Read(ReferenceMapPath);

        Assert.Equal(map.Environment, spec.Environment);
        Assert.Equal(map.Name, spec.Name);
        // The map file stores blocks in placement order, the spec in driving order.
        Assert.Equal(
            map.Blocks.Select(b => (b.X, b.Y, b.Z, b.Direction)).Order(),
            spec.Pieces.Select(p => (p.X, p.Y, p.Z, p.Direction.ToString())).Order());
    }

    [Fact]
    public void FullSpec_RoundTripsAndIsStable()
    {
        var first = SpecJson.Write(FullSpec());
        var read = SpecJson.Read(first);

        Assert.Equal(first, SpecJson.Write(read));
        Assert.Equal(first, SpecJson.Write(FullSpec()));
        Assert.Equal("Tëst $o<b>", read.Name);
        Assert.Equal(12345, read.Generator!.Seed);
        Assert.Equal("fast", read.Generator.Options!["mode"].Text);
        Assert.Equal(2, read.Pieces[1].Params!["radius"].Number);
        Assert.Equal(Direction.West, read.Pieces[1].Direction);
        Assert.Equal(-2, read.Pieces[1].Z);
        Assert.Equal("road-finish", read.Pieces[2].Block);
        Assert.Null(read.Pieces[2].Prefab);
    }

    [Fact]
    public void Write_UsesTheDocumentedLayout()
    {
        var text = SpecJson.WriteString(FullSpec());

        Assert.DoesNotContain('\r', text);
        Assert.EndsWith("}\n", text);
        Assert.False(SpecJson.Write(FullSpec()).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Contains("\n  \"formatVersion\": 1,\n", text);
        Assert.Contains("\"name\": \"Tëst $o<b>\"", text); // readable, not \u-escaped
        Assert.True(text.IndexOf("\"kind\"", StringComparison.Ordinal) < text.IndexOf("\"radius\"", StringComparison.Ordinal));
        Assert.True(text.IndexOf("\"formatVersion\"", StringComparison.Ordinal) < text.IndexOf("\"environment\"", StringComparison.Ordinal));
        Assert.DoesNotContain("null", text);
    }

    [Fact]
    public void Write_LeavesOutUnsetOptionalFields()
    {
        var spec = new TrackSpec
        {
            Environment = "Stadium",
            Pieces = [new SpecPiece { Block = "a", X = 0, Y = 1, Z = 0, Direction = Direction.North }],
        };
        var text = SpecJson.WriteString(spec);

        Assert.DoesNotContain("\"name\"", text);
        Assert.DoesNotContain("trackType", text);
        Assert.DoesNotContain("generator", text);
        Assert.DoesNotContain("prefab", text);
        Assert.DoesNotContain("params", text);
    }

    [Fact]
    public void Read_IgnoresFieldOrderWhitespaceAndBom()
    {
        const string json = """
            {"pieces":[{"direction":"East","z":3,"y":1,"x":2,"params":{"b":1,"a":"x"},"block":"r"}],
               "environment":"Stadium","formatVersion":1}
            """;
        var bytes = Encoding.UTF8.Preamble.ToArray().Concat(Encoding.UTF8.GetBytes(json)).ToArray();
        var spec = SpecJson.Read(bytes);

        Assert.Equal("r", spec.Pieces[0].Block);
        Assert.Equal((2, 1, 3, Direction.East), (spec.Pieces[0].X, spec.Pieces[0].Y, spec.Pieces[0].Z, spec.Pieces[0].Direction));
        Assert.Equal(["a", "b"], spec.Pieces[0].Params!.Keys);
    }

    private const string Piece = """{"block":"r","x":0,"y":1,"z":0,"direction":"North"}""";

    private static string Spec(string pieces = Piece, string extra = "") =>
        $$"""{"formatVersion":1,"environment":"Stadium",{{extra}}"pieces":[{{Piece}},{{pieces}}]}""";

    [Theory]
    [InlineData("{", "spec.invalid-json", "")]
    [InlineData("[]", "spec.wrong-type", "")]
    [InlineData("""{"environment":"Stadium","pieces":[]}""", "spec.missing-field", "/formatVersion")]
    [InlineData("""{"formatVersion":2,"environment":"Stadium","pieces":[]}""", "spec.unsupported-version", "/formatVersion")]
    [InlineData("""{"formatVersion":1,"pieces":[]}""", "spec.missing-field", "/environment")]
    [InlineData("""{"formatVersion":1,"environment":"","pieces":[]}""", "spec.invalid-value", "/environment")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","pieces":{}}""", "spec.wrong-type", "/pieces")]
    [InlineData("""{"formatVersion":1,"formatVersion":1,"environment":"Stadium","pieces":[]}""", "spec.duplicate-field", "/formatVersion")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","peices":[]}""", "spec.unknown-field", "/peices")]
    [InlineData("""{"formatVersion":1,"environment":"Stadium","name":null,"pieces":[]}""", "spec.wrong-type", "/name")]
    [InlineData("""{"formatVersion":1.0,"environment":"Stadium","pieces":[]}""", "spec.wrong-type", "/formatVersion")]
    public void Read_RejectsBadTopLevel(string json, string checkId, string path)
    {
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(json));
        Assert.Equal(checkId, e.CheckId);
        Assert.Equal(path, e.Path);
        Assert.Null(e.PieceIndex);
    }

    [Theory]
    [InlineData("""{"x":0,"y":1,"z":0,"direction":"North"}""", "spec.missing-field", "/pieces/1")]
    [InlineData("""{"block":"r","prefab":"p","x":0,"y":1,"z":0,"direction":"North"}""", "spec.invalid-value", "/pieces/1")]
    [InlineData("""{"block":"r","parms":{},"x":0,"y":1,"z":0,"direction":"North"}""", "spec.unknown-field", "/pieces/1/parms")]
    [InlineData("""{"block":"r","y":1,"z":0,"direction":"North"}""", "spec.missing-field", "/pieces/1/x")]
    [InlineData("""{"block":"r","x":"0","y":1,"z":0,"direction":"North"}""", "spec.wrong-type", "/pieces/1/x")]
    [InlineData("""{"block":"r","x":0.5,"y":1,"z":0,"direction":"North"}""", "spec.wrong-type", "/pieces/1/x")]
    [InlineData("""{"block":"r","x":1e2,"y":1,"z":0,"direction":"North"}""", "spec.wrong-type", "/pieces/1/x")]
    [InlineData("""{"block":"r","x":3000000000,"y":1,"z":0,"direction":"North"}""", "spec.wrong-type", "/pieces/1/x")]
    [InlineData("""{"block":"r","x":0,"y":1,"z":0,"direction":"north"}""", "spec.invalid-value", "/pieces/1/direction")]
    [InlineData("""{"block":"r","x":0,"y":1,"z":0,"direction":"North","params":{"a":true}}""", "spec.wrong-type", "/pieces/1/params/a")]
    [InlineData("""{"block":"r","x":0,"y":1,"z":0,"direction":"North","params":{"a":1,"a":2}}""", "spec.duplicate-field", "/pieces/1/params/a")]
    [InlineData("""{"block":"r","x":0,"y":1,"z":0,"direction":"North","params":[]}""", "spec.wrong-type", "/pieces/1/params")]
    [InlineData("""{"block":"","x":0,"y":1,"z":0,"direction":"North"}""", "spec.invalid-value", "/pieces/1/block")]
    [InlineData("""{"block":"r","x":0,"y":1,"z":0,"direction":"North","params":{"a/b":null}}""", "spec.wrong-type", "/pieces/1/params/a~1b")]
    public void Read_RejectsBadPieces_AndNamesThePiece(string piece, string checkId, string path)
    {
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(Spec(piece)));
        Assert.Equal(checkId, e.CheckId);
        Assert.Equal(path, e.Path);
        Assert.Equal(1, e.PieceIndex);
    }

    [Theory]
    [InlineData("""{"version":"1","seed":1}""", "spec.missing-field", "/generator/name")]
    [InlineData("""{"name":"random","version":"1","seed":-1}""", "spec.invalid-value", "/generator/seed")]
    [InlineData("""{"name":"random","version":"1","seed":1,"opts":{}}""", "spec.unknown-field", "/generator/opts")]
    [InlineData("""{"name":"random","version":"1","seed":1,"options":{"length":1.5}}""", "spec.wrong-type", "/generator/options/length")]
    public void Read_RejectsBadGenerator(string generator, string checkId, string path)
    {
        var e = Assert.Throws<SpecFormatException>(() => SpecJson.Read(Spec(extra: $"\"generator\":{generator},")));
        Assert.Equal(checkId, e.CheckId);
        Assert.Equal(path, e.Path);
    }
}
