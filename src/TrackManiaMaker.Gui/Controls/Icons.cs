using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace TrackManiaMaker.Gui.Controls;

/// <summary>The menu's icons (<c>Assets/Icons</c>, rendered by <c>scripts/gui-icons.py</c>): gold for tracks, green for playing, cyan for tools, red for the way out.</summary>
public static class Icons
{
    private static readonly Dictionary<string, Bitmap> Loaded = [];

    public static IImage NewTrack => Get("new-track");
    public static IImage Tracks => Get("tracks");
    public static IImage Settings => Get("settings");
    public static IImage Back => Get("back");
    public static IImage Send => Get("send");
    public static IImage SaveAs => Get("save-as");
    public static IImage Again => Get("again");
    public static IImage Delete => Get("delete");
    public static IImage Car => Get("car");

    /// <summary>A medal by its name in lower case: author, gold, silver, bronze.</summary>
    public static IImage Medal(string name) => Get("medal-" + name);

    /// <summary>Little arrows for <c>Button.arrow</c>.</summary>
    public static Geometry Left { get; } = Geometry.Parse("M10 0 L10 14 L0 7 Z");
    public static Geometry Right { get; } = Geometry.Parse("M0 0 L0 14 L10 7 Z");

    private static Bitmap Get(string name)
    {
        if (!Loaded.TryGetValue(name, out var icon))
        {
            using var file = AssetLoader.Open(new Uri($"avares://TrackManiaMaker.Gui/Assets/Icons/{name}.png"));
            Loaded[name] = icon = new Bitmap(file);
        }
        return icon;
    }
}
