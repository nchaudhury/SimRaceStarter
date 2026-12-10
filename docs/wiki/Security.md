# Security model

SimLaunch runs as administrator so it can start wheel and telemetry tools that need it. That makes it a target: any program running as you could try to use it to get admin rights. Here is how it stops that.

## Nothing runs as administrator without your OK

The first time SimLaunch is about to start something as administrator, Windows shows a **SimLaunch: run as administrator?** prompt with the exact program and arguments. The default button is **No**.

- Your **Yes** covers that exact program, arguments, folder and exe file. Change any of them, or update the app, and it asks again.
- Programs without admin rights cannot click the prompt for you (Windows blocks it).
- Approvals live in `HKLM\SOFTWARE\SimLaunch\Approved`, which only administrators can change. `uninstall` clears them.
- The prompt warns when the app's own folder can be changed without admin rights. Install such apps under `C:\Program Files` if you can.

If you click **No**, that step fails with *not approved to run as administrator* and nothing else happens.

## The local service

- Listens on `127.0.0.1` only and rejects other `Host` headers (no DNS rebinding).
- Every `/api/*` call except `/api/ping` needs a random per-run token (`X-SimLaunch-Token`). It is in `%LOCALAPPDATA%\SimLaunch\server.json` for the CLI and MCP. Web pages cannot call the API.
- **Stop** only touches processes in your own desktop session.

## Files

- The file API (and the agent file tools) only reach files inside an app's `configDirs`: text files up to 4 MB.
- It uses your normal user rights, even though the dashboard is elevated.
- Every write keeps a `.bak` of the old file. So does every config save (`simlaunch.json.bak`).

## `install` and the scheduled task

The scheduled task starts SimLaunch as administrator without a prompt. If its exe sat in a folder any program can write to, a program could swap it. So `install` refuses unless the SimLaunch folder can only be changed by administrators, such as `C:\Program Files\SimLaunch`. An elevated dashboard started from such a writable folder logs a warning.

In a protected folder, `simlaunch.json` can only be changed through the dashboard, the CLI, MCP or an elevated editor.

## Apps that must not run as admin

Apps start elevated by default; games do not. Set `"admin": false` (untick **Run as administrator**) for an app that must run with normal rights. OpenKneeboard, for example, refuses to run elevated.
