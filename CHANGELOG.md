# ASFFreeGames 2.1.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.1.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

- Added a public Steam Store fallback for manual and scheduled collection when Reddit/Redlib fail or return no games. No Reddit proxy or API key required.
- Added `freegames status` to test Steam search without requesting licenses. Reports successful searches and matching entries. A complete source failure now reports an error instead of an unknown command.
- Checks zero-price Steam apps, deduplicates IDs and respects existing filters. Searches up to 50 results per 100% discount category and the five newest free titles when F2P is enabled. App-only search may miss package offers. Region, ownership and base-game requirements still apply.

## Upgrade

Stop ASF 7, back up the old plugin outside plugins, replace ASFFreeGames.dll and restart. Keep your configuration. Test with `freegames status` before using `freegames`, which can add free licenses.

## Verification

52 tests passed including simulated Reddit failure followed by live Steam searches. ASF 7.0.0.12 IPC returned 3/3 successful searches and six candidates with a disabled test bot on Windows. No Steam licenses were requested. Run tests with ASF_STORE_LIVE=1 to include the live check.

---
# ASFFreeGames 2.0.0.0 (2026-12-17)

Independent fork of [Maxisoft/ASFFreeGames](https://github.com/maxisoft/ASFFreeGames) based on commit 72f46b2. Original copyrights and GNU AGPL v3 terms apply. [Corresponding source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.0.0.0).

- Ported the plugin and tests to .NET 11 and ASF 7.0.0.12. Updated bot commands, file types and lifecycle callbacks.
- Added cancellation support for command dispatch, license requests and release lookups.
- Changed optional plugin update checks to Exadious/ASFFreeGames and the ASFFreeGames.zip asset.
- Handled missing NLog configuration and added ASF 7 compatibility tests.

## Upgrade

Stop ASF. Back up the current plugin outside plugins. Replace the old ASFFreeGames.dll with the one from ASFFreeGames.zip and keep your existing settings. Restart ASF with only one copy installed. This version requires ASF 7.

## Verification

47 tests passed. ASF 7.0.0.12 generic on Windows loaded this build alongside BotScheduler 2.0.0.0 without bots. Live Reddit retrieval, Steam license requests and Linux Docker were not tested.
