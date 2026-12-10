# SimLaunch wiki

SimLaunch starts your sim-racing helper apps (SimHub, Simucube Tuner, Conspit Link, CrewChief, ...) with the right profile for each game, then starts the game. One click, or one sentence to Claude.

![The SimLaunch dashboard: one card per game group](images/dashboard-grid.png)

## Pick your path

| I want to... | Read |
|---|---|
| Install it and launch my first group | [Installation](Installation.md) |
| Learn what every button does | [Dashboard tour](Dashboard-Tour.md) |
| Load a different wheelbase or SimHub profile per game | [Groups and profiles](Groups-and-Profiles.md) |
| Edit `simlaunch.json` by hand | [Configuration reference](Configuration.md) |
| Script it from a terminal or a Stream Deck | [Command line](CLI.md) |
| Let Claude, Codex or another agent set it up and run it | [Agentic setup](Agentic-Setup.md) |
| Understand the admin prompts | [Security model](Security.md) |
| Fix something that does not work | [Troubleshooting](Troubleshooting.md) |

## How it fits together

```mermaid
flowchart LR
    you([You]) --> dash[Dashboard window]
    you --> cli[SimLaunchCli.exe]
    agent([Claude / agents]) --> mcp[MCP server<br/>SimLaunchCli.exe mcp]
    dash --> api[(SimLaunch service<br/>127.0.0.1:47800)]
    cli --> api
    mcp --> api
    api --> cfg[[simlaunch.json]]
    api --> apps[SimHub · Simucube Tuner · Conspit Link · ...]
    api --> game[The game]
```

Everything goes through one local service, so the dashboard, the CLI and an agent always see the same config and the same running apps.

## Words used in this wiki

- **App**: a helper program, such as SimHub. It has a path, default arguments and a process name.
- **Game**: what starts last. An exe, a `steam://` link or a Microsoft Store `shell:AppsFolder\...` id.
- **Group**: a card on the grid. A list of apps, started top to bottom, plus an optional game.
- **Profile**: the arguments a group gives one of its apps, such as `-switchgame FH6` for SimHub. They replace that app's default arguments for that group only.
