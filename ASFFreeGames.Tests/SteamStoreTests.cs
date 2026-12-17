using System;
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
    public async Task PrimarySuccessAndCallerCancellationDoNotInvokeFallback() {
        var entries = SteamStore.Parse(Page(), ERedditGameEntryKind.None);
        var result = await ListFreeGamesMainStrategy.WithFallback(
            _ => Task.FromResult<System.Collections.Generic.IReadOnlyCollection<RedditGameEntry>>(entries),
            _ => throw new InvalidOperationException(), default);
        Assert.Same(entries, result);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ListFreeGamesMainStrategy.WithFallback(
            _ => throw new OperationCanceledException(), _ => throw new InvalidOperationException(), new CancellationToken(true)));
    }

    [Fact]
    public async Task LiveStore() {
        if (Environment.GetEnvironmentVariable("ASF_STORE_LIVE") != "1") return;
        var games = await ListFreeGamesMainStrategy.WithFallback(
            _ => throw new AggregateException(new System.Net.Http.HttpRequestException("Forbidden")),
            async ct => {
                var response = await SteamStore.Fetch(new(), ct);
                Assert.Equal(0, response.Failed);
                return response.Games;
            }, default);
        output.WriteLine($"Steam pages all successful, IDs: {string.Join(", ", games.Select(g => g.Identifier))}");
        Assert.Contains(games, g => g.IsFreeToPlay);
    }
}
