# Security model

SimLaunch runs as administrator so it can start wheel and telemetry tools that need it. That makes it a target: any program running as you could try to use it to get admin rights. Here is how it stops that.

## Nothing runs as administrator without your OK

The first time SimLaunch is about to start something as administrator, Windows shows a **SimLaunch: run as administrator?** prompt with the exact program and arguments. The default button is **No**.

- Your **Yes** covers that exact program, arguments, folder and exe file. Change any of them, or update the app, and it asks again.
- The prompt only appears for something you started from the dashboard. Agents, the CLI and scripts never cause it (see below).
- Programs without admin rights cannot click the prompt for you (Windows blocks it).
- Approvals live in `HKLM\SOFTWARE\SimLaunch\Approved`, which only administrators can change. `uninstall` clears them.
- The exe's hash is computed fresh on every elevated start, while SimLaunch holds the file open, so it cannot be swapped between the check and the start. Nothing is cached.
- The prompt warns when the app's own folder can be changed without admin rights. Install such apps under `C:\Program Files` if you can.

If you click **No**, that step fails with *not approved to run as administrator* and nothing else happens.

## Agents, the CLI and scripts

The service hands out two tokens:

- **Automation token**, in `%LOCALAPPDATA%\SimLaunch\server.json`, used by the CLI, the MCP server and your scripts. It is never put in a URL.
- **Dashboard token**, never written to disk. The dashboard window opens at `http://127.0.0.1:<port>/#<one-time code>`; the page trades the code (single use, about 2 minutes) for its token with `POST /api/session`.

With the automation token a caller **can**:

- create, change and delete groups (which apps, their profile args, the game, the color);
- change the `name`, `notes` and `color` of apps and games;
- run dry runs, launch and stop groups, apps and games;
- read and write files inside an app's `configDirs`.

It **cannot**:

- add, delete or change apps or games (path, args, admin, process, find, folder, workDir, configDirs, resend, launch), or `settings`;
- open the file picker (`/api/browse`);
- approve anything to run as administrator. An admin step you have not approved yet fails with *not approved to run as administrator yet: start it once from the SimLaunch dashboard*. A dry run marks such steps `[admin: needs approval in the dashboard]`. Once you have launched it from the dashboard, agents can launch it too. New profile args in a group are a new command line, so they need one launch from the dashboard first.

## The local service

- Listens on `127.0.0.1` only and rejects other `Host` headers (no DNS rebinding).
- Every `/api/*` call except `/api/ping` and `/api/session` needs one of the two tokens (`X-SimLaunch-Token`). Web pages cannot call the API.
- The dashboard page has a Content-Security-Policy that keeps it from loading or sending anything to other hosts.
- **Stop** only touches processes in your own desktop session.
- The browser window is never started elevated.

## Files

- The file API (and the agent file tools) only reach files inside an app's `configDirs`: text files up to 4 MB.
- It refuses junctions and symbolic links inside those folders, and file listings skip them, so a link cannot point it elsewhere.
- It uses your normal user rights, even though the dashboard is elevated. So do the service's own writes to `%LOCALAPPDATA%\SimLaunch`.
- Every write keeps a `.bak` of the old file. So does every config save (`simlaunch.json.bak`).

## `install` and the scheduled task

The scheduled task starts SimLaunch as administrator without a prompt. If its exe sat in a folder any program can write to, a program could swap it. So `install` refuses unless the SimLaunch folder can only be changed by administrators, such as `C:\Program Files\SimLaunch`. An elevated dashboard started from such a writable folder logs a warning. `install` writes the task definition into a temp folder only administrators can change, so nothing can swap it before the task is created.

In a protected folder, `simlaunch.json` can only be changed through the dashboard, the CLI, MCP or an elevated editor.

## Limits

- Malware running as you that can read the browser's memory can take the dashboard token, and with it do anything the dashboard can, except click the admin prompt.
- If `simlaunch.json` sits in a folder you can write to, any program running as you can edit apps directly. The admin prompt still guards elevation, but run SimLaunch from `C:\Program Files\SimLaunch` so the config is admin-only.
- An app you approved runs as administrator; SimLaunch cannot make an untrustworthy app safe.

## Apps that must not run as admin

Apps start elevated by default; games do not. Set `"admin": false` (untick **Run as administrator**) for an app that must run with normal rights. OpenKneeboard, for example, refuses to run elevated.
