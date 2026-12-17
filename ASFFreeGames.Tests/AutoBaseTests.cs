using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.ASFExtensions.Games;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;
using Xunit;
using static ASFFreeGames.Commands.FreeGamesCommand;

namespace Maxisoft.ASF.Tests;

public class AutoBaseTests {
    private static readonly SteamStore.Details Offer = new("Ishizuchi", 552990, "World of Warships", true);

    [Theory]
    [InlineData(false, true, false, false, "Disabled")]
    [InlineData(true, false, false, false, "NotFree")]
    [InlineData(true, null, false, false, "NotFree")]
    [InlineData(true, true, true, false, "Blocked")]
    [InlineData(true, true, false, true, "Disabled")]
    public async Task ExcludedBasesAreNeverRequested(bool enabled, bool? free, bool blocked, bool skipDlc, string expected) {
        ASFFreeGamesOptions options = new() {
            AutoBase = enabled, SkipDLC = skipDlc, Blacklist = blocked ? ["a/552990"] : []
        };
        var result = await EnsureBase(Offer with { Free = free }, options, [], _ => false,
            _ => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(expected, result.ToString());
    }

    [Fact]
    public async Task AlreadyOwnedAndDefaultOff() {
        ASFFreeGamesOptions options = new();
        Assert.False(options.AutoBase);
        var result = await EnsureBase(Offer, options, [], _ => true,
            _ => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(BaseResult.Ready, result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DlcRequiresPositiveOwnershipAndRequestsBaseOnlyOnce(bool verified) {
        List<string> events = [];
        HashSet<GameIdentifier> requested = [];
        ASFFreeGamesOptions options = new() { AutoBase = true, SkipFreeToPlay = true };
        var result = await EnsureBase(Offer, options, requested, _ => false, app => {
            events.Add($"claim {app}");
            return Task.FromResult(EResult.OK);
        }, (key, _) => {
            events.Add($"verify {key}");
            return Task.FromResult(verified);
        }, default);
        Assert.Equal(verified ? BaseResult.Ready : BaseResult.Unconfirmed, result);
        Assert.Equal(["claim 552990", "verify a/552990"], events);
        var again = await EnsureBase(Offer, options, requested, _ => verified,
            _ => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(result, again);
    }

    [Fact]
    public async Task RateLimitStopsBatch() {
        var result = await EnsureBase(Offer, new() { AutoBase = true }, [], _ => false,
            _ => Task.FromResult(EResult.RateLimitExceeded), (_, _) => throw new InvalidOperationException(), default);
        Assert.Equal(BaseResult.RateLimited, result);
    }

    [Fact]
    public void ContradictoryOrNonGameMetadataCannotEnableClaims() {
        Assert.Null(SteamStore.ParseDetails("""{"12":{"data":{"type":"game","is_free":true,"price_overview":{"final":999},"name":"Test"}}}""", 12).Free);
        Assert.Null(SteamStore.ParseDetails("""{"12":{"data":{"type":"demo","is_free":true,"name":"Test"}}}""", 12).Free);
    }
}
