using System;
using System.Collections.Generic;
using ASFFreeGames.Commands;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.ASFExtensions.Games;
using static Maxisoft.ASF.FreeGames.Strategies.ListFreeGamesMainStrategy;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.Reddit;
using Xunit;
using Xunit.Abstractions;

namespace Maxisoft.ASF.Tests;

public class SteamStoreTests(ITestOutputHelper output) {
    private static string Page(string id = "123", string price = "0", string discount = "100") =>
        JsonSerializer.Serialize(new { total_count = 1, results_html = $"<a data-ds-appid=\"{id}\" data-ds-itemkey=\"App_{id}\"><div data-price-final=\"{price}\" data-discount=\"{discount}\"></div></a>" });

    [Fact]
    public void StrictDiscounts() {
        var entry = Assert.Single(SteamStore.Parse(Page(), ERedditGameEntryKind.Dlc));
        Assert.Equal("a/123", entry.Identifier);
        Assert.True(entry.IsForDlc);
        Assert.Empty(SteamStore.Parse(Page(price: "99"), ERedditGameEntryKind.None));
        Assert.Empty(SteamStore.Parse(Page(discount: "90"), ERedditGameEntryKind.None));
        Assert.Empty(SteamStore.Parse(Page(), ERedditGameEntryKind.FreeToPlay));
        Assert.Throws<JsonException>(() => SteamStore.Parse(Page("1,2"), ERedditGameEntryKind.None));
    }

    [Fact]
    public async Task FiltersAndDeduplication() {
        var result = await SteamStore.Fetch(new() { SkipFreeToPlay = true }, default, (_, _) => Task.FromResult(Page()));
        Assert.Single(result.Games);
        Assert.Equal(2, result.Total);
        result = await SteamStore.Fetch(new() { SkipDLC = true, SkipFreeToPlay = true }, default, (_, _) => Task.FromResult(Page()));
        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task PartialFailureAndCancellation() {
        var result = await SteamStore.Fetch(new(), default, (u, _) => Task.FromResult(u.Query.Contains("category1=21") ? Page() : "blocked"));
        Assert.Equal(2, result.Failed);
        Assert.True(Assert.Single(result.Games).IsForDlc);
        await Assert.ThrowsAsync<IOException>(() => SteamStore.Fetch(new(), default, (_, _) => Task.FromResult("{}")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SteamStore.Fetch(new(), new CancellationToken(true), (_, ct) => Task.FromCanceled<string>(ct)));
    }

    [Fact]
    public async Task ParallelMergePreservesKindsAndIdTypes() {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var (games, sources) = await Combine([
            new(EListFreeGamesStrategy.SteamStore, async ct => {
                await started.Task.WaitAsync(ct);
                return [new("a/7", ERedditGameEntryKind.Dlc, 100)];
            }),
            new(EListFreeGamesStrategy.Reddit, _ => {
                started.SetResult();
                return Task.FromResult<IReadOnlyCollection<RedditGameEntry>>([
                    new("app/7, s/7,invalid", ERedditGameEntryKind.FreeToPlay, 200)]);
            }),
            new(EListFreeGamesStrategy.Redlib, _ => throw new IOException())
        ], default);
        Assert.Equal(2, games.Count);
        var app = Assert.Single(games, g => g.Identifier == "a/7");
        Assert.True(app.IsFreeToPlay && app.IsForDlc);
        Assert.Equal(EListFreeGamesStrategy.SteamStore | EListFreeGamesStrategy.Reddit, sources);
        Assert.Equal(sources, app.Sources);
    }

    [Fact]
    public async Task AllSourcesFailOrCallerCancels() {
        Source broken = new(EListFreeGamesStrategy.Reddit, _ => throw new IOException());
        await Assert.ThrowsAsync<IOException>(() => Combine([broken], default));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Combine([
            new(EListFreeGamesStrategy.SteamStore, ct => Task.FromCanceled<IReadOnlyCollection<RedditGameEntry>>(ct))
        ], new CancellationToken(true)));
    }

    [Fact]
    public void MissingFreeBaseGameIsReported() {
        var dlc = SteamStore.ParseDetails("""{"42":{"data":{"name":"DLC","fullgame":{"appid":"123","name":"Base"}}}}""", 42);
        var parent = SteamStore.ParseDetails("""{"123":{"data":{"name":"Base","type":"game","is_free":true}}}""", 123);
        var info = dlc with { Free = parent.Free };
        Assert.Contains("a/123, free", FreeGamesCommand.Requirement(info, _ => false));
        Assert.Null(FreeGamesCommand.Requirement(info, id => id == new GameIdentifier(123, GameIdentifierType.App)));
        Assert.Contains("paid", FreeGamesCommand.Requirement(info with { Free = false }, _ => false));
    }

    [Fact]
    public void OldPackagesAndMatchingNumericIdsDoNotCount() {
        var app = new GameIdentifier(42, GameIdentifierType.App);
        var sub = new GameIdentifier(42, GameIdentifierType.Sub);
        HashSet<uint> before = [10];
        static bool Includes(uint package, uint id) => package == 10 && id == 42;
        Assert.False(FreeGamesCommand.IsOwned(app, [42], null, Includes));
        Assert.True(FreeGamesCommand.IsOwned(sub, [42], before, Includes));
        Assert.True(FreeGamesCommand.IsOwned(app, [10], null, Includes));
        Assert.False(FreeGamesCommand.IsOwned(app, [10, 42], before, Includes));
        Assert.True(FreeGamesCommand.IsOwned(app, [10], new HashSet<uint>(), Includes));
    }

    [Fact]
    public async Task OnlyVerifiedLicensesCount() {
        var app = new GameIdentifier(12, GameIdentifierType.App);
        var sub = new GameIdentifier(12, GameIdentifierType.Sub);
        int checks = 0;
        var verified = await FreeGamesCommand.Verify([app, sub], id => id == app && ++checks >= 2, default);
        Assert.Equal(app, Assert.Single(verified));
    }

    [Fact]
    public async Task LiveStore() {
        if (Environment.GetEnvironmentVariable("ASF_STORE_LIVE") != "1") return;
        var (games, sources) = await Combine([
            new(EListFreeGamesStrategy.Reddit, _ => throw new IOException("Forbidden")),
            new(EListFreeGamesStrategy.SteamStore, async ct => {
                var response = await SteamStore.Fetch(new(), ct);
                if (response.Failed > 0) throw new IOException();
                return response.Games;
            })
        ], default);
        Assert.Equal(EListFreeGamesStrategy.SteamStore, sources);
        output.WriteLine($"Steam pages successful, IDs: {string.Join(", ", games.Select(g => g.Identifier))}");
        Assert.Contains(games, g => g.IsFreeToPlay);
        var details = await SteamStore.Lookup(new GameIdentifier(844890, GameIdentifierType.App), default);
        Assert.Equal(552990U, details?.BaseId);
        output.WriteLine($"DLC: {details}");
    }
}
