# Research: app and game launch catalog

Collected 2026-12-08. Each fact is tagged:

- **confirmed** + URL: stated by an official doc, the app's source code, or a direct quote.
- **confirmed (local)**: seen on the author's PC (file on disk, exe manifest, strings in the binary).
- **community**: forum or third-party site, plausible but not official.
- **unverified**: my best knowledge, not checked. Verify before you hard-code it.

"No profile CLI" means I found no documented argument that selects a profile. It does not prove none exists.

## TL;DR: real profile/preset selection from outside the app

| App | Mechanism | Status |
|---|---|---|
| Simucube Tuner | `sc-tuner.exe --load <uuid>[,<uuid>]` (+ `--tray`) | confirmed |
| CrewChief V4 | `CrewChiefV4.exe -game <GAME> -profile "<name>"` | confirmed |
| SimHub | `SimHubWPF.exe -switchgame <GameCode>`, `-triggeraction <name>` | confirmed |
| OpenKneeboard | `OpenKneeboard-RemoteControl-SET_PROFILE.exe name "<profile>"` | confirmed |
| Joystick Gremlin | `joystick_gremlin.exe --profile <path.xml> --enable --start-minimized` | confirmed (source) |
| Content Manager | `acmanager://race/quick?presetFile=<path>` (starts a Quick Drive preset) | confirmed (source) |
| MAIRA (MarvinsAIRA 2.x) | only `-minimized` / `-tray`; per car/track switching is built in | confirmed (source) |
| Conspit Link 2.0 | no CLI; per-game auto switch keys in `Documents\ConspitLink_Setting\BaseSettings.json` | confirmed (local) |
| Moza, Fanatec App, G HUB, Thrustmaster, SRS, Trading Paints, RaceLab, iOverlay, Garage 61, Hush, EmuWheel | no profile CLI found; rely on the app's own game detection | see sections |

Admin warning: **OpenKneeboard refuses to run elevated**, and anything a launcher starts inherits the launcher's elevation (confirmed, https://github.com/OpenKneeboard/OpenKneeboard/blob/master/docs/troubleshooting/elevation.md). So run the launcher non-elevated and elevate only the apps whose manifest needs it (Conspit Link, Hush). Windows will show a UAC prompt for each.

---

## SimHub

| Item | Value | Status |
|---|---|---|
| Default exe | `C:\Program Files (x86)\SimHub\SimHubWPF.exe` | confirmed, https://github.com/SHWotever/SimHub/wiki/Command-line-interface |
| Process | `SimHubWPF` | confirmed (local) |
| Admin | No. Manifest is `asInvoker` | confirmed (local) |

CLI (introduced in 6.8.7; since 9.5.6 commands also work at first launch, before that SimHub had to be running). Source: https://github.com/SHWotever/SimHub/wiki/Command-line-interface (confirmed)

```
SimHubWPF.exe -minimize
SimHubWPF.exe -restore
SimHubWPF.exe -exit
SimHubWPF.exe -switchgame <GameCode>          # GameCode = folder name in <SimHub>\PluginsData
SimHubWPF.exe -startreplay <GameCode> "<file>.telemetry"
SimHubWPF.exe -triggeraction <ActionName>
SimHubWPF.exe -triggerinput <Name>             # also -triggerinputpress / -triggerinputrelease
```

