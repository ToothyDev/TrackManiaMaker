using TrackManiaMaker.Core.Maps;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

public class MapImporterTests
{
    private static string TestData(string name) => Path.Combine(AppContext.BaseDirectory, "testdata", name);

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
