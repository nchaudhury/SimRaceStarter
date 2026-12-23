# SimLaunch: one-click sim racing launcher for Windows

**Start SimHub, Simucube Tuner, CrewChief and your other sim-racing apps with the right profile for each game, then the game itself. One click, or one sentence to Claude.**

SimLaunch (repo: SimRaceStarter) is a free, open-source sim racing app launcher and profile switcher for Windows. Make one card per game, for example Assetto Corsa, iRacing, BeamNG.drive or Forza Horizon, tick the helper apps it needs, pick a SimHub game and a wheelbase (force feedback) profile, and launch it all in order. It has a dashboard, a command line and a built-in MCP server, so Claude or another AI agent can set it up and run it for you.

![SimLaunch dashboard: one launch card per sim racing game](docs/wiki/images/dashboard-grid.png)

Windows 10/11 · .NET Framework 4.8 (built in) · no installer, no dependencies · MIT license.

**📖 [Read the wiki](docs/wiki/Home.md)**: [Installation](docs/wiki/Installation.md) · [Dashboard tour](docs/wiki/Dashboard-Tour.md) · [Groups and profiles](docs/wiki/Groups-and-Profiles.md) · [Configuration](docs/wiki/Configuration.md) · [Command line](docs/wiki/CLI.md) · [Agentic setup](docs/wiki/Agentic-Setup.md) · [Security](docs/wiki/Security.md) · [Troubleshooting](docs/wiki/Troubleshooting.md)

## Features

- **One click per game**: a group starts your helper apps in order, with a delay between them, then the game.
- **Per-game profiles**: switch the Simucube Tuner wheelbase profile, the SimHub game, the CrewChief game and profile, or a Content Manager race preset. SimHub and Simucube Tuner switch in place if they are already running.
- **Preview before launch**: see the exact program and arguments of every step without starting anything.
- **Stop a group**: close everything a group started, the game too if you want.
- **Any game launcher**: start a game from its exe, a `steam://rungameid/<id>` link or a Microsoft Store / Xbox app (`shell:AppsFolder`) id.
- **Dashboard, tray icon, CLI and Start Menu shortcuts**: script launches from a terminal or a Stream Deck button.
- **AI agent ready**: a built-in MCP server lets Claude, Codex or another agent find your profile ids, build groups, preview and launch them.
- **Safe by default**: listens on `127.0.0.1` only, nothing runs as administrator without your OK, file access limited to each app's settings folders.
- **Tiny and portable**: one exe and one JSON file, built with the C# compiler that ships with Windows.

## Supported apps and sims

**Helper apps.** Any Windows program can be added as an app. These have per-game profile switching from outside the app:

| App | What SimLaunch can select |
|---|---|
| Simucube Tuner (Simucube 2 / 3 wheelbases) | Wheelbase profile |
| SimHub (dashboards, bass shakers, LEDs) | Game |
| CrewChief V4 (spotter and race engineer) | Game and profile |
| Content Manager (Assetto Corsa) | Quick Drive race preset |

Conspit Link 2.0, Hush, Forza EmuWheel and others, such as MOZA Pit House, Fanatec App or Logitech G HUB, are started with their own settings and their own game detection. Details for each app: [`docs/research-app-catalog.md`](docs/research-app-catalog.md).

**Sims.** Any game you can start from an exe, Steam or the Microsoft Store. The research catalog lists launch ids and process names for Assetto Corsa, Assetto Corsa Competizione, Assetto Corsa EVO, iRacing, Le Mans Ultimate, rFactor 2, Automobilista 2, BeamNG.drive, EA SPORTS WRC, DiRT Rally 2.0, F1 24 and F1 25, Forza Horizon 4, 5 and 6, Forza Motorsport, RaceRoom and Richard Burns Rally.

## Download

Download **[SimLaunch.exe](../../releases/latest/download/SimLaunch.exe)**, put it in a folder of its own and run it. On first run it writes `simlaunch.json` next to itself from a built-in sample.

Want the command line and the MCP server for agents too? Get `SimLaunch-<version>.zip` from [Releases](../../releases). Windows SmartScreen may warn about the unsigned download: **More info → Run anyway**.

## Quick start

