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
