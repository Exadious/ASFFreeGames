using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal static partial class SteamStore {
    private static bool Number(JsonElement obj, string property, out uint value) {
        value = 0;
        return obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(property, out var item)
            && item.ValueKind == JsonValueKind.Number && item.TryGetUInt32(out value);
    }

    private static bool Data(JsonElement root, uint id, out JsonElement data) {
        data = default;
        return id != 0 && root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(id.ToString(CultureInfo.InvariantCulture), out var node)
            && node.ValueKind == JsonValueKind.Object && node.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.True && node.TryGetProperty("data", out data)
            && data.ValueKind == JsonValueKind.Object;
    }

    // A free app or 100% discount alone does not identify a claimable package.
    internal static uint? FreePackage(string json, uint appId) {
        using var doc = JsonDocument.Parse(json);
        if (!Data(doc.RootElement, appId, out var app)
            || !Number(app, "steam_appid", out uint actual) || actual != appId
            || !app.TryGetProperty("packages", out var ids) || ids.ValueKind != JsonValueKind.Array
            || !app.TryGetProperty("package_groups", out var groups) || groups.ValueKind != JsonValueKind.Array) return null;
        HashSet<uint> free = [], rejected = [];
        foreach (var group in groups.EnumerateArray()) {
            if (group.ValueKind != JsonValueKind.Object || !group.TryGetProperty("subs", out var subs)
                || subs.ValueKind != JsonValueKind.Array) continue;
            foreach (var sub in subs.EnumerateArray()) {
                if (!Number(sub, "packageid", out uint id) || id == 0) continue;
                if (sub.TryGetProperty("is_free_license", out var flag) && flag.ValueKind == JsonValueKind.True
                    && Number(sub, "price_in_cents_with_discount", out uint price) && price == 0
                    && ids.EnumerateArray().Any(n => n.ValueKind == JsonValueKind.Number && n.TryGetUInt32(out uint key) && key == id))
                    free.Add(id);
                else rejected.Add(id);
            }
        }
        free.ExceptWith(rejected);
        return free.Count == 1 ? free.Single() : null;
    }

    internal static bool MatchesPackage(string json, uint packageId, uint appId) {
        using var doc = JsonDocument.Parse(json);
        return Data(doc.RootElement, packageId, out var package)
            && package.TryGetProperty("apps", out var apps) && apps.ValueKind == JsonValueKind.Array
            && apps.GetArrayLength() == 1 && Number(apps[0], "id", out uint actual) && actual == appId
            && (!package.TryGetProperty("price", out var price) || (Number(price, "final", out uint final) && final == 0));
    }

    internal static async Task<uint?> FindFreeSub(uint appId, CancellationToken token) {
        try {
            var json = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/appdetails?appids={appId}&l=english"), token).ConfigureAwait(false);
            return FreePackage(json, appId);
        } catch (Exception e) when (e is IOException or HttpRequestException or JsonException or OperationCanceledException) {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    internal static async Task<uint?> ResolveFreePackage(uint appId, CancellationToken token) {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(6));
        try {
            var app = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/appdetails?appids={appId}&l=english"), budget.Token).ConfigureAwait(false);
            if (FreePackage(app, appId) is not uint sub) return null;
            var package = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/packagedetails?packageids={sub}&l=english"), budget.Token).ConfigureAwait(false);
            return MatchesPackage(package, sub, appId) ? sub : null;
        } catch (Exception e) when (e is IOException or HttpRequestException or JsonException or OperationCanceledException) {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }
}
