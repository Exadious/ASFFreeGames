using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Maxisoft.ASF.HttpClientSimple;

namespace Maxisoft.ASF.Reddit;

internal static class RedditHelper {
	private const int MaxGameEntry = 1024;
	internal const string User = "ASFinfo";

	internal static async Task<IReadOnlyCollection<RedditGameEntry>> GetGames(SimpleHttpClient client, string? token, CancellationToken ct) {
		Uri uri = new(string.IsNullOrEmpty(token)
			? $"https://www.reddit.com/user/{User}/comments.json?sort=new&limit=25&raw_json=1"
			: $"https://oauth.reddit.com/user/{User}/comments?sort=new&limit=25&raw_json=1");
		Dictionary<string, string> headers = new() { ["Accept"] = "application/json" };
		if (!string.IsNullOrEmpty(token)) headers.Add("Authorization", "Bearer " + token);
		await using var response = await client.GetStreamAsync(uri, headers, ct).ConfigureAwait(false);
		if (!response.Response.IsSuccessStatusCode) {
			throw new RedditServerException("Reddit request failed", response.StatusCode) {
				RetryAfter = response.Response.Headers.RetryAfter?.Date ?? DateTimeOffset.UtcNow.Add(response.Response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(5))
			};
		}
		return ParseListing(await ParseJsonNode(response, ct).ConfigureAwait(false));
	}

	internal static IReadOnlyCollection<RedditGameEntry> ParseListing(JsonNode? node) =>
		node is JsonObject && node["data"] is JsonObject data && data["children"] is JsonArray children
			? LoadMessages(children) : throw new JsonException();

	internal static IReadOnlyCollection<RedditGameEntry> LoadMessages(JsonNode children) {
		Maxisoft.Utils.Collections.Dictionaries.OrderedDictionary<RedditGameEntry, EmptyStruct> games = new(new GameEntryIdentifierEqualityComparer());

		IReadOnlyCollection<RedditGameEntry> returnValue() {
			while (games.Count is > 0 and > MaxGameEntry) {
				games.RemoveAt(games.Count - 1);
			}

			return (IReadOnlyCollection<RedditGameEntry>) games.Keys;
		}

		// ReSharper disable once LoopCanBePartlyConvertedToQuery
		foreach (JsonNode? comment in (JsonArray) children) {
			JsonNode? commentData = comment?["data"];

			if (commentData is null) {
				continue;
			}

			long date;
			string text;

			try {
				text = commentData["body"]?.GetValue<string>() ?? string.Empty;

				try {
					date = checked((long) (commentData["created_utc"]?.GetValue<double>() ?? 0));
				}
				catch (Exception e) when (e is FormatException or InvalidOperationException) {
					date = 0;
				}

				if (!double.IsNormal(date) || (date <= 0)) {
					date = checked((long) (commentData["created"]?.GetValue<double>() ?? 0));
				}
			}
			catch (Exception e) when (e is FormatException or InvalidOperationException) {
				continue;
			}

			if (!double.IsNormal(date) || (date <= 0)) {
				continue;
			}

			MatchCollection matches = RedditHelperRegexes.Command().Matches(text);

			foreach (Match match in matches) {
				ERedditGameEntryKind kind = ERedditGameEntryKind.None;

				if (RedditHelperRegexes.IsPermanentlyFree().IsMatch(text)) {
					kind |= ERedditGameEntryKind.FreeToPlay;
				}

				if (RedditHelperRegexes.IsDlc().IsMatch(text)) {
					kind = ERedditGameEntryKind.Dlc;
				}

				foreach (Group matchGroup in match.Groups) {
					if (!matchGroup.Name.StartsWith("appid", StringComparison.InvariantCulture)) {
						continue;
					}

					foreach (Capture capture in matchGroup.Captures) {
						RedditGameEntry gameEntry = new(capture.Value, kind, date);

						try {
							games.Add(gameEntry, default(EmptyStruct));
						}
						catch (ArgumentException) { }

						if (games.Count >= MaxGameEntry) {
							return returnValue();
						}
					}
				}
			}
		}

		return returnValue();
	}

	internal static async Task<JsonNode?> ParseJsonNode(HttpStreamResponse stream, CancellationToken cancellationToken) {
		string data = await stream.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

		return JsonNode.Parse(data);
	}
}
