# SimLaunch

A small Windows launcher for sim racing. One click starts a group of helper apps (SimHub, Simucube Tuner, Conspit Link, ...) with per-game profile arguments, then the game. It has a dashboard, a CLI, a local HTTP API and an MCP server, so Claude and other agents can set it up and run it.

Everything lives in one folder: `SimLaunch.exe` (dashboard), `SimLaunchCli.exe` (console build of the same code, for terminals, scripts and MCP), and `simlaunch.json` (your config).

Windows 10/11 only. Requires .NET Framework 4.8 (built into Windows 10 1903+ and Windows 11).

## Download

Download **[SimLaunch.exe](../../releases/latest/download/SimLaunch.exe)** (latest release), put it in a folder of its own, and run it. That's all: on first run it writes `simlaunch.json` next to itself from a built-in sample, and you set up your apps, games and groups in the dashboard. Windows SmartScreen may warn about an unsigned download: **More info → Run anyway**.

Want the CLI (terminals, scripts, Claude via MCP) too? Get `SimLaunch-<version>.zip` from the [Releases](../../releases) page instead and unzip it anywhere. Or build it yourself (see *Build from source*).

Maintainers: pushing a tag like `v0.2.0` makes CI build, test and publish the release.

## Quick start

1. Double-click `SimLaunch.exe`. Accept the one UAC prompt. The first time each app starts as administrator, SimLaunch asks you once (see *Security model*). The dashboard opens as a chromeless app window of your default browser if it is Chromium-based (Brave, Chrome, Vivaldi), otherwise Edge, and a tray icon appears (Open dashboard / Exit). If you decline UAC it still runs, but shows **Not admin**.
2. Optional, once, after moving the SimLaunch folder to `C:\Program Files\SimLaunch` (it refuses folders others can change): `SimLaunchCli.exe install` (asks for UAC one more time). This creates a scheduled task so later starts skip the UAC prompt, a Desktop shortcut, and a Start Menu folder `SimLaunch` with a `Launch <group name>` shortcut per group. Run it again after you add or rename groups, or move this folder. `SimLaunchCli.exe uninstall` removes all of it.

Starting `SimLaunch.exe` while the dashboard is already running just opens the window again.

## The dashboard

- **Grid**: one card per group, showing its game and apps with live running dots. The pencil opens the group editor: name, game, color, and which apps start in which order, each with an optional profile (SimHub game codes and your Simucube Tuner profiles are suggested by name). **+ New group** adds one. Buttons: **Launch** (apps, then the game), **Apps only**, **Restart** (stops and restarts apps that are already running), **Preview** (a dry run: shows exactly which exe and args each step would use, without starting anything), **Stop**. Keys `1`-`9` select a card, `Enter` launches it.
- **Apps**: every app and game with its path, args and rights (Admin / User). Start or stop one at a time. **Edit**, **+ Add app** and **+ Add game** open a form with a **Browse…** button for the exe. Renaming or deleting an app or game updates the groups that use it.
- **Config**: the raw `simlaunch.json`, for fields the forms don't show (`find`, `configDirs`, `workDir`, per-app `delayMs`, settings). Validate, Save (`Ctrl+S`), Reload. The server validates before saving and keeps `simlaunch.json.bak`.
- The right-hand event log shows every start, stop, profile switch and error.

Hand edits to `simlaunch.json` in a text editor are picked up live. An invalid edit is ignored (the last good config stays) and logged.

## Groups and profiles

A **group** = a list of apps (started in order) + optionally a game. Each app entry in a group can carry `args`. When present, those args **replace** the app's default `args`. That is how a group selects a profile.

Launch sequence: for each app, skip it if it is already running (unless Restart), else start it and wait `delayMs`; then start the game.

Apps with `"resend": true` are the exception: if they are already running and the group entry has `args`, SimLaunch starts them again with those args. The app forwards the second launch to the running instance, so the profile switches without a restart. Known examples:

