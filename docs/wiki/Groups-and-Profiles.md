# Groups and profiles

A **group** is one card on the grid: a list of apps, started top to bottom, and optionally a game. Each app in a group can carry **profile arguments**. They replace that app's default arguments for that group only, and that is how one group loads your drift wheelbase profile while another loads your GT profile.

## Make a group

Click **+ New group** on the Grid. Type a name; the id fills itself in (you can change it).

![New group dialog](images/new-group-dialog.png)

1. **Game**: pick one, or *No game · apps only*. Untick **Start the game** to keep the game on the card but start it yourself.
2. **Color**: the card's accent.
3. **Apps**: tick the apps this group uses. Use **↑ ↓** to set the order; they start top to bottom.
4. **Profile args**: type them in the field next to an app, or double-click the field for suggestions. Leave it empty to use the app's default args.
5. **Save**, then **Preview** on the new card to check it.

## Profile suggestions

The editor suggests profiles for the two apps that switch by command line:

![Group editor with profile suggestions confirmed under SimHub and Simucube Tuner](images/group-editor-dialog.png)

- **SimHub**: every game code, as `-switchgame FH6`, `-switchgame AssettoCorsa`, ...
- **Simucube Tuner**: your own Tuner profiles, read from `%LOCALAPPDATA%\Simucube\Tuner\profiles\local\<device>\`. Picking one fills in `--tray --load <uuid>`. A green ✓ under the field confirms which profile the id belongs to (here *Forza Claude Drifiting* on a Simucube 2 wheelbase).

Simucube suggestions only appear when the Simucube Tuner app has that folder in its `configDirs`, as the sample config does.

## What happens on Launch

```mermaid
flowchart TD
    start([Launch]) --> each{For each app,<br/>top to bottom}
    each --> running{Already running?}
    running -- no --> s[Start it with the group's args<br/>or its default args] --> wait[Wait delayMs<br/>default 1.5 s] --> each
    running -- "yes, resend app<br/>and group has args" --> r[Send the new args<br/>to the running app] --> each
    running -- "yes, other app" --> skip[Leave it alone] --> each
    each -- done --> game[Start the game] --> done([Done])
```

**Restart** stops and restarts apps that are already running instead of leaving them alone.

## Switching profile without a restart

SimHub and Simucube Tuner pass a second launch on to the copy already running. Tick **Send profile to the running app** in their app editor (`"resend": true` in the config). Then going from your Assetto Corsa group to your Forza group switches SimHub's game and Tuner's wheelbase profile in place.

Do not tick it for other apps: they would open a second copy.

## Worked example: Forza drift

```json
{ "id": "forza-drift", "name": "Forza Horizon 6 · Drift", "game": "fh6", "launchGame": true, "color": "#b14cff",
  "apps": [
    { "id": "simhub",   "args": "-switchgame FH6" },
    { "id": "simucube", "args": "--tray --load 2b3f57bf-6392-48aa-95df-7d4c71571cbc" },
    { "id": "conspit" } ] }
```

![Preview of the Forza drift group](images/preview-plan.png)

- SimHub gets `-switchgame FH6`; Simucube Tuner loads the drift profile. If either is already running (say from the Assetto Corsa group), it just switches.
- Conspit Link has no profile args, so it starts with its defaults, or is left alone if it already runs.
- Then Forza Horizon 6 starts through `shell:AppsFolder\...`, without admin rights (games default to `"admin": false`).

A plain `forza` group is the same with a different Simucube profile id.

## Which apps can switch profile from the command line

| App | Profile from the command line | Args |
|---|---|---|
| Simucube Tuner | Yes, also while running | `--tray --load <profile-uuid>` |
| SimHub | Game selection, also while running | `-switchgame <GameCode>`, `-triggeraction <name>` |
| CrewChief V4 | Yes | `-game <GAME> -profile "<name>"`; `-c_exit` closes it |
| Content Manager (Assetto Corsa) | Race preset | launch `acmanager://race/quick?presetFile=<.cmpreset>` |
| Conspit Link 2.0 | No | It switches per game by itself (`Documents\ConspitLink_Setting\BaseSettings.json`). Needs admin. |
| Hush | No | Mute is a click in its window. Needs admin. |
| Forza EmuWheel | No | Reads `configuration.json` in its folder. Needs vJoy. |

SimHub game codes, CrewChief game names and sources for every row: [`docs/research-app-catalog.md`](../research-app-catalog.md).

### Where to find the ids

- **Simucube Tuner profile uuid**: the file name of the `.tdp` file under `%LOCALAPPDATA%\Simucube\Tuner\profiles\local\<device>\`. The `"name"` inside the file is the name Tuner shows. The group editor does this lookup for you.
- **SimHub game code**: the folder names under `<SimHub>\PluginsData` (`AssettoCorsa`, `FH6`, `BeamNgDrive`, `IRacing`, `LMU`, ...).
- **CrewChief profile**: the file names in `Documents\CrewChiefV4\Profiles`.
