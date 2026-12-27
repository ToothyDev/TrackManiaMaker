using System.Text.Json;
using TrackManiaMaker.Core;

namespace TrackManiaMaker.Cli;

/// <summary>Tells of a newer release after a command (decision 240): two lines on the error output, so the command's own output stays as it is.</summary>
public static class UpdateNotice
{
    /// <summary>GitHub is asked while the command runs; one that is done sooner waits this much longer at most.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    /// <summary>Whether to look: only when a person is reading along, and unless the app beside this program has it turned off.</summary>
    public static bool Wanted(string folder, bool errorRedirected) => !errorRedirected && !TurnedOff(Path.Combine(folder, "settings.json"));

    public static async Task Show(Task<Update?> search, TextWriter error)
    {
        if (await Task.WhenAny(search, Task.Delay(Patience)) != search || await search is not { } update)
            return;
        error.WriteLine();
        error.WriteLine($"Update available: {AppInfo.Name} {update.Version} is out, you have {AppInfo.Version}.");
        error.WriteLine($"Download: {update.Page}");
    }

    private static bool TurnedOff(string settingsFile)
    {
        try
        {
            if (!File.Exists(settingsFile))
                return false;
            using var settings = JsonDocument.Parse(File.ReadAllBytes(settingsFile));
            return settings.RootElement.ValueKind == JsonValueKind.Object
                && settings.RootElement.TryGetProperty("LookForUpdates", out var look) && look.ValueKind == JsonValueKind.False;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
