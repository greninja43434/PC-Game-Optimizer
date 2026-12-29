using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm : Form
{
    private static MainForm? _activeInstance;

    private readonly SettingsStore _settingsStore;
    private readonly StateStore _stateStore;
    private readonly AppSettings _settings;
    private readonly GameOptimizerEngine _engine;
    private readonly WindowsPowerPlanService _power;
    private readonly WindowsPageFileService _pageFile;
    private readonly WindowsRegistryTweaker _registry;
    private readonly WindowsSystemTweaker _systemTweaker;
    private readonly WindowsQosPolicyService _qos;
    private readonly IPingService _pingService;
    private readonly IStorageAdvisor _storage;
    private readonly IStartupManager _startup;
    private readonly ICacheCleaner _cacheCleaner;
    private readonly PageFileUndoStore _pageFileUndoStore;
    private readonly SessionStore _sessionStore;
    private readonly WindowsElevationTask _elevation = new();
    private readonly IBatteryStatus _battery = new WindowsBatteryStatus();
    private readonly UpdateChecker _updateChecker = new();
    private DateTimeOffset? _sessionStartedAt;
    private bool _sessionAutoStarted;
    private string? _sessionGame;
    private long _sessionRamFreedMb;
    private bool _sessionRecorded = true;
    private string? _lastFpsFile;
    private bool _restoreReminderShown;
    private PageFileUndo? _pageFileUndo;
    private IFpsCapture? _fpsCapture;
    private DateTime _lastAutoClean = DateTime.MinValue;
    private bool _autoCleaning;
    private bool _benchmarking;
    private readonly WindowsSystemSampler _sampler = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };
    private readonly List<LogEntry> _logEntries = new();
    private readonly List<ProcessRow> _allProcessRows = new();
    private readonly HashSet<string> _autoSuppressedGames = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _settingsWarning;
    private readonly string? _stateWarning;

    private ProtectionContext _protection = WhitelistPolicy.CreateContext(null, null);
    private LiveSnapshot? _lastSnapshot;
    private string _currentPowerPlanName = "Unavailable";
    private string? _ramResultText;
    private bool _ramResultPositive;
    private bool _busy;
    private string _busyText = string.Empty;
    private bool _sampling;
    private bool _closing;
    private bool _closeRequested;
    private bool _recoveryNeeded;
    private bool _syncingUi;
    private bool _logExpanded;
    private string _processFilter = string.Empty;
    private int _selectedTab;

    public MainForm()
    {
        _activeInstance = this;
        _settingsStore = new SettingsStore(AppPaths.SettingsFile);
        _stateStore = new StateStore(AppPaths.StateFile);
        _settings = _settingsStore.Load(out _settingsWarning);
        var initialState = _stateStore.Load(out _stateWarning);
        _power = new WindowsPowerPlanService();
        _pageFile = new WindowsPageFileService();
        _registry = new WindowsRegistryTweaker();
        _systemTweaker = new WindowsSystemTweaker();
        _qos = new WindowsQosPolicyService();
        _pingService = new NetworkPingService();
        _storage = new WindowsStorageAdvisor();
        _startup = new WindowsStartupManager(AppPaths.Folder);
        _cacheCleaner = new ShaderCacheCleaner();
        _pageFileUndoStore = new PageFileUndoStore(Path.Combine(AppPaths.Folder, "pagefile-backup.json"));
        _sessionStore = new SessionStore(AppPaths.SessionsFile);
        _engine = new GameOptimizerEngine(
            _power,
            new WindowsServiceManager(),
            new WindowsProcessCloser(),
            new WindowsMemoryCleaner(),
            new WindowsProcessCatalog(),
            _stateStore,
            initialState,
            new WindowsStandbyListCleaner(),
            new WindowsProcessTweaker(),
            _systemTweaker,
            _registry,
            _qos);
        _engine.Log += entry => SafeLog(entry.Level, entry.Message);
        _recoveryNeeded = _engine.HasPendingRestore;

        _syncingUi = true;
        BuildUi();
        BindBoostChecks();
        RefreshSettingsUi();
        _syncingUi = false;

        BuildTrayIcon();

        _timer.Tick += OnTimerTick;
        FormClosing += OnFormClosing;
        FormClosed += (_, _) =>
        {
            DisposeTrayIcon();
            DisposeFpsOverlay();
            DisposeHotkey();
            if (ReferenceEquals(_activeInstance, this))
            {
                _activeInstance = null;
            }
        };
    }

    /// <summary>Called from the global exception handler to put Windows back before the process ends.</summary>
    public static void TryEmergencyRestore()
    {
        var form = _activeInstance;
        if (form == null)
        {
            return;
        }

        try
        {
            if (form._engine.HasPendingRestore)
            {
                form._engine.Restore(emergency: true);
            }
        }
        catch
        {
            // The backup stays on disk for recovery on next launch.
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowsThemeInterop.TryEnableDarkTitleBar(Handle);
        RegisterHotkey();
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            ClampWindowToScreen();
            if (_settingsWarning != null)
            {
                AppendLogEntry(new LogEntry(DateTime.Now, LogLevel.Warning, _settingsWarning));
            }

            if (_stateWarning != null)
            {
                AppendLogEntry(new LogEntry(DateTime.Now, LogLevel.Warning, _stateWarning));
            }

            AppendLogEntry(new LogEntry(DateTime.Now, LogLevel.Info, "Game Optimizer ready."));
            if (!string.IsNullOrEmpty(Program.StartupNotice))
            {
                var noticeLevel = string.Equals(Program.StartupNotice, ElevationPolicy.TaskReadyNotice, StringComparison.Ordinal)
                    ? LogLevel.Info
                    : LogLevel.Warning;
                AppendLogEntry(new LogEntry(DateTime.Now, noticeLevel, Program.StartupNotice));
            }
            if (_recoveryNeeded)
            {
                var state = _engine.GetState();
                AppendLogEntry(new LogEntry(DateTime.Now, LogLevel.Warning, state.IsActive
                    ? "Game Mode from a previous run is still active. Restore Windows to undo it."
                    : "The last restore did not finish. Use Restore to finish it."));
            }

            RefreshPowerPlanLabel();
            UpdateRamResultLabel();
            UpdateModeUi();
            SelectPage(PageGameMode, focusGrid: false);
            RefreshStartup();
            RefreshHistoryUi();
            await RefreshLiveAsync();
            if (_closing || IsDisposed)
            {
                return;
            }

            _timer.Start();
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "Startup failed: " + ex.Message);
        }
    }

    private void ClampWindowToScreen()
    {
        var area = Screen.FromControl(this).WorkingArea;
        var maxWidth = Math.Max(640, area.Width - 24);
        var maxHeight = Math.Max(500, area.Height - 24);
        if (Width > maxWidth || Height > maxHeight)
        {
            MinimumSize = new Size(Math.Min(MinimumSize.Width, maxWidth), Math.Min(MinimumSize.Height, maxHeight));
            Size = new Size(Math.Min(Width, maxWidth), Math.Min(Height, maxHeight));
        }
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        if (_closing)
        {
            return;
        }

        HandleShowRequest();

        if (_busy || _sampling)
        {
            return;
        }

        await RefreshLiveAsync();
    }

    private async Task RefreshLiveAsync()
    {
        if (_sampling || _closing)
        {
            return;
        }

        _sampling = true;
        try
        {
            LiveSnapshot snapshot;
            try
            {
                snapshot = await Task.Run(() => _sampler.Sample());
            }
            catch (Exception ex)
            {
                SafeLog(LogLevel.Warning, "Live stats could not be read: " + ex.Message);
                return;
            }

            if (_closing || IsDisposed)
            {
                return;
            }

            _lastSnapshot = snapshot;
            RefreshPowerPlanLabel();
            UpdateStats(snapshot);
            RebuildProcessRows();
            await RefreshGameBoostAsync();
            await CheckAutoDetectAsync(snapshot);
            await MaybeAutoCleanAsync(snapshot);
            CheckRestoreReminder();
            UpdateFpsOverlay();
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "Live update failed: " + ex.Message);
        }
        finally
        {
            _sampling = false;
        }
    }

    private void RefreshPowerPlanLabel()
    {
        var plan = _engine.GetActivePowerPlan();
        _currentPowerPlanName = plan?.Name ?? "Unavailable";
        _powerCard.SetValue(_currentPowerPlanName);
    }

    private void UpdateStats(LiveSnapshot snapshot)
    {
        // Thin progress bars inside the cards show usage at a glance. Memory turns amber above 85% and red above 90%.
        _cpuCard.SetState($"{snapshot.CpuPercent:0}%", snapshot.CpuPercent / 100.0, null, null);
        if (snapshot.GpuPercent >= 0)
        {
            _gpuCard.SetState($"{snapshot.GpuPercent:0}%", snapshot.GpuPercent / 100.0, null, null);
        }
        else
        {
            _gpuCard.SetState("N/A", null, Theme.TextMuted, Theme.TextMuted);
        }

        if (snapshot.VramTotalMb > 0)
        {
            var vramFraction = snapshot.VramUsedMb / (double)snapshot.VramTotalMb;
            _vramCard.SetState(
                $"{snapshot.VramUsedMb / 1024.0:0.0} / {snapshot.VramTotalMb / 1024.0:0.0} GB",
                vramFraction, null, null);
        }
        else
        {
            _vramCard.SetState("N/A", null, Theme.TextMuted, Theme.TextMuted);
        }

        if (snapshot.TotalMemoryMb > 0)
        {
            var memoryFraction = snapshot.UsedMemoryMb / (double)snapshot.TotalMemoryMb;
            var memoryText = $"{snapshot.UsedMemoryMb / 1024.0:0.0} / {snapshot.TotalMemoryMb / 1024.0:0.0} GB";
            if (memoryFraction >= 0.90)
            {
                _memCard.SetState(memoryText, memoryFraction, Theme.Danger, Theme.Danger);
            }
            else if (memoryFraction >= 0.85)
            {
                _memCard.SetState(memoryText, memoryFraction, Theme.Warning, Theme.Warning);
            }
            else
            {
                _memCard.SetState(memoryText, memoryFraction, null, null);
            }
        }

        if (_ramResultText == null)
        {
            _ramResultLabel.Text = snapshot.FreeMemoryMb > 0
                ? $"Free RAM right now: {snapshot.FreeMemoryMb:N0} MB"
                : "Free RAM right now: \u2014 MB";
            _ramResultLabel.ForeColor = Theme.TextMuted;
            _ramResultLabel.FillColor = Theme.SurfaceAlt;
        }
        else
        {
            UpdateRamResultLabel();
        }
    }

    /// <summary>Boosts games that start while Game Mode is active and logs when a boosted game closes.</summary>
    private async Task RefreshGameBoostAsync()
    {
        if (!_engine.IsActive || _busy || _benchmarking || _closing)
        {
            return;
        }

        if (!_settings.BoostGameProcess || _settings.MonitoredGames.Count == 0)
        {
            return;
        }

        if (CurrentDetectedGames().Count == 0 && !_engine.HasBoostedGames)
        {
            return;
        }

        var boost = BuildBoostOptions();
        var games = _settings.MonitoredGames.ToList();
        try
        {
            await Task.Run(() => _engine.RefreshRunningGames(boost, games));
        }
        catch
        {
            // Game boost tracking never stops the live refresh.
        }
    }

    private void RebuildProcessRows()
    {
        if (_lastSnapshot == null)
        {
            return;
        }

        _allProcessRows.Clear();
        foreach (var process in _lastSnapshot.Processes)
        {
            var info = _protection.Evaluate(process.Name);
            var isHelper = _settings.CloseHelpers.Contains(process.Name, StringComparer.OrdinalIgnoreCase);
            var willClose = !info.IsProtected && (_settings.CloseApps.Contains(process.Name, StringComparer.OrdinalIgnoreCase) || isHelper);
            _allProcessRows.Add(new ProcessRow
            {
                Pid = process.Pid,
                Name = process.Name,
                RamMb = process.RamMb,
                CpuPercent = process.CpuPercent,
                Checked = willClose,
                IsProtected = info.IsProtected,
                ProtectedReason = info.Label,
                Status = info.IsProtected ? info.Label : willClose ? "Will close in Game Mode" : "Not closed",
                Icon = ProcessIconCache.Get(process.Name),
            });
        }

        ApplyProcessFilter();
    }

    private void ApplyProcessFilter()
    {
        if (_lastSnapshot == null || _processGrid == null)
        {
            return;
        }

        var filter = _processFilter;
        var rows = filter.Length == 0
            ? _allProcessRows.ToList()
            : _allProcessRows.Where(r => r.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

        _processGrid.EmptyText = _allProcessRows.Count == 0
            ? "No user processes found."
            : "No processes match this filter.";
        _processGrid.SetRows(rows);

        var total = _allProcessRows.Count;
        _processCountLabel.Text = filter.Length > 0
            ? $"{rows.Count} of {total} processes"
            : total == 1 ? "1 process" : $"{total} processes";
        PositionProcessToolbar();
    }

    private void RefreshProtection()
    {
        _protection = WhitelistPolicy.CreateContext(EnabledWhitelist(), _settings.MonitoredGames);
    }

    private List<string> EnabledWhitelist() => EnabledWhitelist(_settings);

    private static List<string> EnabledWhitelist(AppSettings source)
    {
        return source.Whitelist.Where(w => w.Enabled).Select(w => w.Name).ToList();
    }

    private void SelectTab(int index, bool focusGrid = true) => SelectPage(index, focusGrid);

    private void SetBusy(bool busy, string busyText = "")
    {
        _busy = busy;
        _busyText = busy ? busyText : string.Empty;
        _bigButton.Enabled = !busy;
        _clearRamButton.Enabled = !busy;
        _refreshButton.Enabled = !busy;
        _bannerButton.Enabled = !busy;
        if (_cacheButton != null)
        {
            _cacheButton.Enabled = !busy;
        }
        UpdateModeUi();

        if (!busy && _closeRequested)
        {
            _closeRequested = false;
            if (IsHandleCreated && !IsDisposed)
            {
                BeginInvoke(new Action(Close));
            }
        }
    }

    // ---- Activity log ----

    private void SafeLog(LogLevel level, string message)
    {
        var entry = new LogEntry(DateTime.Now, level, message);
        try
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action<LogEntry>(AppendLogEntry), entry);
                return;
            }

            AppendLogEntry(entry);
        }
        catch
        {
            // The window is closing or its handle is gone. Nothing to log to.
        }
    }

    private void AppendLogEntry(LogEntry entry)
    {
        if (_closing || IsDisposed)
        {
            return;
        }

        _logEntries.Add(entry);
        if (_logEntries.Count > 500)
        {
            _logEntries.RemoveRange(0, _logEntries.Count - 500);
            RebuildLogBox();
        }
        else
        {
            _logBox.AppendText(FormatLogLine(entry) + Environment.NewLine);
            ScrollLogToEnd();
        }

        _logCountLabel.Text = _logEntries.Count == 1 ? "1 entry" : $"{_logEntries.Count} entries";
        LayoutLogPanel();
    }

    private static string FormatLogLine(LogEntry entry)
    {
        return $"[{entry.Time:HH:mm:ss}] {entry.Message}";
    }

    private void RebuildLogBox()
    {
        _logBox.Text = string.Join(Environment.NewLine, _logEntries.Select(FormatLogLine)) + (_logEntries.Count > 0 ? Environment.NewLine : string.Empty);
        ScrollLogToEnd();
    }

    private void ScrollLogToEnd()
    {
        if (!_logBox.IsHandleCreated)
        {
            return;
        }

        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.SelectionLength = 0;
        _logBox.ScrollToCaret();
    }

    private void ClearLog()
    {
        _logEntries.Clear();
        _logBox.Clear();
        _logCountLabel.Text = "0 entries";
        LayoutLogPanel();
    }

    private void ToggleLog()
    {
        _logExpanded = !_logExpanded;
        _logBox.Visible = _logExpanded;
        _logToggleButton.Text = _logExpanded ? "Hide log" : "Show log";
        LayoutRoot();
        if (_logExpanded)
        {
            ScrollLogToEnd();
            _logBox.Focus();
        }
    }

    // ---- Exit handling ----

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        // Clicking X hides the window to the tray when background mode is on. Use Exit in the tray menu to really exit.
        if (!_exitRequested && e.CloseReason == CloseReason.UserClosing && _settings.RunInBackground)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        if (_busy)
        {
            e.Cancel = true;
            if (!_closeRequested)
            {
                _closeRequested = true;
                SafeLog(LogLevel.Info, "Finishing the current action before closing...");
            }

            return;
        }

        _timer.Stop();

        try
        {
            StopFpsLogging(save: true);
        }
        catch
        {
            // FPS logging never blocks exit.
        }

        if (_engine.HasPendingRestore)
        {
            Cursor = Cursors.WaitCursor;
            SafeLog(LogLevel.Info, "Restoring Windows before exit...");
            RestoreResult result;
            try
            {
                result = _engine.Restore(emergency: true);
            }
            catch (Exception ex)
            {
                result = new RestoreResult(false, 0, 0, false, 1);
                SafeLog(LogLevel.Error, "Restore on exit failed: " + ex.Message);
            }

            Cursor = Cursors.Default;
            if (!result.FullyRestored)
            {
                try
                {
                    MessageBox.Show(
                        this,
                        "Some items could not be restored before exit.\n\nGame Optimizer kept a backup in %APPDATA%\\GameOptimizer\\state.json and will offer to finish the restore the next time you open it.",
                        "Game Optimizer",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                catch
                {
                    // Closing must continue even if the message cannot be shown.
                }
            }
        }

        _closing = true;
    }
}
