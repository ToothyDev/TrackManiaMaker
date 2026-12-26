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
        ["race"] = "Like Nadeo's Race tracks: sometimes road and platform, sometimes banked turns, hills or stretches of dirt.",
        ["speed"] = "Like Nadeo's Speed tracks: fast platforms and road in turn, big curves and jumps, with hills, stunts or dirt.",
        ["obstacle"] = "Like Nadeo's Obstacle tracks: road full of pillars, holes and ramps, or loops and wallrides, or platform.",
        ["race/platform"] = "A Race track that changes between road and platform, now and then with a loop or wallride.",
        ["race/banked"] = "A Race track full of banked turns and hills, all on road.",
        ["race/hills"] = "A Race track of plain road, flat and over hills.",
        ["race/dirt"] = "A Race track of road with long stretches of dirt.",
        ["speed/no-stunts"] = "A Speed track of platform, road and hills, without loops or wallrides.",
        ["speed/stunts"] = "A Speed track of platform and road, with loops, wallrides and pipes.",
        ["speed/dirt"] = "A Speed track of platform, road and dirt.",
        ["obstacle/stunts"] = "An Obstacle track of loops, wallrides and pipes, joined by road.",
        ["obstacle/hazards"] = "An Obstacle track of pillars, holes, narrow pieces and ramps, on hilly road.",
        ["obstacle/platform"] = "An Obstacle track that is mostly platform, flat and sloped, with jumps and few obstacles.",
        ["amplified"] = "Rare blocks all the time: holes, bumps, ramps, roulettes, loops, wallrides and rings.",
        ["chaos"] = "The craziest: anything can come at any point, on every surface.",
    };

    /// <summary>The styles named after and measured in Nadeo's own campaign tracks (decision 233); the New Track screen marks them "Nadeo".</summary>
    private static readonly HashSet<string> Nadeo = ["race", "speed", "obstacle"];

    public static bool IsNadeo(string? id) => id is not null && Nadeo.Contains(id);

    /// <summary>"Race", or "Race, banked" for a subtype.</summary>
    public static string Name(string? id) => id is null ? "Mixed" : (char.ToUpperInvariant(id[0]) + id[1..]).Replace("/", ", ").Replace('-', ' ');

    /// <summary>A subtype on its button: "No stunts"; null = the seed picks one.</summary>
    public static string Kind(string? subtype) => subtype is null ? "Surprise me" : Name(subtype);

    public static string Description(TrackType? type) => type is null ? AnyDescription : Descriptions.GetValueOrDefault(type.FullId, type.Description);
}
