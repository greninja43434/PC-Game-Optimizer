# Game Optimizer

![Game Optimizer icon](src/GameOptimizer.App/Assets/app.png)

[![Build Game Optimizer](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml/badge.svg)](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml)

Game Optimizer is a lightweight, open-source game booster for Windows 10 and Windows 11.
GitHub Actions compiles it into a **Windows installer, `GameOptimizer-Setup-1.1.0.exe`**, and a portable **`GameOptimizer.exe`**.
The installer puts Game Optimizer in Program Files, adds Start Menu and Desktop shortcuts, and adds an uninstaller. No .NET download is needed.

- **Language:** C# (.NET 8, Windows Forms)
- **Output:** `GameOptimizer-Setup-1.1.0.exe` (installer, Inno Setup) and `GameOptimizer.exe` (portable single file, about 71 MB)
- **Platform:** Windows 10 (64-bit) and Windows 11
- **License:** MIT

---

## Features

| Feature | What it does |
| --- | --- |
| **One-click Game Mode** | Switches to High Performance or Ultimate Performance (if available), pauses non-critical background services, closes the apps you selected, and trims unused working-set RAM. |
| **Restore Windows** | Switches back to your previous power plan and restarts every service that Game Mode paused. |
| **Emergency restore** | Game Mode is restored when you exit the app normally. A JSON backup in `%APPDATA%\GameOptimizer\state.json` lets the app recover and finish restoring after a crash or forced close. |
| **Safe process manager** | Sortable live list of your processes with Name, RAM (MB), CPU (%), and protection status. Check or uncheck which apps Game Mode closes. Preferences are saved locally. |
| **Protected whitelist** | Built-in, non-removable protection for Windows core processes, anti-cheat tools, GPU/audio drivers and Game Optimizer itself. An editable list protects Steam, Epic Games Launcher and Discord by default (you can uncheck them) and any process you add. Games in your game list are always protected. |
| **Auto-Detect Game Mode** | Optional. Add your game `.exe` names; Game Mode starts when a game launches and Windows is restored when it closes. |
| **Clear RAM** | Trims background process working sets with `EmptyWorkingSet` / `SetProcessWorkingSetSize`, clears the Windows standby memory list, and shows free RAM before and after in MB. |
| **Auto RAM clean** | Optional (on by default). While a game from your list runs, background memory and the standby list are cleaned every 5 minutes. The game itself is never trimmed. |
| **Boost tab** | Extra steps for FPS, input delay and stutters: game priority and 0.5 ms timer, power throttling off for games, mouse acceleration off, per-game GPU preference and fullscreen optimizations off, Defender scans and Windows tips/telemetry tasks paused, cloud sync paused, network priority (DSCP 46), lower priority apps, hidden helper apps, page file size, SSD or HDD check, GPU hardware scheduling switch, ping test. On by default; each step can be turned off. |
| **Startup apps tab** | Lists apps that start with Windows (registry Run keys and Startup folders). Uncheck one to stop it from starting; Game Optimizer keeps a backup and turns it back on with one click. |
| **FPS log and benchmark** | While Game Mode runs with a game from your list, frames are recorded and logged (average FPS, 1% low FPS, frame time) to `%APPDATA%\GameOptimizer\fps`. A 30 s off / 30 s on benchmark shows the difference. |
| **Live stats header** | CPU %, GPU load, VRAM used / total, RAM used / total in GB, and the active power plan, updated every 2 seconds. |
| **Dry run / preview** | Shows exactly which power plan change, services, apps and memory trim will happen before anything runs. |
| **Activity log** | Collapsible timestamped log (for example `[14:02:11] Closed Google Chrome (1,240 MB freed).`) with a Clear button. |

Game Optimizer uses standard Windows APIs only. With the default settings, Game Mode changes the power plan, stops the services listed below, closes the selected apps, and also runs the Boost steps that are on by default (cloud sync paused, Defender scans and Windows tips/telemetry tasks paused, game boost, mouse tweaks, game graphics, network priority, auto RAM clean). Every step is listed in the table below; every Boost step can be turned off on the Boost tab. All game settings are put back by **Restore Windows**. The GPU hardware scheduling switch and the page file button are separate user actions with their own undo. It never edits the hosts file or DNS, never disables services permanently and never breaks Windows Update.

---

## Download and install Game Optimizer

