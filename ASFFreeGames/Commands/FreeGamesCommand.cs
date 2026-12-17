using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ArchiSteamFarm.Steam;
using ASFFreeGames.ASFExtensions.Bot;
using ASFFreeGames.ASFExtensions.Games;
using ASFFreeGames.Configurations;
using Maxisoft.ASF;
using Maxisoft.ASF.ASFExtensions;
using Maxisoft.ASF.Configurations;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.HttpClientSimple;
using Maxisoft.ASF.Reddit;
using Maxisoft.ASF.Utils;
using SteamKit2;
using Maxisoft.ASF.ASFExtensions.Games;

namespace ASFFreeGames.Commands {
	// Implement the IBotCommand interface
	internal sealed partial class FreeGamesCommand(ASFFreeGamesOptions options) : IBotCommand, IDisposable {
		public void Dispose() {
			Strategy.Dispose();

			if (HttpFactory.IsValueCreated) {
				HttpFactory.Value.Dispose();
			}

			SemaphoreSlim?.Dispose();
		}

		internal const string SaveOptionsInternalCommandString = "_SAVEOPTIONS";
		internal const string CollectInternalCommandString = "_COLLECT";

		private static PluginContext Context => ASFFreeGamesPlugin.Context;

		// Declare a private field for the plugin options instance
		private ASFFreeGamesOptions Options = options ?? throw new ArgumentNullException(nameof(options));

		private readonly Lazy<SimpleHttpClientFactory> HttpFactory = new(() => new SimpleHttpClientFactory(options));

		public IListFreeGamesStrategy Strategy { get; internal set; } = new ListFreeGamesMainStrategy();
		public EListFreeGamesStrategy PreviousSucessfulStrategy { get; private set; } = EListFreeGamesStrategy.Reddit | EListFreeGamesStrategy.Redlib;

		// Define a constructor that takes an plugin options instance as a parameter

		/// <inheritdoc />
		/// <summary>
		/// Executes the FREEGAMES command, which allows the user to collect free games from a Reddit list or set or reload the plugin options.
		/// </summary>
		/// <param name="bot">The bot instance that received the command.</param>
		/// <param name="message">The message that contains the command.</param>
		/// <param name="args">The arguments of the command.</param>
		/// <param name="steamID">The SteamID of the user who sent the command.</param>
		/// <param name="cancellationToken"></param>
		/// <returns>A string response that indicates the result of the command execution.</returns>
		public async Task<string?> Execute(Bot? bot, string message, string[] args, ulong steamID = 0, CancellationToken cancellationToken = default) {
			if (args.Length >= 2) {
				switch (args[1].ToUpperInvariant()) {
					case "AUTOBASE":
						return await AutoBaseCommand(bot, args, 2, cancellationToken).ConfigureAwait(false);
					case "APPS":
						return await ShowApps(bot, args, cancellationToken).ConfigureAwait(false);
					case "PACKAGE":
						if (args.Length != 3 || !uint.TryParse(args[2], out uint appId) || appId == 0)
							return FormatBotResponse(bot, "Usage: freegames package <numeric AppID>");
						uint? sub = await SteamStore.ResolveFreePackage(appId, cancellationToken).ConfigureAwait(false);
						return FormatBotResponse(bot, sub.HasValue
							? $"a/{appId}: free package s/{sub}. No license requested."
							: $"a/{appId}: no unique free package verified. No license requested.");
					case "SOURCES":
					case "LIST":
					case "STEAM":
						return await HandleCollectCommand(bot, args[1].ToUpperInvariant(), cancellationToken).ConfigureAwait(false);
					case "STATUS":
						try {
							var result = await SteamStore.Fetch(Options, cancellationToken).ConfigureAwait(false);
							return FormatBotResponse(bot, $"AutoBase: {AutoBaseState}. Steam Store: {result.Total - result.Failed}/{result.Total} searches OK, {result.Games.Count} candidates. No licenses requested.");
						} catch (IOException e) {
							return FormatBotResponse(bot, e.Message);
						}
					case "SET":
						return await HandleSetCommand(bot, args, cancellationToken).ConfigureAwait(false);
					case "RELOAD":
						return await HandleReloadCommand(bot).ConfigureAwait(false);
					case SaveOptionsInternalCommandString:
						return await HandleInternalSaveOptionsCommand(bot, cancellationToken).ConfigureAwait(false);
					case CollectInternalCommandString:
						return await HandleInternalCollectCommand(bot, args, cancellationToken).ConfigureAwait(false);
					default:
						return FormatBotResponse(bot, "Unknown FreeGames option. Use list, status, package, steam, autobase, set or reload.");
				}
			}

			return await HandleCollectCommand(bot, "ALL", cancellationToken).ConfigureAwait(false);
		}

