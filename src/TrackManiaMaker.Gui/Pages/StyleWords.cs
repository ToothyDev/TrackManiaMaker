using TrackManiaMaker.Core.Generation;

namespace TrackManiaMaker.Gui.Pages;

/// <summary>Track styles (the track types of <c>data/track-types/</c>) in words for the player. A type without words here shows its own.</summary>
internal static class StyleWords
{
    public const string AnyDescription = "A bit of everything: road, dirt, ramps, loops and wallrides, as often as real tracks use them.";

    private static readonly Dictionary<string, string> Descriptions = new()
    {
        ["tech"] = "Tight and technical: many tricky corners, braking and racing lines. Road only, never very fast.",
        ["fullspeed"] = "Flat out: wide platforms, big curves, turbos, loops and wallrides at 300 km/h and more.",
        ["dirt"] = "Sliding around: at least half of the track is on dirt, with dirt hills and waves, and road in between.",
        ["race"] = "Like Nadeo's Race tracks: road that climbs, banks and winds, a bit of platform, now and then a loop or wallride.",
        ["speed"] = "Like Nadeo's Speed tracks: fast platforms and road in turn, big curves, hills, turbos and jumps.",
        ["obstacle"] = "Like Nadeo's Obstacle tracks: road full of pillars, holes, narrow pieces and ramps, with loops and wallrides in between.",
        ["amplified"] = "Rare blocks all the time: holes, bumps, ramps, roulettes, loops, wallrides and rings.",
        ["chaos"] = "The craziest: anything can come at any point, on every surface.",
    };

    /// <summary>The styles named after and measured in Nadeo's own campaign tracks (decision 233); the New Track screen marks them "Nadeo".</summary>
    private static readonly HashSet<string> Nadeo = ["race", "speed", "obstacle"];

    public static bool IsNadeo(string? id) => id is not null && Nadeo.Contains(id);

    public static string Name(string? id) => id is null ? "Mixed" : char.ToUpperInvariant(id[0]) + id[1..];

    public static string Description(TrackType? type) => type is null ? AnyDescription : Descriptions.GetValueOrDefault(type.Id, type.Description);
}