You do not need Visual Studio or the .NET SDK. GitHub builds the installer and the portable exe for you.

### Step 1 - Trigger or wait for the build

The workflow **Build Game Optimizer** runs automatically on every push to `main`.
If you just merged these files into `main`, the build has already started.

To start a build by hand:

1. Open the repository on GitHub: `https://github.com/greninja43434/PC-Game-Optimizer`
2. Click the **Actions** tab.
3. In the left list, click **Build Game Optimizer**.
4. Click **Run workflow** (on the right), keep **Branch: main**, and click the green **Run workflow** button.
5. Wait a few minutes until the run shows a green check mark.

A push to `main` (or a manual run on `main`) does three things:

- uploads `GameOptimizer.exe` and `GameOptimizer-Setup-1.1.0.exe` as workflow artifacts,
- creates a GitHub Release named `Game Optimizer v1.1.0 (Build N)`,
- attaches the installer and the portable exe to that release.

### Step 2 - Download

**Option A - From Releases (recommended)**

1. Open the repository main page: `https://github.com/greninja43434/PC-Game-Optimizer`
2. On the right side, click **Releases** (direct link: `https://github.com/greninja43434/PC-Game-Optimizer/releases`).
3. Click the newest release, **Game Optimizer v1.1.0 (Build N)**.
4. Under **Assets**, click **`GameOptimizer-Setup-1.1.0.exe`** (installer) or **`GameOptimizer.exe`** (portable). The download starts immediately.

**Option B - From the Actions run**

1. Open the **Actions** tab and click the newest green run of **Build Game Optimizer**.
2. Scroll to the **Artifacts** section at the bottom.
3. Click **`GameOptimizer-installer-win-x64`** (installer) or **`GameOptimizer-win-x64`** (portable). GitHub downloads a `.zip` file.
4. Extract it. Inside is the setup file or `GameOptimizer.exe`.

### Step 3 - Install it (recommended)

1. Double-click `GameOptimizer-Setup-1.1.0.exe`.
2. Windows asks for administrator rights (User Account Control). Click **Yes**.
3. Click through the setup steps. Game Optimizer installs to `Program Files\Game Optimizer` and adds a **Start Menu** shortcut and a **Desktop** shortcut (the desktop shortcut is checked by default).
4. On the last page, keep **Launch Game Optimizer** checked and click **Finish**.
5. From now on, open the app from the **Start Menu** or the **Desktop** shortcut, like any other installed program.
6. To remove it, open **Settings -> Apps -> Installed apps**, find **Game Optimizer** and click **Uninstall**. Your settings in `%APPDATA%\GameOptimizer` are kept unless you delete that folder.

### Step 4 - Portable option (no install)

1. Download `GameOptimizer.exe` and put it anywhere you like (for example on your Desktop). It needs no other files.
2. Double-click `GameOptimizer.exe` and accept the User Account Control prompt.

> **SmartScreen warning:** the installer and the exe are not code-signed with a paid certificate, so Windows SmartScreen may show **"Windows protected your PC"**. Click **More info**, then **Run anyway**. The complete source code and the build workflow are public in this repository, and you can inspect or build the files yourself. Only run files downloaded from this repository's Releases page or Actions artifacts.

---

## Quick start

1. **Pick apps to close.** Open the **Processes** tab. Check the apps Game Mode should close (for example a browser or an updater). Lock icons are protected processes and cannot be checked. Your choices are saved automatically.
2. **Try dry run first (optional).** Tick **Dry run - preview changes first** in the Game Mode card. The main button changes to **PREVIEW GAME MODE**. It shows the exact power plan change, services to pause, apps to close and memory trim. Nothing changes until you click **Start Game Mode** inside the preview.
3. **Start Game Mode.** Click **START GAME MODE**. The header badge changes to **GAME MODE ACTIVE** and the button changes to **RESTORE WINDOWS**.
4. **Finish.** Click **RESTORE WINDOWS** (or just close Game Optimizer). The previous power plan returns and paused services start again. Closed apps are not reopened.
5. **Clear RAM anytime.** Click **CLEAR RAM** in the Memory Cleaner card. The card and the log show free RAM in MB before and after.

Tip: click **Show log** at the bottom to see every action with a timestamp. Click **Clear** to empty the log.

---

## What Game Mode does

