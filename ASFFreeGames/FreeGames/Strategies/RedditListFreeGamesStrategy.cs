using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Maxisoft.ASF.Reddit;

// ReSharper disable once CheckNamespace
namespace Maxisoft.ASF.FreeGames.Strategies;

[SuppressMessage("ReSharper", "RedundantNullableFlowAttribute")]
public sealed class RedditListFreeGamesStrategy : IListFreeGamesStrategy {
	private RedditServerException? blocked;
	public void Dispose() { }

	public async Task<IReadOnlyCollection<RedditGameEntry>> GetGames([NotNull] ListFreeGamesContext context, CancellationToken cancellationToken) {
		cancellationToken.ThrowIfCancellationRequested();

		string? token = Environment.GetEnvironmentVariable("FREEGAMES_REDDIT_ACCESS_TOKEN")?.Trim();
		context.Report.Add(string.IsNullOrEmpty(token) ? "Reddit: anonymous (403 may require OAuth)" : "Reddit: OAuth");
		if (blocked is { } previous && previous.RetryAfter > DateTimeOffset.UtcNow) {
			context.Report.Add($"Reddit: paused until {previous.RetryAfter:u}");
			throw previous;
		}
		try {
			return await RedditHelper.GetGames(context.HttpClient.Value, token, cancellationToken).ConfigureAwait(false);
		} catch (RedditServerException e) when ((int)e.StatusCode is 403 or 429 or 401) {
			blocked = e;
			throw;
		}
	}
}
