# Game Optimizer

![Game Optimizer icon](src/GameOptimizer.App/Assets/app.png)

[![Build Game Optimizer](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml/badge.svg)](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml)

Game Optimizer is a lightweight, open-source game booster for Windows 10 and Windows 11.
GitHub Actions compiles it into a **Windows installer, `GameOptimizer-Setup-1.4.0.exe`**, and a portable **`GameOptimizer.exe`**.
The installer puts Game Optimizer in Program Files, adds Start Menu and Desktop shortcuts, adds an uninstaller, and sets up one-time permission so the app opens without a User Account Control prompt every time. No .NET download is needed.

- **Language:** C# (.NET 8, Windows Forms)
- **Output:** `GameOptimizer-Setup-1.4.0.exe` (installer, Inno Setup) and `GameOptimizer.exe` (portable single file, about 71 MB)
- **Platform:** Windows 10 (64-bit) and Windows 11
- **License:** MIT

---

## Features

| Feature | What it does |
| --- | --- |
| **Clean sidebar layout** | A left menu groups every page: **Home** (Game Mode, Processes, Auto-Detect), **Tools** (Boost, Startup, Whitelist) and **System** (History, Permission, Updates). Each page has a clear title and one-line description, the Game Mode and Memory Cleaner cards sit side by side on the home page, and a green accent marks the active page and main actions. |
| **One-click Game Mode** | Switches to High Performance or Ultimate Performance (if available), pauses non-critical background services, closes the apps you selected, and trims unused working-set RAM. |
| **Start without a permission prompt every time** | The first launch (or Setup) asks Windows for administrator rights once and creates a hidden start entry named **Game Optimizer** in Task Scheduler. Later launches use that entry, so the User Account Control prompt does not show again. A portable exe that you move to a new folder asks one more time and updates the entry. The uninstaller removes the entry. |
| **Runs in the background** | Clicking X hides the window to the notification area (system tray) and keeps Game Optimizer running, so Game Mode, Auto-Detect and Auto RAM clean keep working. Double-click the tray icon to open the window again, or right-click it and click **Exit**. Turn the option off in the tray menu or on the Boost tab (**Window and tray**) to make X exit the app. Starting the app again while it is hidden opens the existing window instead of an "already running" message. |
| **Permission check and repair** | The **Permission** page shows if you have administrator rights, if the start task named **Game Optimizer** points to this copy of the exe, and your battery state. **Fix start permission** repairs the task after one Windows prompt. |
| **Update check** | The **Updates** page asks GitHub for the newest Game Optimizer release and shows a download button. Nothing downloads or installs by itself, and no data is sent. |
| **Find installed games** | On the **Auto-Detect** page, **Find installed games** scans the Steam and Epic Games libraries and any folder you pick. Check the games to add them to your game list. |
| **Per-game profiles** | Select a game in the Auto-Detect list and pick **Competitive**, **Chill** or **Use global settings** for it. That game then uses its own close list and Boost choices; the global settings do not change. |
| **Tray quick actions and hotkey** | The tray menu can **Start Game Mode** or **Restore Windows**. Press **Ctrl+Alt+G** to do the same from any app, even while the window is hidden in the tray. |
| **Session history** | The **History** page keeps a short report of each session: game, length, RAM freed and FPS results (average and 1% low). |
| **Optional FPS counter** | A small always-on-top window shows live FPS while Game Mode is on and a game from your list runs. Off by default on the Boost tab (Window and tray). It is a plain window and never touches the game process. |
| **Battery-aware mode** | On battery power Game Mode skips the heavy steps (cloud sync pause, Defender task pause, telemetry task pause). On by default on the Boost tab. |
| **Restore reminder** | A tray hint and log line show when Game Mode has been active for 2 hours. On by default on the Boost tab. |
| **Restore Windows** | Switches back to your previous power plan and restarts every service that Game Mode paused. |
| **Emergency restore** | Game Mode is restored when you exit the app normally. A JSON backup in `%APPDATA%\GameOptimizer\state.json` lets the app recover and finish restoring after a crash or forced close. |
| **Safe process manager** | Sortable live list of your processes with app icons, right-aligned monospace RAM (MB) and CPU (%) columns, row hover highlight and a compact STATUS column. Check or uncheck which apps Game Mode closes. Preferences are saved locally. |
| **Protected whitelist** | Built-in, non-removable protection for Windows core processes, anti-cheat tools, GPU/audio drivers and Game Optimizer itself. An editable list protects Steam, Epic Games Launcher and Discord by default (you can uncheck them) and any process you add. Games in your game list are always protected. |
| **Auto-Detect Game Mode** | Optional. Add your game `.exe` names; Game Mode starts when a game launches and Windows is restored when it closes. |
| **Clear RAM** | Trims background process working sets with `EmptyWorkingSet` / `SetProcessWorkingSetSize`, clears the Windows standby memory list, and shows free RAM before and after in MB. |
| **Auto RAM clean** | Optional (on by default). While a game from your list runs, background memory and the standby list are cleaned every 5 minutes. The game itself is never trimmed. |
| **Boost tab** | Extra steps for FPS, input delay and stutters: game priority (High or Above Normal, never Realtime), safe game core mask, background apps kept off core 0, 0.5 ms timer, power throttling off for games, mouse acceleration off, per-game GPU preference and fullscreen optimizations off, Defender scans and Windows tips/telemetry tasks paused, cloud sync paused, network priority (DSCP 46), lower priority apps, hidden helper apps, overlay and recorder presets, shader and temp cache cleanup, page file size, SSD or HDD check, GPU hardware scheduling switch, ping test. On by default; each step can be turned off. |
| **Game priority and CPU cores** | While Game Mode is active, each running game from your list gets High priority (or Above Normal if you pick the safer option), Above Normal threads and no power throttling. You can also limit the game to a safe core mask, for example all cores except core 0 or the first half of cores. A game that starts later is boosted too. When the game closes, the log says its priority is back to Normal, and Restore puts a still-running game back to Normal. Realtime is never used. |
| **Overlay and recorder presets** | One-click checkbox groups on the Boost tab add common frame-pacing and RAM hogs to the close list: browsers and web apps (Chrome, Edge, WebView2, Firefox, Opera, Brave), chat and voice apps (Discord, Teams, Slack, Telegram and more), recorders and overlays (OBS, Medal, Overwolf, Xbox Game Bar, Wallpaper Engine) and RGB/hardware controllers (iCUE, Armoury Crate, G HUB, OpenRGB, SignalRGB, MSI Afterburner). |
| **Profile presets** | Two one-click buttons in the Game Mode card. **Competitive**: closes browsers, chat, overlays, RGB apps and hidden helpers, and keeps low-priority apps off core 0. **Chill**: keeps browsers, chat, voice and overlays open, and keeps Discord, Steam and Epic protected. Your game list is never added to the close list. |
| **Shader and temp cache cleanup (on demand)** | A button on the Boost tab clears stale DirectX, Vulkan and GPU driver shader caches (D3DSCache, NVIDIA, AMD, Intel) and temporary files older than 7 days. It never runs during a game and is not part of the 5-minute auto loop. Locked files are skipped and counted. |
| **Startup apps tab** | Lists apps that start with Windows (registry Run keys and Startup folders). Uncheck one to stop it from starting; Game Optimizer keeps a backup and turns it back on with one click. |
| **FPS log and benchmark** | While Game Mode runs with a game from your list, frames are recorded and logged (average FPS, 1% low FPS, frame time) to `%APPDATA%\GameOptimizer\fps`. A 30 s off / 30 s on benchmark shows the difference. |
| **Live stats header** | CPU %, GPU load, VRAM used / total, RAM used / total in GB, and the active power plan, updated every 2 seconds. CPU, GPU, VRAM and Memory cards have a thin progress bar along the bottom edge. The Memory card turns amber above 85% and red above 90%. When the PC does not report GPU or VRAM numbers, the card shows a dim **N/A**. |
| **Dry run / preview** | Shows exactly which power plan change, services, apps and memory trim will happen before anything runs. |
| **Clear visual style** | Dark theme with small vector icons on the tabs and main buttons. The main button has a crisp indigo border when idle and a green border while Game Mode is active. Tab buttons have icons (list, radar, bolt, power, shield). The CLEAR RAM result shows in a pill badge. |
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

