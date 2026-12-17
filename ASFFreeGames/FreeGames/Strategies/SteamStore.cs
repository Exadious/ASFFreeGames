using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.Reddit;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal static partial class SteamStore {
    [GeneratedRegex(@"<span class=""title"">([^<]+)</span>")]
    private static partial Regex TitleRegex();
    private static readonly HttpClient Client = new(new HttpClientHandler {
        AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = false, UseCookies = false
    }) { MaxResponseContentBufferSize = 2_000_000, Timeout = TimeSpan.FromSeconds(8) };

    private const string Search = "https://store.steampowered.com/search/results/?query&start=0&maxprice=free&infinite=1&l=english&";
    private static readonly Regex Row = new(@"<a\s+([^>]+)>(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    [GeneratedRegex("data-ds-appid=\"([1-9][0-9]{0,9})\"", RegexOptions.CultureInvariant)]
    private static partial Regex App();

    internal sealed record Result(IReadOnlyCollection<RedditGameEntry> Games, int Failed, int Total);

    internal static async Task<Result> Fetch(ASFFreeGamesOptions options, CancellationToken token,
        Func<Uri, CancellationToken, Task<string>>? download = null) {
        download ??= (uri, ct) => Client.GetStringAsync(uri, ct);
        List<(string Query, ERedditGameEntryKind Kind)> queries = [
            ("count=50&specials=1&category1=998", ERedditGameEntryKind.None)
        ];
        if (options.SkipDLC != true) queries.Add(("count=50&specials=1&category1=21", ERedditGameEntryKind.Dlc));
        if (options.SkipFreeToPlay != true) queries.Add(("count=5&sort_by=Released_DESC&category1=998", ERedditGameEntryKind.FreeToPlay));

        async Task<List<RedditGameEntry>?> Load((string Query, ERedditGameEntryKind Kind) page) {
            try {
                string json = await download(new Uri(Search + page.Query), token).ConfigureAwait(false);
                return Parse(json, page.Kind);
            } catch (Exception e) when (e is HttpRequestException or IOException or JsonException or RegexMatchTimeoutException or OperationCanceledException) {
                token.ThrowIfCancellationRequested();
                return null;
            }
        }

        var pages = await Task.WhenAll(queries.Select(Load)).ConfigureAwait(false);
        int failed = pages.Count(p => p == null);
        if (failed == pages.Length) throw new IOException("Steam Store search unavailable or invalid response.");
        return new Result(pages.OfType<List<RedditGameEntry>>().SelectMany(p => p).DistinctBy(g => g.Identifier).ToArray(), failed, pages.Length);
    }

    internal static List<RedditGameEntry> Parse(string json, ERedditGameEntryKind kind) {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("total_count", out var count)
            || count.ValueKind != JsonValueKind.Number || !count.TryGetInt32(out int total) || total < 0
            || !root.TryGetProperty("results_html", out var html) || html.ValueKind != JsonValueKind.String)
            throw new JsonException("Unexpected Steam search response.");
        List<RedditGameEntry> games = [];
        if (total == 0) return games;
        bool recognized = false;
        foreach (Match row in Row.Matches(html.GetString()!)) {
            string attrs = row.Groups[1].Value;
            string body = row.Groups[2].Value;
            Match match = App().Match(attrs);
            if (!match.Success || !uint.TryParse(match.Groups[1].Value, out uint id)
                || !attrs.Contains($"data-ds-itemkey=\"App_{id}\"", StringComparison.Ordinal)) continue;
            recognized = true;
            if (!body.Contains("data-price-final=\"0\"", StringComparison.Ordinal)) continue;
            if (kind == ERedditGameEntryKind.FreeToPlay) {
                if (!body.Contains("discount_final_price free\"", StringComparison.Ordinal)) continue;
            } else if (!body.Contains("data-discount=\"100\"", StringComparison.Ordinal)) continue;
            games.Add(new RedditGameEntry($"a/{id}", kind, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) {
                Title = WebUtility.HtmlDecode(TitleRegex().Match(body).Groups[1].Value)
            });
            if (games.Count >= (kind == ERedditGameEntryKind.FreeToPlay ? 5 : 50)) break;
        }
        if (!recognized) throw new JsonException("Unrecognized Steam result rows.");
        return games;
    }
}
