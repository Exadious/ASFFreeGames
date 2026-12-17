using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using Maxisoft.ASF.Reddit;
using Maxisoft.ASF.Redlib;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal sealed class SourceReport {
    private readonly ConcurrentQueue<(string Text, bool Warning)> lines = new();
    public void Add(string text, bool warning = false) => lines.Enqueue((text, warning));
    public override string ToString() => string.Join(Environment.NewLine, lines.Select(l => l.Text));

    public void Log() {
        foreach (var line in lines) {
            string text = "[FreeGames] " + line.Text;
            if (line.Warning) ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericWarning(text);
            else ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo(text);
        }
    }

    // Do not log request URLs, raw exception messages, headers, response bodies or proxy credentials.
    internal static string Error(Exception error) => error switch {
        RedditServerException e when (int)e.StatusCode >= 400 => $"HTTP {(int)e.StatusCode} {e.StatusCode}",
        HttpRequestException e when e.StatusCode.HasValue => $"HTTP {(int)e.StatusCode.Value} {e.StatusCode.Value}",
        HttpRequestException e => e.HttpRequestError.ToString(),
        OperationCanceledException or TimeoutException => "timeout",
        JsonException => "invalid JSON or unexpected response",
        RedlibDisabledException => "disabled in configuration",
        _ => error.GetType().Name
    };
}
