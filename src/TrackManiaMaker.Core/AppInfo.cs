using System.Reflection;

namespace TrackManiaMaker.Core;

/// <summary>Basic facts about the tool itself.</summary>
public static class AppInfo
{
    /// <summary>Human-readable product name.</summary>
    public const string Name = "TrackManiaMaker";

    /// <summary>The program's version: a release's own, <c>0.0.0-dev</c> for any other build (decision 218). Without the commit the build adds after a "+".</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
