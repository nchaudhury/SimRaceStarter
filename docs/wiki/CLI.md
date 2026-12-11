# Command line

`SimLaunchCli.exe` is the console build of SimLaunch, in the release zip. Use it from a terminal, a script, a Stream Deck button or a scheduled task. `SimLaunch.exe` accepts the same commands but has no console, so you will not see their output.

Every command talks to the running service and starts it if needed (a UAC prompt, unless you ran `install`).

The CLI cannot approve anything to run as administrator, and cannot add or change apps, games or settings. A step that runs as administrator must have been launched once from the dashboard with that exact program and args; until then `launch` fails it with *not approved to run as administrator yet*, and `--dry-run` marks it `[admin: needs approval in the dashboard]`. The same goes for the Start Menu group shortcuts and Stream Deck buttons below.

## Commands

```text
SimLaunchCli.exe launch <group> [--no-game] [--restart] [--dry-run] [--no-wait]
SimLaunchCli.exe stop <group> [--game]
SimLaunchCli.exe start-app <id> [args...]     stop-app <id>
SimLaunchCli.exe start-game <id>              stop-game <id>
SimLaunchCli.exe status | groups | config | open | quit
SimLaunchCli.exe install | uninstall
SimLaunchCli.exe mcp                          MCP server on stdio
SimLaunchCli.exe help
```

| Flag | Meaning |
|---|---|
| `--no-game` | Start the apps, not the game (the dashboard's **Apps only**). |
| `--restart` | Restart apps that already run. |
| `--dry-run` | Show what would run; start nothing (the dashboard's **Preview**). |
| `--no-wait` | Return at once instead of waiting for the launch to finish. |
| `stop ... --game` | Close the game too. |

## Examples

List groups:

```text
> SimLaunchCli.exe groups
  ac                 Assetto Corsa                game: ac           apps: simhub, simucube, conspit, crewchief
  forza              Forza Horizon 6              game: fh6          apps: simhub, simucube, conspit
  forza-drift        Forza Horizon 6 · Drift      game: fh6          apps: simhub, simucube, conspit
  beamng             BeamNG.drive                 game: beamng       apps: simhub, simucube
```

Check a group before launching it:

```text
> SimLaunchCli.exe launch forza-drift --dry-run
  DRY-RUN   SimHub                 F:\SimHub\SimHubWPF.exe -switchgame FH6
  DRY-RUN   Simucube Tuner         F:\SimucubeTuner\sc-tuner.exe --tray --load 2b3f57bf-6392-48aa-95df-7d4c71571cbc
  DRY-RUN   Conspit Link           F:\Conspit Link 2.0\ConspitLink2.0.exe
  DRY-RUN   Forza Horizon 6        shell:AppsFolder\Microsoft.ForteBaseGame_8wekyb3d8bbwe!Forzahorizon6
  All set.
```

What is running:

```text
> SimLaunchCli.exe status
SimLaunch 0.3.0  [NOT administrator]
  -        SimHub
  -        Simucube Tuner
  -        Conspit Link
  -        CrewChief
  -        Assetto Corsa              (game)
  -        Forza Horizon 6            (game)
  -        BeamNG.drive               (game)
Last launch: Forza Horizon 6 · Drift - done
```

Done racing, close everything including the game:

```powershell
.\SimLaunchCli.exe stop forza-drift --game
```

## Shortcuts and Stream Deck

`SimLaunchCli.exe install` makes a Start Menu shortcut per group. To make your own, point a shortcut or a Stream Deck *Open* action at:

```text
"C:\Program Files\SimLaunch\SimLaunch.exe" launch forza-drift
```

Use `SimLaunch.exe` here, not `SimLaunchCli.exe`, so no console window flashes. Launch the group once from the dashboard first, so its admin steps are approved.

## HTTP API

The CLI is a thin client over a local HTTP API on `127.0.0.1`. Scripts in any language can call it; see [Agentic setup → HTTP API](Agentic-Setup.md#without-mcp-the-http-api) and the endpoint table in [`docs/DESIGN.md`](../DESIGN.md).
