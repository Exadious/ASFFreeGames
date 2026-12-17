using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    internal static string GrantMessage(uint id, EResult status, IReadOnlyCollection<uint>? apps, IReadOnlyCollection<uint>? packages) {
        string FormatIds(IReadOnlyCollection<uint>? ids) => ids switch {
            null => "unavailable", { Count: 0 } => "none", _ => string.Join(",", ids)
        };
        string outcome = apps?.Contains(id) == true ? "requested app granted"
            : packages?.Count > 0 ? "checking package ownership"
            : apps?.Count > 0 ? "different app returned"
            : apps == null || packages == null ? "grant data incomplete" : "no grants";
        return $"a/{id}: {status}, granted apps [{FormatIds(apps)}], packages [{FormatIds(packages)}], {outcome}";
    }

    private static async Task<EResult> ClaimApp(Bot bot, uint id, Action<string> report) {
        var (status, apps, packages) = await bot.Actions.AddFreeLicenseApp(id).ConfigureAwait(false);
        report(GrantMessage(id, status, apps, packages));
        return status;
    }

    private static string? CheckWindow(Bot? bot, Promotion promotion) =>
        promotion.Skip(DateTimeOffset.UtcNow.ToUnixTimeSeconds(), id =>
            bot?.IsConnectedAndLoggedOn == true && Owned(bot, new(id, Maxisoft.ASF.ASFExtensions.Games.GameIdentifierType.App)));
}
