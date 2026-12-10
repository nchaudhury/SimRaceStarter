# Agentic setup

SimLaunch ships an MCP server, so Claude, Codex or any MCP-capable agent can read your setup, find your profiles, build groups, preview them and launch them. You ask in plain words:

> Set up a Forza drift group with my Simucube drift profile, and preview it.

The agent looks up the profile id in Simucube Tuner's files, writes the group, runs a dry run and shows you the plan. The new card appears on your dashboard at the same time.

```mermaid
sequenceDiagram
    actor You
    participant Agent as Claude / agent
    participant MCP as SimLaunchCli.exe mcp
    participant SL as SimLaunch service
    You->>Agent: "Set up a Forza drift group with my drift profile"
    Agent->>MCP: list_groups, get_config
    Agent->>MCP: list_app_files simucube, read_app_file ...tdp
    Note over Agent: finds the .tdp whose "name" is the drift profile
    Agent->>MCP: upsert kind=group {id: forza-drift, apps: [...]}
    MCP->>SL: validate, save, keep .bak
    Agent->>MCP: launch_group forza-drift dryRun=true
    MCP-->>Agent: per-step exe + args, nothing started
    Agent-->>You: the plan, and "launch it?"
```

## 1. Get the CLI

The MCP server is `SimLaunchCli.exe mcp`. It comes in the `SimLaunch-<version>.zip` release, or from `build.ps1`. Note its full path, for example `C:\Program Files\SimLaunch\SimLaunchCli.exe`.

