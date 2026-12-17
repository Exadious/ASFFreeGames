using System;
using System.Collections.Generic;
using System.Linq;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.Reddit;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    internal record OfferGroup(RedditGameEntry Display, RedditGameEntry[] Routes, bool Owned);
    internal record Inventory(OfferGroup[] Groups, int Found, int Expired, int Excluded, int Duplicates) {
        internal string Summary(int blocked, bool online) {
            int owned = Groups.Count(g => g.Owned);
            string state = online ? $"{owned} owned, {blocked} blocked, {Groups.Length - owned - blocked} eligible to try"
                : "ownership and eligibility unknown (offline)";
            return $"{Found} IDs after filters, {Expired} expired, {Excluded} excluded, {Duplicates} duplicates | {Groups.Length} offers: {state}";
        }
    }

    // Only a verified single-app mapping establishes an alias. Bundles remain separate.
    internal static Inventory BuildInventory(IReadOnlyCollection<RedditGameEntry> entries,
        Dictionary<uint, (Promotion Window, uint[] Apps)> promos, Func<GameIdentifier, bool> owns,
        long now, Action<string> note) {
        Dictionary<GameIdentifier, List<RedditGameEntry>> groups = [];
        int expired = 0, excluded = 0, duplicates = 0;
        foreach (var entry in entries) {
            if (!GameIdentifier.TryParse(entry.Identifier, out var key)) { excluded++; continue; }
            if (key.Type == GameIdentifierType.Sub && promos.TryGetValue((uint)key.Id, out var data)) {
                if (data.Window.Skip(now, app => owns(new(app, GameIdentifierType.App))) is string reason) {
                    if (data.Window.End > 0 && now >= data.Window.End) expired++;
                    else excluded++;
                    note($"{key}: skipped, {reason}.");
                    continue;
                }
                if (data.Apps is [> 0]) key = new(data.Apps[0], GameIdentifierType.App);
            }
            if (!groups.TryGetValue(key, out var routes)) groups.Add(key, routes = []);
            else duplicates++;
            routes.Add(entry);
        }
        var result = groups.Select(pair => {
            var routes = pair.Value.OrderByDescending(g => g.Identifier == pair.Key.ToString()).ToArray();
            var display = routes.Aggregate((a,b) => a with {
                Kind = a.Kind | b.Kind, Sources = a.Sources | b.Sources, Title = a.Title ?? b.Title
            });
            bool owned = owns(pair.Key) || routes.Any(g => GameIdentifier.TryParse(g.Identifier, out var id) && owns(id));
            return new OfferGroup(display, routes, owned);
        }).ToArray();
        return new(result, entries.Count, expired, excluded, duplicates);
    }
}
