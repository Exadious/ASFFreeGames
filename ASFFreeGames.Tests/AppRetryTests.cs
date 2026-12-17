using System.Linq;
using ASFFreeGames.Commands;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;
using Xunit;

namespace Maxisoft.ASF.Tests;

public class AppRetryTests {
    [Fact]
    public void ReadOnlyExactStorePackage() {
        const string json = """{"42":{"success":true,"data":{"apps":[{"id":11},{"id":11},{"id":12}]}}}""";
        Assert.Equal(new uint[] {11,12}, SteamStore.PackageApps(json,42));
        Assert.Empty(SteamStore.PackageApps(json,43));
        Assert.Empty(SteamStore.PackageApps(json.Replace("true","false"),42));
        Assert.Empty(SteamStore.PackageApps(json.Replace("12","0"),42));
    }

    [Fact]
    public void ProductInfoReadsOnlyAppIds() {
        KeyValue root = new("42");
        root["appids"] = new KeyValue("appids");
        root["appids"].Children.Add(new KeyValue("0", "11"));
        root["appids"].Children.Add(new KeyValue("1", "12"));
        root["appids"].Children.Add(new KeyValue("2", "11"));
        root["appids"].Children.Add(new KeyValue("3", "0"));
        root.Children.Add(new KeyValue("depot", "77"));
        Assert.Equal(new uint[] {11,12}, SteamStore.ProductApps(root));
    }

    [Theory]
    [InlineData(EResult.AccessDenied, EPurchaseResultDetail.InvalidPackage,true)]
    [InlineData(EResult.Fail, EPurchaseResultDetail.NoDetail,true)]
    [InlineData(EResult.OK, EPurchaseResultDetail.NoDetail,false)]
    [InlineData(EResult.AccessDenied, EPurchaseResultDetail.RegionNotSupported,false)]
    [InlineData(EResult.AccessDenied, EPurchaseResultDetail.DoesNotOwnRequiredApp,false)]
    [InlineData(EResult.RateLimitExceeded, EPurchaseResultDetail.InvalidPackage,false)]
    [InlineData(EResult.Fail, EPurchaseResultDetail.RateLimited,false)]
    public void ClassifyPackageFailure(EResult result, EPurchaseResultDetail detail, bool expected) =>
        Assert.Equal(expected, FreeGamesCommand.RetryByApp(result,detail));

    [Fact]
    public void SkipFilteredOwnedAndRepeatedApps() {
        var ids = FreeGamesCommand.NewApps([0,1,2,3,3], ["a/1"], key => key.Id == 2);
        Assert.Equal("a/3", Assert.Single(ids).ToString());
        Assert.Contains("no app IDs", FreeGamesCommand.Mapping(42, []));
    }
}