- There is **no `-profile` flag**. `-switchgame` selects the game; SimHub then restores per-game settings itself. Profile switching from outside is possible via `-triggeraction` / `-triggerinput` bound to an action in SimHub (unverified that a "load profile" action exists for every plugin).
- A forum user reports `-switchgame` does not work for custom games (community, https://www.simhubdash.com/community-2/simhub-support/activate-custom-game-via-command-line).
- Settings: JSON files in `<SimHub>\PluginsData\` (`GameSettings.json`, `GlobalSimhubSettings.json`, per-plugin files in `PluginsData\Common\`, one folder per game). confirmed (local)

Game codes, checked as exact string literals in `SimHubWPF.exe` 9.13.5 (confirmed (local)). Folders that already exist on the author's PC: `AssettoCorsa`, `IRacing`, `FH6`.

| Game | GameCode |
|---|---|
| Assetto Corsa / ACC / AC EVO / AC Rally | `AssettoCorsa` / `AssettoCorsaCompetizione` / `AssettoCorsaEVO` / `AssettoCorsaRally` |
| iRacing | `IRacing` |
| Le Mans Ultimate / rFactor 2 | `LMU` / `RFactor2` |
| Automobilista 2 | `Automobilista2` |
| RaceRoom | `RRRE` |
| BeamNG.drive | `BeamNgDrive` |
| EA WRC | `EAWRC23` |
| F1 23 / 24 / 25 | `F12023` / `F12024` / `F12025` |
| Forza Horizon 4 / 5 / 6 | `FH4` / `FH5` / `FH6` |
| Forza Motorsport (2023) / FM7 | `FM8` / `FM7` (FM8 is most likely the 2023 game: unverified) |
| Richard Burns Rally | `RBR` |
| DiRT Rally 2.0 | not found as an exact literal. Check the `PluginsData` folder name after first use (unverified) |

## Simucube Tuner (Simucube 2 / 3, ActivePedal)

| Item | Value | Status |
|---|---|---|
| Default exe | `C:\Program Files\SimucubeTuner\sc-tuner.exe` | confirmed (doc example), https://docs.simucube.com/TunerSoftware/commandlineoptions.html |
| Process | `sc-tuner` | confirmed (local) |
| Admin | No. `asInvoker` | confirmed (local) |

CLI, `sc-tuner.exe [options] [profile file...]`. A second launch passes its arguments to the running instance. confirmed, https://docs.simucube.com/TunerSoftware/commandlineoptions.html

| Flag | Meaning |
|---|---|
| `--load uuid1,uuid2` | Activate profiles by UUID (one per device). Overwrites unsaved changes |
| `--tray` | Tray icon only, no window. On a second instance it does not raise the window |
| `--start-all` | Start all devices. **Devices will move.** Only works on a second instance |
| `--no-minimize-to-tray` | Closing the window exits the app |
| `--read-only-mode` / `--locked-mode` / `--normal-mode` | Lock profile editing or changing |
| `<file.tdp>` | Import profile file (shows an import dialog) |
| `--help`, `--version` | |

- Tuner 2.5+ can make this shortcut for you: Overview, hamburger menu, "Create shortcut for profiles" (confirmed, https://simucube.com/SIMUCUBE-TUNER-2-5/).
- **How to get the UUID**: profiles are JSON files `%LOCALAPPDATA%\Simucube\Tuner\profiles\local\<device>\<uuid>.tdp`. The file name is the UUID; the `"name"` key holds the display name. Example on the author's PC: `wheel_base_sc2_wheelbase\e1d635b2-62bd-47f9-8134-182201e480a7.tdp` = "Forza". A launcher can map name to UUID by reading these files. confirmed (local)
- Other files: `%LOCALAPPDATA%\Simucube\Tuner\Tuner.db`, `%APPDATA%\Simucube\Tuner.ini`, `Documents\SimucubeTuner\` (game configs, logs). confirmed (local)
- Built-in automatic profile switching per sim or per car, using process detection (confirmed, https://docs.simucube.com/TunerSoftware/userinterface/automaticprofileswitch.html).
- Recommended launcher call: `sc-tuner.exe --tray --load <uuid>`. If Tuner is already running, the same call switches the profile.

## Conspit Link 2.0

| Item | Value | Status |
|---|---|---|
| Default path | unknown (installer lets the user pick) | unverified |
| Process | `ConspitLink2.0` | confirmed (local) |
| Admin | **Yes**. Manifest is `requireAdministrator` | confirmed (local) |
| CLI | None documented. The binary only has internal switches (`--device-worker`, `--splash`, `-quickstart`). Do not use them. | confirmed (local), no web docs found |

Settings (JSON, editable). confirmed (local):
- `Documents\ConspitLink_Setting\BaseSettings.json`, for example `"AresAutoChangeConfig": "open"` and `"AresGameSelectName": "ASSETTO_CORSA"` (same pair with an `AresApex` prefix). This is per-game automatic config switching plus the selected game. A launcher could write `AresGameSelectName` before it starts Conspit Link (unverified that the app honours an edit made while it is closed).
- `Documents\ConspitLink_Setting\GameMatchSteamGame.json` maps game keys to Steam names: `ASSETTO_CORSA`, `ASSETTO_CORSA_COMPETIZIONE`, `ASSETTO_CORSA_EVO`, `AUTOMOBILISTA2`, `DIRT_RALLY_2.0`, `EA_WRC`, `F1_24`, `F1_25`, `FORZA_HORIZON_5`, `FORZA_HORIZON_6`, `FORZA_MOTORSPORT_8`, `IRACING`, `LEMANS_ULTIMATE`, `RACE_ROOM_RACING_EXPERIENCE`, `RFACTOR2`, `RICHARD_BURNS_RALLY`, and others.
- `Documents\ConspitLink_Setting\Settings.json` (UDP port 20778, exit option); per-device folders `ConspitAresToGameConfig\`, `MAX01V2\`.
- Wheel presets: `Documents\ConspitFile\*.300GT`, `*.290GP`, `*.310GT`, `*.MAX01`, `*.PW1`.
- Qt application. No HTTP or IPC API found.

## MOZA Pit House

| Item | Value | Status |
|---|---|---|
| Default dir | `C:\Program Files (x86)\MOZA Pit House\` | confirmed, https://support.mozaracing.com/en/support/solutions/articles/70000625635-moza-pit-house-user-manual |
| Exe / process | `MOZA Pit House.exe` / `MOZA Pit House` | community, https://www.advanceduninstaller.com/MOZA-Pit-House-4dae50d78451836324a7eec22e14f9d5-application.htm |
| Preset library | `Documents\MOZA Pit House\PresetLibrary` | confirmed (manual above) |
| CLI | **None found.** A customer asked Moza how to load a preset by script or SDK, and no answer is public (https://support.mozaracing.com/support/discussions/topics/70000509478) | confirmed absence of docs |
| Admin | unknown | unverified |

- Updates exit the app and run `MaintenanceTool.exe` (confirmed, same manual).
- Alternatives: Boxflat (Linux only, reverse-engineered, per-game presets) https://github.com/Lawstorant/boxflat. A "Moza-Cmd" Windows CLI that needs Pit House closed was mentioned in search results, but I could not find its repo (unverified).

## Fanatec App (and legacy Control Panel / FanaLab)

| Item | Value | Status |
|---|---|---|
| Exe path / process | not documented. A forum post names a "Fanatec App" process plus a `FanatecService` service | community, https://forum.fanatec.com/discussion/comment/136891 |
| Legacy FanaLab | `C:\Program Files (x86)\Fanatec\FanaLab\Control\FanaLab.exe` | community, https://forum.fanatec.com/discussion/comment/54070 |
| FanaLab profiles | `%LOCALAPPDATA%\Fanatec\FanaLab\settings\` and `...\xml\` | community, https://forum.fanatec.com/discussion/comment/95450 |
| Profile CLI | **None.** FanaLab: "not possible" (https://bi.fanatec.com/discussion/comment/58637/). Fanatec App: none documented | confirmed absence (FanaLab) |
| Per-game switching | Built in. Set a profile as the favourite or default for a game and it loads when the game is detected. A game exe can be added manually | confirmed, https://help.fanatec.com/hc/en-us/articles/44193747165073-How-to-Manually-Add-an-EXE-Game-Path-to-the-Fanatec-App |

- Fanatec says not to run FanaLab and the Fanatec App together, and the old Driver/Control Panel is end-of-life (confirmed, https://www.fanatec.com/s/download-apps-driver).
- The legacy Control Panel is a `joy.cpl` property page: open it with `control joy.cpl` (unverified that it opens the Fanatec page directly).

## Logitech G HUB

| Item | Value | Status |
|---|---|---|
| Exe | `C:\Program Files\LGHUB\lghub.exe`. The updater `lghub_updater.exe` in the same folder runs as a service | community, https://silentinstallhq.com/logitech-g-hub-silent-install-how-to-guide/ |
| Processes | `lghub`, `lghub_agent`, `lghub_updater` | unverified |
| Settings | `%LOCALAPPDATA%\LGHUB\settings.db` (SQLite, holds all profiles) | confirmed, https://support.logi.com/hc/articles/1500005396981 |
| CLI | `--background` / `--minimized` (start hidden) | community only, https://www.pcrisk.com/blog/windows/13932-logitech-g-hub-not-opening |
| Profile CLI | **None.** Profiles switch automatically when a game exe linked to the profile is running | confirmed (behaviour), https://support.logitech.com/article/26854 |

## Thrustmaster

- Wheel settings live in the Windows Game Controllers applet: `control joy.cpl` opens the device list (Windows built-in, confirmed). Thrustmaster's own property page has **no CLI and no profiles** (unverified; no docs found).
- T.A.R.G.E.T (flight gear only) uses `.fcf` profiles with a GUI "Run" button (confirmed, https://support.thrustmaster.com/en/kb/1854-en/). Not relevant for wheels.

## CrewChief V4

| Item | Value | Status |
|---|---|---|
| Default exe | `C:\Program Files (x86)\Britton IT Ltd\CrewChiefV4\CrewChiefV4.exe` | community, https://github.com/lowlyocean/CrewChiefV4/blob/master/help.txt |
| Process | `CrewChiefV4` | confirmed (local) |
| Admin | No. `asInvoker` | confirmed (local) |
| Profiles | `Documents\CrewChiefV4\Profiles\*.json` (for example `defaultSettings.json`) | confirmed (local) |

CLI. confirmed, https://tonywhitley.github.io/Help/GameSpecific_CommandLineSwitches.html

```
CrewChiefV4.exe -game RACE_ROOM
CrewChiefV4.exe -profile "my favorite game my awesome profile"   # profile file name, no .json (unverified on extension)
CrewChiefV4.exe -c_exit        # close running instance
-cpu1..-cpu8, -nodevicescan, -skip_updates, -debug, -sound_test
```

`-game` values. The doc lists: RACE_ROOM, PCARS2, PCARS_64BIT, PCARS_32BIT, PCARS_NETWORK, PCARS2_NETWORK, RF1, ASSETTO_64BIT, ASSETTO_32BIT, RF2, RF2_64BIT, IRACING, F1_2018, F1_2019, ACC, AMS2, AMS2_NETWORK, AMS, FTRUCK, MARCAS, GSC. The source adds RBR, DIRT, DIRT_2, F1_2020, F1_2021, GTR2, ASR (confirmed, https://gitlab.com/mr_belowski/CrewChiefV4/-/blob/master/CrewChiefV4/GameDefinition.cs). `LMU` appears in community autostart configs (community, https://www.overtake.gg/threads/crewchief-auto-start.180147/page-2); the 4.19 binary on the author's PC should be checked.

- RaceLab's Tools Manager starts CrewChief with `-minimized` by default (community, https://docs.racelab.app/docs/advanced-features/tools-manager). `-minimized` is not in the official switch list (unverified).
- The same GameDefinition.cs also lists the **game process names** CrewChief watches for. They are used in the games table below.

## Trading Paints

| Item | Value | Status |
|---|---|---|
| Exe | `C:\Program Files (x86)\Rhinode LLC\Trading Paints\Trading Paints.exe` (+ `TP Updater.exe`) | community, https://www.advanceduninstaller.com/Trading-Paints-2cdf95e5e265a57d0b3370ee3b6a7013-application.htm |
| Process | `Trading Paints` | unverified |
| CLI / profiles | None found. Lives in the tray; "X" does not exit | confirmed, https://help.tradingpaints.com/downloader/how-do-i-completely-close-the-trading-paints-downloader/ |
| Note | iRacing-only. MAIRA 2.x has a built-in Trading Paints downloader | confirmed, https://github.com/mherbold/MarvinsAIRARefactored |

## RaceLab

| Item | Value | Status |
|---|---|---|
| Exe | `%LOCALAPPDATA%\racelabapps\RacelabApps.exe`; also `Update.exe` and `RaceLabVROverlay.exe` | community, https://advanceduninstaller.com/RacelabApps-4ca39cc0460190fb6fd34125ed372562-application.htm |
| Process | `RacelabApps` | community |
| CLI | None documented. The `Update.exe` layout suggests a Squirrel installer, so `Update.exe --processStart RacelabApps.exe` should start the current version | unverified |
| Overlap | RaceLab has its own **Tools Manager** that auto-starts other apps "With RaceLab" or "With Sim", with an Arguments field, and finds apps through the registry or common folders | confirmed, https://docs.racelab.app/docs/advanced-features/tools-manager |

## Garage 61

- No official doc found for the Windows agent exe, path, or CLI. iRacing-only telemetry uploader (confirmed scope, https://coachdaveacademy.com/tutorials/coach-dave-delta-vs-garage-61-which-is-best-for-you/). Find the exe on the rig and treat it as a plain "start if not running" app. **unverified**

## iOverlay

- Exe `iOverlay.exe` (community, https://www.ioverlay.app/downloads/docs/vr/iOverlayVR_OpenKneeboard.pdf). Install path not documented. Has a "Minimize to system tray" setting; no CLI documented (confirmed, https://ioverlay.app/help). iRacing-only.

## OpenKneeboard

| Item | Value | Status |
|---|---|---|
| Exe | `C:\Program Files\OpenKneeboard\bin\OpenKneeboardApp.exe`. The bin folder is also written to `HKCU\Software\Fred Emmott\OpenKneeboard\InstallationBinPath` | confirmed, https://github.com/OpenKneeboard/OpenKneeboard/blob/master/docs/api/registry-values.md |
| Remote controls | `C:\Program Files\OpenKneeboard\utilities\OpenKneeboard-RemoteControl-*.exe` (v1.9+ also `...\InstallationUtilitiesPath`) | confirmed, https://github.com/OpenKneeboard/OpenKneeboard/blob/master/docs/features/remote-controls.md |
| Settings | v1.9+: `%LOCALAPPDATA%\OpenKneeboard\Settings`; v1.8 and older: `Saved Games\OpenKneeboard`. The author says **do not write tools that edit them** | confirmed, https://github.com/OpenKneeboard/OpenKneeboard/blob/master/docs/faq/index.md |
| Admin | **Must not run as admin** | confirmed (see TL;DR) |

```
OpenKneeboard-RemoteControl-SET_PROFILE.exe name "My Profile"
OpenKneeboard-RemoteControl-SET_PROFILE.exe guid <GUID>         # v1.9+ (the older "id" form was removed)
OpenKneeboard-RemoteControl-SET_TAB.exe name "Radio Log" 0 1
```

Also: NEXT/PREVIOUS_PROFILE, HIDE, SHOW, TOGGLE_VISIBILITY, RECENTER_VR. Switching profile discards notes and bookmarks. There are C, Lua and Python APIs as well (https://github.com/OpenKneeboard/OpenKneeboard/tree/master/docs/api).

## MarvinsAIRA (MAIRA)

| Item | 1.x "classic" (unmaintained) | 2.x "Refactored" (current) |
|---|---|---|
| Exe | `{autopf}\MarvinsAIRA\MarvinsAIRA.exe` | `{autopf}\Marvin's Awesome iRacing App\MarvinsAIRARefactored.exe` |
| Settings | `Documents\...\Settings.xml` | `Documents\MAIRA\` (renamed from `Documents\MarvinsAIRA Refactored\`) |
| Installer | Inno Setup, `PrivilegesRequired=lowest`, so `{autopf}` = `%LOCALAPPDATA%\Programs` for a per-user install or `C:\Program Files` for all users | same |

Sources (confirmed): https://github.com/mherbold/MarvinsAIRA (InstallScript.iss, App.Settings.cs) and https://github.com/mherbold/MarvinsAIRARefactored (InnoSetup/MarvinsAIRA.iss, App.xaml.cs).

- 2.x CLI (confirmed, App.xaml.cs): `-minimized` / `-m` and `-tray` / `-t`. A `/` prefix also works. **No profile flag.**
- 2.x switches settings automatically per car and track ("contexts"). It also has its own **App manager** that launches other sim apps, and a game bridge for LMU, rF2, AC, ACC, AC EVO, AC Rally and RaceRoom (confirmed, README).
- Process: `MarvinsAIRARefactored` (2.x), `MarvinsAIRA` (1.x). Not admin.

## Joystick Gremlin

- CLI from the source (confirmed, https://github.com/WhiteMagic/JoystickGremlin/blob/develop/joystick_gremlin.py):
  - `--profile <path>`: profile XML to load on startup
  - `--enable`: activate on launch
  - `--start-minimized`
- Exe: `joystick_gremlin.exe`, default `C:\Program Files (x86)\H2ik\Joystick Gremlin\` (unverified). Logs in `%USERPROFILE%\Joystick Gremlin\` (community). The GremlinEx fork stores profiles in `%USERPROFILE%\Joystick Gremlin Ex` (confirmed, https://muchimi.github.io/JoystickGremlinEx/usage). Gremlin also has its own process-based automatic profile activation (unverified). Needs vJoy.

## Content Manager (Assetto Corsa)

| Item | Value | Status |
|---|---|---|
| Exe | Portable, wherever the user puts it. | confirmed (local) |
| Process | `Content Manager` | confirmed (local) |
| Settings | `%LOCALAPPDATA%\AcTools Content Manager\`; Quick Drive presets in `...\Presets\Quick Drive\` | confirmed (local) |
| Admin | No. `asInvoker` | confirmed (local) |

`acmanager://` URIs, also accepted as a command-line argument. confirmed, https://github.com/gro-ove/actools/blob/master/AcManager/Tools/ArgumentsHandler.Commands.cs and `ArgumentsHandler.Race.cs`:
- `acmanager://launch`: just opens CM
- `acmanager://race/quick?presetFile=<path to .cmpreset>`: starts Quick Drive with that preset. Also `preset=<inline>` or `presetData=<base64>`, optional `assistsFile=`, and `loadPreset=1` to open the preset without starting
- `acmanager://race/config?configFile=<race.ini>`: starts AC with a prepared race.ini
- `acmanager://race/online/join?ip=..&httpPort=..&car=..`: joins a server
- `acmanager://csp/...`, `replay`, `rsr`, `lobby` and others exist

A launcher can therefore start AC with a given car, track and assists through CM. The URI handler is registered by CM itself (unverified exactly when it registers). On Linux these links only work when AC and CM are not already running (community, https://vronlinux.org/docs/games/assetto-corsa/).

## Forza EmuWheel 1.4a + Hush (FirstPlatoLV)

All confirmed (local), by inspecting `G:\Downloads 2\forza_emuwheel_v1.4a\`:
- `Forza EmuWheel.exe` (file version 1.3.1.0, WPF, `asInvoker`): reads `configuration.json` in its folder (device GUIDs and axis map; here: Simucube 2 Pro) and feeds a vJoy device. Process `Forza EmuWheel`. No command-line arguments used (no `GetCommandLineArgs`).
- `Configurator.exe`: GUI that writes `configuration.json`.
- `Hush.exe` (1.3.1.0, WPF, **`requireAdministrator`**): GUI with Mute/Unmute. It rewrites `HKLM\SYSTEM\CurrentControlSet\Enum\HID\...` HardwareID usage values (`HID_DEVICE_UP:0001_U:0004/0005`) and `...\Control\GameInput\Devices\` to hide the real wheel from Forza, and imports `registry\vjoy.reg` with `regedit.exe /s`. **No CLI**, so mute/unmute needs a click.
- Usage order: mute the wheel in Hush, start EmuWheel, then start the game. Unmute to use the wheel natively again (community, https://forums.sim-pli.city/post/268).
- Source re-implementation: https://github.com/EmuWheel-RE/Feeder (replaces `Forza EmuWheel.exe`).

## Sim Racing Studio (SRS)

- Settings: `Documents\SimRacingStudio 2.0\config.ini` (holds `webui_port`, default browser). Profiles live in the in-app Profile Manager, can be exported as zip, and `.srs` files import on double-click. SRS switches the vehicle profile automatically (confirmed, https://simracingstudio.freshdesk.com/support/solutions/articles/35000208992-profile-manager-for-motion-wind-shake-and-other-devices and https://simracingstudio.freshdesk.com/support/solutions/articles/35000200065-srs-stuck-on-loading-freezes-or-crashes).
- Support recommends "Run as administrator" when it is stuck or crashes (confirmed, same article).
- Exe name, install path and CLI not documented (unverified). It serves a web UI on `webui_port` (for example 43733); no public API docs found.

## Kapps

- Almost nothing public. Third-party overlays are added to Kapps as "Add Custom Overlay" URLs (community, https://github.com/Labtreeo/Laptics_Dash). Exe, path and CLI unknown. **unverified**

## Fanaleds

- Third-party Fanatec wheel LED app, mentioned on the Fanatec forum (https://forum.fanatec.com/discussion/comment/43456). No docs, exe or CLI found. **unverified**

## vJoy / x360ce

- vJoy on the author's PC: `C:\Program Files\vJoy\x64\vJoyConf.exe` 2.1.9.1, plus JoyMonitor, vJoyList, vJoyFeeder (confirmed (local)). A driver, so nothing to "start" per game. Joystick Gremlin and EmuWheel need it. The `vJoyConfig.exe` CLI exists (for example `vJoyConfig 1 -f -a x y z -b 16`; unverified syntax). Changing it needs admin.
- x360ce: portable `x360ce.exe` that writes `xinput1_3.dll` + `x360ce.ini` into the game folder (per-game by design). No launcher action needed (unverified).

---

## VR

### OpenXR Toolkit
- Settings per application under `HKCU\Software\OpenXR_Toolkit\<app name as reported by the game>`. Some global overrides are under `HKLM\SOFTWARE\OpenXR_Toolkit` (confirmed, https://mbucchia.github.io/OpenXR-Toolkit/other-features; community for the key layout, https://forums.flightsimulator.com/t/openxr-and-its-use-in-other-games/341563/2).
- Companion app (`companion.exe` in `C:\Program Files\OpenXR-Toolkit\`, unverified path) can disable the toolkit per app. No CLI. It is an API layer, so it needs no launch. The project is no longer maintained (unverified).
- A launcher could swap per-game presets by exporting and importing that HKCU subkey (`reg export` / `reg import`) while the game is closed (unverified, but plain registry).

### SteamVR
- App id **250820** (confirmed, Steam API). Start with `steam://rungameid/250820` (community log, https://github.com/alvr-org/ALVR/issues/2533).
- Exe: `<Steam>\steamapps\common\SteamVR\bin\win64\vrstartup.exe`. Processes: `vrserver`, `vrmonitor`, `vrcompositor` (community, https://steamdb.info/app/250820/config). Settings: `<Steam>\config\steamvr.vrsettings` (JSON, unverified).
- This PC has a leftover SteamVR folder only (confirmed (local)).

### Oculus / Meta Link (Meta Quest Link app)
- Runtime: `C:\Program Files\Oculus\Support\oculus-runtime\OVRServer_x64.exe`; service `OVRService` (community, https://communityforums.atmeta.com/discussions/dev-pcvr/proper-way-to-pause-the-ovr-service/274811).
- Client: `...\Support\oculus-client\OculusClient.exe`, **renamed `Client.exe` in a late-2025 update** (community, https://communityforums.atmeta.com/discussions/GamesApps/oculus-program-launching-automatically-when-windows-starts/1132679). Search for both names.
- Starting the service needs admin: `net start OVRService` (community, same thread). Oculus Debug Tool can also start and stop it (confirmed, https://developer.oculus.com/documentation/native/pc/dg-debug-tool).
- Not installed on the author's PC (confirmed (local)).

---

## Games

Steam app ids were all checked against `store.steampowered.com/api/appdetails` (confirmed). Launch with `steam://rungameid/<id>`. Process names come from CrewChief's `GameDefinition.cs` (https://gitlab.com/mr_belowski/CrewChiefV4/-/blob/master/CrewChiefV4/GameDefinition.cs) where marked "CC".

| Game | Steam id | Main process (no .exe) | Status / notes |
|---|---|---|---|
| Assetto Corsa | 244210 | `acs` (game); `AssettoCorsa` is the launcher | CC + confirmed (local). Steam starts `AssettoCorsa.exe` (or CM if it replaced it). Prefer CM `acmanager://` to pick car and track |
| Assetto Corsa Competizione | 805550 | `AC2-Win64-Shipping` | CC. Steam shows a launch dialog (VR choices): unverified |
| Assetto Corsa EVO | 3058630 | `AssettoCorsaEVO` | community (user log, https://www.codeweavers.com/support/forums/general?msg=342391&t=27) |
| iRacing | 266410 | Sim: `iRacingSim64DX11`. UI: `iRacingUI` | CC; UI confirmed, https://support.iracing.com/support/solutions/articles/31000171857-unexpected-error-when-launching-iracing |
| Le Mans Ultimate | 2399420 | `Le Mans Ultimate` | unverified process. VR: older guides used Steam launch option `+VR`; since v1.0 VR is a normal launch option, so the hack is not needed (community, https://coachdaveacademy.com/tutorials/virtual-reality-guide-for-le-mans-ultimate/) |
| rFactor 2 | 365960 | `rFactor2` | CC. Steam starts a launcher/mod manager first (unverified) |
| Automobilista 2 | 1066890 | `AMS2AVX` (alt `AMS2`) | CC. Steam shows a launch dialog (OpenVR / Oculus / 2D). A user reports `+VR` on a shortcut to AMS2AVX.exe (community, https://forum.reizastudios.com/goto/post?id=69025). OpenXR needs the OpenComposite `openvr.dll` swap (community) |
| BeamNG.drive | 284160 | `BeamNG.drive` (launcher exe `BeamNG.drive.exe`; the x64 child is `BeamNG.drive.x64`, unverified) | confirmed (local) path. Renderer args `-gfx dx11`, `-gfx vk`, `-gfx d3d12` (confirmed, https://documentation.beamng.com/support/troubleshooting/direct3d12/). VR is an in-game toggle, not an arg (confirmed, https://documentation.beamng.com/support/vr) |
| EA SPORTS WRC | 1849250 | `WRC` | unverified process. Goes through EA app + EA Javelin anticheat |
| DiRT Rally 2.0 | 690790 | `dirtrally2` | unverified. VR is chosen in the Steam launch dialog; no VR flag found |
| F1 25 | 3059520 | `F1_25` | community (EA forum Event Viewer logs, https://forums.ea.com/idea/f1-25-bug-reports-en/anticheat---ctd/13668750/comments/13669411). EA app + Javelin |
| F1 24 | 2488620 | `F1_24` | unverified (same pattern) |
| Forza Horizon 5 (Steam) | 1551360 | `ForzaHorizon5` | unverified process |
| Forza Horizon 4 (Steam) | 1293830 | `ForzaHorizon4` | unverified process |
| Forza Motorsport 2023 (Steam) | 2440510 | `forza_steamworks_release_final` | community, https://steamcommunity.com/app/2440510/discussions/4/595143265765869171/ |
| RaceRoom | 211500 | `RRRE64` (alt `RRRE`) | CC. Exe in `Game\x64\`. Community args `-webdev`, `-webHudUrl=` (https://simracingsystem.com/printthread.php?tid=7835) |
| Richard Burns Rally | not on Steam | `RichardBurnsRally_SSE` | CC. Usually installed with RSF (rallysimfans.hu) and started from its launcher (unverified) |

### iRacing launch behaviour
- `steam://rungameid/266410` (or the iRacing shortcut) opens the **UI** (`iRacingUI.exe` in `<iRacing>\ui\`). The **sim** (`iRacingSim64DX11.exe`) is started by the UI only when you join a session, so you cannot launch the sim directly (community; a Steam user reports Steam opening the UI/web launcher, https://steamcommunity.com/app/266410/discussions/0/535152511373776365).
- Default non-Steam install: `C:\Program Files (x86)\iRacing` (confirmed, iRacing support link above). User config: `Documents\iRacing\app.ini` (confirmed, https://support.iracing.com/support/solutions/articles/31000178873-iracing-ui-crashing-or-stuck-on-welcome-to-iracing-).
- Practical result: helper apps should watch for `iRacingSim64DX11`, but "game started" for the launcher is `iRacingUI`.

### Microsoft Store / Xbox app Forza titles
- Both Forza Horizon and Forza Motorsport ship on **Steam and on the Microsoft Store / Game Pass**. Store builds launch through `shell:AppsFolder\<PackageFamilyName>!<AppId>`:
  - `explorer.exe shell:AppsFolder\<AUMID>` or `Start-Process "shell:AppsFolder\<AUMID>"`.
  - Get the real AUMID with PowerShell `Get-StartApps | ? Name -like '*Forza*'` (the AppID column). Do not hard-code it.
- **Forza Horizon 6 (the author's PC, Store):** `shell:AppsFolder\Microsoft.ForteBaseGame_8wekyb3d8bbwe!Forzahorizon6`. Exe `C:\XboxGames\Forza Horizon 6\Content\forzahorizon6.exe`, process `forzahorizon6` (confirmed (local)). There is also a `msgamelaunch://shortcutLaunch/?ProductId=9NR1R1XWLCNB&Exe=Forzahorizon6` link.
- Forza Horizon 5 Store: package `Microsoft.624F8B84B80_8wekyb3d8bbwe`, AppId probably `ForzaHorizon5` (**unverified**, check with Get-StartApps). Store product id 9NNX1VVR3KNQ (confirmed, https://www.microsoft.com/store/apps/9NNX1VVR3KNQ).
- Forza Horizon 4 Store: package `Microsoft.SunriseBaseGame_8wekyb3d8bbwe` (community, https://forums.forza.net/t/where-does-the-pc-version-install-to/63749).
- Forza Motorsport 2023 Store: process `forza_gaming.desktop.x64_release_final`; `gamelaunchhelper.exe` is only a stub (community, https://forum.fanatec.com/discussion/comment/109150). Package family name unverified.
- Store games run inside a protected package folder (`C:\Program Files\WindowsApps` or `C:\XboxGames`). Wait for the real game process, not `GameLaunchHelper`.

---

## Design notes for the launcher

1. **Profile per game, in order of reliability:** Simucube `--load <uuid>`, CrewChief `-game/-profile`, SimHub `-switchgame`, OpenKneeboard `SET_PROFILE`, Joystick Gremlin `--profile`, CM `acmanager://race/quick?presetFile=`. Everything else (Moza, Fanatec, G HUB, SRS, Conspit, MAIRA) switches by itself when it sees the game process. Just start it early, before the game.
2. **Second-instance pattern:** Simucube and SimHub accept commands while running, so "start or switch" is one call. CrewChief exits with `-c_exit`.
3. **Elevation:** only Conspit Link and Hush need admin (manifest), plus `net start OVRService`. Do not run the whole launcher elevated, because of OpenKneeboard.
4. **Config-file swapping** is possible for Conspit (`BaseSettings.json`), CrewChief (`Profiles\*.json`), SimHub (`PluginsData\*.json`), OpenXR Toolkit (HKCU key) and G HUB (`settings.db`, SQLite, risky). Only do it while the app is closed. OpenKneeboard's author explicitly asks tools not to edit its settings.
5. **Existing competitors** with "start apps with sim": RaceLab Tools Manager, MAIRA App manager, Simulator Controller (https://github.com/SeriousOldMan/Simulator-Controller).

Not checked: Garage 61 / iOverlay / Kapps / Fanaleds / SRS exe paths, the Fanatec App exe name, and the AUMIDs of FH5 and FM2023 on a real Store install. Check these on the rig.