Tip: run `SimLaunchCli.exe install` first (see [Installation](Installation.md#4-optional-no-uac-prompt-plus-shortcuts)). Without it, the first agent call while SimLaunch is closed shows a UAC prompt on your screen, and the agent waits until you answer.

## 2. Register the MCP server

### Claude Code

From any terminal:

```powershell
claude mcp add --scope user simlaunch -- "C:\Program Files\SimLaunch\SimLaunchCli.exe" mcp
```

Or, for one project only, put `.mcp.json` in the project folder and approve the server when Claude Code starts there:

```json
{ "mcpServers": { "simlaunch": { "command": "C:\\Program Files\\SimLaunch\\SimLaunchCli.exe", "args": ["mcp"] } } }
```

In this repo, `.mcp.json` is git-ignored because it holds an absolute path.

### Claude Desktop

Add the same `mcpServers` block to `%APPDATA%\Claude\claude_desktop_config.json` (Settings → Developer → Edit Config), then restart Claude Desktop.

### Codex

In `%USERPROFILE%\.codex\config.toml`:

```toml
[mcp_servers.simlaunch]
command = 'C:\Program Files\SimLaunch\SimLaunchCli.exe'
args = ["mcp"]
```

### Any other MCP client

Command `SimLaunchCli.exe`, argument `mcp`, transport stdio (newline-delimited JSON-RPC 2.0).

### Check it works

Ask: *"Which SimLaunch groups do I have?"* The agent should call `list_groups` and list your cards.

## 3. Give the agent the rules

[`AGENTS.md`](../../AGENTS.md) in this repo holds the workflow and the safety rules for agents. Claude Code and Codex read it by themselves when they work in this repo. Elsewhere, paste this into your agent's instructions (or your own `CLAUDE.md` / `AGENTS.md`):

```markdown
## SimLaunch
- Use the `simlaunch` MCP tools. Start with `status`, `list_groups`, `get_config`; read each app's `notes`.
- Find profile ids in the app's own files with `list_app_files` / `read_app_file` (read-only). Do not invent CLI flags.
- Change config with `upsert` (top-level merge; arrays like a group's `apps` are replaced whole). You can edit groups and app/game names and notes; to add or change an app, game or settings, ask me to do it in the dashboard.
- Always `launch_group ... dryRun=true` after a change and show me the steps.
- Never launch, restart or stop real apps or games unless I ask.
- If a step is marked "needs approval in the dashboard" or fails with "not approved", ask me to launch it once from the dashboard. Do not retry.
```

## The tools

| Tool | What it does | Changes anything? |
|---|---|---|
| `status` | Which apps and games run or are missing, admin state, last launch with per-step results, recent log. | No |
| `list_groups` | Groups with their game, apps and profile args. | No |
| `get_config` | The whole `simlaunch.json`. | No |
| `upsert` | Create or update a group, or set the `name`, `notes`, `color` of an app or game (`kind` = `app` \| `game` \| `group`). Merges top-level fields; `null` removes a field. | Config (groups, names) |
| `delete` | Delete a group. | Config (groups) |
| `launch_group` | Start a group. `dryRun=true` only shows the plan. Waits and returns per-step results. | Starts apps (unless dry run) |
| `stop_group` | Close a group's apps; `game=true` closes the game too. | Stops apps |
| `start_app` / `stop_app` | One app or game, optionally with explicit args. | Starts/stops |
| `list_app_files` | Files inside an app's `configDirs`. | No |
| `read_app_file` | Read one of those files (text, up to 4 MB). | No |
| `write_app_file` | Write one, keeping a `.bak`. Close the app first. | App settings |

Every config change is validated by the service and keeps `simlaunch.json.bak`, so a bad edit can be undone by copying the `.bak` back.

## Prompts that work well

- *"What's running right now?"*
- *"Which Simucube profiles do I have? Make the BeamNG group use the Default one."*
- *"Add CrewChief to the Assetto Corsa group with the ASSETTO_64BIT game."*
- *"Preview every group and tell me which steps I still need to approve."*
- *"Make an iRacing group like the AC one, with SimHub on IRacing and my MAIN wheelbase profile. Purple card."*
- *"Preview the ac group."* / *"Launch forza."* / *"Stop everything from the forza group, game too."*

## What an agent does, step by step

The workflow from `AGENTS.md`, for "set up a Forza drift group with my Simucube drift profile":

1. **Inspect**: `status`, `list_groups`, `get_config`. Read each app's `notes`.
2. **Find the profile id**, read-only:
   - Simucube Tuner: `list_app_files app=simucube`, then `read_app_file` on `0/<device>/<uuid>.tdp`. The file name is the uuid; the JSON `"name"` is what Tuner shows.
   - SimHub: game codes are folder names under `PluginsData`.
   - CrewChief: `-game <GAME> -profile "<name>"`, profiles in `Documents\CrewChiefV4\Profiles`.
   - Conspit Link, Hush, EmuWheel: no profile flags. The agent should not invent any.
   - Two similar names: the agent should ask you.
3. **Write config**: `upsert kind=group` with `apps: [{id, args}]`. If an app is missing or needs a different path or `resend`, the agent asks you to add or edit it in the dashboard.
4. **Verify**: `launch_group group=forza-drift dryRun=true`. Every step shows its exe and args; none is `failed`.
5. **Launch** only if you asked. A step marked `[admin: needs approval in the dashboard]` (a new app or new profile args) fails until you launch the group once from the dashboard and click **Yes**.

The group appears on the dashboard right away, so you can check it there too:

![The result: a Forza drift card, previewed](images/preview-dry-run.png)

## What stays with you

- **Admin rights.** Only a launch from the dashboard can approve something to run as administrator: a Windows prompt names the exact program and arguments, and defaults to **No**. Agents can launch what you approved, nothing new. Change the program or its args and it needs your approval again. See [Security model](Security.md#agents-the-cli-and-scripts).
- **Apps, games and settings.** Agents can edit groups and names/notes only. Adding an app or changing its path, args, admin flag or `configDirs` is yours, in the dashboard.
- **Files outside `configDirs`.** The file tools only reach folders listed in an app's `configDirs`, with your normal user rights.
- **OpenKneeboard settings.** Its author asks tools not to edit them; agents should leave them alone.

## Without MCP: the HTTP API

Agents that run shell commands but have no MCP can use the CLI (`SimLaunchCli.exe launch <group> --dry-run`, ...) or call the HTTP API directly. The port and a per-run automation token (same limits as the MCP tools) are in `%LOCALAPPDATA%\SimLaunch\server.json` while SimLaunch runs:

```powershell
$s = Get-Content "$env:LOCALAPPDATA\SimLaunch\server.json" -Raw | ConvertFrom-Json
$h = @{ 'X-SimLaunch-Token' = $s.token }; $base = "http://127.0.0.1:$($s.port)"
Invoke-RestMethod "$base/api/status" -Headers $h
Invoke-RestMethod "$base/api/launch" -Method Post -Headers $h -ContentType 'application/json' -Body '{"group":"forza-drift","dryRun":true}'
```

`POST /api/launch` returns at once; poll `GET /api/status` until `job.state` is `done` or `failed`. All endpoints: [`docs/DESIGN.md`](../DESIGN.md#http-api-all-json-token-header-required-except-ping).

## For agents changing SimLaunch's code

Read [`AGENTS.md`](../../AGENTS.md) → *Changing the code*. In short: C# 5 only (the `csc.exe` in .NET Framework 4.8), no NuGet, build with `build.ps1`, test with `tests\smoke.ps1` (dry runs only, un-elevated headless server), and a new endpoint needs its MCP tool, CLI command and a line in `docs/DESIGN.md`.
