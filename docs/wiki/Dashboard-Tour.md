# Dashboard tour

The dashboard has three tabs (**Grid**, **Apps**, **Config**) and an event log on the right.

## Grid

One card per group.

![The Grid tab](images/dashboard-grid.png)

### Reading a card

![A group card](images/group-card.png)

- **03**: the card's number. Press `1`–`9` to select a card, `Enter` to launch it.
- **Forza Horizon 6 · Drift**: the group name. Below it, the game and the group id (`forza-drift`) that the CLI, shortcuts and agents use.
- **Idle 0/4**: how many of the group's apps and game are running. It reads **Live** when all are, **Partial** when some are, **Launching** during a launch.
- **Chips**: the apps, in start order. The dot turns green while the app runs. A slanted colored bar after a name means the group gives that app a profile. Hover a chip to see its path and profile. An amber chip means the exe was not found.
- **✎** opens the group editor.

### The buttons

| Button | What it does |
|---|---|
| **Launch** | Starts the apps top to bottom, then the game. Apps already running are left alone, except that SimHub and Simucube Tuner get the new profile (see [resend](Groups-and-Profiles.md#switching-profile-without-a-restart)). |
| **Apps only** | Same, without the game. |
| **Restart** | Stops and restarts the group's apps that are already running. |
| **Preview** | A dry run: shows each step's exact program and arguments. Nothing starts. |
| **Stop** | Closes the group's apps. |

### Preview before you launch

![Preview: the launch plan as a row of lights and a list of command lines](images/preview-dry-run.png)

The lights show the steps in order; the list below them shows the command line of each step. Use this after every change. During a real launch the same panel shows each light going amber (starting), then green (started) or red (failed).

## Apps

Every app and game, with its path, default arguments and rights (**Admin** or **User**). **Start** and **Stop** act on one process. **Missing** means the exe was not found.

![The Apps tab](images/apps-tab.png)

**Edit**, **+ Add app** and **+ Add game** open a form:

![The app editor](images/app-editor-dialog.png)

- **Program**: an exe, a shortcut (`.lnk`), `steam://rungameid/<id>` or `shell:AppsFolder\<app id>`. **Browse…** opens a file picker.
- **Default args**: used when a group gives this app no profile.
- **Process name**: how SimLaunch tells the app is running. Blank = the exe name. `a|b` for several.
- **Run as administrator**: on by default for apps, off for games.
- **Send profile to the running app**: for SimHub and Simucube Tuner, which switch profile without a restart.
- **Notes**: free text. Agents read it, so put the app's command-line flags and profile ids here.

Renaming or deleting an app or game updates the groups that use it.

## Config

The raw `simlaunch.json`, for fields the forms do not show (`find`, `configDirs`, `workDir`, per-app `delayMs`, settings). **Validate** checks it, **Save** (or `Ctrl+S`) writes it. The server validates again before saving and keeps the previous file as `simlaunch.json.bak`.

![The Config tab](images/config-tab.png)

You can also edit `simlaunch.json` in a text editor while SimLaunch runs. It picks up the change; an invalid edit is ignored and logged, and the last good config stays.

All fields: [Configuration reference](Configuration.md).

## Event log

![The event log](images/event-log.png)

Every start, stop, profile switch, dry run and error, newest at the bottom. Errors are red, warnings amber.
