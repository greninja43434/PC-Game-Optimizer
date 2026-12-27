# Game Optimizer

![Game Optimizer icon](src/GameOptimizer.App/Assets/app.png)

[![Build Game Optimizer](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml/badge.svg)](https://github.com/greninja43434/PC-Game-Optimizer/actions/workflows/build.yml)

Game Optimizer is a lightweight, open-source game booster for Windows 10 and Windows 11.
GitHub Actions compiles it into **one standalone file, `GameOptimizer.exe`**.
There is no installer, no setup wizard and no .NET download for the user.

- **Language:** C# (.NET 8, Windows Forms)
- **Output:** single self-contained, compressed `GameOptimizer.exe` (about 66 MB)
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
| **Clear RAM** | Trims background process working sets with `EmptyWorkingSet` / `SetProcessWorkingSetSize` and shows free RAM before and after in MB. |
| **Live stats header** | CPU %, RAM used / total in GB, and the active power plan, updated every 2 seconds. |
| **Dry run / preview** | Shows exactly which power plan change, services, apps and memory trim will happen before anything runs. |
| **Activity log** | Collapsible timestamped log (for example `[14:02:11] Closed Google Chrome (1,240 MB freed).`) with a Clear button. |

Game Optimizer uses standard, documented Windows APIs only. It does **not** touch the registry, does **not** disable services permanently, does **not** edit the hosts file or DNS, and does **not** break Windows Update.

---

## Get `GameOptimizer.exe`

You do not need Visual Studio or the .NET SDK. GitHub builds the file for you.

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

- uploads `GameOptimizer.exe` as a workflow artifact,
- creates a GitHub Release named `Game Optimizer v1.0.0 (Build N)`,
- attaches `GameOptimizer.exe` to that release.

### Step 2 - Download `GameOptimizer.exe`

**Option A - From Releases (recommended)**

1. Open the repository main page: `https://github.com/greninja43434/PC-Game-Optimizer`
2. On the right side, click **Releases** (direct link: `https://github.com/greninja43434/PC-Game-Optimizer/releases`).
3. Click the newest release, **Game Optimizer v1.0.0 (Build N)**.
4. Under **Assets**, click **`GameOptimizer.exe`**. The download starts immediately.

**Option B - From the Actions run**

1. Open the **Actions** tab and click the newest green run of **Build Game Optimizer**.
2. Scroll to the **Artifacts** section at the bottom.
3. Click **`GameOptimizer-win-x64`**. GitHub downloads a `.zip` file.
4. Extract it. Inside is `GameOptimizer.exe`.

### Step 3 - Run it

1. Put `GameOptimizer.exe` anywhere you like (for example on your Desktop). It needs no other files.
2. Double-click `GameOptimizer.exe`.
3. Windows asks for administrator rights (User Account Control). Click **Yes**. Game Optimizer needs this to change power plans, pause services and close apps.
4. Windows SmartScreen may show **"Windows protected your PC"** because this open-source `.exe` is not signed with a paid code-signing certificate. Click **More info**, then **Run anyway**.
5. The first start can take a few seconds because the single file unpacks itself. After that, the dark Game Optimizer window opens.

> **About the SmartScreen warning:** SmartScreen flags many new, unsigned executables. This is expected for a self-built open-source tool. The complete source code and the build workflow are public in this repository, and you can inspect or build the file yourself. Only run the file if you downloaded it from this repository's Releases page or Actions artifacts.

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
| **Memory** | Trims working sets of background processes (Windows core, anti-cheat, GPU/audio drivers, Game Optimizer itself and games in your game list are skipped). | Nothing to restore. Trimmed memory is paged back in by Windows when needed. |

### Apps Game Mode closes by default

These are pre-checked so the first boost already removes common background tasks:

`OneDrive.exe`, `Teams.exe`, `ms-teams.exe`, `Skype.exe`, `Dropbox.exe`, `GoogleDriveFS.exe`, `AdobeARM.exe`, `jusched.exe`

You can uncheck any of them in the Processes tab. Unchecked apps are saved in your settings and stay unchecked.

### What Game Optimizer never does

- No registry edits of any kind.
- No permanent disabling of services, scheduled tasks or Windows Update.
- No "FPS boost" registry hacks, timer resolution hacks, hosts file edits, DNS changes or network throttling tweaks.
- No deletion of system files, caches or restore points.
- No telemetry, no network calls, no accounts, no auto-updates. The app is fully offline.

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

- **Stats header:** CPU usage, RAM used / total (GB) and the active power plan refresh every 2 seconds with a single background sample. The timer skips a beat when the previous one is still running or Game Mode is busy.
- **Clear RAM:** opens background processes it is allowed to touch and calls `EmptyWorkingSet`. If that fails it tries `SetProcessWorkingSetSize`. It shows free physical RAM before and after in MB, both in the Memory Cleaner card and in the log.
- Trimming working sets makes Windows page out unused memory. It is safe and reversible: Windows pages the memory back in when an app needs it again.

---

## Safety, recovery and files

Game Optimizer keeps everything inside `%APPDATA%\GameOptimizer`:

| File | Purpose |
| --- | --- |
| `settings.json` | Your checked apps, whitelist, auto-detect list, toggle states and dry-run choice. |
| `state.json` | Backup of the active Game Mode session: previous power plan, applied plan, paused services, start time and whether Auto-Detect started it. |
| `state.json.corrupt` | Only created when `state.json` could not be read. The broken file is kept for you. |

**Normal exit:** closing Game Optimizer while Game Mode is active restores the power plan and starts paused services first, then closes.

**Unexpected exit (crash, Task Manager, power loss):** the backup is already on disk because Game Optimizer writes each change to `state.json` *before* it makes that change. On the next launch a banner appears: *"Recovery: Game Mode from an earlier run is still active."* Click **Restore now** (or **RESTORE WINDOWS**) to finish the restore.

**Partial restore failure:** if a service refuses to start or the power plan cannot be switched, the item stays in `state.json`, the banner shows what is left, and **Restore** retries it. Nothing is silently dropped.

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
```

The result is `dist\GameOptimizer.exe`: one file, no installer, no external DLLs or runtime needed.

The GitHub Actions workflow `.github/workflows/build.yml` runs the same commands on `windows-latest`, uploads the artifact and creates the Release on every push to `main` and on manual `workflow_dispatch`.

The app manifest (`src/GameOptimizer.App/app.manifest`) requests `requireAdministrator`, declares Windows 10/11 compatibility and enables Per-Monitor V2 DPI awareness.

---

## Project structure

```text
.
├── .github/workflows/build.yml          # CI: test, publish single-file exe, artifact + release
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
