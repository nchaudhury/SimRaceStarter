# Installation

Windows 10 or 11. Needs .NET Framework 4.8, which is built into Windows 10 1903+ and Windows 11. Nothing else to install.

## 1. Download

| You want | Download from [Releases](https://github.com/nchaudhury/SimRaceStarter/releases/latest) |
|---|---|
| Just the dashboard | `SimLaunch.exe` |
| The dashboard plus the command line and MCP server for agents | `SimLaunch-<version>.zip` |

Put it in a folder of its own, for example `C:\Program Files\SimLaunch` (see step 4 for why that folder is best).

Windows SmartScreen may warn about an unsigned download: click **More info → Run anyway**.

## 2. First start

Double-click `SimLaunch.exe`.

1. Windows asks for administrator rights (UAC). Click **Yes**. Many wheel and telemetry tools only work when started as administrator, so the dashboard runs elevated. Click **No** and it still runs, but the top bar shows **Not admin**.
2. SimLaunch writes `simlaunch.json` next to the exe, from a built-in sample with an Assetto Corsa and a BeamNG group.
3. The dashboard opens as an app window of your default browser if it is Chromium-based (Chrome, Brave, Vivaldi), otherwise Edge. A tray icon appears with **Open dashboard** and **Exit**.

![Top bar: link status, admin status, clock and Exit](images/top-bar.png)

Green **Link** means the window is talking to the SimLaunch service. **Admin** (green) or **Not admin** (amber) shows whether apps can start as administrator.

Starting `SimLaunch.exe` again while it runs just brings the window back.

## 3. Make it yours

The sample paths probably do not match your PC. Open the **Apps** tab and click **Edit** on each app, then **Browse…** to pick its exe. Add the apps you use with **+ Add app**, and your games with **+ Add game**.

![The Apps tab lists every app and game with its path and rights](images/apps-tab.png)

Then build a group per game: see [Groups and profiles](Groups-and-Profiles.md). Or let an agent build the groups and profiles: [Agentic setup](Agentic-Setup.md). Apps and games are yours to add here; agents cannot add or change them.

Before the first real launch, click **Preview** on a card. It shows the exact program and arguments each step would use and starts nothing.

## 4. Optional: no UAC prompt, plus shortcuts

Run once, from a terminal in the SimLaunch folder:

```powershell
.\SimLaunchCli.exe install
```

It asks for UAC one more time, then creates:

- a scheduled task, so later starts skip the UAC prompt,
- a Desktop shortcut,
- a Start Menu folder `SimLaunch` with a `Launch <group name>` shortcut per group (pin those to Start, or bind them to a Stream Deck button).

`install` only works from a folder that only administrators can change, such as `C:\Program Files\SimLaunch`. The scheduled task starts SimLaunch as administrator without asking, so a copy in a folder any program can write to would be a way in. See [Security model](Security.md).

Run `install` again after you add or rename groups, or move the folder. `.\SimLaunchCli.exe uninstall` removes the task, the shortcuts and your admin approvals.

## Updating

Quit SimLaunch (tray icon → **Exit**), replace the exe(s), start it again. Your `simlaunch.json` stays.

## Build from source

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Uses the C# compiler that ships with Windows (.NET Framework 4.8): no SDK, no downloads. Produces `SimLaunch.exe` (UI embedded) and `SimLaunchCli.exe`. Quit the dashboard first, or the exe is locked.

Smoke test, dry runs only:

```powershell
powershell -File tests\smoke.ps1
```

Maintainers: pushing a tag like `v0.2.0` makes CI build, test and publish the release.