		private static string FormatBotResponse(Bot? bot, string resp) => IBotCommand.FormatBotResponse(bot, resp);

		private async Task<string?> HandleSetCommand(Bot? bot, string[] args, CancellationToken cancellationToken) {
			using CancellationTokenSource cts = CreateLinkedTokenSource(cancellationToken);
			cancellationToken = cts.Token;

			if (args.Length >= 3) {
				switch (args[2].ToUpperInvariant()) {
					case "AUTOBASE":
						return await AutoBaseCommand(bot, args, 3, cancellationToken).ConfigureAwait(false);
					case "VERBOSE":
						Options.VerboseLog = true;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, "Verbosity on");
					case "NOVERBOSE":
						Options.VerboseLog = false;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, "Verbosity off");
					case "F2P":
					case "FREETOPLAY":
					case "NOSKIPFREETOPLAY":
						Options.SkipFreeToPlay = false;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, $"{ASFFreeGamesPlugin.StaticName} is going to collect f2p games");
					case "NOF2P":
					case "NOFREETOPLAY":
					case "SKIPFREETOPLAY":
						Options.SkipFreeToPlay = true;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, $"{ASFFreeGamesPlugin.StaticName} is now skipping f2p games");
					case "DLC":
					case "NOSKIPDLC":
						Options.SkipDLC = false;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, $"{ASFFreeGamesPlugin.StaticName} is going to collect dlc");
					case "NODLC":
					case "SKIPDLC":
						Options.SkipDLC = true;
						await SaveOptions(cancellationToken).ConfigureAwait(false);

						return FormatBotResponse(bot, $"{ASFFreeGamesPlugin.StaticName} is now skipping dlc");

					default:
						return FormatBotResponse(bot, $"Unknown \"{args[2]}\" variable to set");
				}
			}

			return null;
		}

		/// <summary>
		/// Creates a linked cancellation token source from the given cancellation token and the Context cancellation token.
		/// </summary>
		/// <param name="cancellationToken">The cancellation token to link.</param>
		/// <returns>A CancellationTokenSource that is linked to both tokens.</returns>
		private static CancellationTokenSource CreateLinkedTokenSource(CancellationToken cancellationToken) => Context.Valid ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, Context.CancellationToken) : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		private Task<string?> HandleReloadCommand(Bot? bot) {
			ASFFreeGamesOptionsLoader.Bind(ref Options);

			return Task.FromResult(FormatBotResponse(bot, $"Reloaded {ASFFreeGamesPlugin.StaticName} options"))!;
		}

		private async Task<string?> HandleCollectCommand(Bot? bot, string mode, CancellationToken token) {
			StringBuilder output = new();
			int collected = await CollectGames(bot is not null ? [bot] : Context.Bots.ToArray(), ECollectGameRequestSource.RequestedByUser, mode, output, token).ConfigureAwait(false);
			if (collected == -2) return FormatBotResponse(bot, "Another FreeGames request is running. Please retry.");
			if (collected < 0 && mode != "SOURCES") return FormatBotResponse(bot, "Selected sources unavailable. Check ASF logs.");
			if (mode is not ("LIST" or "SOURCES")) output.Append(System.Globalization.CultureInfo.InvariantCulture, $"Verified {collected} new license(s).");
			return FormatBotResponse(bot, output.ToString().Trim());
		}

		private async ValueTask<string?> HandleInternalSaveOptionsCommand(Bot? bot, CancellationToken cancellationToken) {
			await SaveOptions(cancellationToken).ConfigureAwait(false);

			return null;
		}

		private async ValueTask<string?> HandleInternalCollectCommand(Bot? bot, string[] args, CancellationToken cancellationToken) {
			Dictionary<string, Bot> botMap = Context.Bots.ToDictionary(static b => b.BotName.Trim(), static b => b, StringComparer.InvariantCultureIgnoreCase);

			List<Bot> bots = [];

			for (int i = 2; i < args.Length; i++) {
				string botName = args[i].Trim();

				// ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
				if (botMap.TryGetValue(botName, out Bot? savedBot) && savedBot is not null) {
					bots.Add(savedBot);
				}
			}

			if (bots.Count == 0) {
				if (bot is null) {
					return null;
				}

				bots = [bot];
			}

			int collected = await CollectGames(bots, ECollectGameRequestSource.Scheduled, cancellationToken: cancellationToken).ConfigureAwait(false);

			if (collected < 0) return FormatBotResponse(bot, "Reddit, Redlib and Steam Store unavailable. Check ASF logs.");
			return FormatBotResponse(bot, $"Collected a total of {collected} free game(s)" + (bots.Count > 1 ? $" on {bots.Count} bots" : $" on {bots.FirstOrDefault()?.BotName}"));
		}

		private async Task SaveOptions(CancellationToken cancellationToken) {
			using CancellationTokenSource cts = CreateLinkedTokenSource(cancellationToken);
			cancellationToken = cts.Token;
			cts.CancelAfter(10_000);
			await ASFFreeGamesOptionsLoader.Save(Options, cancellationToken).ConfigureAwait(false);
		}

		private SemaphoreSlim? SemaphoreSlim;
		private readonly object LockObject = new();
		private readonly HashSet<GameIdentifier> PreviouslySeenAppIds = new();

		private const int DayInSeconds = 24 * 60 * 60;
		private static readonly Lazy<Regex> InvalidAppPurchaseRegex = new(BuildInvalidAppPurchaseRegex);

		private static readonly EPurchaseResultDetail[] InvalidAppPurchaseCodes = { EPurchaseResultDetail.AlreadyPurchased, EPurchaseResultDetail.RegionNotSupported, EPurchaseResultDetail.InvalidPackage, EPurchaseResultDetail.DoesNotOwnRequiredApp };

		// ReSharper disable once RedundantDefaultMemberInitializer
