# ASF-FreeGames

**[Download ASFFreeGames 2.9.0.0 for ASF 7](https://github.com/Exadious/ASFFreeGames/releases/latest/download/ASFFreeGames.zip)** · [Changelog](CHANGELOG.md) · [AGPL v3](LICENSE.txt)

This is an independent ASF 7 port of [Maxisoft’s ASFFreeGames](https://github.com/maxisoft/ASFFreeGames). Optional plugin updates come from Exadious/ASFFreeGames. See the [source for this release](https://github.com/Exadious/ASFFreeGames/tree/v2.9.0.0).

ASF-FreeGames is an ArchiSteamFarm 7 plugin for discovering and claiming free Steam licenses from Steam Store, Reddit and Redlib.

## Installation

1. Use ASF 7 (tested with 7.0.0.12). Stop ASF and back up your plugin folder outside the plugins directory.
2. Download [ASFFreeGames.zip](https://github.com/Exadious/ASFFreeGames/releases/latest/download/ASFFreeGames.zip). Replace the old ASFFreeGames.dll in its existing folder. For a new installation extract into `plugins/ASFFreeGames/`. Keep your configuration and avoid duplicate DLLs.
3. Restart ASF and check the log for ASFFreeGamesPlugin V2.9.0.0. The plugin can automatically request free licenses for logged-in bots.

## Offer counts

`freegames list` and `freegames` use the same per-bot eligibility checks before collection. Each run refreshes its sources. Counts can change between runs if the available offers, Steam metadata or account state change.

The summary starts with IDs after configured filters. Subtract expired, excluded and duplicate IDs to get distinct offers. A verified single-app package can be grouped with its app. Bundles and unknown mappings stay separate. Each online bot sees owned, blocked or deferred, and eligible counts. Eligibility means the plugin can try a claim. Only verified ownership counts as a successful activation. Offline bots show unknown ownership. Preview rows include source labels, grouped IDs and names where Steam provides them within the lookup budget.

## Free starter editions and DLC packages

With AutoBase enabled, the plugin checks for an explicitly free, zero-price license when a DLC app requires a missing paid base game. It verifies package contents and accepts either a package containing exactly the DLC and base game or two separate single-app packages. In the latter case the bot waits for confirmed base ownership before claiming the DLC. Use `freegames list` to preview matching packages. Extra content required to play a DLC is not automatically purchased.

## Promotion dates and Steam grants

Use `freegames apps 1963242` to check package contents and promotion status without requesting a license. The plugin prefers live Steam PICS data, then the ASF cache and public Store for app IDs. It checks start, expiry and ownership exclusions when provided. Collection checks up to ten package offers within a shared ten-second lookup budget. Unknown expiry alone does not disqualify an offer. The three historical packages listed in the changelog use archived dates if Steam supplies neither timestamp. Direct app offers do not inherit dates from unrelated packages.

`freegames list` shows skipped packages. `freegames sources` counts candidates before promotion checks. App requests report the actual granted app and package IDs returned by Steam, including empty or unavailable lists. Only newly confirmed ASF ownership counts as success.

## Retry failed packages by app ID

Use `freegames apps 1963242` to inspect a package without requesting licenses. The plugin queries Steam product information (PICS) when a bot is online, then checks the ASF cache and public Steam Store data. Unavailable packages may have no visible app IDs.

During manual or scheduled collection, an invalid package or a failed lookup (Fail, NoMatch or InvalidParam with no purchase detail) can trigger a free-license request for each mapped app. The plugin skips owned, blocked and already listed apps, respects the offer filters and checks known DLC requirements with AutoBase. Each bot has a limit of ten package lookups and ten mapped app candidates per run. Retries never loop back to another package. Steam rate limits stop further requests.

ASF verifies new app ownership separately. A verified app does not imply ownership of the original package. A mapping alone does not establish eligibility or extend an expired promotion.

## Source diagnostics

Run `freegames sources` to check availability without claiming licenses. ASF logs include per-source timings, HTTP failures, Redlib host selection and the number of unique IDs before and after filters. One entry may contain several IDs. A candidate does not guarantee a license.

Redlib tries the last successful host first, then other instances from the directory in small batches. The default directory has a bundled fallback. Set `RedlibInstanceUrl` to `off` to disable Redlib. A bot challenge or unexpected HTML triggers a warning and another host is tried.

Direct Reddit requests can return HTTP 403 without authorized API access. If you have approved access, supply a valid Reddit OAuth bearer token through the ASF process environment variable `FREEGAMES_REDDIT_ACCESS_TOKEN` and restart ASF. Only the Reddit OAuth endpoint receives this header. Refresh expired tokens externally and restart ASF. Never paste tokens into ASF commands or issue reports. Steam and Redlib work independently of this token.

## Free package retry

Run `freegames package 844890` to look up a free package for an app without claiming it. This reads the public Steam Store. A match does not guarantee account eligibility.

For manual and scheduled collection, if a free app request returns no confirmed ownership, the plugin checks Steam for a single free license with a zero price. The package must list exactly that app. Conflicting prices, ambiguous offers, bundles and blacklisted IDs are skipped. The plugin uses ASF’s free-license endpoint and rechecks ownership. A successful response alone does not count as a new license.

This retry is automatic and includes eligible AutoBase requests. Each bot checks up to ten app IDs per collection run, with at most one retry per app. Rate limits stop further requests. AutoBase settings and the requirement to verify the base game before requesting DLC still apply.

## AutoBase (optional)

AutoBase starts **off**. A Master or Owner can enable it for all bots with `freegames autobase on`. Use `freegames autobase` to check the setting or `freegames autobase off` to stop future requests. The aliases `freegames set autobase on` and `freegames set autobase off` also work. The setting is saved as `autoBase` in `config/freegames.json.config`. If you set `FREEGAMES_AutoBase` in Docker, the environment controls this option.

When enabled, scheduled collection, `freegames` and `freegames steam` can add a missing free base game to your Steam library before claiming a DLC. This is an exception to `nof2p` for dependencies only. Bot and game blacklists and `nodlc` still apply. The plugin checks Steam metadata and requests a free license only. It never buys a game. The base game may remain in your library even if the DLC fails.

Each missing base is requested at most once per bot per run. The plugin waits up to ten seconds for ASF to confirm ownership before requesting the DLC. A missing confirmation skips that DLC for this run. Check `freegames list` before using a collection command.

## Commands

| IPC command | Action | Requests licenses |
| --- | --- | --- |
| `freegames autobase [on/off]` | Check or change the global base-game setting | No |
| `freegames apps <PackageID>` | Look up Steam app IDs for a package | No |
| `freegames package <AppID>` | Look up a free single-app package | No |
| `freegames sources` | Check live sources, errors, timings and filter counts | No |
| `freegames list` | Preview filtered offers with IDs, sources and known DLC requirements | No |
| `freegames status` | Check Steam Store connectivity and candidate count | No |
| `freegames steam` | Collect from Steam Store only | Yes |
| `freegames` | Collect from all responding sources | Yes |

## How collection works

Scheduled and manual collection query Steam Store, Reddit and Redlib concurrently. Each successful source contributes results. Matching app or package IDs are combined and retain their source labels. An app and a package with the same number remain separate. Candidates can include previously owned, expired or region-locked offers. Steam-only collection does not contact Reddit or Redlib.

The Steam search checks up to 50 results per 100% discount category and the five newest free games if F2P is enabled. No Reddit proxy or API key is required. Steam requests use the system HTTP settings. Availability and store markup may vary.

For up to 20 flagged DLC entries per scan the plugin checks Steam metadata within a shared ten-second budget. Single-app packages are supported. The plugin displays known dependencies and their price category. With AutoBase off it skips DLCs whose base game is missing. A base game may still appear as its own eligible offer. Unresolved dependencies are marked when metadata is unavailable.

The plugin checks ASF licenses before claiming and waits up to four seconds after a batch for ownership notifications. A new package must match the requested package or contain the requested app. Delayed or missing package metadata can leave a claim unconfirmed. Verify later with `owns BOT APPID`. Existing settings and blacklists remain in effect.

For information about issuing 📢commands see [ASF's wiki](https://github.com/JustArchiNET/ArchiSteamFarm/wiki)

### Advanced configuration

The plugin behavior is configurable via command

- `freegames set nof2p` to ⛔**prevent** the plugin from collecting **free to play** games
- `freegames set f2p` to ☑️**allow** the plugin to collect **f2p** (the default)
- `freegames set nodlc` to ⛔**prevent** the plugin from collecting **dlc**
- `freegames set dlc` to ☑️**allow** the plugin to collect **dlc** (the default)

In addition to the commands above, the configuration is stored in a 📖`config/freegames.json.config` JSON file, which one may 🖊 edit using a text editor to suit their needs.

## Proxy Setup

The plugin can be configured to use a proxy (HTTP(S), SOCKS4, or SOCKS5) for its HTTP requests to Reddit. You can achieve this in two ways:

1. **Environment Variable:** Set the environment variable `FREEGAMES_RedditProxy` with your desired proxy URL (e.g., `http://yourproxy:port`).
2. **`freegames.json.config`:** Edit the `redditProxy` property within the JSON configuration file located at `<asf>/config/freegames.json.config`. Set the value to your proxy URL.

**Example `freegames.json.config` with Proxy:**

```json
{
...
  "redditProxy": "http://127.0.0.1:1080"
}
```

**Important Note:** If you pass a proxy **password**, it will be **stored in clear text** in the `freegames.json.config` file, even when passing it via the environment variable.

**Note:** Whichever method you choose (environment variable or config file), only one will be used at a time.
The environment variable takes precedence over the config file setting.

## FAQ

### Log is full of `Request failed after 5 attempts!` messages is there something wrong ?

- There's nothing wrong (most likely), those error messages are the result of the plugin trying to add a steam key which is unavailable. With time those errors should occurs less frequently (see [#3](https://github.com/maxisoft/ASFFreeGames/issues/3) for more details).

### How to configure automatic updates for the plugin?

The plugin supports checking for updates on GitHub. You can enable automatic updates by modifying the `PluginsUpdateList` property in your ArchiSteamFarm configuration (refer to the [ArchiSteamFarm wiki](https://github.com/JustArchiNET/ArchiSteamFarm/wiki/Configuration#pluginsupdatelist) for details).

**Important note:** Enabling automatic updates for plugins can have security implications. It's recommended to thoroughly test updates in a non-production environment before enabling them on your main system.

------

## Dev notes

### Compilation

Install .NET SDK 11. Extract the official [ASF-generic.zip for 7.0.0.12](https://github.com/JustArchiNET/ArchiSteamFarm/releases/tag/7.0.0.12) to `artifacts/asf/` in this checkout. The folder should contain ArchiSteamFarm.dll. The upstream submodule is optional.

```sh
dotnet test ASFFreeGames.Tests -c Release
dotnet build ASFFreeGames -c Release
```

Package only `ASFFreeGames/bin/Release/net11.0/ASFFreeGames.dll` with the license and changelog. ASF supplies the runtime dependencies.

[![GitHub sponsor](https://img.shields.io/badge/GitHub-sponsor-ea4aaa.svg?logo=github-sponsors)](https://github.com/sponsors/maxisoft)