- uploads `GameOptimizer.exe` and `GameOptimizer-Setup-1.4.0.exe` as workflow artifacts,
- creates a GitHub Release named `Game Optimizer v1.4.0 (Build N)`,
- attaches the installer and the portable exe to that release.

### Step 2 - Download

**Option A - From Releases (recommended)**

1. Open the repository main page: `https://github.com/greninja43434/PC-Game-Optimizer`
2. On the right side, click **Releases** (direct link: `https://github.com/greninja43434/PC-Game-Optimizer/releases`).
3. Click the newest release, **Game Optimizer v1.4.0 (Build N)**.
4. Under **Assets**, click **`GameOptimizer-Setup-1.4.0.exe`** (installer) or **`GameOptimizer.exe`** (portable). The download starts immediately.

**Option B - From the Actions run**

1. Open the **Actions** tab and click the newest green run of **Build Game Optimizer**.
2. Scroll to the **Artifacts** section at the bottom.
3. Click **`GameOptimizer-installer-win-x64`** (installer) or **`GameOptimizer-win-x64`** (portable). GitHub downloads a `.zip` file.
4. Extract it. Inside is the setup file or `GameOptimizer.exe`.

### Step 3 - Install it (recommended)

1. Double-click `GameOptimizer-Setup-1.4.0.exe`.
2. Windows asks for administrator rights (User Account Control). Click **Yes**.
3. Click through the setup steps. Game Optimizer installs to `Program Files\Game Optimizer` and adds a **Start Menu** shortcut and a **Desktop** shortcut (the desktop shortcut is checked by default). Setup also creates the start entry, so the app opens without another User Account Control prompt.
4. On the last page, keep **Launch Game Optimizer** checked and click **Finish**.
5. From now on, open the app from the **Start Menu** or the **Desktop** shortcut, like any other installed program. The X button hides the window to the tray; right-click the tray icon and click **Exit** to close the app.
6. To remove it, open **Settings -> Apps -> Installed apps**, find **Game Optimizer** and click **Uninstall**. Your settings in `%APPDATA%\GameOptimizer` are kept unless you delete that folder.

