# SimLaunch — design

One small Windows exe (`SimLaunch.exe`, ~100 KB) that starts sim-racing helper apps in groups, with
per-group command-line args (profiles), optionally starts the game, and exposes everything to AI
agents over a local HTTP API, a CLI, and an MCP server.

## Why this stack
- **C# 5 on .NET Framework 4.8, compiled with the `csc.exe` that ships with Windows.** No SDK, no
  runtime download, ~100 KB exe, ~150 ms cold start. Build = `build.ps1`.
- **UI = one inline HTML file** (no framework, no web fonts) embedded in the exe, shown as a chromeless
  `--app` window of the default browser when it is Chromium-based (else Edge, or `settings.browser`).
  Edge is not tried first because redirect tools such as MSEdgeRedirect swallow `--app` launches.
- **Cross-platform later:** the UI, the HTTP API and `simlaunch.json` are platform-neutral. Only
  `Program.cs`'s process/elevation layer is Windows-specific; port that to Go/.NET 8 when needed
  (or run under Mono).

## Processes and elevation
- Manifest is `asInvoker`. `SimLaunch.exe` (no args) = dashboard mode: if not elevated it relaunches
  itself with `runas` (one UAC prompt), then serves on `127.0.0.1:<port>` and opens the UI.
  `SimLaunch.exe install` makes a highest-privilege scheduled task + desktop shortcut so later starts
  skip the UAC prompt.
- If a dashboard is already running (port answers `/api/ping`), a second start just opens the UI.
- Apps start **elevated by default** (inherit the dashboard's admin token: telemetry shared memory
  and many wheel tools need it). `"admin": false` starts an app un-elevated via the desktop shell.
- The UI browser window is always started un-elevated.
- Tray icon: Open dashboard / Exit.

## Security
- Server binds 127.0.0.1 only and rejects any `Host` that isn't `127.0.0.1:<port>` / `localhost:<port>`
  (DNS rebinding).
- Every `/api/*` call except `/api/ping` and `/api/session` needs header `X-SimLaunch-Token`. Two random
  per-run tokens, two tiers:
  - **automation** (CLI, MCP, scripts): written to `%LOCALAPPDATA%\SimLaunch\server.json` (with port + pid),
    never put in a URL. Config saves may change `groups` and only `name`/`notes`/`color` of apps and games
    (`Core.AutomationEditError`); no `/api/browse`; an elevated start that is not yet approved fails instead
    of prompting.
  - **UI**: never on disk or in the HTML. The dashboard opens `/#<one-time code>` (single use, ~2 min); the page
    trades it via `POST /api/session` for the UI token, kept in `sessionStorage`. Full access, and the only
    caller that can trigger the approval prompt.
  A custom header forces a CORS preflight, which is never answered, so web pages cannot call the API. The page
  has a CSP (`connect-src 'self'`, no external loads) and escapes every config value it renders.
- File API is confined to each app's declared `configDirs` (`Core.Inside`: no `..`, no absolute paths, no junction
  or symlink below the root; listings skip them); writes keep a `.bak`. When elevated it impersonates
  explorer's token (`Shell.AsUser`), so it never reaches more than the user could without admin.
- Trust model: same-user processes are NOT trusted with admin rights. They can read the automation token and usually edit
  `simlaunch.json`, so every elevated start goes through `Core.ExecElevated`: a native Yes/No (UIPI keeps
  non-admin processes from clicking it) keyed by SHA-256 of path, args, working dir and the exe (and .lnk) contents,
  remembered in `HKLM\SOFTWARE\SimLaunch\Approved`. The hash is computed on every start while the file is held
  open (no cache). Only a UI-token call can show the prompt. `Stop` only kills processes in the dashboard's session.
- `install` refuses unless `Core.HomeWritable()` is null (exe, config and folder changeable only by
  Administrators/SYSTEM/TrustedInstaller, and no parent lets others swap it); an elevated dashboard logs a warning otherwise.

