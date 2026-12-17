using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maxisoft.ASF.Reddit;
using Maxisoft.ASF.Redlib;
using Maxisoft.ASF.Redlib.Html;
using Maxisoft.ASF.Redlib.Instances;

namespace Maxisoft.ASF.FreeGames.Strategies;

public sealed class RedlibListFreeGamesStrategy : IListFreeGamesStrategy {
    private readonly CachedRedlibInstanceListStorage cache = new([], DateTimeOffset.MinValue);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> paused = new();
    private string? lastHost;
    private static readonly string[] preferred = ["redlib.tiekoetter.com", "redlib.reallyaweso.me", "redlib.hbubli.cc", "redlib.utilibre.org", "reddit.jeremyh.xyz"];

    public void Dispose() { }

    internal static string EmptyReason(string html) {
        if (string.IsNullOrWhiteSpace(html)) return "empty response";
        string[] markers = ["anubis", "making sure you", "captcha", "checking your browser", "just a moment", "not a bot", "verify you are human"];
        if (markers.Any(m => html.Contains(m, StringComparison.OrdinalIgnoreCase))) return "bot challenge";
        return html.Contains("addlicense", StringComparison.OrdinalIgnoreCase)
            ? "unrecognized command markup" : "no addlicense commands";
    }

    public async Task<IReadOnlyCollection<RedditGameEntry>> GetGames([NotNull] ListFreeGamesContext context, CancellationToken cancellationToken) {
        List<Uri> instances;
        using var directory = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        directory.CancelAfter(3000);
        try {
            instances = await new CachedRedlibInstanceList(context.Options, cache)
                .ListInstances(context.HttpClientFactory.CreateForGithub(), directory.Token).ConfigureAwait(false);
        } catch (Exception e) when (e is not (RedlibDisabledException or OutOfMemoryException) && !cancellationToken.IsCancellationRequested) {
            context.Report.Add($"Redlib directory: {SourceReport.Error(e)}", true);
            if (context.Options.RedlibInstanceUrl != new ASFFreeGames.Configurations.ASFFreeGamesOptions().RedlibInstanceUrl) throw;
            instances = await RedlibInstanceList.ListFromEmbedded(cancellationToken).ConfigureAwait(false);
            context.Report.Add("Redlib: using bundled directory");
        }

        int Rank(Uri uri) {
            if (uri.Host == lastHost) return -1;
            int index = Array.IndexOf(preferred, uri.Host);
            return index >= 0 ? index : preferred.Length;
        }
        var hosts = instances.DistinctBy(u => u.Host).OrderBy(Rank).ToArray();
        var available = hosts.Where(u => !paused.TryGetValue(u.Host, out var end) || end <= DateTimeOffset.UtcNow).ToArray();
        if (available.Length < hosts.Length) context.Report.Add($"Redlib: {hosts.Length - available.Length} hosts cooling down");
        int offset = 0;
        while (offset < available.Length) {
            int size = offset == 0 ? 1 : 3;
            var results = await Task.WhenAll(available.Skip(offset).Take(size).Select(Read)).ConfigureAwait(false);
            for (int i = 0; i < results.Length; i++) {
                if (results[i].Length == 0) continue;
                lastHost = available[offset + i].Host;
                context.Report.Add($"Redlib: selected {lastHost}");
                return results[i];
            }
            offset += size;
        }
        throw new InvalidDataException("No usable Redlib page");

        async Task<RedditGameEntry[]> Read(Uri host) {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(3000);
            var until = DateTimeOffset.UtcNow.AddMinutes(2);
            try {
                Uri url = new(host, $"/user/{RedditHelper.User}?sort=new");
                await using var response = await context.HttpClient.Value.GetStreamAsync(url, cancellationToken: timeout.Token).ConfigureAwait(false);
                var retry = response.Response.Headers.RetryAfter;
                if (retry != null) until = retry.Date ?? DateTimeOffset.UtcNow.Add(retry.Delta ?? TimeSpan.FromMinutes(5));
                response.Response.EnsureSuccessStatusCode();
                string html = await response.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                var entries = RedlibHtmlParser.ParseGamesFromHtml(html);
                if (entries.Count > 0) {
                    long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    return entries.Select(entry => entry.ToRedditGameEntry(now)).ToArray();
                }
                context.Report.Add($"Redlib {host.Host}: HTTP {(int)response.StatusCode}, {EmptyReason(html)}", true);
            } catch (Exception e) when (e is not OutOfMemoryException && !cancellationToken.IsCancellationRequested) {
                context.Report.Add($"Redlib {host.Host}: {SourceReport.Error(e)}", true);
            }
            paused[host.Host] = until;
            return [];
        }
    }
}