| Step | When Game Mode starts | When you restore |
| --- | --- | --- |
| **Power plan** | Switches to **Ultimate Performance** if it exists, otherwise **High Performance**, otherwise keeps your current plan and logs a warning. | Switches back to the plan that was active before. If you deleted that plan in the meantime, the current plan is kept and a warning is logged. |
| **Background services** | Stops running services from this fixed, conservative list: `SysMain` (Superfetch), `WSearch` (Windows Search), `wuauserv` (Windows Update), `BITS`, `DoSvc` (Delivery Optimization), `MapsBroker`, `DiagTrack`, `dmwappushservice`. | Starts each service that Game Mode stopped. Start types are never changed, so Windows Update and search work normally again. |
| **Selected apps** | Closes apps you checked in the Processes tab. Apps with a window get a normal close request first; anything still running is terminated. Protected processes are skipped. | Not restored. Apps you closed must be opened again by you. Unsaved work in force-closed apps can be lost. |
| **Memory** | Trims working sets of background processes (Windows core, anti-cheat, GPU/audio drivers, Game Optimizer itself and games in your game list are skipped) and clears the standby memory list. | Nothing to restore. Trimmed memory is paged back in by Windows when needed. |
| **Cloud sync** | When **Pause cloud sync** is on, OneDrive, Dropbox, Google Drive and iCloud processes are suspended (paused), not closed, so they stop uploading. | The same processes are resumed. |
| **Defender scheduled scans** | When **Pause Defender scheduled scans** is on, the Defender scan tasks under `\Microsoft\Windows\Windows Defender` that are not already off are disabled, and only those are recorded. | The same tasks are enabled again. |
| **Windows tips and telemetry tasks** | When **Pause Windows tips and telemetry tasks** is on, background tasks such as Compatibility Appraiser, ProgramDataUpdater, CEIP Consolidator and Feedback Siuf tasks that are not already off are disabled, and only those are recorded. | The same tasks are enabled again. |
| **Game boost** | When **Boost running games** is on: running games from your list get High priority, Above Normal threads and no power throttling (EcoQoS off); the system timer is raised to 0.5 ms. | The system timer is released and restored. Game priority ends with the game process. |
| **Mouse tweaks** | Windows mouse acceleration is turned off while Game Mode is active. | Your previous mouse thresholds and acceleration are restored. |
| **Game graphics** | For a running game from your list, its `UserGpuPreferences` value is set to High performance and its `AppCompatFlags\Layers` value gets `DISABLEDXMAXIMIZEDWINDOWEDMODE` (fullscreen optimizations off). Previous values are saved first. | The previous registry values are written back, or removed if the game had none. |
| **Network priority** | A QoS policy named `GameOptimizer-<game>.exe` marks the running game's traffic with DSCP 46 through the built-in `NetQos` cmdlets. | The policy is removed again. |
| **Lower priority apps** | Apps on your list (browsers, torrent apps by default) get Below Normal priority so the game gets CPU first. Protected apps and games are skipped. | Normal priority is restored for the running apps. |
| **Hidden helpers** | Updaters and crash reporters you checked on the Boost tab are closed along with the selected apps (for example Google Update and Microsoft Edge Update). | Not restored. |

Every Boost step is optional and can be turned off on the Boost tab. A step that fails (for example access denied or a missing Windows feature) logs a warning, is removed from the restore list, and never stops the rest.

### Apps Game Mode closes by default

These are pre-checked so the first boost already removes common background tasks:

`OneDrive.exe`, `Teams.exe`, `ms-teams.exe`, `Skype.exe`, `Dropbox.exe`, `GoogleDriveFS.exe`, `AdobeARM.exe`, `jusched.exe`

Plus the hidden helpers checked by default on the Boost tab: `googleupdate.exe`, `googlecrashhandler.exe`, `googlecrashhandler64.exe`, `microsoftedgeupdate.exe`, `microsoftedgeupdatecore.exe`, `opera_autoupdate.exe`, `adobeupdateservice.exe`.

With **Pause cloud sync** on (default), OneDrive, Dropbox and Google Drive are paused instead of closed, and resumed when Game Mode ends.

You can uncheck any of them in the Processes tab or the Boost tab. Unchecked apps are saved in your settings and stay unchecked.

### What Game Optimizer never does