### Step 4 - Portable option (no install)

1. Download `GameOptimizer.exe` and put it anywhere you like (for example on your Desktop). It needs no other files.
2. Double-click `GameOptimizer.exe` and accept the User Account Control prompt once. Game Optimizer remembers it, and later launches start without a prompt. If you move the exe to another folder, accept one more prompt.

> **SmartScreen warning:** the installer and the exe are not code-signed with a paid certificate, so Windows SmartScreen may show **"Windows protected your PC"**. Click **More info**, then **Run anyway**. The complete source code and the build workflow are public in this repository, and you can inspect or build the files yourself. Only run files downloaded from this repository's Releases page or Actions artifacts.

---

## Quick start

1. **Pick apps to close.** Open the **Processes** tab. Check the apps Game Mode should close (for example a browser or an updater). Lock icons are protected processes and cannot be checked. Your choices are saved automatically.
2. **Try dry run first (optional).** Tick **Dry run - preview changes first** in the **Game Mode** card on the home page. The main button changes to **PREVIEW GAME MODE**. It shows the exact power plan change, services to pause, apps to close and memory trim. Nothing changes until you click **Start Game Mode** inside the preview.
3. **Start Game Mode.** Click **START GAME MODE**. The header badge changes to **GAME MODE ACTIVE** and the button changes to **RESTORE WINDOWS**.
4. **Finish.** Click **RESTORE WINDOWS**. The previous power plan returns and paused services start again. Closed apps are not reopened. With background mode on (default), clicking X only hides the window to the tray; use **Exit** in the tray menu to close the app, which restores Windows first.
5. **Clear RAM anytime.** Click **CLEAR RAM** in the Memory Cleaner card. The pill badge and the log show free RAM in MB before and after.
6. **Pick a profile (optional).** In the Game Mode card, click **Competitive** (max FPS: close extra apps, keep background apps off core 0) or **Chill** (keep Discord and the browser open). Any later change to a boost setting marks the profile as Custom again.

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
| **Game boost** | When **Boost running games** is on: running games from your list get High priority (or Above Normal if selected), Above Normal threads on High, no power throttling (EcoQoS off), and the chosen safe core mask if one is set. The system timer is raised to 0.5 ms. A game that starts while Game Mode is already active is boosted on the next 2-second check; when it closes, the log reports that its priority is back to Normal. | The system timer is released and restored and a still-running game is put back to Normal priority. A closed game process is gone, so nothing is left to change. |
| **Mouse tweaks** | Windows mouse acceleration is turned off while Game Mode is active. | Your previous mouse thresholds and acceleration are restored. |
| **Game graphics** | For a running game from your list, its `UserGpuPreferences` value is set to High performance and its `AppCompatFlags\Layers` value gets `DISABLEDXMAXIMIZEDWINDOWEDMODE` (fullscreen optimizations off). Previous values are saved first. | The previous registry values are written back, or removed if the game had none. |
| **Network priority** | A QoS policy named `GameOptimizer-<game>.exe` marks the running game's traffic with DSCP 46 through the built-in `NetQos` cmdlets. | The policy is removed again. |
| **Lower priority apps** | Apps on your list (browsers, torrent apps by default) get Below Normal priority so the game gets CPU first. When **Keep low-priority background apps off core 0** is on, they also move to all cores except core 0 (the old CPU mask is saved first). Protected apps and games are skipped. | Normal priority and the previous CPU affinity are restored for the running apps. |
| **Hidden helpers** | Updaters and crash reporters you checked on the Boost tab, plus any overlay or recorder preset group you checked, are closed along with the selected apps (for example Google Update, Microsoft Edge Update, Chrome, Discord, OBS or iCUE). | Not restored. |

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
- No deletion of system files or restore points. Shader and old temp caches are cleared only when you click the cache button on the Boost tab.
- No telemetry, no accounts, no auto-updates. The only network use is the ping test you start yourself (8 ICMP pings to `1.1.1.1`).
- The only scheduled task it creates is its own start entry (**Game Optimizer**). It has no trigger and runs only when you open the app. The uninstaller removes it.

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

