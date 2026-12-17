using System.Collections.Generic;
using System.Linq;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.Reddit;
using static ASFFreeGames.Commands.FreeGamesCommand;
using Xunit;

namespace Maxisoft.ASF.Tests;

public class InventoryTests {
    private static RedditGameEntry Entry(string id) => new(id, ERedditGameEntryKind.Dlc, 1);
    private static readonly Dictionary<uint, (Promotion, uint[])> Packages = new() {
        [1946142] = (new Promotion(0,0,4680240), [4680240]),
        [1963242] = (new Promotion(0,1797159600,0), [1300710,1336220]),
        [1998885] = (default, [24010,222621])
    };

    [Fact]
    public void MetrolinkOwnedUsesSameFourteenOffersForPreviewAndCollection() {
        var entries = Enumerable.Range(1,13).Select(i => Entry($"a/{i}")).ToList();
        entries.AddRange([Entry("s/1946142"), Entry("a/4680240"), Entry("s/1963242")]);
        var inv = BuildInventory(entries, Packages, key => key.Id == 4680240, 1797159600, _ => {});
        Assert.Equal(14, inv.Groups.Length);
        Assert.Equal(1, inv.Expired);
        Assert.Equal(1, inv.Excluded);
        Assert.Single(inv.Groups, g => g.Owned);
        Assert.Contains("14 offers: 1 owned, 2 blocked, 11 eligible to try", inv.Summary(2,true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SingleAppAliasRetainsBothSources(bool reverse) {
        var entries = new[] {
            Entry("s/1946142") with { Sources = EListFreeGamesStrategy.Redlib },
            Entry("a/4680240") with { Sources = EListFreeGamesStrategy.SteamStore, Title = "Metrolink" }
        };
        var inv = BuildInventory(reverse ? entries.Reverse().ToArray() : entries, Packages, _ => false, 1, _ => {});
        var group = Assert.Single(inv.Groups);
        Assert.Equal(1, inv.Duplicates);
        Assert.Equal("a/4680240", group.Display.Identifier);
        Assert.Equal("Metrolink", group.Display.Title);
        Assert.Equal(EListFreeGamesStrategy.Redlib | EListFreeGamesStrategy.SteamStore, group.Display.Sources);
    }

    [Fact]
    public void NoGuessingForBundlesOrUnknownPackages() {
        var inv = BuildInventory([Entry("s/1998885"),Entry("a/222621"),Entry("s/42"),Entry("a/42")],
            Packages, _ => false, 1, _ => {});
        Assert.Equal(4, inv.Groups.Length);
        Assert.Contains("offline", inv.Summary(0,false));
    }
}