#pragma warning disable CA1805
		internal bool VerboseLog =>
#if DEBUG
			Options.VerboseLog ?? true
#else
		Options.VerboseLog ?? false
#endif
		;
#pragma warning restore CA1805

		private async Task<int> CollectGames(IEnumerable<Bot> bots, ECollectGameRequestSource requestSource, string mode = "ALL", StringBuilder? output = null, CancellationToken cancellationToken = default) {
			using CancellationTokenSource cts = CreateLinkedTokenSource(cancellationToken);
			cancellationToken = cts.Token;

			if (cancellationToken.IsCancellationRequested) {
				return 0;
			}

			SemaphoreSlim? semaphore = SemaphoreSlim;

			if (semaphore is null) {
				lock (LockObject) {
					SemaphoreSlim ??= new SemaphoreSlim(1, 1);
					semaphore = SemaphoreSlim;
				}
			}

			if (!await semaphore.WaitAsync(100, cancellationToken).ConfigureAwait(false)) {
				if (output != null) return -2;
				return 0;
			}

			int res = 0;

			try {
				IReadOnlyCollection<RedditGameEntry> games;

				ListFreeGamesContext strategyContext = new(Options, new Lazy<SimpleHttpClient>(() => HttpFactory.Value.CreateGeneric())) {
					Strategy = Strategy,
					SteamOnly = mode == "STEAM",
					HttpClientFactory = HttpFactory.Value,
					PreviousSucessfulStrategy = PreviousSucessfulStrategy
				};

				try {
#pragma warning disable CA2000
					games = await Strategy.GetGames(strategyContext, cancellationToken).ConfigureAwait(false);
#pragma warning restore CA2000
				}
				catch (Exception e) when (e is InvalidOperationException or JsonException or IOException or RedditServerException) {
					if (Options.VerboseLog ?? false) {
						ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericException(e);
					}
					else {
						ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericError($"Unable to retrieve offers {e.GetType().Name}: {e.Message}");
					}

					return -1;
				}
				finally {
					if (mode == "SOURCES") output?.AppendLine(strategyContext.Report.ToString());
					PreviousSucessfulStrategy = strategyContext.PreviousSucessfulStrategy;

					if (Options.VerboseLog ?? false) {
						ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo($"PreviousSucessfulStrategy = {PreviousSucessfulStrategy}");
					}
				}

#pragma warning disable CA1308
				string remote = strategyContext.PreviousSucessfulStrategy.ToString().ToLowerInvariant();
#pragma warning restore CA1308
				var listed = games.Select(g => g.Identifier).ToHashSet(StringComparer.OrdinalIgnoreCase);
				int unique = games.Count;
				games = games.Where(Eligible).ToArray();
				string summary = $"{unique} unique IDs, {games.Count} after filters (nof2p={Options.SkipFreeToPlay == true}, nodlc={Options.SkipDLC == true}).";
				ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo("[FreeGames] " + summary);
				if (mode == "SOURCES") {
					output?.AppendLine(summary);
					return 0;
				}
				Dictionary<uint, (Promotion Window, uint[] Apps)> promos = [];
				var online = bots.FirstOrDefault(b => b.IsConnectedAndLoggedOn && !Options.IsBlacklisted(b));
				using (var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)) {
					budget.CancelAfter(TimeSpan.FromSeconds(10));
					foreach (var entry in games) {
						if (!GameIdentifier.TryParse(entry.Identifier, out var key) || key.Type != GameIdentifierType.Sub) continue;
						uint sub = (uint)key.Id;
						Promotion window = default;
						uint[] apps = [];
						if (online != null && promos.Count < PackageRetry.MaxChecks && !budget.IsCancellationRequested) {
							try {
								apps = await SteamStore.ResolveApps(online, sub,
									line => online.ArchiLogger.LogGenericInfo($"[FreeGames] {line}"), budget.Token, p => window = p).ConfigureAwait(false);
							} catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
								online.ArchiLogger.LogGenericWarning("[FreeGames] Promotion lookup time limit reached.");
							}
						}
						promos[sub] = (window.WithHistory(sub), apps);
					}
				}
				var details = await Describe(games, promos, cancellationToken).ConfigureAwait(false);
				var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
				foreach (Bot bot in bots) {
					cancellationToken.ThrowIfCancellationRequested();
					if (Options.IsBlacklisted(bot)) continue;
					bool connected = bot.IsConnectedAndLoggedOn;
					bool Has(GameIdentifier key) => connected && Owned(bot, key);
					void Report(string note) {
						output?.AppendLine(note);
						bot.ArchiLogger.LogGenericInfo($"[FreeGames] {note}");
					}
					var inventory = BuildInventory(games, promos, Has, now, Report);
					var context = Context.BotContexts.GetBotContext(bot);
					Dictionary<GameIdentifier, Plan> plans = [];
					List<RedditGameEntry> ready = [];
					List<string> rows = [];
					int checks = 0;
					foreach (var group in inventory.Groups) {
						var item = group.Display;
						if (!GameIdentifier.TryParse(item.Identifier, out var key)) continue;
						var info = details.GetValueOrDefault(item.Identifier);
						string state = group.Owned ? "owned" : "offline";
						if (connected && !group.Owned) {
							bool allowed = context != null && !context.HasApp(in key) && bot.GamesToRedeemInBackgroundCount == 0;
							state = allowed ? "eligible to try" : "deferred";
							if (allowed && Requirement(info, Has) is string reason) {
								if (checks++ < PackageRetry.MaxChecks &&
									await FindPlan(bot, key, info, cancellationToken).ConfigureAwait(false) is { } plan) {
									plans[key] = plan;
									state = plan.ToString();
								} else {
									allowed = Options.AutoBase && Options.SkipDLC != true && info?.Free == true &&
										info.BaseId is uint parent && !Options.IsBlacklisted(new GameIdentifier(parent, GameIdentifierType.App));
									state = allowed ? "AutoBase: " + reason : reason;
								}
							}
							if (allowed) ready.Add(item);
							else if (mode != "LIST") Report($"{key}: skipped, {state}.");
						}
						if (mode == "LIST") {
							string label = string.IsNullOrWhiteSpace(item.Title) ? info?.Name ?? "" : item.Title;
							if (!group.Owned && item.IsForDlc && info == null) state += " | dependency unknown";
							rows.Add($"{string.Join(", ", group.Routes.Select(g => g.Identifier))} {label} [{item.Sources}] | {state}");
						}
					}
					int blocked = inventory.Groups.Count(g => !g.Owned) - ready.Count;
					Report($"{bot.BotName} | Sources: {remote} | {inventory.Summary(blocked, connected)}");
					if (mode == "LIST") {
						output?.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"AutoBase: {AutoBaseState} | No licenses requested.");
						foreach (string row in rows) output?.AppendLine(row);
						continue;
					}
					if (!connected || context == null || bot.GamesToRedeemInBackgroundCount > 0) continue;
					LogNewGameCount(ready, remote, VerboseLog || requestSource is ECollectGameRequestSource.RequestedByUser);
					bool save = false;
					HashSet<GameIdentifier> requested = [];
					var before = bot.OwnedPackages.Keys.ToHashSet();
					PackageRetry retry = new(Options, requested);
					List<GameIdentifier> candidates = [];
					Queue<RedditGameEntry> pending = new(ready.OrderByDescending(g => g.IsForDlc));
					Dictionary<GameIdentifier, GameIdentifier> parents = [];
					int lookups = 0, editionChecks = checks;
					while (pending.TryDequeue(out var offer)) {

						if (!GameIdentifier.TryParse(offer.Identifier, out var gid) || Owned(bot, gid)) continue;
						if (requested.Contains(gid) || retry.AlreadyRetried(gid)) continue;
						bool mapped = parents.TryGetValue(gid, out var original);
						if (mapped && (Owned(bot, original) || Options.IsBlacklisted(gid))) continue;
						if (context.HasApp(in gid)) continue;
						if ((mapped || gid.Type == GameIdentifierType.Sub) &&
							CheckWindow(bot, promos[(uint)(mapped ? original : gid).Id].Window) is string skip) {
							Report($"{gid}: skipped, {skip}.");
							continue;
						}
						var info = details.GetValueOrDefault(offer.Identifier);
						if (mapped) {
							info = await SteamStore.Lookup(gid, cancellationToken).ConfigureAwait(false);
							if (info?.BaseId != null && Options.SkipDLC == true) continue;
							if (info == null && Options.SkipDLC == true) continue;
						}
						if (Requirement(info, key => Owned(bot, key)) is { } reason) {
							var plan = plans.GetValueOrDefault(gid);
							if (mapped && editionChecks++ < PackageRetry.MaxChecks)
								plan = await FindPlan(bot, gid, info, cancellationToken).ConfigureAwait(false);
							if (plan != null) {
								await ApplyPlan(bot, plan, gid, requested, retry, Report, cancellationToken).ConfigureAwait(false);
								if (retry.RateLimited) { Report("Steam rate limit reached."); break; }
								continue;
							}
							var result = await EnsureBase(info, Options, requested, key => Owned(bot, key),
								app => ClaimApp(bot, app, Report),
								(key, ct) => WaitForBase(bot, key, ct), cancellationToken).ConfigureAwait(false);
							if (result == BaseResult.Unconfirmed && info?.BaseId is uint baseId && Options.AutoBase && info.Free == true) {
								GameIdentifier parent = new(baseId, GameIdentifierType.App);
								var package = await retry.Run(bot, parent, output, cancellationToken).ConfigureAwait(false);
								if (retry.RateLimited) result = BaseResult.RateLimited;
								else if (Owned(bot, parent) || (package != null && await WaitForBase(bot, parent, cancellationToken).ConfigureAwait(false)))
									result = BaseResult.Ready;
							}
							string note = result == BaseResult.Ready
								? $"{gid}: base a/{info!.BaseId} verified, requesting DLC."
								: $"{gid}: {reason}. AutoBase: {result}. DLC skipped.";
							output?.AppendLine(note);
							bot.ArchiLogger.LogGenericInfo($"[FreeGames] {note}");
							if (result == BaseResult.RateLimited) { retry.RateLimited = true; break; }
							if (result != BaseResult.Ready) continue;
						}
						cancellationToken.ThrowIfCancellationRequested();
						if (!bot.IsConnectedAndLoggedOn) break;
						if ((mapped && Owned(bot, original)) || Owned(bot, gid) || !requested.Add(gid)) continue;
						string? resp;
						if (gid.Type == GameIdentifierType.App) {
							var status = await ClaimApp(bot, (uint)gid.Id, Report).ConfigureAwait(false);
							resp = $"{gid}: {status}";
							if (mapped) Report($"{original}: free app retry via {resp}");
							retry.RateLimited = PackageRetry.IsLimited(status);
							if (!mapped && status is (EResult.OK or EResult.Fail or EResult.NoMatch or EResult.InvalidParam))
								candidates.Add(gid);
						} else {
							var (status, detail) = await bot.Actions.AddFreeLicensePackage((uint)gid.Id, cancellationToken).ConfigureAwait(false);
							resp = $"{gid}: {status}/{detail}";
							retry.RateLimited = PackageRetry.IsLimited(status) || detail == EPurchaseResultDetail.RateLimited;
							if (RetryByApp(status, detail) && !Owned(bot, gid) && lookups++ < PackageRetry.MaxChecks) {
								Report(resp);
								var ids = promos[(uint)gid.Id].Apps;
								Report(Mapping((uint)gid.Id, ids));
								foreach (var app in NewApps(ids, listed, key => Options.IsBlacklisted(key) || Owned(bot, key) || requested.Contains(key))) {
									if (parents.Count >= PackageRetry.MaxChecks) { Report("App retry limit reached."); break; }
									if (!parents.TryAdd(app, gid)) continue;
									pending.Enqueue(offer with { Identifier = app.ToString() });
								}
							}
						}

						if (!string.IsNullOrWhiteSpace(resp) && (VerboseLog || requestSource == ECollectGameRequestSource.RequestedByUser || !context.ShouldHideErrorLogForApp(in gid))) {
							bot.ArchiLogger.LogGenericInfo($"[FreeGames] {resp}", nameof(CollectGames));
						}
						if (retry.RateLimited || resp?.Contains("RateLimited", StringComparison.OrdinalIgnoreCase) == true) {
							retry.RateLimited = true;
							output?.AppendLine("Steam rate limit reached. Remaining requests skipped.");
							break;
						}
						if (InvalidAppPurchaseRegex.Value.IsMatch(resp ?? "")) save |= context.RegisterInvalidApp(in gid);
					}

					var confirmed = await Verify(requested, key => Owned(bot, key, before), cancellationToken).ConfigureAwait(false);
					List<GameIdentifier> retried = [];
					foreach (var app in candidates) {
						if (retry.RateLimited || !bot.IsConnectedAndLoggedOn) break;
						if (confirmed.Contains(app)) continue;
						if (await retry.Run(bot, app, output, cancellationToken).ConfigureAwait(false) != null)
							retried.Add(app);
					}
					if (retried.Count > 0) {
						confirmed.UnionWith(await Verify(retried, key => Owned(bot, key, before), cancellationToken).ConfigureAwait(false));
					}
					// Include delayed app notifications, counting the original offer only once.
					confirmed.UnionWith(requested.Where(key => Owned(bot, key, before)));
					foreach (var pair in parents) {
						if (confirmed.Contains(pair.Value)) {
							confirmed.Remove(pair.Key);
							requested.Remove(pair.Key);
						} else if (confirmed.Contains(pair.Key)) {
							Report($"{pair.Value}: app {pair.Key} verified, original package not confirmed.");
						}
					}
					foreach (var id in confirmed) {
						lock (context) context.RegisterApp(in id);
						save = true;
						res++;
						output?.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{id}: ownership verified");
						bot.ArchiLogger.LogGenericInfo($"[FreeGames] Ownership verified: {id}");
					}
					foreach (var id in requested.Except(confirmed)) {
						output?.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{id}: ownership not confirmed");
						var entry = games.FirstOrDefault(g => g.Identifier == id.ToString());
						if (entry.Identifier == null) continue;
						if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - entry.Date > DayInSeconds) {
							lock (context) context.AppTickCount(in id, increment: true);
						}
					}

					if (save) {
						await context.SaveToFileSystem(cancellationToken).ConfigureAwait(false);
					}

					context.NewRun();
				}
			}
			catch (OperationCanceledException) { return -1; }
			finally {
				semaphore.Release();
			}

			return res;
		}

		private void LogNewGameCount(IReadOnlyCollection<RedditGameEntry> games, string remote, bool logZero = false) {
			int totalAppIdCounter = PreviouslySeenAppIds.Count;
			int newGameCounter = 0;

			foreach (RedditGameEntry entry in games) {
				if (GameIdentifier.TryParse(entry.Identifier, out GameIdentifier identifier) && PreviouslySeenAppIds.Add(identifier)) {
					newGameCounter++;
				}
			}

			if ((totalAppIdCounter == 0) && (games.Count > 0)) {
				ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo($"[FreeGames] found potentially {games.Count} free games on {remote}", nameof(CollectGames));
			}
			else if (newGameCounter > 0) {
				ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo($"[FreeGames] found {newGameCounter} fresh free game(s) on {remote}", nameof(CollectGames));
			}
			else if ((newGameCounter == 0) && logZero) {
				ArchiSteamFarm.Core.ASF.ArchiLogger.LogGenericInfo($"[FreeGames] found 0 new game out of {games.Count} free games on {remote}", nameof(CollectGames));
			}
		}

		private static Regex BuildInvalidAppPurchaseRegex() {
			StringBuilder stringBuilder = new("^.*?(?:");

			foreach (EPurchaseResultDetail code in InvalidAppPurchaseCodes) {
				stringBuilder.Append("(?:");
				ReadOnlySpan<char> codeString = code.ToString().Replace(nameof(EPurchaseResultDetail), @"\w*?", StringComparison.InvariantCultureIgnoreCase);

				while ((codeString.Length > 0) && (codeString[0] == '.')) {
					codeString = codeString[1..];
				}

				if (codeString.Length <= 1) {
					continue;
				}

				stringBuilder.Append(codeString[0]);

				foreach (char c in codeString[1..]) {
					if (char.IsUpper(c)) {
						stringBuilder.Append(@"(?>\s*)");
					}

					stringBuilder.Append(c);
				}

				stringBuilder.Append(")|");
			}

			while ((stringBuilder.Length > 0) && (stringBuilder[^1] == '|')) {
				stringBuilder.Length -= 1;
			}

			stringBuilder.Append(").*?$");

			return new Regex(stringBuilder.ToString(), RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace);
		}
	}
}