1. Open the **Auto-Detect** page.
2. Type a game executable, for example `cs2.exe`, `valorant.exe`, `GTA5.exe` or a full path such as `D:\Games\Game\game.exe`. The `.exe` ending is added for you if you leave it out. Or click **Find installed games** to scan the Steam and Epic Games libraries (and any folder you pick) and add the games you check.
3. Click **Add game** (or press Enter). Repeat for each game.
4. Turn on the toggle next to **Auto-Detect Game Mode**.
5. Optional: select a game in the list and pick a profile for it (**Competitive**, **Chill** or **Use global settings**). The profile applies only when Auto-Detect starts Game Mode for that game. It changes the close list, helpers, whitelist choice and Boost toggles used for that session, and the global settings stay as they are.

Now Game Optimizer checks for these `.exe` names every 2 seconds:

- When a game starts and Game Mode is off, Game Mode is applied automatically. The summary shows which game started it.
- When the game closes and Game Mode was started automatically, Windows is restored automatically.
- If you press **RESTORE WINDOWS** yourself while the game is still running, Game Mode stays off until that game closes and starts again.
- Auto-Detect starts Game Mode directly. The dry-run preview applies to the main **Start Game Mode** button.
- Games in this list are always protected from being closed, even when Auto-Detect is off.

---

## RAM cleaner and live stats

- **Stats header:** CPU usage, GPU load, VRAM used / total, RAM used / total (GB) and the active power plan refresh every 2 seconds with a single background sample. The CPU, GPU, VRAM and Memory cards draw a thin progress bar from the same sample. The Memory card and bar turn amber above 85% and red above 90%. GPU numbers come from the standard Windows GPU performance counters; when a PC or driver has no such counters, the cards show a dim **N/A**. GPU temperature is not shown because Windows has no standard GPU temperature counter. The timer skips a beat when the previous one is still running or Game Mode is busy.
- **Clear RAM:** opens background processes it is allowed to touch and calls `EmptyWorkingSet`. If that fails it tries `SetProcessWorkingSetSize`. Then it clears the Windows standby memory list (cached file data) with `NtSetSystemInformation`. It shows free physical RAM before and after in MB in a pill badge in the Memory Cleaner card and in the log.
- **Auto RAM clean:** while a game from your Auto-Detect list runs, the same clean runs every 5 minutes and writes an info line to the log. Games, anti-cheat, Windows core processes and this app are never trimmed.
- Trimming working sets makes Windows page out unused memory. It is safe and reversible: Windows pages the memory back in when an app needs it again.

