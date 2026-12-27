using System.Reflection;

namespace TrackManiaMaker.Core;

/// <summary>Basic facts about the tool itself.</summary>
public static class AppInfo
{
    /// <summary>Human-readable product name.</summary>
    public const string Name = "TrackManiaMaker";

    /// <summary>Where the releases are, on GitHub.</summary>
    public const string Repository = "ToothyDev/TrackManiaMaker";

    /// <summary>The version of a build that isn't a release (Directory.Build.props).</summary>
    public const string DevVersion = "0.0.0-dev";

    /// <summary>The program's version: a release's own, <see cref="DevVersion"/> for any other build (decision 218). Without the commit the build adds after a "+".</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
