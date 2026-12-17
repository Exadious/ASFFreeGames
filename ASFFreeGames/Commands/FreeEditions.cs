using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    internal record Edition(uint Sub, uint[] Apps, Promotion Window);
    internal record Plan(uint Base, Edition Dlc, Edition? Starter) {
        public override string ToString() => Starter == null
            ? $"free package s/{Dlc.Sub} includes base a/{Base}"
            : $"free base s/{Starter.Sub} then DLC s/{Dlc.Sub}";
    }

    internal static Plan? SelectPlan(uint app, uint parent, Edition? dlc, Edition? starter) {
        if (app == parent || app == 0 || parent == 0 || dlc == null || !dlc.Apps.Contains(app)) return null;
        if (dlc.Apps.Length == 2 && dlc.Apps.Contains(parent)) return new(parent, dlc, null);
        if (dlc.Apps.Length != 1 || starter == null || starter.Sub == dlc.Sub ||
            starter.Apps.Length != 1 || starter.Apps[0] != parent) return null;
        return new(parent, dlc, starter);
    }

    private async Task<Plan?> FindPlan(Bot bot, GameIdentifier id, SteamStore.Details? info, CancellationToken token) {
        if (!Options.AutoBase || Options.SkipDLC == true || id.Type != GameIdentifierType.App ||
            info?.BaseId is not uint parent || info.Free == true || !bot.IsConnectedAndLoggedOn ||
            Options.IsBlacklisted(bot) || Options.IsBlacklisted(id) || Options.IsBlacklisted(new GameIdentifier(parent, GameIdentifierType.App))) return null;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(10000);
        async Task<Edition?> Read(uint app) {
            if (await SteamStore.FindFreeSub(app, budget.Token).ConfigureAwait(false) is not uint sub ||
                Options.IsBlacklisted(new GameIdentifier(sub, GameIdentifierType.Sub))) return null;
            Promotion window = default;
            var ids = await SteamStore.ResolveApps(bot, sub, line => bot.ArchiLogger.LogGenericInfo($"[FreeGames] {line}"),
                budget.Token, p => window = p).ConfigureAwait(false);
            window = window.WithHistory(sub);
            return CheckWindow(bot, window) == null ? new(sub, ids, window) : null;
        }
        try {
            var dlc = await Read((uint)id.Id).ConfigureAwait(false);
            if (dlc == null) return null;
            var starter = dlc.Apps.Length == 1 ? await Read(parent).ConfigureAwait(false) : null;
            return SelectPlan((uint)id.Id, parent, dlc, starter);
        } catch (OperationCanceledException) when (!token.IsCancellationRequested) {
            bot.ArchiLogger.LogGenericWarning($"[FreeGames] {id}: free edition lookup timed out.");
            return null;
        }
    }

    private async Task ApplyPlan(Bot bot, Plan plan, GameIdentifier target, HashSet<GameIdentifier> requested,
        PackageRetry retry, Action<string> report, CancellationToken token) {
        GameIdentifier parent = new(plan.Base, GameIdentifierType.App);
        async Task<bool> Send(Edition offer, GameIdentifier expected) {
            token.ThrowIfCancellationRequested();
            GameIdentifier sub = new(offer.Sub, GameIdentifierType.Sub);
            if (Owned(bot, expected)) return true;
            if (!bot.IsConnectedAndLoggedOn || !Options.AutoBase || Options.SkipDLC == true || Options.IsBlacklisted(bot)
                || Options.IsBlacklisted(sub) || Options.IsBlacklisted(target) || Options.IsBlacklisted(parent)
                || CheckWindow(bot, offer.Window) != null || retry.RateLimited) return false;
            if (!Owned(bot, sub) && retry.ReservePackage(sub)) {
                requested.Add(expected);
                if (plan.Starter == null) requested.Add(parent);
                var (result, detail) = await bot.Actions.AddFreeLicensePackage(offer.Sub, token).ConfigureAwait(false);
                report($"{sub}: {result}/{detail}");
                retry.RateLimited = PackageRetry.IsLimited(result) || detail == EPurchaseResultDetail.RateLimited;
                if (retry.RateLimited || result is not (EResult.OK or EResult.AlreadyOwned)) return false;
            }
            return await WaitForBase(bot, expected, token).ConfigureAwait(false);
        }
        report($"{target}: {plan}");
        if (plan.Starter != null && !await Send(plan.Starter, parent).ConfigureAwait(false)) {
            report($"{parent}: starter not confirmed, skipping DLC.");
            return;
        }
        await Send(plan.Dlc, target).ConfigureAwait(false);
    }
}