---

## Boost tab

Open the **Boost** tab for the extra performance steps. All game-related steps apply only while Game Mode is active and are put back by **Restore Windows** (or automatically when Auto-Detect closes the game).

| Section | What it does |
| --- | --- |
| **Game boost** | High priority (or Above Normal, chosen in the **Game priority** list), Above Normal threads, power throttling off for running games from your list, plus a 0.5 ms system timer. **Game CPU cores** limits the game to a safe core mask: all cores, all except core 0, first half or second half of the cores (shown only when the PC has 4 or more logical cores). Realtime is never used. **Keep low-priority background apps off core 0** moves those apps off core 0 while Game Mode is active and restores their CPU mask on Restore. |
| **Mouse tweaks** | Turns Windows mouse acceleration off while Game Mode is active and restores it on Restore. |
| **Game graphics** | Sets the High performance GPU preference and turns off fullscreen optimizations for each running game from your list. Tip shown in the app: pick **Fullscreen (exclusive)** in the game's own video settings for the lowest input delay. |
| **Network priority** | Marks the running game's packets with DSCP 46 through a per-game QoS policy. Your router must respect DSCP for the full effect. |
| **Pause cloud sync** | Suspends OneDrive, Dropbox, Google Drive and iCloud processes while playing and resumes them after. |
| **Ping test** | Sends 8 pings to `1.1.1.1` and shows the average, minimum, maximum and loss. Run it with Game Mode off and on to compare. |
| **Defender scheduled scans** | Disables the Windows Defender scheduled scan tasks while playing and enables the same tasks again on Restore. |
| **Windows tips and telemetry tasks** | Disables Windows tips and telemetry background tasks (Compatibility Appraiser, ProgramDataUpdater, CEIP Consolidator, UsbCeip, Feedback Siuf) while playing and enables the same tasks again on Restore. |
| **Lower priority apps** | Apps on your list get Below Normal priority while Game Mode is active. Add or remove apps with one click. |
| **Hidden helpers** | Pick updaters and crash reporters that Game Mode should close. |
| **Overlay and recorder presets** | Four checkbox groups that add whole sets of common frame-pacing and RAM hogs to the close list in one click: browsers and web apps, chat and voice apps, recorders and overlays, and RGB/hardware controllers. Uncheck a group to remove its apps again. |
| **GPU hardware scheduling** | Shows if Hardware-Accelerated GPU Scheduling is on. One button turns it on or off; a restart is needed. This Windows setting is separate from Game Mode. |
| **Page file** | Shows the current page file entries and can set the page file on a chosen fixed drive to 8, 16, 24 or 32 GB (initial and maximum size). It takes effect after a restart. The change is not part of Game Mode: it stays until you click **Restore old page file**, which puts the first saved value back. The undo record is kept in `pagefile-backup.json`. |
| **Game drives** | Checks which drive each running game is on. Game Mode warns in the log at start when a game sits on a hard disk (HDD); the **Check game drives** button runs the check on demand. |
| **Shader and temp cache cleanup (on demand)** | **Clear shader and temp caches** deletes files in the DirectX shader cache, the DirectX/Vulkan caches of NVIDIA, AMD and Intel, and files in `%TEMP%` older than 7 days. It shows how many files were removed, how many MB were freed and how many files were in use and skipped. It never runs during a game and is not part of the auto loop. |
| **Window and tray** | **Keep running in the background when I click X (tray icon)** is on by default. Clicking X hides the window to the system tray; Game Mode, Auto-Detect and Auto RAM clean keep running there. Double-click the tray icon to open the window, or right-click it to Start Game Mode / Restore Windows / Exit. **Ctrl+Alt+G** starts or restores Game Mode from any app. **Show a small FPS counter on top while Game Mode is on** adds the optional FPS window. **Battery-aware** skips cloud sync pause, Defender task pause and telemetry task pause on battery power. **Remind me when Game Mode has been on for 2 hours** adds the long-session hint. |
| **FPS log and benchmark** | See below. |

