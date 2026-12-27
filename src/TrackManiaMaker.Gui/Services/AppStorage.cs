using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrackManiaMaker.Gui.Services;

/// <summary>What the user set. <see cref="GameFolder"/>: the game's Challenges folder; null = look for it.
/// <see cref="LookForUpdates"/> also counts for the command line beside the app (its <c>UpdateNotice</c>).</summary>
public sealed record AppSettings(string? GameFolder = null, bool MovingGlobe = true, string? Style = null, int Seconds = 30, bool LookForUpdates = true);

/// <summary>
/// The settings file and the tracks the app keeps. The app is portable (decision 202): both are in the folder of the
/// program itself, and it writes nowhere else but where the user saves a map.
/// </summary>
public sealed class AppStorage(string folder)
{
    /// <summary>The folder of the running program.</summary>
    public static AppStorage Portable => new(AppContext.BaseDirectory);

    public string TracksFolder => Path.Combine(folder, "Tracks");

    /// <summary>Whether the app can write here: not in Program Files, on a read-only disk or inside a zip.</summary>
    public bool Writable
    {
        get
        {
            try
            {
                Directory.CreateDirectory(TracksFolder);
                using var probe = new FileStream(Path.Combine(TracksFolder, ".write-test"), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    private string SettingsFile => Path.Combine(folder, "settings.json");

    /// <summary>The saved settings; the defaults when there are none or the file is broken.</summary>
    public AppSettings LoadSettings()
    {
        try
        {
            return File.Exists(SettingsFile) ? JsonSerializer.Deserialize(File.ReadAllBytes(SettingsFile), SettingsJson.Default.AppSettings) ?? new() : new();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(settings, SettingsJson.Default.AppSettings));
    }
}

/// <summary>Reads and writes the settings without reflection, which the trimmed release can't rely on (decision 202).</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
