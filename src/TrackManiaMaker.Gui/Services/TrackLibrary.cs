using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Gui.Services;

/// <summary>A kept track: its description file, and its picture beside it (there is none for a track with errors).</summary>
public sealed record LibraryTrack(string File, TrackSpec Spec)
{
    public string PictureFile => File[..^TrackLibrary.Ending.Length] + ".png";
    public string Name => Spec.Name ?? Path.GetFileName(File)[..^TrackLibrary.Ending.Length];
}

/// <summary>The tracks the app keeps ("My Tracks"): a folder of track descriptions with their pictures.</summary>
public sealed class TrackLibrary(string folder)
{
    public const string Ending = ".spec.json";

    /// <summary>All kept tracks, newest first. Files that can't be read are left out.</summary>
    public IReadOnlyList<LibraryTrack> List() => !Directory.Exists(folder) ? [] :
        [.. new DirectoryInfo(folder).GetFiles("*" + Ending).OrderByDescending(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => Read(f.FullName)).OfType<LibraryTrack>()];

    /// <summary>Keeps a track. The very same track is kept once (and moves to the front); another one of the same name gets a number.</summary>
    public LibraryTrack Add(TrackSpec spec, byte[]? picture)
    {
        Directory.CreateDirectory(folder);
        var bytes = SpecJson.Write(spec);
        var name = GameFolder.SafeName(spec.Name ?? "Track");
        for (var n = 1; ; n++)
        {
            var file = Path.Combine(folder, (n == 1 ? name : $"{name} ({n})") + Ending);
            if (File.Exists(file) && !File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes))
                continue;
            File.WriteAllBytes(file, bytes);
            var track = new LibraryTrack(file, spec);
            if (picture is not null)
                File.WriteAllBytes(track.PictureFile, picture);
            return track;
        }
    }

    public void Delete(LibraryTrack track)
    {
        File.Delete(track.File);
        File.Delete(track.PictureFile);
    }

    /// <summary>Gives a kept track another name.</summary>
    public LibraryTrack Rename(LibraryTrack track, string name)
    {
        if (name == track.Name)
            return track;
        var renamed = Add(track.Spec with { Name = name }, File.Exists(track.PictureFile) ? File.ReadAllBytes(track.PictureFile) : null);
        if (renamed.File != track.File)
            Delete(track);
        return renamed;
    }

    private static LibraryTrack? Read(string file)
    {
        try
        {
            return new LibraryTrack(file, SpecJson.Read(File.ReadAllBytes(file)));
        }
        catch (Exception e) when (e is SpecFormatException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
