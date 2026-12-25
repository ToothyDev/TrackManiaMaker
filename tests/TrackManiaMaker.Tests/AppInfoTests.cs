using TrackManiaMaker.Core;

namespace TrackManiaMaker.Tests;

public class AppInfoTests
{
    [Fact]
    public void Name_IsSet() => Assert.Equal("TrackManiaMaker", AppInfo.Name);

    [Fact]
    public void Version_HasNoCommit() => Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$", AppInfo.Version);
}
