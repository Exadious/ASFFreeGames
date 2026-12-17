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
using SteamKit2;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    internal static bool RetryByApp(EResult status, EPurchaseResultDetail detail) =>
        !PackageRetry.IsLimited(status) && status is not (EResult.RegionLocked or EResult.Banned)
        && (detail == EPurchaseResultDetail.InvalidPackage ||
            (detail == EPurchaseResultDetail.NoDetail && status is EResult.Fail or EResult.NoMatch or EResult.InvalidParam));

    internal static string Mapping(uint sub, IEnumerable<uint> ids) {
        string apps = string.Join(", ", ids.Select(id => $"a/{id}"));
        return $"s/{sub}: " + (apps.Length == 0 ? "no app IDs available from Steam." : apps);
    }

    private async Task<string> ShowApps(Bot? bot, string[] args, CancellationToken token) {
        if (args.Length != 3 || !uint.TryParse(args[2], out uint sub) || sub == 0)
            return FormatBotResponse(bot, "Usage: freegames apps <numeric PackageID>");
        StringBuilder text = new();
        var online = bot ?? Context.Bots.FirstOrDefault(b => b.IsConnectedAndLoggedOn && !Options.IsBlacklisted(b));
        Promotion window = default;
        var ids = await SteamStore.ResolveApps(online, sub, line => text.AppendLine(line), token, p => window = p).ConfigureAwait(false);
        var effective = window.WithHistory(sub);
        if (effective != window) text.AppendLine("Using archived promotion dates.");
        text.AppendLine(CheckWindow(online, effective) ?? (effective.End == 0 ? "Expiry unknown." : $"Ends {DateTimeOffset.FromUnixTimeSeconds(effective.End):u}"));
        text.AppendLine(Mapping(sub, ids)).Append("No licenses requested.");
        return FormatBotResponse(bot, text.ToString());
    }

    internal static IEnumerable<GameIdentifier> NewApps(IEnumerable<uint> ids, HashSet<string> listed,
        Func<GameIdentifier, bool> skip) {
        foreach (uint id in ids.Distinct()) {
            GameIdentifier app = new(id, GameIdentifierType.App);
            if (id > 0 && !listed.Contains(app.ToString()) && !skip(app)) yield return app;
        }
    }
}
