using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ASFFreeGames.ASFExtensions.Games;
using Maxisoft.ASF.ASFExtensions.Games;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal static partial class SteamStore {
    internal record Details(string Name, uint? BaseId, string? BaseName, bool? Free);

    internal static Details ParseDetails(string data, uint id) {
        using var doc = JsonDocument.Parse(data);
        var app = doc.RootElement.GetProperty(id.ToString(CultureInfo.InvariantCulture)).GetProperty("data");
        string title = app.GetProperty("name").GetString() ?? $"a/{id}";
        bool? free = app.TryGetProperty("is_free", out var flag) ? flag.GetBoolean() : null;
        if (free == true && (!app.TryGetProperty("type", out var type) || type.GetString() != "game"
            || (app.TryGetProperty("steam_appid", out var actual) && actual.GetUInt32() != id)
            || (app.TryGetProperty("price_overview", out var price) && price.TryGetProperty("final", out var final) && final.GetInt32() > 0)))
            free = null;
        if (app.TryGetProperty("fullgame", out var parent) && uint.TryParse(parent.GetProperty("appid").ToString(), out uint baseId) && baseId != 0 && baseId != id)
            return new(title, baseId, parent.TryGetProperty("name", out var name) ? name.GetString() : null, free);
        return new(title, null, null, free);
    }

    private static async Task<Details> ReadApp(uint id, CancellationToken token) {
        string json = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/appdetails?appids={id}&l=english"), token).ConfigureAwait(false);
        return ParseDetails(json, id);
    }

    internal static async Task<Details?> Lookup(GameIdentifier id, CancellationToken token) {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        Details? dlc = null;
        try {
            uint appId = checked((uint) id.Id);
            if (id.Type == GameIdentifierType.Sub) {
                string json = await Client.GetStringAsync(new Uri($"https://store.steampowered.com/api/packagedetails?packageids={appId}&l=english"), timeout.Token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var apps = doc.RootElement.GetProperty(appId.ToString(CultureInfo.InvariantCulture)).GetProperty("data").GetProperty("apps");
                if (apps.GetArrayLength() != 1) return null;
                appId = apps[0].GetProperty("id").GetUInt32();
            }
            var item = await ReadApp(appId, timeout.Token).ConfigureAwait(false);
            if (item.BaseId is not uint parent) return item with { Free = null };
            dlc = item with { Free = null };
            var game = await ReadApp(parent, timeout.Token).ConfigureAwait(false);
            return dlc with { Free = game.BaseId == null ? game.Free : null, BaseName = game.Name };
        } catch (Exception e) when (e is HttpRequestException or JsonException or IOException or InvalidOperationException or
            System.Collections.Generic.KeyNotFoundException or FormatException or OperationCanceledException) {
            token.ThrowIfCancellationRequested();
            return dlc;
        }
    }
}
