namespace TrackManiaMaker.Core.Maps;

/// <summary>A map's medal times in milliseconds; <see cref="Author"/> is the fastest.</summary>
public sealed record MedalTimes(int Author, int Gold, int Silver, int Bronze)
{
    /// <summary>
    /// Medals spaced behind <paramref name="authorSeconds"/> as the TMNF editor does by default and 80% of the user's
    /// validated maps keep (decision 193): author × 1.06, × 1.2 and × 1.5, each cut to the second and plus one second.
    /// The author time is rounded to the hundredth, as the game shows and stores driven times.
    /// </summary>
    public static MedalTimes FromAuthorTime(double authorSeconds)
    {
        if (!double.IsFinite(authorSeconds) || authorSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(authorSeconds), authorSeconds, "An author time must be a positive number of seconds.");
        var author = (int)Math.Round(authorSeconds * 100, MidpointRounding.AwayFromZero) * 10;
        // Integer arithmetic, so 1.06 × a whole second never lands a hair below it.
        int Behind(int percent) => (int)((long)author * percent / 100_000 + 1) * 1000;
        return new MedalTimes(author, Behind(106), Behind(120), Behind(150));
    }
}
