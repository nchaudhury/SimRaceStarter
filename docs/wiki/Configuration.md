# Configuration reference

Everything lives in `simlaunch.json`, next to `SimLaunch.exe`. The dashboard forms cover the common fields; the **Config** tab and a text editor reach all of them. Start from [`simlaunch.example.json`](../../simlaunch.example.json).

Every save through the dashboard, CLI or MCP is validated first and keeps the previous file as `simlaunch.json.bak` (one level). Hand edits are picked up live; an invalid one is ignored and logged.

## Shape

```json
{
  "settings": { "port": 47800, "delayMs": 1500 },
  "apps":   [ { "id": "simhub", "name": "SimHub", "path": "%ProgramFiles(x86)%\\SimHub\\SimHubWPF.exe", "process": "SimHubWPF", "resend": true } ],
  "games":  [ { "id": "ac", "name": "Assetto Corsa", "launch": "steam://rungameid/244210", "process": "acs" } ],
  "groups": [ { "id": "ac", "name": "Assetto Corsa", "game": "ac", "color": "#e10600",
                "apps": [ { "id": "simhub", "args": "-switchgame AssettoCorsa" } ] } ]
}
```

Backslashes in JSON strings are doubled: `"F:\\SimHub\\SimHubWPF.exe"`.

## settings

| Field | Default | Meaning |
|---|---|---|
| `port` | `47800` | Local port of the service (1024–65535). Change it if another program uses 47800. |
| `delayMs` | `1500` | Wait after each started app, in milliseconds. |
| `browser` | your default browser, else Edge | Full path to a Chromium browser exe for the dashboard window. |

## apps[]

| Field | Meaning |
|---|---|
| `id` | Unique id (required). Used by groups, the CLI and agents. |
| `name` | Display name. |
| `path` | Exe, `.lnk`, or URI (`steam://...`, `shell:...`). `%ENV%` variables are expanded. Required unless `find` is set. |
| `args` | Default args (also `%ENV%`-expanded). A group's args replace them. |
| `process` | Process name(s) used to tell whether it runs; `a\|b` for several. Default: the exe name. |
| `admin` | Default `true`: starts as administrator (after your one-time OK). `false` starts it with normal rights. |
| `find` | Wildcard name used when `path` is missing: searched in `folder`, then Start Menu and Desktop shortcuts. |
| `folder` | Folder to search with `find` (portable apps). |
| `workDir` | Working directory. Default: the exe's folder. |
| `configDirs` | Folders whose files the dashboard and agents may list, read and write. Also feeds the Simucube profile suggestions. |
| `resend` | `true` = send group args to an already running copy. Only for SimHub and Simucube Tuner. |
| `notes` | Free text: CLI flags, profile ids. Agents read this. |

## games[]

| Field | Meaning |
|---|---|
| `id`, `name` | As for apps. |
| `launch` | Exe or URI (required): `steam://rungameid/<id>`, `shell:AppsFolder\<package>!<app>`, an exe or a `.lnk`. |
| `args`, `process` | As for apps. |
| `admin` | Default `false`. |

## groups[]

| Field | Meaning |
|---|---|
| `id`, `name` | Id for the CLI, shortcuts and agents; display name. |
| `game` | A game id. Optional: leave it out for an apps-only group. |
| `launchGame` | Default `true`. `false` keeps the game on the card without starting it. |
| `color` | Card accent, such as `#b14cff`. |
| `apps` | `[{ "id": "...", "args": "...", "delayMs": 3000 }]`, started in order. `args` replaces the app's default args; `delayMs` overrides `settings.delayMs` for the wait after that app. |

## Validation

A save is refused when ids repeat, an app has neither `path` nor `find`, a game has no `launch`, or a group names an app or game that does not exist.

## Files SimLaunch keeps elsewhere

| Path | What |
|---|---|
| `%LOCALAPPDATA%\SimLaunch\server.json` | Port and per-run token, while the service runs. The CLI and MCP server read it. |
| `%LOCALAPPDATA%\SimLaunch\simlaunch.log` | Startup problems. |
| `HKLM\SOFTWARE\SimLaunch\Approved` | Programs you allowed to run as administrator. |
