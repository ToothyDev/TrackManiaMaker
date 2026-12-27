using System.Text.RegularExpressions;

namespace TrackManiaMaker.Core;

/// <summary>A release's version, e.g. <c>1.2.0</c> or <c>1.2.0-beta.1</c>, ordered as semver.org says: a beta comes before its release.</summary>
public sealed partial record ReleaseVersion(int Major, int Minor, int Patch, string Beta = "") : IComparable<ReleaseVersion>
{
    /// <summary>What the release workflow marks as a pre-release: 0.x.y and anything with a "-".</summary>
    public bool IsPreRelease => Major == 0 || Beta.Length > 0;

    /// <summary>Null if <paramref name="text"/> is anything but a version (without a "v" before it).</summary>
    public static ReleaseVersion? Parse(string? text)
    {
        var match = Format().Match(text ?? "");
        return match.Success && int.TryParse(match.Groups[1].Value, out var major) && int.TryParse(match.Groups[2].Value, out var minor) && int.TryParse(match.Groups[3].Value, out var patch)
            ? new(major, minor, patch, match.Groups[4].Value)
            : null;
    }

    public int CompareTo(ReleaseVersion? other)
    {
        if (other is null)
            return 1;
        var numbers = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (numbers != 0 || Beta == other.Beta)
            return numbers;
        if (Beta.Length == 0 || other.Beta.Length == 0)
            return Beta.Length == 0 ? 1 : -1;
        var (mine, theirs) = (Beta.Split('.'), other.Beta.Split('.'));
        for (var i = 0; i < Math.Min(mine.Length, theirs.Length); i++)
        {
            // Numbers by value and before words, words by their letters.
            var part = (int.TryParse(mine[i], out var a), int.TryParse(theirs[i], out var b)) switch
            {
                (true, true) => a.CompareTo(b),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(mine[i], theirs[i]),
            };
            if (part != 0)
                return part;
        }
        return mine.Length.CompareTo(theirs.Length);
    }

    public override string ToString() => $"{Major}.{Minor}.{Patch}{(Beta.Length > 0 ? "-" + Beta : "")}";

    [GeneratedRegex(@"\A([0-9]+)\.([0-9]+)\.([0-9]+)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?\z")]
    private static partial Regex Format();
}
