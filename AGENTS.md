# AGENTS.md

For AI agents (Claude, Codex, ...) that operate or modify SimLaunch. Human docs: `README.md` and the wiki in `docs/wiki/` (agent setup: `docs/wiki/Agentic-Setup.md`). Architecture and HTTP API: `docs/DESIGN.md`. When a doc and the code disagree, the code in `src/` wins.

## Files

| Path | What |
|---|---|
| `simlaunch.json` | The user's real config (apps, games, groups, settings). |
| `src/Program.cs` | Entry point, mode switch, JSON helpers (`U`). |
| `src/Core.cs` | Config load/validate/save, path resolution, start/stop, launch jobs, config-file API. |
| `src/Server.cs` | Dashboard: elevation, HTTP API, tray, browser app window (default Chromium browser, else Edge), log file, un-elevated start, scheduled task. |
| `src/Client.cs` | CLI commands and the MCP server (tool list and schemas). |
| `src/web/index.html` | The whole UI, embedded in `SimLaunch.exe` as a resource. |
| `docs/wiki/` | User wiki: install, dashboard tour, groups, config, CLI, agentic setup, security, troubleshooting. Screenshots in `docs/wiki/images/`. |
| `docs/research-app-catalog.md` | CLI/profile flags per app, with sources. |
| `simlaunch.example.json` | Sample config, copied to `simlaunch.json` on first run. |
| `tests/smoke.ps1` | API/CLI/MCP smoke test (dry runs only). |
| `tests/SecurityTest.cs`, `tests/WritableTest.cs` | Unit checks of the automation limits, file confinement and folder safety (`/main:` builds, see CI). |

## How to drive it

Use the first that is available:

1. **MCP tools** (server `simlaunch`, registered in `.mcp.json`): `status`, `list_groups`, `get_config`, `upsert`, `delete`, `launch_group`, `stop_group`, `start_app`, `stop_app`, `list_app_files`, `read_app_file`, `write_app_file`.
2. **CLI**: `SimLaunchCli.exe <cmd>` (`status`, `groups`, `config`, `launch <group> --dry-run`, ...; `SimLaunchCli.exe help`).
3. **HTTP API** on `127.0.0.1`, automation token (same limits as MCP) from `%LOCALAPPDATA%\SimLaunch\server.json` (exists only while the dashboard runs):

```powershell
$s = Get-Content "$env:LOCALAPPDATA\SimLaunch\server.json" -Raw | ConvertFrom-Json
$h = @{ 'X-SimLaunch-Token' = $s.token }; $base = "http://127.0.0.1:$($s.port)"
Invoke-RestMethod "$base/api/status" -Headers $h
Invoke-RestMethod "$base/api/launch" -Method Post -Headers $h -ContentType 'application/json' -Body '{"group":"forza-drift","dryRun":true}'
```

`POST /api/launch` returns at once; poll `GET /api/status` until `job.state` is `done` or `failed`. The MCP `launch_group` tool and the CLI `launch` already wait.

Things to know:

- MCP and CLI calls start the dashboard if it is not running. Unless `install` was run, that shows a **UAC prompt on the user's screen**. Say so before the first call.
- `upsert` merges **top-level fields only**; a field set to `null` is removed. Arrays are replaced whole: to change one entry of a group's `apps`, send the complete `apps` array.
- Automation (MCP, CLI, the `server.json` token) may change **groups** and only `name`, `notes`, `color` of apps and games. Adding, deleting or changing apps or games (path, args, admin, process, configDirs, resend, ...) or `settings` is refused with *only the SimLaunch dashboard can add or change apps, games, settings or configDirs*: ask the user to do it in the dashboard. There is no `set_config`.
- `delete` only deletes groups.
- Automation cannot approve anything to run as administrator. A dry-run step ending `[admin: needs approval in the dashboard]`, or a launch error *not approved to run as administrator yet*, means the user must launch it once from the dashboard. Do not retry.
- Every config save is validated and keeps `simlaunch.json.bak` (one level only: the previous save).

## Safe workflow: set up a profile

Example: "set up a Forza drift group with my Simucube drift profile".

