using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using ASFFreeGames.ASFExtensions.Games;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;

namespace ASFFreeGames.Commands;

// One instance per bot and collection run. Direct package requests share the same deduplication set.
internal sealed class PackageRetry(ASFFreeGamesOptions options, HashSet<GameIdentifier> requested) {
    private readonly HashSet<uint> checkedApps = [];
    private readonly HashSet<GameIdentifier> sentPackages = [];
    internal bool ReservePackage(GameIdentifier sub) => !requested.Contains(sub) && sentPackages.Add(sub);
    internal bool AlreadyRetried(GameIdentifier id) => sentPackages.Contains(id);
    internal bool RateLimited { get; set; }
    internal const int MaxChecks = 10;

    internal static bool IsLimited(EResult result) =>
        result is EResult.RateLimitExceeded or EResult.LimitExceeded or EResult.AccountLimitExceeded;

    internal async Task<GameIdentifier?> TryPackage(GameIdentifier app, Func<GameIdentifier, bool> owned,
        Func<uint, CancellationToken, Task<uint?>> resolve,
        Func<uint, CancellationToken, Task<(EResult, EPurchaseResultDetail)>> request,
        Action<string> report, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if (RateLimited || app.Type != GameIdentifierType.App || app.Id is <= 0 or > uint.MaxValue
            || options.IsBlacklisted(app) || owned(app) || checkedApps.Count >= MaxChecks || !checkedApps.Add((uint)app.Id)) return null;
        if (await resolve((uint)app.Id, token).ConfigureAwait(false) is not uint sub || sub == 0) {
            report($"{app}: no unambiguous free package verified.");
            return null;
        }

        GameIdentifier package = new(sub, GameIdentifierType.Sub);
        token.ThrowIfCancellationRequested();
        if (owned(app) || owned(package) || options.IsBlacklisted(package) || options.IsBlacklisted(app)
            || !ReservePackage(package)) return null;
        // Never send a cart/purchase request, even if the public store data is stale.
        (EResult result, EPurchaseResultDetail detail) = await request(sub, token).ConfigureAwait(false);
        RateLimited = IsLimited(result) || detail == EPurchaseResultDetail.RateLimited;
        report($"{app}: retry via {package}: {result}/{detail}.");
        return package;
    }

    internal async Task<GameIdentifier?> Run(Bot bot, GameIdentifier app, StringBuilder? output, CancellationToken token) {
        if (!bot.IsConnectedAndLoggedOn || options.IsBlacklisted(bot)) return null;
        return await TryPackage(app, key => FreeGamesCommand.Owned(bot, key), SteamStore.ResolveFreePackage,
            (sub, ct) => bot.Actions.AddFreeLicensePackage(sub, ct),
            note => {
                output?.AppendLine(note);
                bot.ArchiLogger.LogGenericInfo($"[FreeGames] {note}");
            }, token).ConfigureAwait(false);
    }
}