### FPS log and benchmark

- When Game Mode starts (manual or Auto-Detect) and a game from your list is running, Game Optimizer records frame presents from the standard Windows graphics ETW providers (`Microsoft-Windows-DXGI` and `Microsoft-Windows-D3D9`). No game files or overlays are touched.
- When Game Mode ends, a summary is written to the log and a CSV file is saved to `%APPDATA%\GameOptimizer\fps\fps-<game>-<date>-<time>.csv` with average FPS, 1% low FPS, average frame time and one row per second. The 1% low number is the best sign of stutters.
- **Benchmark:** with your game running, click **Run 30 s + 30 s benchmark**. Game Optimizer measures 30 seconds with Game Mode off, starts Game Mode, measures 30 seconds more, restores Windows and shows the difference in average FPS and 1% low FPS. Keep the game in focus during both halves.
- ETW capture needs administrator rights, which the app has once the one-time permission setup is done. If no frames arrive (for example the game is paused in the background), the log says so.

---

## Startup apps

Open the **Startup** tab to see apps that start with Windows: registry Run keys (current user and all users) and the Startup folders. Uncheck an app to stop it from starting. Game Optimizer saves what it removed in `startup-backup.json` (files are moved to `%APPDATA%\GameOptimizer\startup-backup`) so **Turn back on** puts it back exactly where it was.

---

## Safety, recovery and files

Game Optimizer keeps everything inside `%APPDATA%\GameOptimizer`:

| File | Purpose |
| --- | --- |
| `settings.json` | Your checked apps, whitelist, auto-detect list, Boost choices, toggle states and dry-run choice. |
| `state.json` | Backup of the active Game Mode session: previous power plan, applied plan, paused services, suspended apps, lowered priority apps, app CPU affinity changes, paused Defender and Windows tips/telemetry tasks, game graphics registry values, QoS policies, mouse and timer settings, start time and whether Auto-Detect started it. |
| `pagefile-backup.json` | The old page file value, so **Restore old page file** can undo a page file change. Kept until you use that button. |
| `state.json.corrupt` | Only created when `state.json` could not be read. The broken file is kept for you. |
| `startup-backup.json` and `startup-backup\\` | Apps you turned off on the Startup tab, so they can be turned back on. |
| `fps\\fps-*.csv` | FPS logs (average FPS, 1% low FPS, frame time, one row per second). |
| `show.request` | Created for a moment when Game Optimizer is started a second time, so the running copy shows its hidden window. It is deleted right away. |
| `sessions.json` | Session history for the **History** page: game, start and end time, RAM freed, FPS results and the FPS log file. Kept for the newest 100 sessions and capped in size. |
| `self-test.txt` | Only written when the app runs with `--self-test` (used by the build pipeline). |

**Normal exit:** exiting Game Optimizer (tray icon -> **Exit**, or the X button when background mode is off) while Game Mode is active restores the power plan and starts paused services first, then closes. Clicking X with background mode on (default) does not exit: the window hides to the tray and Game Mode keeps running.

**Unexpected exit (crash, Task Manager, power loss):** the backup is already on disk because Game Optimizer writes each change to `state.json` *before* it makes that change. On the next launch a banner appears: *"Recovery: Game Mode from an earlier run is still active."* Click **Restore now** (or **RESTORE WINDOWS**) to finish the restore.

