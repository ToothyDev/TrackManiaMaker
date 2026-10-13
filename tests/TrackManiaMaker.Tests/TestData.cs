using System.CommandLine;
using TrackManiaMaker.Cli;
using TrackManiaMaker.Core.Generation;
using TrackManiaMaker.Core.Prefabs;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// What many test classes load or run the same way: the files of <c>data/</c> and <c>testdata/</c> (copied next to the test
/// assembly), the libraries made from them (once per test run), the command line, and temporary folders.
/// </summary>
internal static class TestData
{
    /// <summary>A file or folder under the test assembly's folder, e.g. <c>PathTo("testdata", "specs", "jump-test.spec.json")</c>.</summary>
    public static string PathTo(params string[] parts) => Path.Combine([AppContext.BaseDirectory, .. parts]);

    /// <summary>The prefabs the generator and the specs use (<c>data/prefabs</c>).</summary>
    public static PrefabLibrary Prefabs { get; } = PrefabJson.LoadForEnvironment(PathTo("data", "prefabs"), Stadium);

    /// <summary>The prefabs with the old fixed wallride (<c>testdata/prefabs</c>, task 10.5): the older test specs use it.</summary>
    public static PrefabLibrary FixedWallridePrefabs { get; } = PrefabJson.LoadForEnvironment(PathTo("testdata", "prefabs"), Stadium);

    public static TrackTypeLibrary Types { get; } = TrackTypeJson.LoadForEnvironment(PathTo("data", "track-types"), Stadium, Prefabs);

    /// <summary>Runs the command line in this process.</summary>
    public static (int ExitCode, string Output, string Error) RunCli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = CliApp.BuildRootCommand().Parse(args).Invoke(new InvocationConfiguration { Output = output, Error = error });
        return (exitCode, output.ToString(), error.ToString());
    }
}

/// <summary>A new empty folder in the system's temp folder, deleted with everything in it on dispose.</summary>
internal sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"tmm-{Guid.NewGuid():N}");

    public TempDir() => Directory.CreateDirectory(Path);

    /// <summary>A path inside the folder.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, true);
}
