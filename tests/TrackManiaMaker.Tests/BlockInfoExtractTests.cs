using System.CommandLine;
using System.Text;
using TrackManiaMaker.Cli;
using TrackManiaMaker.Core.GameData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// The extractor needs the real game files (task 3.2, run by the user), so these tests cover
/// what can be checked without them: error handling and the stable JSON output.
/// </summary>
public class BlockInfoExtractTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"tmm-packs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>A packlist.dat listing no packs: version, count 0, crc32, salt, 16-byte signature.</summary>
    private static void WriteEmptyPackList(string dir) =>
        File.WriteAllBytes(Path.Combine(dir, "packlist.dat"), [1, 0, .. new byte[8], .. new byte[16]]);

    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = CliApp.BuildRootCommand().Parse(args)
            .Invoke(new InvocationConfiguration { Output = output, Error = error });
        return (exitCode, output.ToString(), error.ToString());
    }

    [Fact]
    public void MissingPackList_IsAUsageError()
    {
        var dir = TempDir();
        try
        {
            var (exitCode, _, error) = Run("extract-blocks", "--packs", dir, "--output", Path.Combine(dir, "out.json"));

            Assert.Equal(CliApp.UsageErrorExitCode, exitCode);
            Assert.Contains("packlist.dat", error);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void UnreadablePak_IsRecordedAndDoesNotStopTheRun()
    {
        var dir = TempDir();
        try
        {
            WriteEmptyPackList(dir);
            File.WriteAllText(Path.Combine(dir, "Stadium.pak"), "not a pak");
            var output = Path.Combine(dir, "out.json");

            var (exitCode, stdout, _) = Run("extract-blocks", "--packs", dir, "--output", output);

            Assert.Equal(0, exitCode);
            Assert.Contains("1 errors", stdout);
            var json = File.ReadAllText(output);
            Assert.Contains("\"name\": \"Stadium\"", json);
            Assert.Contains("\"hasKey\": false", json);
            Assert.Contains("\"error\":", json);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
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
