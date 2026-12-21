namespace TrackManiaMaker.Gui.Services;

/// <summary>Where the game looks for tracks, and file names it can have there.</summary>
public static class GameFolder
{
    /// <summary>Our maps go into their own folder in the game's track list.</summary>
    public const string Subfolder = "TrackManiaMaker";
    public const string MapEnding = ".Challenge.Gbx";

    /// <summary>The game's Challenges folder under <paramref name="documents"/>, if the game has made one there.</summary>
    public static string? Find(string documents) =>
        new[] { "TrackMania", "TmForever" }.Select(d => Path.Combine(documents, d, "Tracks", "Challenges")).FirstOrDefault(Directory.Exists);

    public static string? Find() => Find(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));

    public static string MapPath(string challenges, string trackName) => Path.Combine(challenges, Subfolder, SafeName(trackName) + MapEnding);

    /// <summary>A track name as a file name Windows accepts, on every system.</summary>
    public static string SafeName(string name)
    {
        var safe = new string([.. name.Select(c => c < ' ' || "<>:\"/\\|?*".Contains(c) ? '_' : c)]).Trim(' ', '.');
        return safe.Length == 0 ? "Track" : safe.Length > 80 ? safe[..80].TrimEnd(' ', '.') : safe;
    }
}
