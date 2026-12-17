using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.ASFExtensions.Games;
using ASFFreeGames.Commands;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;
using Xunit;
using Xunit.Abstractions;

namespace Maxisoft.ASF.Tests;

public class PackageRetryTests(ITestOutputHelper output) {
    private static readonly GameIdentifier App = new(844890, GameIdentifierType.App);
    private static readonly GameIdentifier Sub = new(1919031, GameIdentifierType.Sub);
    private const string Promo = """{"packageid":1919031,"is_free_license":true,"price_in_cents_with_discount":0}""";
    private const string Retail = """{"packageid":264135,"is_free_license":false,"price_in_cents_with_discount":2178}""";
    private const string Package = """{"1919031":{"success":true,"data":{"apps":[{"id":844890}]}}}""";
    private static string Page(string subs) =>
        """{"844890":{"success":true,"data":{"steam_appid":844890,"packages":[1919031,264135],"package_groups":[{"subs":["""
        + subs + "]}]}}}";

    [Fact]
    public void PromoAndRetailAreDistinct() {
        Assert.Equal(1919031U, SteamStore.FreePackage(Page(Retail + "," + Promo), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Retail), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo), 1));
        Assert.Null(SteamStore.FreePackage(Page(Promo.Replace("true", "false")), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo.Replace(":0}", ":99}")), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo.Replace("1919031", "99")), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo + "," + Promo.Replace("1919031", "264135")), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo + "," + Retail.Replace("264135", "1919031")), 844890));
        Assert.Null(SteamStore.FreePackage(Page(Promo.Replace("price_in_cents_with_discount", "unknown")), 844890));
    }

    [Fact]
    public void RequireCorrectAppAndNonContradictoryPackagePrice() {
        Assert.True(SteamStore.MatchesPackage(Package, 1919031, 844890));
        Assert.False(SteamStore.MatchesPackage(Package, 1919031, 123));
        Assert.False(SteamStore.MatchesPackage(Package, 264135, 844890));
        Assert.False(SteamStore.MatchesPackage(Package.Replace("\"apps\"", "\"price\":{\"final\":1},\"apps\""), 1919031, 844890));
        Assert.False(SteamStore.MatchesPackage(Package.Replace("[{", "[{\"id\":12},{"), 1919031, 844890));
        Assert.False(SteamStore.MatchesPackage(Package.Replace("true", "false"), 1919031, 844890));
    }

    [Fact]
    public async Task SingleRetryAfterEmptyGrant() {
        HashSet<GameIdentifier> sent = [App];
        PackageRetry retry = new(new(), sent);
        List<uint> calls = [];
        Task<GameIdentifier?> Run() => retry.TryPackage(App, _ => false,
            (app, _) => Task.FromResult(SteamStore.FreePackage(Page(Promo + "," + Retail), app)),
            (id, _) => { calls.Add(id); return Task.FromResult((EResult.OK, EPurchaseResultDetail.NoDetail)); },
            _ => { }, default);
        Assert.Equal(Sub, await Run());
        Assert.True(retry.AlreadyRetried(Sub));
        Assert.False(retry.AlreadyRetried(App));
        Assert.Null(await Run());
        Assert.Equal(1919031U, Assert.Single(calls));
        Assert.Equal(App, Assert.Single(sent));
    }

    [Theory]
    [InlineData("a/844890")]
    [InlineData("s/1919031")]
    [InlineData("1919031")]
    public async Task BlockedIdsNeverClaimed(string blocked) {
        PackageRetry retry = new(new ASFFreeGamesOptions { Blacklist = [blocked] }, []);
        Assert.Null(await retry.TryPackage(App, _ => false, (_, _) => Task.FromResult<uint?>(1919031),
            (_, _) => throw new InvalidOperationException(), _ => { }, default));
    }

    [Fact]
    public async Task NoDuplicateDuringDelayedGrantOrDirectSubRequest() {
        foreach (bool alreadySent in new[] { true, false }) {
            PackageRetry retry = new(new(), alreadySent ? [Sub] : []);
            bool granted = false;
            Assert.Null(await retry.TryPackage(App, _ => granted, (_, _) => {
                granted = !alreadySent;
                return Task.FromResult<uint?>(1919031);
            }, (_, _) => throw new InvalidOperationException(), _ => { }, default));
        }
    }

    [Fact]
    public async Task RateLimitPreventsFurtherLookups() {
        PackageRetry retry = new(new(), []);
        await retry.TryPackage(App, _ => false, (_, _) => Task.FromResult<uint?>(1919031),
            (_, _) => Task.FromResult((EResult.RateLimitExceeded, EPurchaseResultDetail.RateLimited)), _ => { }, default);
        Assert.True(retry.RateLimited);
        Assert.Null(await retry.TryPackage(new(42, GameIdentifierType.App), _ => false, (_, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(), _ => { }, default));
    }

    [Fact]
    public async Task LivePromotionLookup() {
        if (Environment.GetEnvironmentVariable("ASF_STORE_LIVE") != "1") return;
        uint? result = await SteamStore.ResolveFreePackage(844890, default);
        output.WriteLine($"Ishizuchi live package: {result}");
        // The temporary promotion may expire. The regular retail package must never be selected.
        Assert.NotEqual(264135U, result);
    }
}