- No hidden or permanent changes. Game Mode registry writes are listed above and are put back by Restore. The GPU hardware scheduling switch is a separate action. A page file change stays until you click **Restore old page file** (the old value is kept in `pagefile-backup.json`).
- No permanent disabling of services, scheduled tasks or Windows Update.
- No hosts file edits, DNS changes, driver changes or overclocking.
- No deletion of system files, caches or restore points.
- No telemetry, no accounts, no auto-updates. The only network use is the ping test you start yourself (8 ICMP pings to `1.1.1.1`).

---

## Protected whitelist

Open the **Whitelist** tab to see both lists.

**Always protected (locked):**

- **Windows core:** `explorer.exe`, `dwm.exe`, `csrss.exe`, `winlogon.exe`, `svchost.exe`, `lsass.exe`, `services.exe`, `System`, `audiodg.exe`, taskbar, search, security and other shell components.
- **Anti-cheat:** Easy Anti-Cheat, BattlEye, Riot Vanguard, PunkBuster, GameGuard, ACE/SGuard and similar tools.
- **GPU and audio drivers:** NVIDIA, AMD, Intel and Realtek helper processes.
- **Game Optimizer itself** (`GameOptimizer.exe`).

**Your protected apps (editable):**

- `steam.exe`, `epicgameslauncher.exe`, `discord.exe` are checked (protected) by default.
- Uncheck one to allow Game Mode to close it. It then becomes a normal process in the Processes tab that you can check.
- Add any process name (for example `obs64.exe`), then click **Add**. Remove an entry with **Remove selected**.
- A game that is running is always protected, including games in your auto-detect list.

If you try to check a locked process in the Processes tab, nothing is closed. The log explains why it is protected.

---

## Auto-Detect Game Mode

1. Open the **Auto-Detect** tab.
2. Type a game executable, for example `cs2.exe`, `valorant.exe`, `GTA5.exe` or a full path such as `D:\Games\Game\game.exe`. The `.exe` ending is added for you if you leave it out.
3. Click **Add game** (or press Enter). Repeat for each game.
4. Turn on the toggle next to **Auto-Detect Game Mode**.

Now Game Optimizer checks for these `.exe` names every 2 seconds:

- When a game starts and Game Mode is off, Game Mode is applied automatically. The summary shows which game started it.
- When the game closes and Game Mode was started automatically, Windows is restored automatically.
- If you press **RESTORE WINDOWS** yourself while the game is still running, Game Mode stays off until that game closes and starts again.
- Auto-Detect starts Game Mode directly. The dry-run preview applies to the main **Start Game Mode** button.
- Games in this list are always protected from being closed, even when Auto-Detect is off.

---

## RAM cleaner and live stats

- **Stats header:** CPU usage, GPU load, VRAM used / total, RAM used / total (GB) and the active power plan refresh every 2 seconds with a single background sample. GPU numbers come from the standard Windows GPU performance counters; when a PC or driver has no such counters, the card shows a dash. GPU temperature is not shown because Windows has no standard GPU temperature counter. The timer skips a beat when the previous one is still running or Game Mode is busy.
- **Clear RAM:** opens background processes it is allowed to touch and calls `EmptyWorkingSet`. If that fails it tries `SetProcessWorkingSetSize`. Then it clears the Windows standby memory list (cached file data) with `NtSetSystemInformation`. It shows free physical RAM before and after in MB, both in the Memory Cleaner card and in the log.
- **Auto RAM clean:** while a game from your Auto-Detect list runs, the same clean runs every 5 minutes and writes an info line to the log. Games, anti-cheat, Windows core processes and this app are never trimmed.
- Trimming working sets makes Windows page out unused memory. It is safe and reversible: Windows pages the memory back in when an app needs it again.

---

## Boost tab

Open the **Boost** tab for the extra performance steps. All game-related steps apply only while Game Mode is active and are put back by **Restore Windows** (or automatically when Auto-Detect closes the game).

