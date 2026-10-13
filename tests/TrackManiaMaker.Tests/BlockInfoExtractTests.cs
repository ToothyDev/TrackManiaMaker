using System.CommandLine;
using System.Text;
using TrackManiaMaker.Cli;
using TrackManiaMaker.Core.GameData;
using static TrackManiaMaker.Tests.TestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// The extractor needs the real game files (task 3.2, run by the user), so these tests cover
/// what can be checked without them: error handling and the stable JSON output.
/// </summary>
public class BlockInfoExtractTests
{
    /// <summary>A packlist.dat listing no packs: version, count 0, crc32, salt, 16-byte signature.</summary>
    private static void WriteEmptyPackList(string dir) =>
        File.WriteAllBytes(Path.Combine(dir, "packlist.dat"), [1, 0, .. new byte[8], .. new byte[16]]);

    [Fact]
    public void MissingPackList_IsAUsageError()
    {
        using var dir = new TempDir();

        var (exitCode, _, error) = RunCli("extract-blocks", "--packs", dir.Path, "--output", dir.File("out.json"));

        Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
        Assert.Contains("packlist.dat", error);
    }

    [Fact]
    public void UnreadablePak_IsRecordedAndDoesNotStopTheRun()
    {
        using var dir = new TempDir();
        WriteEmptyPackList(dir.Path);
        File.WriteAllText(dir.File("Stadium.pak"), "not a pak");
        var output = dir.File("out.json");

        var (exitCode, stdout, _) = RunCli("extract-blocks", "--packs", dir.Path, "--output", output);

        Assert.Equal(0, exitCode);
        Assert.Contains("1 errors", stdout);
        var json = File.ReadAllText(output);
        Assert.Contains("\"name\": \"Stadium\"", json);
        Assert.Contains("\"hasKey\": false", json);
        Assert.Contains("\"error\":", json);
    }

    [Fact]
    public void Json_IsStableAndHasTheExpectedShape()
    {
        var unit = new BlockUnitRecord(1, 0, 0, "Road", false, new Dictionary<string, IReadOnlyList<ClipRef>>
        {
            ["south"] = [new ClipRef("StadiumRoadClip", "Clips/Road.Gbx")],
            ["north"] = [new ClipRef(null, "Clips/Road.Gbx")],
        });
        var dump = new BlockInfoDump(
            [new PakSummary("Stadium", true, 2, new Dictionary<string, int> { ["CGameCtnBlockInfoRoad"] = 1 }, null)],
            [new BlockInfoRecord("Stadium", "Blocks/Road.Gbx", "CGameCtnBlockInfoRoad", "StadiumRoadMain", "Stadium",
                10, "None", [unit], [], null)]);

        var first = BlockInfoDumpJson.Write(dump);
        var second = BlockInfoDumpJson.Write(dump);

        Assert.Equal(first, second);
        var text = Encoding.UTF8.GetString(first);
        Assert.DoesNotContain("\r", text);
        Assert.EndsWith("}\n", text);
        Assert.Contains("\"copperPrice\": 10", text);
        // sides are written in alphabetical order, whatever order they were added in
        Assert.True(text.IndexOf("\"north\"", StringComparison.Ordinal) < text.IndexOf("\"south\"", StringComparison.Ordinal));
        Assert.Contains("\"file\": \"Clips/Road.Gbx\"", text);
    }
}
