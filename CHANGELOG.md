# ASFFreeGames 2.9.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.9.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## Consistent offer counts

- Use the same per-bot inventory for `freegames list` and `freegames`. Apply ownership exclusions before counting, including Metrolink package 1946142 when app 4680240 is owned.
- Group confirmed single-app package aliases and preserve source labels. Keep bundles and unknown mappings separate.
- Report IDs after filters, expired and excluded entries, duplicates, distinct offers, ownership, blocked offers and eligible attempts. Confirm new ownership separately.
- Look up missing Redlib titles through Steam when available. Reuse AutoBase plans during collection.
- 109 tests passed. Local ASF with an offline test bot reported 32 offers for both commands. The signed-in Metrolink case is covered by a regression test.

Stop ASF, replace the plugin DLL and restart. Keep your existing configuration.

---

# ASFFreeGames 2.8.0.0 (2026-12-17)

## Free starter editions and combined promotions

- AutoBase checks for a free package containing the base game and DLC or a free starter edition followed by a free DLC package.
- Verify zero-price license flags and exact package contents. Respect blacklists, ownership, promotion windows and rate limits. Wait for the base game before requesting a separate DLC.
- Preview available package combinations with `freegames list`. No new configuration is needed.
- 105 tests passed, including live Store lookups. The three package claims were verified manually in ASF. The automated claim path has not been run against a signed-in account.

---

# ASFFreeGames 2.7.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.7.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## Promotion eligibility and license diagnostics

