using System.Net;
using TrackManiaMaker.Cli;
using TrackManiaMaker.Core;
using TrackManiaMaker.Gui.Services;

namespace TrackManiaMaker.Tests;

/// <summary>Finding a newer release and telling of it in the command line (issue #104); the app's note is in <see cref="GuiWindowTests"/>.</summary>
public sealed class UpdateTests
{
    [Theory]
    [InlineData("1.0.0", "1.2.0", "v1.1.0", "v1.2.0", "v1.0.0")]
    [InlineData("1.9.0", "1.10.0", "v1.10.0", "v1.9.0")]
    [InlineData("1.2.0", null, "v1.2.0", "v1.1.0")]
    [InlineData("1.3.0", null, "v1.2.0")]
    [InlineData("1.0.0", null, "v1.1.0-beta.1", "v1.0.0")] // A beta only for who runs a pre-release.
    [InlineData("1.1.0-beta.2", "1.1.0-beta.10", "v1.1.0-beta.10", "v1.1.0-beta.2")]
    [InlineData("1.1.0-beta.2", "1.1.0", "v1.1.0-beta.10", "v1.1.0")]
    [InlineData("0.5.0", "0.6.0", "v0.6.0")]
    [InlineData("1.0.0", null, "nightly", "1.1.0", "v1.1", "v2.0.0/../../evil")]
    [InlineData("1.0.0", null)]
    public async Task Finds_the_newest_release_newer_than_the_running_one(string running, string? expected, params string[] tags)
    {
        var network = new Network(HttpStatusCode.OK, $"[{string.Join(",", tags.Select(t => $$"""{"tag_name": "{{t}}"}"""))}]");
        var found = await UpdateCheck.Find(running, network);
        Assert.Equal(expected, found?.Version.ToString());
        if (found is not null)
            Assert.Equal($"https://github.com/ToothyDev/TrackManiaMaker/releases/tag/v{expected}", found.Page);
        Assert.Equal(1, network.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "{}")]
    [InlineData(HttpStatusCode.OK, "<html>Please log in to the hotel's wifi</html>")]
    [InlineData(HttpStatusCode.OK, """{"message": "?"}""")]
    [InlineData(HttpStatusCode.OK, """[1, {}, {"tag_name": null}]""")]
    public async Task No_answer_is_no_update(HttpStatusCode status, string answer) =>
        Assert.Null(await UpdateCheck.Find("1.0.0", new Network(status, answer)));

    [Fact]
    public async Task No_internet_is_no_update() => Assert.Null(await UpdateCheck.Find("1.0.0", new Network(null, "")));

    [Fact]
    public async Task A_build_that_is_no_release_never_asks()
    {
        var network = new Network(HttpStatusCode.OK, """[{"tag_name": "v1.0.0"}]""");
        Assert.Null(await UpdateCheck.Find(AppInfo.DevVersion, network));
        Assert.Equal(0, network.Requests);
        Assert.Equal(AppInfo.DevVersion, AppInfo.Version);
    }

    [Fact]
    public async Task The_command_line_tells_of_an_update_but_does_not_wait_for_a_slow_answer()
    {
        var error = new StringWriter();
        await UpdateNotice.Show(new TaskCompletionSource<Update?>().Task, error);
        await UpdateNotice.Show(Task.FromResult<Update?>(null), error);
        Assert.Equal("", error.ToString());

        await UpdateNotice.Show(Task.FromResult<Update?>(new Update(new ReleaseVersion(1, 2, 0))), error);
        Assert.Contains("TrackManiaMaker 1.2.0 is out", error.ToString());
        Assert.Contains("/releases/tag/v1.2.0", error.ToString());
    }

    [Fact]
    public void The_command_line_looks_only_for_a_person_and_keeps_to_the_apps_setting()
    {
        using var folder = new TempDir();
        var storage = new AppStorage(folder.Path);
        Assert.True(UpdateNotice.Wanted(folder.Path, errorRedirected: false));
        Assert.False(UpdateNotice.Wanted(folder.Path, errorRedirected: true));
        storage.SaveSettings(new AppSettings());
        Assert.True(UpdateNotice.Wanted(folder.Path, errorRedirected: false));
        storage.SaveSettings(new AppSettings(LookForUpdates: false));
        Assert.False(UpdateNotice.Wanted(folder.Path, errorRedirected: false));
    }

    /// <summary>Answers every request the same way; without a status there is no connection.</summary>
    private sealed class Network(HttpStatusCode? status, string answer) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return status is { } code
                ? Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(answer) })
                : throw new HttpRequestException("No such host is known.");
        }
    }
}
