using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using SteamKit2;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal static partial class SteamStore {
    internal static uint[] PackageApps(string json, uint sub) {
        using var doc = JsonDocument.Parse(json);
        if (!Data(doc.RootElement, sub, out var data) || !data.TryGetProperty("apps", out var apps)
            || apps.ValueKind != JsonValueKind.Array) return [];
        HashSet<uint> ids = [];
        foreach (var item in apps.EnumerateArray()) {
            if (!Number(item, "id", out uint id) || id == 0) return [];
            ids.Add(id);
        }
        return ids.ToArray();
    }

    internal static uint[] ProductApps(KeyValue product) =>
        product["appids"].Children.Select(child => uint.TryParse(child.Value, out uint id) ? id : 0u)
            .Where(id => id > 0).Distinct().ToArray();

    internal static async Task<uint[]> ResolveApps(Bot? bot, uint sub, Action<string> note, CancellationToken token, Action<Promotion>? observe = null) {
        token.ThrowIfCancellationRequested();
        if (sub == 0) return [];
        if (bot?.IsConnectedAndLoggedOn == true) {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(6000);
            try {
                var steam = bot.GetRequiredHandler<SteamApps>();
                var access = await steam.PICSGetAccessTokens(Array.Empty<uint>(), new uint[] { sub })
                    .ToTask().WaitAsync(timeout.Token).ConfigureAwait(false);
                access.PackageTokens.TryGetValue(sub, out var key);
                var result = await steam.PICSGetProductInfo([], [new SteamApps.PICSRequest(sub, key)])
                    .ToTask().WaitAsync(timeout.Token).ConfigureAwait(false);
                if (result.Results is null) throw new InvalidOperationException();
                foreach (var page in result.Results) {
                    if (!page.Packages.TryGetValue(sub, out var product)) continue;
                    observe?.Invoke(Promotion.Read(product.KeyValues));
                    var ids = ProductApps(product.KeyValues);
                    if (ids.Length > 0) {
                        note($"s/{sub}: Steam PICS");
                        return ids;
                    }
                }
                note($"s/{sub}: no app IDs from Steam PICS");
            } catch (Exception e) when (e is not OutOfMemoryException) {
                token.ThrowIfCancellationRequested();
                note($"s/{sub}: Steam PICS {SourceReport.Error(e)}");
            }
        }
        if (ArchiSteamFarm.Core.ASF.GlobalDatabase?.PackagesDataReadOnly.TryGetValue(sub, out var cached) == true
            && cached.AppIDs is { Count: > 0 }) {
            note($"s/{sub}: ASF cache");
            return cached.AppIDs.Where(id => id > 0).Distinct().ToArray();
        }
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(4000);
        try {
            var json = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/packagedetails?packageids={sub}&l=english"), budget.Token).ConfigureAwait(false);
            return PackageApps(json, sub);
        } catch (Exception e) when (e is not OutOfMemoryException) {
            token.ThrowIfCancellationRequested();
            note($"s/{sub}: Steam Store {SourceReport.Error(e)}");
            return [];
        }
    }
}
