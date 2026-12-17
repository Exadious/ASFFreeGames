using ASFFreeGames.Commands;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;
using Xunit;

namespace Maxisoft.ASF.Tests;

public class PromotionTests {
    [Theory]
    [InlineData(1963242u, 1797159600L)]
    [InlineData(1963238u, 1797159600L)]
    [InlineData(1929633u, 1797012000L)]
    public void ExpiryBoundary(uint sub, long end) {
        var promo = default(Promotion).WithHistory(sub);
        Assert.Null(promo.Skip(end - 1, _ => false));
        Assert.Contains("expired", promo.Skip(end, _ => false));
        Assert.Contains("not started", promo.Skip(promo.Start - 1, _ => false));
    }

    [Fact]
    public void SteamOverridesHistoryAndChecksOwnership() {
        KeyValue root = new("1963242");
        root["extended"] = new KeyValue("extended");
        root["extended"].Children.Add(new KeyValue("expirytime", "1893456000"));
        root.Children.Add(new KeyValue("dontgrantifappidowned", "1300710"));
        var promo = Promotion.Read(root).WithHistory(1963242);
        Assert.Equal(1893456000, promo.End);
        Assert.Null(promo.Skip(1797159601, _ => false));
        Assert.Contains("excluded", promo.Skip(1797159601, app => app == 1300710));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("invalid")]
    [InlineData("9999999999999")]
    public void InvalidTimeDoesNotExpireUnknownPackages(string value) {
        KeyValue root = new("42");
        root.Children.Add(new KeyValue("expirytime", value));
        Assert.Null(Promotion.Read(root).WithHistory(42).Skip(1797159601, _ => true));
    }

    [Fact]
    public void OkAloneIsNotAGrant() {
        Assert.Contains("no grants", FreeGamesCommand.GrantMessage(1336220, EResult.OK, [], []));
        Assert.Contains("incomplete", FreeGamesCommand.GrantMessage(1336220, EResult.OK, null, null));
        Assert.Contains("different app", FreeGamesCommand.GrantMessage(1336220, EResult.OK, [1300710], []));
        Assert.Contains("checking package", FreeGamesCommand.GrantMessage(1336220, EResult.OK, [], [1963242]));
        Assert.Contains("requested app granted", FreeGamesCommand.GrantMessage(1336220, EResult.OK, [1336220], [1963242]));
    }
}