**Partial restore failure:** if any restore step fails (a service, the power plan, a paused app, a lowered priority, a CPU affinity, a Defender or Windows task, a graphics value, a network policy, mouse or timer), the item stays in `state.json`, the banner lists what is left, and **Restore** retries it. Nothing is silently dropped.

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
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DMyAppVersion=1.4.0 installer\GameOptimizer.iss
```

The results are `dist\GameOptimizer.exe` (portable: one file, no installer, no external DLLs or runtime needed) and `installer-out\GameOptimizer-Setup-1.4.0.exe` (installer with Start Menu and Desktop shortcuts and an uninstaller).

The GitHub Actions workflow `.github/workflows/build.yml` runs the same commands on `windows-latest` (Inno Setup is installed with Chocolatey), uploads the artifacts and creates the Release on every push to `main` and on manual `workflow_dispatch`.

Before upload, the workflow also runs a Windows smoke test:

1. `GameOptimizer.exe --self-test --self-test-skip-task` checks the portable exe (settings, per-game profiles, history, update rules, game finder, battery read, data paths) and writes `self-test.txt`.
2. The installer runs silently, then `schtasks /Query /TN "Game Optimizer"` proves Setup created the one-time start task.
3. The installed exe runs `--self-test` again; this run also checks that the start task points to the installed exe.
4. The uninstaller runs silently, and the workflow checks that the task and the installed files are gone.

**Optional code signing:** add repository secrets `CODE_SIGN_PFX_BASE64` (a `.pfx` code-signing certificate in base64) and `CODE_SIGN_PFX_PASSWORD`. The workflow then signs `GameOptimizer.exe` and the installer with `signtool.exe` before upload. Without these secrets the files are unsigned and Windows SmartScreen may warn on first run.

The app manifest (`src/GameOptimizer.App/app.manifest`) starts asInvoker (so Windows shows no automatic UAC prompt), declares Windows 10/11 compatibility and enables Per-Monitor V2 DPI awareness. The app elevates itself once (or Setup runs `GameOptimizer.exe --setup-task`) and registers the **Game Optimizer** scheduled task with the highest rights and no trigger. Later launches run that task, which starts the app as administrator without a prompt. A second launch while the app is hidden in the tray asks the running copy to show its window via `show.request`. Setup removes the task again on uninstall.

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
│   │   ├── Elevation.cs                 # One-time UAC setup: start task XML, policy, schtasks wrapper
│   │   ├── GameProfiles.cs              # Per-game Competitive / Chill profile rules
│   │   ├── GameLibraries.cs             # Finds installed Steam / Epic games and likely game .exe files
│   │   ├── SessionHistory.cs            # Session reports and newest-first history store
│   │   ├── Updates.cs                   # GitHub release check and version compare
│   │   ├── Battery.cs                   # Battery status and battery-aware policy
│   │   ├── SelfTest.cs                  # Checks used by the --self-test build smoke test
│   │   ├── Presets.cs                   # Overlay/recorder presets, Competitive/Chill profiles, CPU masks
│   │   ├── CacheCleaner.cs              # On-demand GPU shader cache and old temp file cleaner
│   │   ├── WhitelistPolicy.cs           # Hardcoded groups + user-editable protection rules
│   │   ├── Models.cs / Stores.cs        # Settings and state JSON, atomic writes
│   │   ├── WindowsPowerPlanService.cs   # PowrProf power plan API
│   │   ├── WindowsServiceManager.cs     # ServiceController pause/start
│   │   ├── WindowsProcesses.cs          # Graceful close, RAM trim, process catalog
│   │   ├── WindowsSystemSampler.cs      # 2-second CPU/RAM/per-process sampler
│   │   └── ProcessNameRules.cs          # Validates .exe names
│   └── GameOptimizer.App                # WinForms UI (net8.0-windows)
│       ├── app.manifest                 # asInvoker (one-time elevation), DPI awareness, Win10/11
│       ├── Assets/app.ico, app.png      # App icon and logo
│       ├── Program.cs                   # Startup, self-test, one-time elevation task, single instance, fatal error restore
│       ├── Resources.cs                 # Embedded icon and logo loader
│       └── UI
│           ├── MainForm*.cs             # Sidebar layout, pages, actions, history, permission, updates, tray icon
│           ├── FpsOverlayForm.cs        # Small always-on-top FPS counter window
│           ├── GameFinderDialog.cs      # Pick found Steam / Epic games to watch
│           ├── ProcessGrid.cs           # Sortable, checkable, owner-drawn process list with icons
│           ├── ProcessIconCache.cs      # Cached 16 x 16 icons for the process list
│           ├── PreviewDialog.cs         # Dry-run preview
│           ├── Controls.cs / Theme.cs   # Dark theme and custom controls
└── tests/GameOptimizer.Core.Tests       # xUnit tests for engine, whitelist, stores
```

---

## License

MIT. See [LICENSE](LICENSE).