1. **Start** `SimLaunch.exe` and accept the UAC prompt. The dashboard opens as an app window of your browser, with a tray icon.
2. **Point it at your apps**: on the **Apps** tab, **Edit** each app and **Browse…** to its exe. **+ Add app** / **+ Add game** for the rest.
3. **Make a group per game**: **+ New group** on the Grid, pick the game, tick the apps and give each a profile (double-click the field for suggestions).
4. **Preview**, then **Launch**.

![Group editor with SimHub and Simucube Tuner profiles](docs/wiki/images/group-editor-dialog.png)

Optional: move the folder to `C:\Program Files\SimLaunch` and run `SimLaunchCli.exe install` once. Later starts skip the UAC prompt, and you get a Start Menu shortcut per group. Details: [Installation](docs/wiki/Installation.md).

## Preview before you launch

**Preview** shows the exact program and arguments of every step and starts nothing.

![Preview of a launch: steps and command lines](docs/wiki/images/preview-plan.png)

Apps already running are left alone, except SimHub and Simucube Tuner, which switch profile in place. More: [Groups and profiles](docs/wiki/Groups-and-Profiles.md).

## Set it up with Claude (or any agent)

SimLaunch has an MCP server (`SimLaunchCli.exe mcp`), so an agent can read your setup, find your profile ids in the apps' own files, build groups, preview and launch them.

```powershell
claude mcp add --scope user simlaunch -- "C:\Program Files\SimLaunch\SimLaunchCli.exe" mcp
```

Claude Desktop, Codex or another client:

```json
{ "mcpServers": { "simlaunch": { "command": "C:\\Program Files\\SimLaunch\\SimLaunchCli.exe", "args": ["mcp"] } } }
```

Then ask:

- *"Set up a Forza drift group with my Simucube drift profile and preview it."*
- *"Which Simucube profiles do I have? Make the BeamNG group use the Default one."*
- *"Launch forza."* / *"Stop everything from the forza group, game too."*

Admin rights stay with you: only a launch from the dashboard can approve something to run as administrator (a Windows prompt shows the exact program and arguments, defaulting to **No**). Agents can launch what you approved, edit groups and profiles, but cannot add or change apps, games or settings.

Full guide, tool list, rules to give your agent and the HTTP API: **[Agentic setup](docs/wiki/Agentic-Setup.md)**. Agents working in this repo: see [`AGENTS.md`](AGENTS.md).

## Command line

```text
SimLaunchCli.exe launch <group> [--no-game] [--restart] [--dry-run] [--no-wait]
SimLaunchCli.exe stop <group> [--game]
SimLaunchCli.exe status | groups | config | open | quit | install | uninstall | mcp
```

More: [Command line](docs/wiki/CLI.md).

## Profile arguments per app

| App | From the command line | Args |
|---|---|---|
| Simucube Tuner | Yes, also while running | `--tray --load <profile-uuid>` |
| SimHub | Game selection, also while running | `-switchgame <GameCode>` |
| CrewChief V4 | Yes | `-game <GAME> -profile "<name>"` |
| Content Manager (AC) | Race preset | `acmanager://race/quick?presetFile=<.cmpreset>` |
| Conspit Link 2.0, Hush, Forza EmuWheel | No | Started with their own settings |

Sources: [`docs/research-app-catalog.md`](docs/research-app-catalog.md).

## Build from source

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Uses the C# compiler that ships with Windows: no SDK, no downloads. Quit the dashboard first (the exe is locked while it runs). Smoke test, dry runs only: `powershell -File tests\smoke.ps1`. Architecture and HTTP API: [`docs/DESIGN.md`](docs/DESIGN.md). Maintainers: pushing a tag like `v0.2.0` makes CI build, test and publish a release.

## Security in one paragraph

The service listens on `127.0.0.1` only and needs a per-run token. Nothing runs as administrator without your one-time OK per exact program and arguments, given in the dashboard; agents and the CLI cannot approve anything or change apps. File access is limited to each app's `configDirs`, with your normal user rights, and every write keeps a `.bak`. `install` only works from a folder that only administrators can change. Details: [Security model](docs/wiki/Security.md).

## Other platforms

The UI, the HTTP API and `simlaunch.json` are platform-neutral. Only the process and elevation layer is Windows-specific. See [`docs/DESIGN.md`](docs/DESIGN.md).
