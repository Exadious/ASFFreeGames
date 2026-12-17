# ASF-FreeGames

**[Download ASFFreeGames 2.1.0.0 for ASF 7](https://github.com/Exadious/ASFFreeGames/releases/latest/download/ASFFreeGames.zip)** · [Changelog](CHANGELOG.md) · [AGPL v3](LICENSE.txt)

This is an independent ASF 7 port of [Maxisoft’s ASFFreeGames](https://github.com/maxisoft/ASFFreeGames). Optional plugin updates come from Exadious/ASFFreeGames. See the [source for this release](https://github.com/Exadious/ASFFreeGames/tree/v2.1.0.0).

## Description

ASF-FreeGames is a **[plugin](https://github.com/JustArchiNET/ArchiSteamFarm/wiki/Plugins)** for **[ArchiSteamFarm](https://github.com/JustArchiNET/ArchiSteamFarm)** allowing one to automatically **collect free steam games** 🔑 posted on [Reddit](https://www.reddit.com/user/ASFinfo?sort=new).

---

## Installation

1. Use ASF 7 (tested with 7.0.0.12). Stop ASF and back up your plugin folder outside the plugins directory.
2. Download [ASFFreeGames.zip](https://github.com/Exadious/ASFFreeGames/releases/latest/download/ASFFreeGames.zip). Replace the old ASFFreeGames.dll in its existing folder. For a new installation extract into `plugins/ASFFreeGames/`. Keep your configuration and avoid duplicate DLLs.
3. Restart ASF and check the log for ASFFreeGamesPlugin V2.1.0.0. The plugin can automatically request free licenses for logged-in bots.

## Steam Store fallback (2.1.0.0)

Run `freegames status` in ASF IPC for a live Steam Store check without requesting licenses. The count is for matching store entries, not necessarily games your account can claim. Normal `freegames` and scheduled collection can request licenses.

If Reddit and Redlib fail or yield no results, the plugin searches the public Steam Store directly. The Reddit/Redlib stage has a 10-second cancellation budget. No Reddit proxy, login or API key is required. Steam requests use the system HTTP settings and do not use the plugin’s Reddit proxy.

The fallback searches the first 50 results each for 100% discounted games and DLC, plus the five newest free games when free-to-play is enabled. Use `freegames set nof2p` or `freegames set nodlc` to exclude those categories. The fallback uses app IDs only. Package-only offers may be missed, DLC may require ownership of a base game, and regional availability varies. Steam can change its search markup.

## How does it work

Every ⏰`30 minutes` the plugin starts 🔬analyzing [reddit](https://www.reddit.com/user/ASFinfo?sort=new) for new **free games**⚾.
Then every 🔑`addlicense asf appid` command found is broadcasted to each currently **logged bot** 💪.

## Commands

- `freegames` to collect free games right now 🚀
- `getip` to get the IP used by ASF 👀
- `set` to configure this plugin's options (see below) 🛠️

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
