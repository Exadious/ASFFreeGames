using ArchiSteamFarm.Plugins.Interfaces;
using Maxisoft.ASF.Github;
using Xunit;

namespace Maxisoft.ASF.Tests;

public class Asf7CompatibilityTests {
    [Fact]
    public void PluginImplementsAsf7CommandContract() {
        Assert.Equal(7, typeof(IBotCommand).Assembly.GetName().Version!.Major);
        Assert.True(typeof(IBotCommand).IsAssignableFrom(typeof(ASFFreeGamesPlugin)));
    }

    [Fact]
    public void UpdatesUseFork() {
        Assert.Equal("Exadious/ASFFreeGames", GithubPluginUpdater.RepositoryName);
    }
}