1. **Inspect**: `status`, `list_groups`, `get_config`. Read each app's `notes`; they hold known flags and profile ids.
2. **Find the profile id** in the app's own files, read-only:
   - Simucube Tuner: `list_app_files app=simucube`, then `read_app_file` on `0/<device>/<uuid>.tdp` (for example `wheel_base_sc2_wheelbase` for a Simucube 2). The file name is the UUID; the JSON `"name"` key is the display name. Folder: `%LOCALAPPDATA%\Simucube\Tuner\profiles\local\<device>\`.
   - SimHub: game codes are folder names under `PluginsData` (`AssettoCorsa`, `FH6`, `BeamNgDrive`, ...; full list in the research doc).
   - CrewChief: `-game <GAME> -profile "<name>"`, profiles in `Documents\CrewChiefV4\Profiles`.
   - Conspit Link, Hush, EmuWheel: no profile CLI. Do not invent flags.
   - If the id is ambiguous (two similar names), ask the user.
3. **Write config**: `upsert kind=group` with `apps: [{id, args}]`. Group `args` replace the app's default args. You cannot add apps or change their path, args, `resend` or `configDirs`: if an app is missing or wrong, ask the user to add or edit it in the dashboard (**Apps** tab). `upsert kind=app` only sets `name`/`notes`/`color`.
4. **Verify**: `launch_group group=<id> dryRun=true`. Check every step's exe and args, and that no step is `failed` (missing exe).
5. **Launch only if the user asked for it**: `launch_group group=<id>`. Report the per-step results. A new or changed admin step (new app, new profile args) needs the user to launch the group once from the dashboard first; the dry run marks it `[admin: needs approval in the dashboard]`.

## Rules

- Never launch, restart or stop real apps or games unless the user asked. Dry runs, `status` and reads are always fine.
- Close an app before writing its settings files (`write_app_file`); many apps rewrite their settings on exit. Check `status` first; ask before stopping it.
- Keep the `.bak` files. Do not delete or overwrite them by hand. To undo, copy the `.bak` back.
- Only a launch from the dashboard can show the Windows approval prompt for a new program/args combination. If a launch step fails with "not approved", do not retry: ask the user to launch it from the dashboard (or they said No there).
- Do not run the dashboard elevated without the user knowing: it elevates itself on start, so tell them a UAC prompt will appear (none if `install` was run). For tests use `serve --no-admin --no-ui`, as `tests\smoke.ps1` does.
- Only touch files inside an app's `configDirs`. Add a folder to `configDirs` only when the user wants that app's settings managed.
- Do not edit OpenKneeboard settings (its author asks tools not to), and keep apps that refuse admin at `"admin": false`.
- Keep the user's ids, names and colors unless asked to change them.

## Changing the code

- **C# 5 only**: the compiler is the `csc.exe` shipped with .NET Framework 4.8. No `$"..."` interpolation, `?.`, `nameof`, `=>` members, `out var`, tuples or pattern matching. No NuGet packages.
- **Build**: `powershell -ExecutionPolicy Bypass -File build.ps1` (builds `SimLaunch.exe` with the UI resource, and `SimLaunchCli.exe`). Quit the dashboard first (`SimLaunchCli.exe quit`), or the exe is locked.
- **Test**: `powershell -File tests\smoke.ps1`. It starts an un-elevated headless dashboard (`serve --no-admin --no-ui`) if none runs and only does dry runs. Add a check there when you add an endpoint or tool.
- **UI**: one file, `src/web/index.html`, embedded at build time (rebuild to see changes). Keep it framework-free, no external fonts or scripts, small. No token in the HTML: the page trades the one-time `#code` for its UI token via `POST /api/session`. Every config value rendered goes through `esc()` or `textContent`; colors must be `#hex` (`okColor`). Keep the Content-Security-Policy `<meta>`.
- Config and payloads stay `Dictionary<string, object>` (helpers in `U`) so unknown fields survive a round trip. Do not introduce typed models.
- New API endpoint: add it in `Server.Route`, then the MCP tool in `Client.cs` (`Mcp.Tools` + `Mcp.Call`), the CLI if useful, and the table in `docs/DESIGN.md`.
- Keep security as is: bind `127.0.0.1`, check `Host`, require the token (automation vs UI tiers, `Core.AutomationEditError`), confine file access through `Core.FilePath` / `Core.Inside` (no junctions or symlinks; run as the user via `Shell.AsUser`), and start anything elevated only through `Core.ExecElevated` (the user's approval prompt). Never call `Core.Exec` for something that may run elevated.
- Do not edit `simlaunch.json` as part of a code change unless asked; it is the user's live config.