- SimHub: `-switchgame <GameCode>` (`AssettoCorsa`, `FH6`, `BeamNgDrive`, ...)
- Simucube Tuner: `--tray --load <profile-uuid>`

Worked example, a `forza-drift` group:

```json
{ "id": "forza-drift", "name": "Forza Horizon 6 · Drift", "game": "fh6", "launchGame": true, "color": "#b14cff",
  "apps": [
    { "id": "simhub",   "args": "-switchgame FH6" },
    { "id": "simucube", "args": "--tray --load <your-drift-profile-uuid>" },
    { "id": "conspit" }, { "id": "emuwheel" }, { "id": "hush" } ] }
```

Launching it: SimHub gets `-switchgame FH6`; Simucube Tuner loads your drift profile (the UUID is the `.tdp` file name under `%LOCALAPPDATA%\Simucube\Tuner\profiles\local\<device>\`). If either is already running (say from the `ac` group), it just switches. Conspit Link, EmuWheel and Hush have no group args, so they start with their defaults or are left alone if running. Then Forza Horizon 6 starts through `shell:AppsFolder\...`, un-elevated (games default to `admin: false`). A plain `forza` group would be the same with a different Simucube profile UUID.

## Config reference (`simlaunch.json`, next to the exe)

Start from `simlaunch.example.json`.

**settings**: `port` (default 47800, 1024-65535), `delayMs` (default wait after each started app, default 1500), `browser` (optional full path to a Chromium browser exe for the dashboard window; default: your default browser, else Edge). Startup problems are logged to `%LOCALAPPDATA%\SimLaunch\simlaunch.log`.

**apps[]**

| Field | Meaning |
|---|---|
| `id` | Unique id (required). |
| `name` | Display name. |
| `path` | Exe, `.lnk`, or URI (`steam://...`, `shell:...`). `%ENV%` variables are expanded. Required unless `find` is set. |
| `args` | Default args (also `%ENV%`-expanded). |
| `process` | Process name(s) for "is it running", `a\|b` for several. Default: the exe name. |
| `admin` | Default `true`: inherits the dashboard's admin rights. `false` starts it un-elevated through the desktop shell. |
| `find` | Wildcard name used when `path` is missing: searched in `folder` (exe), then Start Menu and Desktop shortcuts. |
| `folder` | Folder to search with `find` (portable apps). |
| `workDir` | Working directory. Default: the exe's folder. |
| `configDirs` | Folders whose files the dashboard/agents may list, read and write (see Security). |
| `resend` | `true` = send group args to an already running instance (see above). |
| `notes` | Free text: CLI flags, profile ids. Agents read this. |

**games[]**: `id`, `name`, `launch` (exe or URI, required), `args`, `process`, `admin` (default `false`).

**groups[]**: `id`, `name`, `game` (a game id, optional), `launchGame` (default `true`), `color` (card accent), `apps: [{ id, args?, delayMs? }]` (`delayMs` overrides `settings.delayMs` for the wait after that app).

Validation refuses duplicate ids, apps without `path`/`find`, games without `launch`, and groups that reference unknown apps or games.

## CLI

All commands talk to the running dashboard and start it if needed (UAC prompt unless installed).

```
SimLaunchCli.exe launch <group> [--no-game] [--restart] [--dry-run] [--no-wait]
SimLaunchCli.exe stop <group> [--game]
SimLaunchCli.exe start-app <id> [args...]     stop-app <id>
SimLaunchCli.exe start-game <id>              stop-game <id>
SimLaunchCli.exe status | groups | config | open | quit
SimLaunchCli.exe install | uninstall
SimLaunchCli.exe mcp                          MCP server on stdio
```

`SimLaunch.exe` accepts the same commands but has no console window of its own.

## Using it with Claude

- **Claude Code**: create `.mcp.json` in this folder (it is git-ignored because it holds an absolute path), then open Claude Code here and approve the server:

```json
{ "mcpServers": { "simlaunch": { "command": "C:\path\to\SimLaunch\SimLaunchCli.exe", "args": ["mcp"] } } }
```

- **Claude Desktop**: add to `%APPDATA%\Claude\claude_desktop_config.json` and restart Claude Desktop:

```json
{ "mcpServers": { "simlaunch": { "command": "C:\path\to\SimLaunch\SimLaunchCli.exe", "args": ["mcp"] } } }
```

Tools: `status`, `list_groups`, `get_config`, `set_config`, `upsert`, `delete`, `launch_group`, `stop_group`, `start_app`, `stop_app`, `list_app_files`, `read_app_file`, `write_app_file`.

Example prompts:
- "Set up a Forza drift group with my Simucube drift profile."
- "Which Simucube profiles do I have? Make the BeamNG group use the Default one."
- "Add CrewChief to the Assetto Corsa group with the ASSETTO_64BIT game."
- "Preview the ac group." / "Launch forza." / "Stop everything from the forza group, game too."

Agent rules and workflow are in `AGENTS.md`.

## Which apps can switch profile by command line

| App | Profile from the command line | How |
|---|---|---|
| Simucube Tuner | Yes, also while running | `--tray --load <uuid>` |
| SimHub | Game selection, also while running | `-switchgame <GameCode>`, `-triggeraction <name>` |
| CrewChief V4 | Yes | `-game <GAME> -profile "<name>"`; `-c_exit` closes it |
| Content Manager (AC) | Race preset | `acmanager://race/quick?presetFile=<.cmpreset>` |
| Conspit Link 2.0 | No | Built-in per-game auto switch in `Documents\ConspitLink_Setting\BaseSettings.json` (edit only while it is closed). Needs admin. |
| Hush | No | Mute/Unmute is a click in its window. Needs admin. |
| Forza EmuWheel | No | Reads `configuration.json` in its folder (written by `Configurator.exe`). Needs vJoy. |

Sources and details: `docs/research-app-catalog.md`.

## Build from source

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

Uses the C# compiler that ships with Windows (.NET Framework 4.8). No SDK or downloads. Produces `SimLaunch.exe` (UI embedded) and `SimLaunchCli.exe`. Exit the dashboard first (the exe is locked while it runs). Smoke test (dry runs only): `powershell -File tests\smoke.ps1`.

## Security model

- The server listens on `127.0.0.1` only and rejects other `Host` headers.
- Every `/api/*` call except `/api/ping` needs a random per-run token (`X-SimLaunch-Token`), stored in `%LOCALAPPDATA%\SimLaunch\server.json` for the CLI and MCP. Web pages cannot call the API.
- The file API only reaches files inside an app's `configDirs` (text files up to 4 MB), and it uses your normal user rights even when the dashboard is elevated. Every write keeps a `.bak` of the old file.
- Apps start elevated by default. Set `"admin": false` for an app that must not run as admin.
- **Nothing runs as administrator without your OK.** Any program running as you can read the token and usually edit `simlaunch.json`, so the elevated dashboard does not trust them. Before it starts something as administrator for the first time, a Windows prompt shows the exact program and arguments (default: **No**). Windows keeps programs without admin rights from clicking it. Your approval covers that exact program, arguments, folder and exe file; any change asks again (also after an app update). Approvals live in `HKLM\SOFTWARE\SimLaunch\Approved`, which only administrators can change; `uninstall` clears them. The prompt warns when the app's own folder can be changed without admin rights: install such apps under `C:\Program Files` if you can.
- Stop only touches processes in your own desktop session.
- **`install` only works from a folder that only administrators can change** (for example `C:\Program Files\SimLaunch`). Its scheduled task starts SimLaunch as administrator without a prompt, so a user-writable copy would let any program replace it. Elsewhere `install` refuses, and an elevated dashboard logs a warning. In such a folder, `simlaunch.json` can only be edited through the dashboard, the CLI or MCP (or an elevated editor).

## Other platforms

The UI, the HTTP API and `simlaunch.json` are platform-neutral. The Windows-specific part is the process/elevation layer (UAC, un-elevated start via the shell, scheduled task, shortcuts); that is what would need porting. Architecture: `docs/DESIGN.md`.
