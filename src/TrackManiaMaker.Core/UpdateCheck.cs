using System.Text.Json;

namespace TrackManiaMaker.Core;

/// <summary>A newer release than the running program.</summary>
public sealed record Update(ReleaseVersion Version)
{
    /// <summary>The release's page, with its changes and downloads.</summary>
    public string Page => $"https://github.com/{AppInfo.Repository}/releases/tag/v{Version}";
}

/// <summary>Asks GitHub whether there is a newer release (decision 240). It only tells; nothing is downloaded or installed.</summary>
public static class UpdateCheck
{
    private static readonly Uri Releases = new($"https://api.github.com/repos/{AppInfo.Repository}/releases");
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The newest release if it is newer than <paramref name="current"/>, else null; also null when it can't be found out
    /// (no internet, GitHub busy), as that is nothing to bother anyone with. A build that isn't a release never asks.
    /// </summary>
    /// <param name="network">Stands in for the internet in tests.</param>
    public static async Task<Update?> Find(string current, HttpMessageHandler? network = null)
    {
        if (current == AppInfo.DevVersion || ReleaseVersion.Parse(current) is not { } running)
            return null;
        try
        {
            using var client = new HttpClient(network ?? new HttpClientHandler()) { Timeout = Patience };
            // GitHub refuses requests that don't name a program.
            client.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.Name);
            return Newest(await client.GetStringAsync(Releases).ConfigureAwait(false), running);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException)
        {
            return null;
        }
    }

    /// <summary>The newest release in GitHub's list that is newer than the running one. Pre-releases are only offered to who runs one.</summary>
    private static Update? Newest(string json, ReleaseVersion running)
    {
        using var list = JsonDocument.Parse(json);
        if (list.RootElement.ValueKind != JsonValueKind.Array)
            return null;
        var newest = list.RootElement.EnumerateArray()
            .Select(release => release.ValueKind == JsonValueKind.Object && release.TryGetProperty("tag_name", out var tag) && tag.ValueKind == JsonValueKind.String ? tag.GetString()! : "")
            .Select(tag => tag.StartsWith('v') ? ReleaseVersion.Parse(tag[1..]) : null)
            .Where(version => version is not null && (running.IsPreRelease || !version.IsPreRelease))
            .Max();
        return newest is not null && newest.CompareTo(running) > 0 ? new Update(newest) : null;
    }
}