- Inspect Steam PICS promotion dates and ownership exclusions before requesting package licenses or their base games. Show skip reasons in `freegames list` and promotion status in `freegames apps <PackageID>`.
- Report granted apps and packages for app requests, including AutoBase and retries. Distinguish empty grants, missing data and newly verified ownership.
- App 1336220 is the Hellraid beta. [Package 1963242](https://steamdb.info/sub/1963242/) excluded owners of app 1300710. It and [1963238](https://steamdb.info/sub/1963238/) ended on December 13 at 11:00 UTC. [1929633](https://steamdb.info/sub/1929633/) ended on December 11 at 18:00 UTC. These three packages have archived fallback dates when live dates are absent.
- All 100 tests passed. Local ASF 7 skipped the three expired packages in preview. Live signed-in grants were not tested.

Stop ASF, replace the plugin DLL and restart. Existing configuration is preserved.

---

# ASFFreeGames 2.6.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.6.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## Retry failed packages by app ID

- Resolve package contents using the ASF cache, Steam PICS with a signed-in bot and the public Store API.
- Retry eligible failed package requests, including AccessDenied/InvalidPackage, through Steam's free app license endpoint. Skip duplicates, existing licenses and blocked apps. Limit retries and stop on Steam rate limits.
- Report mappings, request results and ownership separately. Add read-only `freegames apps <PackageID>`.
- All 92 tests passed. Local ASF resolved package 264135 to app 844890. Public Store data was unavailable for 1963242, 1963238 and 1929633. Signed-in PICS lookup and live activation for these packages remain unverified.

Stop ASF, replace the plugin DLL and restart. Keep your configuration. Try `freegames apps 1963242` with an online bot.

---

# ASFFreeGames 2.5.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.5.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## Reddit and Redlib diagnostics

- Parse multiline Redlib comment links with extra attributes. Recognize HTTP 200 challenge pages and try another instance.
- Refresh the bundled directory, prioritize the last working mirror and pause failed hosts. Use HTTP/1.1 for compatibility.
- Query Reddit comments directly and validate the JSON listing. Support an optional externally managed OAuth token via `FREEGAMES_REDDIT_ACCESS_TOKEN`. Anonymous Reddit may still return HTTP 403. Token refresh is external.
- Add `freegames sources` for read-only diagnostics. Log per-source errors, timings, raw counts and filter totals even when another source succeeds.
- Verified with 82 passing tests and a local ASF run using live Steam and Redlib data. Authenticated Reddit access was not tested.

Stop ASF, replace the plugin DLL and restart. Keep your existing configuration. Check `freegames sources` and `freegames list` before collecting.

---

# ASFFreeGames 2.4.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.4.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## Free package retry

- Retry eligible unconfirmed app and DLC requests using a dynamically resolved Steam package ID. This also applies to AutoBase when enabled.
- Require a unique free-license offer at zero price and check the package contains only the target app. Skip blacklisted, ambiguous, conflicting and already owned packages.
- Recheck ownership after the retry. Count the original offer only once. Limit lookups to ten apps per bot per run and stop on rate limits.
- Use `freegames package 844890` to inspect the current public offer without requesting any license. Availability can vary by region, time and account.

## Upgrade

Stop ASF, back up your previous plugin outside plugins, replace ASFFreeGames.dll and restart. Keep your configuration. Package retry is automatic for scheduled collection, `freegames` and `freegames steam`.

## Verification

75 tests passed. ASF 7.0.0.12 on Windows resolved the temporary Ishizuchi package 1919031 for app 844890 and excluded retail package 264135. License requests were simulated. No live Steam account was used.

---

# ASFFreeGames 2.3.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.3.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

## AutoBase

- Use `freegames autobase on` to enable automatic free base-game requests for all bots. Use `freegames autobase off` to disable them and `freegames autobase` to check the saved state. Changes require Master or Owner access. Default is off.
- Manual and scheduled collection request an eligible free base once per bot per run. ASF must confirm ownership before the plugin requests the DLC. If verification takes longer than ten seconds, the DLC is skipped for this run.
- AutoBase permits required free games even with `nof2p`. It respects `nodlc` and blacklists. Fixed loading of blacklist arrays. Paid and unknown-price dependencies are skipped. A base game can remain in your library if the DLC fails.
- `freegames list` and `freegames status` display the setting without requesting licenses.

## Upgrade

Stop ASF, back up your plugin outside plugins, replace ASFFreeGames.dll and restart. Keep your configuration. Enable AutoBase explicitly if you want to use it. Docker users can also set FREEGAMES_AutoBase, which overrides command changes.

## Verification

66 tests passed. The local ASF 7.0.0.12 test confirmed persistence across reload and restart. Live Steam metadata identified World of Warships as the free base for Ishizuchi. License requests and ownership transitions were simulated. No live Steam account or NAS deployment was used.

---

# ASFFreeGames 2.2.0.0 (2026-12-17)

[Source and build instructions](https://github.com/Exadious/ASFFreeGames/tree/v2.2.0.0) · Independent fork of Maxisoft/ASFFreeGames · GNU AGPL v3

- Manual and scheduled collection now merge Steam Store, Reddit and Redlib results in parallel. Duplicate IDs retain source labels and filters. A failed source no longer discards successful results.
- Run `freegames list` to preview filtered candidates without requesting licenses. Use `freegames steam` to claim Steam Store offers only. The existing `freegames status` diagnostic remains read-only.
- Detect missing base games for flagged DLCs and label free base games using Steam metadata. Skip known missing dependencies without requesting the parent automatically. Lookups are limited to 20 entries and ten seconds per scan. Multi-app packages may remain unresolved.
- Verify new ownership against ASF package notifications and app mappings before counting claims. A delayed update can remain unconfirmed. Pre-existing packages and numeric app/package ID collisions do not count as new claims.
- Unknown subcommands now show usage instead of starting collection.

## Upgrade

Stop ASF 7, back up the previous plugin outside plugins, replace ASFFreeGames.dll and restart. Keep your configuration. Review `freegames list` before collecting. Scheduled collection now includes Steam Store offers even when Reddit or Redlib succeeds.

## Verification

56 tests passed, including live Steam metadata, source merging, cancellation and ownership simulations. Tested all four commands in ASF 7.0.0.12 on Windows with a disabled bot. No live license requests were made. Linux Docker and live Steam ownership changes were not tested.

---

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
