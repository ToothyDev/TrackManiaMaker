using System.Globalization;
using System.Text;

namespace TrackManiaMaker.Gui.Services;

/// <summary>What a random track grows from. <see cref="Words"/>: what the user typed when it wasn't a number.</summary>
public sealed record Seed(int Number, string? Words = null)
{
    /// <summary>
    /// Any text is a seed: a number from 0 up is that number (as on the command line), anything else always becomes the
    /// same number. Null for blank text: no seed given.
    /// </summary>
    public static Seed? Parse(string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Length == 0)
            return null;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            return new Seed(number);
        // FNV-1a: tiny, and unlike string.GetHashCode the same on every computer and at every start.
        var hash = 2166136261;
        foreach (var b in Encoding.UTF8.GetBytes(text))
            hash = unchecked((hash ^ b) * 16777619);
        return new Seed((int)(hash & int.MaxValue), text);
    }

    public override string ToString() => Words ?? Number.ToString(CultureInfo.InvariantCulture);
}
