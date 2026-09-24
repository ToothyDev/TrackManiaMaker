using TrackManiaMaker.Core;

namespace TrackManiaMaker.Tests;

public class AppInfoTests
{
    [Fact]
    public void Name_IsSet() => Assert.Equal("TrackManiaMaker", AppInfo.Name);
}
