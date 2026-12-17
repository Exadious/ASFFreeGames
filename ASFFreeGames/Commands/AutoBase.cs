using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using ASFFreeGames.ASFExtensions.Games;
using ASFFreeGames.Configurations;
using Maxisoft.ASF.ASFExtensions.Games;
using Maxisoft.ASF.FreeGames.Strategies;
using SteamKit2;

namespace ASFFreeGames.Commands;

internal sealed partial class FreeGamesCommand {
    private string AutoBaseState => Options.AutoBase ? "on" : "off";

    private async Task<string?> AutoBaseCommand(Bot? bot, string[] args, int index, CancellationToken token) {
        if (args.Length == index) return FormatBotResponse(bot, $"AutoBase: {AutoBaseState} (all bots).");
        string value = args[index].ToUpperInvariant();
        if (args.Length != index + 1 || value is not ("ON" or "OFF"))
            return FormatBotResponse(bot, "Usage: freegames autobase [on|off]");
        if (Environment.GetEnvironmentVariable("FREEGAMES_AutoBase") != null)
            return FormatBotResponse(bot, "AutoBase is controlled by FREEGAMES_AutoBase.");
        bool previous = Options.AutoBase;
        Options.AutoBase = value == "ON";
        try {
            await SaveOptions(token).ConfigureAwait(false);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException) {
            Options.AutoBase = previous;
            return FormatBotResponse(bot, "Could not save AutoBase. Check config directory permissions.");
        }
        return FormatBotResponse(bot, $"AutoBase: {AutoBaseState} (all bots).");
    }

    internal enum BaseResult { Ready, Disabled, NotFree, Blocked, Unconfirmed, RateLimited }

    // Only the free-license endpoint is used. Even an OK result is insufficient until ASF sees ownership.
    internal static async Task<BaseResult> EnsureBase(
        SteamStore.Details? details, ASFFreeGamesOptions options, HashSet<GameIdentifier> requested,
        Func<GameIdentifier, bool> owns, Func<uint, Task<EResult>> claim,
        Func<GameIdentifier, CancellationToken, Task<bool>> confirm, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if (details?.BaseId is not uint parent || parent == 0) return BaseResult.Ready;
        GameIdentifier id = new(parent, GameIdentifierType.App);
        if (owns(id)) return BaseResult.Ready;
        if (!options.AutoBase || options.SkipDLC == true) return BaseResult.Disabled;
        if (details.Free != true) return BaseResult.NotFree;
        if (options.IsBlacklisted(id)) return BaseResult.Blocked;
        if (!requested.Add(id)) return BaseResult.Unconfirmed;
        EResult result = await claim(parent).ConfigureAwait(false);
        if (PackageRetry.IsLimited(result)) return BaseResult.RateLimited;
        if (result is EResult.AccessDenied or EResult.Banned or EResult.RegionLocked) return BaseResult.Blocked;
        if (result is not (EResult.OK or EResult.AlreadyOwned) && !owns(id)) return BaseResult.Unconfirmed;
        return await confirm(id, token).ConfigureAwait(false) ? BaseResult.Ready : BaseResult.Unconfirmed;
    }

    private static async Task<bool> WaitForBase(Bot bot, GameIdentifier id, CancellationToken token) {
        for (int attempt = 0; attempt < 10; attempt++) {
            if (!bot.IsConnectedAndLoggedOn) return false;
            if (Owned(bot, id)) return true;
            await Task.Delay(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
        }
        return bot.IsConnectedAndLoggedOn && Owned(bot, id);
    }
}