## Config — `simlaunch.json` next to the exe
```jsonc
{
  "settings": { "port": 47800, "delayMs": 1500 },
  "apps": [
    { "id": "simhub", "name": "SimHub",
      "path": "C:\\Program Files (x86)\\SimHub\\SimHubWPF.exe",   // %ENV% vars expanded; .lnk / URI ok
      "args": "",                 // default args
      "process": "SimHubWPF",     // for running detection; default = exe name
      "admin": true,              // default true
      "find": "*SimHub*",         // Start-Menu shortcut pattern used when path is missing
      "configDirs": ["%APPDATA%\\SimHub"],
      "notes": "" }
  ],
  "games": [
    { "id": "acc", "name": "Assetto Corsa Competizione",
      "launch": "steam://rungameid/805550", "args": "", "process": "AC2-Win64-Shipping", "admin": false }
  ],
  "groups": [
    { "id": "acc-gt3", "name": "ACC · GT3", "game": "acc", "launchGame": true, "color": "#e10600",
      "apps": [ { "id": "simhub" }, { "id": "crewchief", "args": "ACC", "delayMs": 3000 } ] }
  ]
}
```
Group app entry `args`, when present, replaces the app's default args (that is the "profile").
Sequence: apps in order (skip ones already running, unless `restart`), wait `delayMs` after each, then
the game.

## HTTP API (all JSON; token header required except ping)
| Method + path | Body / query | Returns |
|---|---|---|
| GET `/` | | dashboard HTML (no token in it) |
| POST `/api/session` | `{code}` (no token) | `{ok, token}` (the UI token), or 401 if the code is unknown, used or expired |
| GET `/api/ping` | | `{app:"simlaunch",version,pid,admin}` |
| GET `/api/config` | | the config object |
| PUT `/api/config` | full config | `{ok}` or `{ok:false,error}`; validated, `.bak` kept. Automation token: groups and app/game `name`/`notes`/`color` only |
| GET `/api/status` | | `{admin, running:{<appOrGameId>:true}, missing:{<id>:true}, job, log:[{t,level,msg}]}` |
| POST `/api/launch` | `{group, game?:bool, restart?:bool, dryRun?:bool}` | `{ok, job}` — runs in background |
| POST `/api/stop` | `{group, game?:bool}` | `{ok, stopped:[ids]}` |
| POST `/api/app/start` | `{id, args?}` | `{ok, detail}` |
| POST `/api/app/stop` | `{id}` | `{ok}` |
| POST `/api/game/start` | `{id}` | `{ok}` |
| POST `/api/game/stop` | `{id}` | `{ok}` |
| POST `/api/browse` | `{path?}` | `{ok, path}`: native Open dialog on the dashboard's desktop (UI Browse button); `path` null if cancelled. UI token only |
| POST `/api/open` | | opens the dashboard window |
| GET `/api/files?app=<id>` | | `{files:[{path,size,mtime}]}` (relative to each configDir, prefixed `<dirIndex>/`) |
| GET `/api/file?app=<id>&path=<p>` | | text body |
| PUT `/api/file?app=<id>&path=<p>` | text body | `{ok}` |
| POST `/api/quit` | | `{ok}` |

`job` = `{group, state:"running"|"done"|"failed", steps:[{id,name,kind:"app"|"game",state:"pending"|"starting"|"started"|"running"|"skipped"|"failed"|"dry-run",detail}]}`.
A dry-run `detail` of an elevated step ends with `[admin: approved]` or `[admin: needs approval in the dashboard]`.

## CLI (same exe)
`SimLaunch.exe [dashboard] | launch <group> [--no-game] [--restart] [--dry-run] | stop <group> |
status | groups | config | install | uninstall | mcp`
CLI commands talk to the running dashboard (starting it if needed).

## MCP
`SimLaunch.exe mcp` = stdio MCP server (JSON-RPC 2.0, newline-delimited). Tools proxy to the HTTP
API: `list_groups`, `status`, `launch_group`, `stop_group`, `get_config`,
`upsert` (kind app/game/group, top-level merge; app/game: name/notes/color only), `delete` (groups), `start_app`/`stop_app` (kind app/game), `list_app_files`, `read_app_file`, `write_app_file`.
Served by `SimLaunchCli.exe mcp` (console build). Registered for Claude Code in `.mcp.json`.
