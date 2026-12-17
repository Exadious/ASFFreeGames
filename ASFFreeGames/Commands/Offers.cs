using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.Reddit;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    internal static bool Owned(Bot bot, GameIdentifier id, IReadOnlySet<uint>? before = null) {
        var licenses = bot.OwnedPackages;
        var packages = ArchiSteamFarm.Core.ASF.GlobalDatabase?.PackagesDataReadOnly;
        return IsOwned(id, licenses.Keys, before, (key, app) => packages != null && packages.TryGetValue(key, out var data) && data.AppIDs?.Contains(app) == true);
    }

    internal static bool IsOwned(GameIdentifier id, IEnumerable<uint> licenses, IReadOnlySet<uint>? before, Func<uint, uint, bool> includes) {
        uint number = checked((uint)id.Id);
        if (id.Type == GameIdentifierType.Sub) return licenses.Contains(number) && before?.Contains(number) != true;
        return licenses.Any(key => before?.Contains(key) != true && includes(key, number));
    }

    private bool Eligible(RedditGameEntry entry) =>
        !(entry.IsFreeToPlay && Options.SkipFreeToPlay == true) && !(entry.IsForDlc && Options.SkipDLC == true)
        && GameIdentifier.TryParse(entry.Identifier, out var id) && !Options.IsBlacklisted(id);

    internal static string? Requirement(SteamStore.Details? info, Func<GameIdentifier, bool> owned) {
        if (info?.BaseId is not uint parent || owned(new GameIdentifier(parent, GameIdentifierType.App))) return null;
        string cost = info.Free switch { true => "free", false => "paid", _ => "price unknown" };
        return $"requires missing base game {info.BaseName} (a/{parent}, {cost})";
    }

    private static async Task<Dictionary<string, SteamStore.Details?>> Describe(IEnumerable<RedditGameEntry> games, Dictionary<uint, (Promotion Window, uint[] Apps)> promos, CancellationToken token) {
        var result = new System.Collections.Concurrent.ConcurrentDictionary<string, SteamStore.Details>();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(10));
        var dlcs = games.Where(g => g.IsForDlc || string.IsNullOrWhiteSpace(g.Title)).OrderByDescending(g => g.IsForDlc).Take(30);
        try {
            await Parallel.ForEachAsync(dlcs, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = budget.Token },
                async (g, ct) => {
                    if (!GameIdentifier.TryParse(g.Identifier, out var id)) return;
                    if (id.Type == GameIdentifierType.Sub && promos.TryGetValue((uint)id.Id, out var promo) && promo.Apps is [> 0])
                        id = new(promo.Apps[0], GameIdentifierType.App);
                    if (await SteamStore.Lookup(id, ct).ConfigureAwait(false) is { } info)
                        result[g.Identifier] = info;
                }).ConfigureAwait(false);
        } catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return result.ToDictionary(k => k.Key, k => (SteamStore.Details?)k.Value);
    }

    // One shared wait for delayed Steam license notifications, including localized ASF responses.
    internal static async Task<HashSet<GameIdentifier>> Verify(IEnumerable<GameIdentifier> requested,
        Func<GameIdentifier, bool> owned, CancellationToken token) {
        HashSet<GameIdentifier> pending = requested.ToHashSet();
        HashSet<GameIdentifier> verified = [];
        for (int attempt = 0; attempt < 5 && pending.Count > 0; attempt++) {
            if (attempt > 0) await Task.Delay(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
            verified.UnionWith(pending.Where(owned));
            pending.ExceptWith(verified);
        }
        return verified;
    }
}
