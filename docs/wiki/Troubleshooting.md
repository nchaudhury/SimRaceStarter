# Troubleshooting

First look at the **event log** on the right of the dashboard. Startup problems that happen before the window opens go to `%LOCALAPPDATA%\SimLaunch\simlaunch.log`.

![Event log](images/event-log.png)

| You see | Why | Fix |
|---|---|---|
| SmartScreen: *Windows protected your PC* | The exe is not code-signed. | **More info → Run anyway**. |
| **Not admin** (amber) in the top bar | You clicked No on the UAC prompt, or started it un-elevated. | Exit from the tray and start `SimLaunch.exe` again, then click Yes. Or run `install` once. |
| A step fails: *not approved to run as administrator* | You clicked No on SimLaunch's admin prompt. | Launch again and click Yes, or untick **Run as administrator** for that app if it does not need it. |
| A step fails: *not approved to run as administrator yet: start it once from the SimLaunch dashboard* | An agent, the CLI or a shortcut launched an admin step you have not approved (a new app, or new profile args). They cannot show the prompt. | Launch that group once from the dashboard and click Yes. After that, agents and shortcuts can launch it. |
| A dry run shows `[admin: needs approval in the dashboard]` | Same: that exact command line was never approved. | Launch it once from the dashboard. |
| An agent says *only the SimLaunch dashboard can add or change apps, games, settings or configDirs* | Agents and the CLI may only edit groups and the names and notes of apps and games. | Add or edit the app on the dashboard's **Apps** tab yourself. |
| A chip is amber, or **Missing** on the Apps tab | The exe was not found at `path` and `find` found nothing. | **Edit** the app and **Browse…** to its exe. |
| An app opens twice | `resend` is on for an app that does not forward launches. | Untick **Send profile to the running app**. Only SimHub and Simucube Tuner need it. |
| The profile does not switch in an app that is already running | `resend` is off, or the group gives that app no args. | Tick **Send profile to the running app**; give the group args. Or use **Restart**. |
| An app says it cannot run as administrator | Some apps refuse elevation. | Untick **Run as administrator** (`"admin": false`). |
| *Port 47800 is busy* | Another program uses the port. | Set `settings.port` in `simlaunch.json` to a free port. |
| The dashboard window does not open | A browser redirect tool swallows `--app` windows, or no Chromium browser was found. | Set `settings.browser` to the full path of `chrome.exe`, `brave.exe` or `msedge.exe`. |
| *NOT CONNECTED* in the window | SimLaunch was restarted, or the window's one-time link was already used (a reload of an old link, a copied URL). | Open the dashboard again from the tray icon or the Start menu. |
| *simlaunch.json edit ignored* in the log | Your hand edit is not valid JSON or fails validation. | Fix it in the **Config** tab: **Validate** points at the error. The last good config stays in use. |
| A save is refused | Duplicate id, app without `path`/`find`, game without `launch`, or a group names something that does not exist. | Read the error; see [Validation](Configuration.md#validation). |
| *a launch is already running* | One launch at a time. | Wait for it to finish. |
| `install` refuses | The folder can be changed without admin rights. | Move SimLaunch to `C:\Program Files\SimLaunch` and run `install` there. |
| An agent call hangs | A UAC prompt is waiting on your screen (the service was not running). | Answer it. Run `install` so it does not happen again. |
| `build.ps1` fails to write the exe | The dashboard is running from that folder. | `SimLaunchCli.exe quit`, then build. |

## Undo a config change

Copy `simlaunch.json.bak` over `simlaunch.json`. It is the file as it was before the last save. Only one level is kept.

## Still stuck

Open an issue with the event log lines and your `simlaunch.json` (remove anything private).