| Section | What it does |
| --- | --- |
| **Game boost** | High priority, Above Normal threads and power throttling off for running games from your list, plus a 0.5 ms system timer. |
| **Mouse tweaks** | Turns Windows mouse acceleration off while Game Mode is active and restores it on Restore. |
| **Game graphics** | Sets the High performance GPU preference and turns off fullscreen optimizations for each running game from your list. Tip shown in the app: pick **Fullscreen (exclusive)** in the game's own video settings for the lowest input delay. |
| **Network priority** | Marks the running game's packets with DSCP 46 through a per-game QoS policy. Your router must respect DSCP for the full effect. |
| **Pause cloud sync** | Suspends OneDrive, Dropbox, Google Drive and iCloud processes while playing and resumes them after. |
| **Ping test** | Sends 8 pings to `1.1.1.1` and shows the average, minimum, maximum and loss. Run it with Game Mode off and on to compare. |
| **Defender scheduled scans** | Disables the Windows Defender scheduled scan tasks while playing and enables the same tasks again on Restore. |
| **Windows tips and telemetry tasks** | Disables Windows tips and telemetry background tasks (Compatibility Appraiser, ProgramDataUpdater, CEIP Consolidator, UsbCeip, Feedback Siuf) while playing and enables the same tasks again on Restore. |
| **Lower priority apps** | Apps on your list get Below Normal priority while Game Mode is active. Add or remove apps with one click. |
| **Hidden helpers** | Pick updaters and crash reporters that Game Mode should close. |
| **GPU hardware scheduling** | Shows if Hardware-Accelerated GPU Scheduling is on. One button turns it on or off; a restart is needed. This Windows setting is separate from Game Mode. |
| **Page file** | Shows the current page file entries and can set the page file on a chosen fixed drive to 8, 16, 24 or 32 GB (initial and maximum size). It takes effect after a restart. The change is not part of Game Mode: it stays until you click **Restore old page file**, which puts the first saved value back. The undo record is kept in `pagefile-backup.json`. |
| **Game drives** | Checks which drive each running game is on. Game Mode warns in the log at start when a game sits on a hard disk (HDD); the **Check game drives** button runs the check on demand. |
| **FPS log and benchmark** | See below. |

### FPS log and benchmark

- When Game Mode starts (manual or Auto-Detect) and a game from your list is running, Game Optimizer records frame presents from the standard Windows graphics ETW providers (`Microsoft-Windows-DXGI` and `Microsoft-Windows-D3D9`). No game files or overlays are touched.
- When Game Mode ends, a summary is written to the log and a CSV file is saved to `%APPDATA%\GameOptimizer\fps\fps-<game>-<date>-<time>.csv` with average FPS, 1% low FPS, average frame time and one row per second. The 1% low number is the best sign of stutters.
- **Benchmark:** with your game running, click **Run 30 s + 30 s benchmark**. Game Optimizer measures 30 seconds with Game Mode off, starts Game Mode, measures 30 seconds more, restores Windows and shows the difference in average FPS and 1% low FPS. Keep the game in focus during both halves.
- ETW capture needs administrator rights, which the app already requests. If no frames arrive (for example the game is paused in the background), the log says so.

---

## Startup apps

Open the **Startup** tab to see apps that start with Windows: registry Run keys (current user and all users) and the Startup folders. Uncheck an app to stop it from starting. Game Optimizer saves what it removed in `startup-backup.json` (files are moved to `%APPDATA%\GameOptimizer\startup-backup`) so **Turn back on** puts it back exactly where it was.

---

## Safety, recovery and files

Game Optimizer keeps everything inside `%APPDATA%\GameOptimizer`:

| File | Purpose |
| --- | --- |
| `settings.json` | Your checked apps, whitelist, auto-detect list, Boost choices, toggle states and dry-run choice. |
| `state.json` | Backup of the active Game Mode session: previous power plan, applied plan, paused services, suspended apps, lowered priority apps, paused Defender and Windows tips/telemetry tasks, game graphics registry values, QoS policies, mouse and timer settings, start time and whether Auto-Detect started it. |
| `pagefile-backup.json` | The old page file value, so **Restore old page file** can undo a page file change. Kept until you use that button. |
| `state.json.corrupt` | Only created when `state.json` could not be read. The broken file is kept for you. |
| `startup-backup.json` and `startup-backup\\` | Apps you turned off on the Startup tab, so they can be turned back on. |
| `fps\\fps-*.csv` | FPS logs (average FPS, 1% low FPS, frame time, one row per second). |

**Normal exit:** closing Game Optimizer while Game Mode is active restores the power plan and starts paused services first, then closes.

**Unexpected exit (crash, Task Manager, power loss):** the backup is already on disk because Game Optimizer writes each change to `state.json` *before* it makes that change. On the next launch a banner appears: *"Recovery: Game Mode from an earlier run is still active."* Click **Restore now** (or **RESTORE WINDOWS**) to finish the restore.

