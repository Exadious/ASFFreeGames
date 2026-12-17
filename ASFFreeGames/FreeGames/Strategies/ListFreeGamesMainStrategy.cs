using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.HttpClientSimple;
using Maxisoft.ASF.Reddit;

namespace Maxisoft.ASF.FreeGames.Strategies;

public sealed class ListFreeGamesMainStrategy : IListFreeGamesStrategy {
    private readonly RedditListFreeGamesStrategy reddit = new();
    private readonly RedlibListFreeGamesStrategy redlib = new();
    private readonly SemaphoreSlim gate = new(1, 1);

    internal record Source(EListFreeGamesStrategy Name, Func<CancellationToken, Task<IReadOnlyCollection<RedditGameEntry>>> Read);

    public async Task<IReadOnlyCollection<RedditGameEntry>> GetGames([System.Diagnostics.CodeAnalysis.NotNull] ListFreeGamesContext context, CancellationToken cancellationToken) {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            List<Source> sources = [
                new(EListFreeGamesStrategy.SteamStore, async ct => {
                    var result = await SteamStore.Fetch(context.Options, ct).ConfigureAwait(false);
                    if (result.Failed > 0) context.Report.Add($"Steam: {result.Failed}/{result.Total} searches unavailable.", true);
                    return result.Games;
                })
            ];
            if (!context.SteamOnly) {
                sources.Add(new(EListFreeGamesStrategy.Reddit, ct => reddit.GetGames(context with {
                    Retry = 1, HttpClient = new Lazy<SimpleHttpClient>(context.HttpClientFactory.CreateForReddit)
                }, ct)));
                sources.Add(new(EListFreeGamesStrategy.Redlib, ct => redlib.GetGames(context with {
                    Retry = 1, HttpClient = new Lazy<SimpleHttpClient>(context.HttpClientFactory.CreateForRedlib)
                }, ct)));
            }
            var (games, successful) = await Combine(sources, cancellationToken, context.Report).ConfigureAwait(false);
            context.PreviousSucessfulStrategy = successful;
            return games;
        } finally {
            gate.Release();
            context.Report.Log();
        }
    }

    internal static async Task<(IReadOnlyCollection<RedditGameEntry>, EListFreeGamesStrategy)> Combine(
        IEnumerable<Source> sources, CancellationToken token, SourceReport? report = null) {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(12));
        async Task<(EListFreeGamesStrategy Name, IReadOnlyCollection<RedditGameEntry> Games)> Read(Source source) {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            try {
                var entries = await source.Read(budget.Token).ConfigureAwait(false);
                report?.Add($"{source.Name}: {entries.Count} entries in {timer.ElapsedMilliseconds} ms");
                return (source.Name, entries);
            } catch (Exception e) when (e is not OutOfMemoryException && !token.IsCancellationRequested) {
                report?.Add($"{source.Name}: {SourceReport.Error(e)} after {timer.ElapsedMilliseconds} ms", true);
                return (EListFreeGamesStrategy.None, Array.Empty<RedditGameEntry>());
            }
        }

        var pages = await Task.WhenAll(sources.Select(Read)).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var successful = pages.Aggregate(EListFreeGamesStrategy.None, (flags, page) => flags | page.Name);
        if (successful == EListFreeGamesStrategy.None) throw new IOException("No selected source responded.");
        Dictionary<GameIdentifier, RedditGameEntry> merged = new();
        foreach (var page in pages) {
            foreach (var offer in page.Games) {
                foreach (string part in offer.Identifier.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
                    if (!GameIdentifier.TryParse(part, out var id) || id.Id is <= 0 or > uint.MaxValue) continue;
                    long date = offer.Date > 10_000_000_000 ? offer.Date / 1000 : offer.Date;
                    // Keep the most restrictive filters and all source labels for duplicates.
                    merged.TryGetValue(id, out var prior);
                    merged[id] = new RedditGameEntry(id.ToString(), prior.Kind | offer.Kind, Math.Max(prior.Date, date)) {
                        Sources = prior.Sources | page.Name, Title = prior.Title ?? offer.Title
                    };
                }
            }
        }
        return (merged.Values.ToArray(), successful);
    }

    public void Dispose() {
        reddit.Dispose();
        redlib.Dispose();
        gate.Dispose();
    }
}