**Partial restore failure:** if any restore step fails (a service, the power plan, a paused app, a lowered priority, a Defender or Windows task, a graphics value, a network policy, mouse or timer), the item stays in `state.json`, the banner lists what is left, and **Restore** retries it. Nothing is silently dropped.

**Starting again with an unfinished restore:** if a restore could not finish, clicking **START GAME MODE** first tries to finish it. If it still fails, Game Mode does not start, the error is logged and the backup is kept for another retry. An unfinished restore is never overwritten by a new session.

**Busy on exit:** if Game Mode is still starting or restoring when you close the window, Game Optimizer finishes the current step first and then closes and restores.

**Small or high-DPI screens:** the window fits itself to the screen. When the window is short, the left column scrolls so **CLEAR RAM** and Game Mode stay reachable.

**Every risky call is guarded:** power plan calls, service stops/starts, each app close and every process trim sit in their own `try`/`catch` blocks. "Access denied" on one item is logged as a warning and never stops the rest.

---

## Build from source

Requirements: Windows 10/11 or any OS with the .NET 8 SDK (the projects set `EnableWindowsTargeting`).

```powershell
# 1. Run the core tests (state backup, restore logic, whitelist, settings)
dotnet test tests/GameOptimizer.Core.Tests/GameOptimizer.Core.Tests.csproj -c Release

# 2. Publish the single standalone file
dotnet publish src/GameOptimizer.App/GameOptimizer.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# 3. Build the Windows installer (needs Inno Setup 6: https://jrsoftware.org/isdl.php)
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DMyAppVersion=1.1.0 installer\GameOptimizer.iss
```

The results are `dist\GameOptimizer.exe` (portable: one file, no installer, no external DLLs or runtime needed) and `installer-out\GameOptimizer-Setup-1.1.0.exe` (installer with Start Menu and Desktop shortcuts and an uninstaller).

The GitHub Actions workflow `.github/workflows/build.yml` runs the same commands on `windows-latest` (Inno Setup is installed with Chocolatey), uploads the artifacts and creates the Release on every push to `main` and on manual `workflow_dispatch`.

The app manifest (`src/GameOptimizer.App/app.manifest`) requests `requireAdministrator`, declares Windows 10/11 compatibility and enables Per-Monitor V2 DPI awareness.

---

## Project structure

```text
.
├── .github/workflows/build.yml          # CI: test, publish exe, build installer, artifacts + release
├── installer
│   └── GameOptimizer.iss                # Inno Setup script for GameOptimizer-Setup.exe
├── GameOptimizer.sln
├── LICENSE
├── README.md
├── src
│   ├── GameOptimizer.Core               # Platform-independent logic + Windows API wrappers
│   │   ├── GameOptimizerEngine.cs       # Activate, Restore, preview, RAM clean, state backup
│   │   ├── WhitelistPolicy.cs           # Hardcoded groups + user-editable protection rules
│   │   ├── Models.cs / Stores.cs        # Settings and state JSON, atomic writes
│   │   ├── WindowsPowerPlanService.cs   # PowrProf power plan API
│   │   ├── WindowsServiceManager.cs     # ServiceController pause/start
│   │   ├── WindowsProcesses.cs          # Graceful close, RAM trim, process catalog
│   │   ├── WindowsSystemSampler.cs      # 2-second CPU/RAM/per-process sampler
│   │   └── ProcessNameRules.cs          # Validates .exe names
│   └── GameOptimizer.App                # WinForms UI (net8.0-windows)
│       ├── app.manifest                 # requireAdministrator, DPI awareness, Win10/11
│       ├── Assets/app.ico, app.png      # App icon and logo
│       ├── Program.cs                   # Startup, single instance, fatal error restore
│       ├── Resources.cs                 # Embedded icon and logo loader
│       └── UI
│           ├── MainForm*.cs             # Layout, tabs, actions, activity log
│           ├── ProcessGrid.cs           # Sortable, checkable, owner-drawn process list
│           ├── PreviewDialog.cs         # Dry-run preview
│           ├── Controls.cs / Theme.cs   # Dark theme and custom controls
└── tests/GameOptimizer.Core.Tests       # xUnit tests for engine, whitelist, stores
```

---

## License

MIT. See [LICENSE](LICENSE).
