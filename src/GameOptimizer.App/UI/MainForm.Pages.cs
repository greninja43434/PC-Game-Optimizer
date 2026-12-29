using System.ComponentModel;
using System.Diagnostics;
using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- History page ----

    private ListBox _historyList = null!;
    private Label _historyDetail = null!;
    private AccentButton _historyClearButton = null!;
    private readonly List<SessionReport> _historyReports = new();

    private Panel BuildHistoryPage()
    {
        var page = new Panel { BackColor = Theme.Surface };

        var section = new Label
        {
            Text = "PAST SESSIONS",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        page.Controls.Add(section);

        var host = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _historyList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Session history",
        };
        _historyList.SelectedIndexChanged += (_, _) => UpdateHistoryDetail();
        host.Controls.Add(_historyList);
        page.Controls.Add(host);

        _historyDetail = new Label
        {
            Text = "No sessions yet. Start Game Mode to record your first session.",
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(_historyDetail);

        _historyClearButton = new AccentButton
        {
            Text = "Clear history",
            Kind = ButtonKind.Ghost,
            Font = Theme.SemiBoldSmall,
        };
        _historyClearButton.Click += (_, _) =>
        {
            _sessionStore.Clear();
            SafeLog(LogLevel.Info, "Session history cleared.");
            RefreshHistoryUi();
        };
        page.Controls.Add(_historyClearButton);

        page.Resize += (_, _) =>
        {
            var w = page.ClientSize.Width;
            var h = page.ClientSize.Height;
            section.SetBounds(0, 0, w, S(22));
            var bottomH = S(72);
            var listTop = S(26);
            host.SetBounds(0, listTop, w, Math.Max(S(60), h - listTop - bottomH - S(8)));
            _historyDetail.SetBounds(0, host.Bottom + S(8), Math.Max(S(120), w - S(150)), bottomH);
            _historyClearButton.SetBounds(Math.Max(0, w - S(128)), Math.Max(0, h - S(36)), S(128), S(34));
        };

        return page;
    }

    private void RefreshHistoryUi()
    {
        if (_historyList == null || _historyList.IsDisposed)
        {
            return;
        }

        _historyReports.Clear();
        _historyReports.AddRange(_sessionStore.Load());
        _historyList.BeginUpdate();
        _historyList.Items.Clear();
        foreach (var report in _historyReports)
        {
            _historyList.Items.Add(SessionReportFormatter.Title(report));
        }

        _historyList.EndUpdate();
        if (_historyReports.Count > 0)
        {
            _historyList.SelectedIndex = 0;
        }
        else
        {
            _historyDetail.Text = "No sessions yet. Start Game Mode to record your first session.";
            _historyDetail.ForeColor = Theme.TextMuted;
        }

        _historyClearButton.Enabled = _historyReports.Count > 0;
    }

    private void UpdateHistoryDetail()
    {
        var index = _historyList.SelectedIndex;
        if (index < 0 || index >= _historyReports.Count)
        {
            return;
        }

        _historyDetail.Text = SessionReportFormatter.Details(_historyReports[index]);
        _historyDetail.ForeColor = Theme.TextSecondary;
    }

    /// <summary>Saves a summary of the finished session. Called after Restore Windows.</summary>
    private void RecordSession(FpsCaptureResult? fps)
    {
        if (_sessionRecorded || _engine.IsActive || !_sessionStartedAt.HasValue)
        {
            return;
        }

        _sessionRecorded = true;
        var ended = DateTimeOffset.Now;
        var game = _sessionGame ?? fps?.Summary.ProcessName ?? CurrentDetectedGames().FirstOrDefault();
        var report = new SessionReport
        {
            StartedAt = _sessionStartedAt.Value,
            EndedAt = ended,
            Game = game,
            AutoStarted = _sessionAutoStarted,
            RamFreedMb = _sessionRamFreedMb,
            AverageFps = fps?.Summary.AverageFps,
            OnePercentLowFps = fps?.Summary.OnePercentLowFps,
            FpsFile = _lastFpsFile,
        };
        _sessionStartedAt = null;
        _restoreReminderShown = false;

        if (_sessionStore.Add(report))
        {
            SafeLog(LogLevel.Success, "Session saved to History. " + SessionReportFormatter.Details(report));
            RefreshHistoryUi();
        }
    }

    // ---- Restore reminder ----

    private void CheckRestoreReminder()
    {
        if (_restoreReminderShown || !_engine.IsActive)
        {
            return;
        }

        var minutes = _settings.RestoreReminderMinutes;
        if (minutes <= 0)
        {
            return;
        }

        var state = _engine.GetState();
        if (!state.ActivatedAt.HasValue)
        {
            return;
        }

        var elapsed = DateTimeOffset.Now - state.ActivatedAt.Value;
        if (elapsed < TimeSpan.FromMinutes(minutes))
        {
            return;
        }

        _restoreReminderShown = true;
        var message = $"Game Mode has been on for {SessionReportFormatter.Duration(elapsed)}. Restore Windows when you are done playing.";
        SafeLog(LogLevel.Warning, message + " Use the tray menu or the main button to restore.");
        ShowTrayBalloon("Game Mode is still on", message + " Right-click the tray icon and click Restore Windows.");
    }

    // ---- Permission page ----

    private Label _permissionElevatedLabel = null!;
    private Label _permissionTaskLabel = null!;
    private Label _permissionDetailLabel = null!;
    private Label _permissionBatteryLabel = null!;
    private AccentButton _permissionFixButton = null!;
    private AccentButton _permissionRefreshButton = null!;
    private bool _permissionBusy;

    private Panel BuildPermissionPage()
    {
        var page = new Panel { BackColor = Theme.Surface };

        page.Controls.Add(new Label
        {
            Text = "PERMISSION CHECK",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(0, 0),
        });

        _permissionElevatedLabel = new Label
        {
            Text = "Administrator rights: checking...",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        page.Controls.Add(_permissionElevatedLabel);

        _permissionTaskLabel = new Label
        {
            Text = "Start without a permission prompt: checking...",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        page.Controls.Add(_permissionTaskLabel);

        _permissionDetailLabel = new Label
        {
            Text = string.Empty,
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(_permissionDetailLabel);

        _permissionBatteryLabel = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        page.Controls.Add(_permissionBatteryLabel);

        _permissionFixButton = new AccentButton
        {
            Text = "Fix start permission",
            Kind = ButtonKind.Primary,
            Font = Theme.SemiBoldSmall,
            Icon = GlyphKind.Shield,
        };
        _permissionFixButton.Click += async (_, _) => await FixPermissionAsync();
        page.Controls.Add(_permissionFixButton);

        _permissionRefreshButton = new AccentButton
        {
            Text = "Check again",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Icon = GlyphKind.Refresh,
        };
        _permissionRefreshButton.Click += async (_, _) => await RefreshPermissionUiAsync();
        page.Controls.Add(_permissionRefreshButton);

        var note = new Label
        {
            Text = "The hidden Windows task \"Game Optimizer\" starts this exact exe with the highest rights you have. Fix asks Windows once, then saves the task. If you move the portable exe to another folder, run Fix once more.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(note);

        page.Resize += (_, _) =>
        {
            var w = page.ClientSize.Width;
            var h = page.ClientSize.Height;
            var y = S(26);
            _permissionElevatedLabel.SetBounds(0, y, w, S(26));
            y += S(32);
            _permissionTaskLabel.SetBounds(0, y, w, S(26));
            y += S(36);
            _permissionDetailLabel.SetBounds(0, y, w, S(64));
            y += S(72);
            _permissionBatteryLabel.SetBounds(0, y, w, S(22));
            y += S(34);
            _permissionFixButton.SetBounds(0, y, S(200), S(40));
            _permissionRefreshButton.SetBounds(S(212), y, S(150), S(40));
            y += S(54);
            note.SetBounds(0, Math.Max(y, h - S(58)), w, S(56));
        };

        return page;
    }

    private async Task RefreshPermissionUiAsync()
    {
        if (_permissionElevatedLabel == null || _permissionTaskLabel == null)
        {
            return;
        }

        _permissionElevatedLabel.Text = "Administrator rights: checking...";
        _permissionTaskLabel.Text = "Start without a permission prompt: checking...";
        _permissionTaskLabel.ForeColor = Theme.Text;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var elevated = false;
        var taskReady = false;
        string? taskError = null;
        try
        {
            (elevated, taskReady, taskError) = await Task.Run(() =>
            {
                var isElevated = _elevation.IsCurrentProcessElevated();
                var ready = _elevation.IsTaskRegisteredForCurrentExe(exePath, out var error);
                return (isElevated, ready, error);
            });
        }
        catch (Exception ex)
        {
            taskError = ex.Message;
        }

        if (IsDisposed)
        {
            return;
        }

        _permissionElevatedLabel.Text = elevated
            ? "Administrator rights: Yes"
            : "Administrator rights: No";
        _permissionElevatedLabel.ForeColor = elevated ? Theme.Success : Theme.Warning;

        _permissionTaskLabel.Text = taskReady
            ? "Start without a permission prompt: Ready"
            : "Start without a permission prompt: Not set up";
        _permissionTaskLabel.ForeColor = taskReady ? Theme.Success : Theme.Danger;

        _permissionDetailLabel.Text = taskReady
            ? "The hidden task \"Game Optimizer\" starts this copy (GameOptimizer.exe). Later launches use it, so the Windows permission prompt does not show again.\nIf you move the exe to another folder, come back and click Fix start permission once."
            : "The task \"Game Optimizer\" is missing, disabled, or points to an older copy of the exe." +
              (string.IsNullOrEmpty(taskError) ? string.Empty : " Windows said: " + taskError) +
              "\nClick Fix start permission. Windows asks once, then saves the task.";

        var battery = _battery.Read();
        _permissionBatteryLabel.Text = !battery.HasBattery
            ? "Power: desktop PC (no battery)."
            : battery.OnBattery
                ? $"Power: on battery{(battery.Percent >= 0 ? $" ({battery.Percent}%)" : string.Empty)}{(battery.BatterySaver ? ", Battery Saver on" : string.Empty)}. Game Mode skips heavy steps on battery."
                : "Power: plugged in (AC).";
    }

    private async Task FixPermissionAsync()
    {
        if (_permissionBusy)
        {
            return;
        }

        _permissionBusy = true;
        _permissionFixButton.Enabled = false;
        _permissionTaskLabel.Text = "Start without a permission prompt: fixing...";
        _permissionTaskLabel.ForeColor = Theme.Text;
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var ok = false;
        string? error = null;

        try
        {
            var elevated = _elevation.IsCurrentProcessElevated();
            if (elevated)
            {
                ok = await Task.Run(() => _elevation.Register(exePath, ElevationPolicy.ElevatedSwitch, out error));
            }
            else
            {
                // Ask Windows once in a small elevated helper that only creates the task.
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = exePath,
                        Arguments = ElevationPolicy.SetupTaskSwitch,
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden,
                        WorkingDirectory = ElevationPolicy.GetWorkingDirectory(exePath),
                    };
                    using var process = Process.Start(psi);
                    if (process != null)
                    {
                        await Task.Run(() => process.WaitForExit(15000));
                    }
                }
                catch (Win32Exception)
                {
                    error = "The Windows permission prompt was closed, so nothing changed.";
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                ok = _elevation.IsTaskRegisteredForCurrentExe(exePath, out var checkError);
                if (!ok && error == null)
                {
                    error = checkError;
                }
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            ok = false;
        }

        _permissionBusy = false;
        if (IsDisposed)
        {
            return;
        }

        _permissionFixButton.Enabled = true;
        SafeLog(ok ? LogLevel.Success : LogLevel.Warning, ok
            ? "Start permission is fixed. Next time Game Optimizer opens without a Windows permission prompt."
            : "Could not set up start without a prompt: " + (error ?? "unknown error"));
        await RefreshPermissionUiAsync();
    }

    // ---- Updates page ----

    private Label _updateCurrentLabel = null!;
    private Label _updateStatusLabel = null!;
    private AccentButton _updateCheckButton = null!;
    private AccentButton _updateDownloadButton = null!;
    private AccentButton _updateOpenButton = null!;
    private UpdateCheckResult? _lastUpdate;
    private bool _updateBusy;

    private Panel BuildUpdatesPage()
    {
        var page = new Panel { BackColor = Theme.Surface };

        page.Controls.Add(new Label
        {
            Text = "VERSION",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(0, 0),
        });

        _updateCurrentLabel = new Label
        {
            Text = "Installed version: " + CurrentAppVersion(),
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(_updateCurrentLabel);

        _updateStatusLabel = new Label
        {
            Text = "Click Check for updates to ask GitHub for the newest Game Optimizer release. Game Optimizer never updates by itself and sends no data.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(_updateStatusLabel);

        _updateCheckButton = new AccentButton
        {
            Text = "Check for updates",
            Kind = ButtonKind.Primary,
            Font = Theme.SemiBoldSmall,
            Icon = GlyphKind.Refresh,
        };
        _updateCheckButton.Click += async (_, _) => await CheckForUpdatesAsync();
        page.Controls.Add(_updateCheckButton);

        _updateDownloadButton = new AccentButton
        {
            Text = "Open download page",
            Kind = ButtonKind.Success,
            Font = Theme.SemiBoldSmall,
            Icon = GlyphKind.Play,
            Enabled = false,
        };
        _updateDownloadButton.Click += (_, _) => OpenUpdateLink(download: true);
        page.Controls.Add(_updateDownloadButton);

        _updateOpenButton = new AccentButton
        {
            Text = "Open Releases page",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _updateOpenButton.Click += (_, _) => OpenUpdateLink(download: false);
        page.Controls.Add(_updateOpenButton);

        var note = new Label
        {
            Text = "Update: download the new installer, run it, and your settings stay. The portable exe can be replaced by the new one in the same folder.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        page.Controls.Add(note);

        page.Resize += (_, _) =>
        {
            var w = page.ClientSize.Width;
            var h = page.ClientSize.Height;
            var y = S(26);
            _updateCurrentLabel.SetBounds(0, y, w, S(26));
            y += S(34);
            _updateStatusLabel.SetBounds(0, y, w, S(72));
            y += S(84);
            _updateCheckButton.SetBounds(0, y, S(180), S(40));
            _updateDownloadButton.SetBounds(S(192), y, S(190), S(40));
            _updateOpenButton.SetBounds(S(394), y, S(170), S(40));
            y += S(56);
            note.SetBounds(0, Math.Max(y, h - S(50)), w, S(48));
        };

        return page;
    }

    private static string CurrentAppVersion()
    {
        var version = typeof(MainForm).Assembly.GetName().Version;
        return version == null ? "1.4.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    private void RefreshUpdateUi()
    {
        if (_updateCurrentLabel == null)
        {
            return;
        }

        _updateCurrentLabel.Text = "Installed version: " + CurrentAppVersion();
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_updateBusy || _updateCheckButton == null)
        {
            return;
        }

        _updateBusy = true;
        _updateCheckButton.Enabled = false;
        _updateStatusLabel.Text = "Checking GitHub for the newest release...";
        _updateStatusLabel.ForeColor = Theme.TextSecondary;
        UpdateCheckResult result;
        try
        {
            result = await _updateChecker.CheckAsync(CurrentAppVersion());
        }
        catch (Exception ex)
        {
            result = UpdatePolicy.Failed(CurrentAppVersion(), ex.Message);
        }

        _updateBusy = false;
        if (IsDisposed)
        {
            return;
        }

        _lastUpdate = result;
        _updateCheckButton.Enabled = true;
        _updateDownloadButton.Enabled = result.Succeeded && result.UpdateAvailable && !string.IsNullOrEmpty(result.DownloadUrl);
        _updateCheckButton.Text = "Check again";

        if (!result.Succeeded)
        {
            _updateStatusLabel.Text = "Update check failed: " + (result.Error ?? "unknown error") + "\nYou can still open the Releases page and download the newest file by hand.";
            _updateStatusLabel.ForeColor = Theme.Warning;
            SafeLog(LogLevel.Warning, "Update check failed: " + (result.Error ?? "unknown error"));
            return;
        }

        if (result.UpdateAvailable)
        {
            _updateStatusLabel.Text = $"Version {result.LatestVersion} is available. You have {result.CurrentVersion}.\nDownload the new build from the Releases page, then run the installer. Your settings stay.";
            _updateStatusLabel.ForeColor = Theme.Accent;
            SafeLog(LogLevel.Success, $"Update available: version {result.LatestVersion} (you have {result.CurrentVersion}).");
        }
        else
        {
            _updateStatusLabel.Text = $"You have the newest version ({result.CurrentVersion}). Check again any time after a new release.";
            _updateStatusLabel.ForeColor = Theme.Success;
            SafeLog(LogLevel.Info, $"Update check: you have the newest version ({result.CurrentVersion}).");
        }
    }

    private void OpenUpdateLink(bool download)
    {
        string? url;
        if (download && _lastUpdate != null)
        {
            url = _lastUpdate.DownloadUrl ?? _lastUpdate.ReleaseUrl;
        }
        else
        {
            url = _lastUpdate?.ReleaseUrl ?? UpdatePolicy.ReleasesPage;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = url ?? UpdatePolicy.ReleasesPage, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "Could not open the browser: " + ex.Message);
        }
    }

    // ---- FPS overlay ----

    private FpsOverlayForm? _fpsOverlay;

    private void UpdateFpsOverlay()
    {
        var want = _settings.ShowFpsOverlay && _engine.IsActive && _fpsCapture is EtwFpsCapture;
        if (!want)
        {
            DisposeFpsOverlay();
            return;
        }

        var capture = (EtwFpsCapture)_fpsCapture!;
        if (_fpsOverlay == null || _fpsOverlay.IsDisposed)
        {
            _fpsOverlay = new FpsOverlayForm();
            _fpsOverlay.Show();
        }

        _fpsOverlay.SetFps(capture.GetLiveFps());
    }

    private void DisposeFpsOverlay()
    {
        var overlay = _fpsOverlay;
        _fpsOverlay = null;
        if (overlay != null)
        {
            try
            {
                overlay.Close();
                overlay.Dispose();
            }
            catch
            {
                // The overlay is optional.
            }
        }
    }

    // ---- Find installed games ----

    private async Task FindInstalledGamesAsync()
    {
        if (_findGamesButton == null || _findGamesButton.Enabled == false)
        {
            return;
        }

        _findGamesButton.Enabled = false;
        _findGamesButton.Text = "Scanning...";
        IReadOnlyList<FoundGame> found;
        try
        {
            found = await Task.Run(() => GameLibraryScanner.Scan(
                GameLibraryScanner.DefaultSteamRoot(),
                GameLibraryScanner.DefaultEpicManifestDir()));
        }
        catch (Exception ex)
        {
            found = Array.Empty<FoundGame>();
            SafeLog(LogLevel.Warning, "Game scan failed: " + ex.Message);
        }

        if (IsDisposed)
        {
            return;
        }

        _findGamesButton.Enabled = true;
        _findGamesButton.Text = "Find installed games";

        if (found.Count == 0)
        {
            SafeLog(LogLevel.Info, "No installed games were found in the Steam or Epic Games libraries. Type the game .exe name above, or use Add folder in the finder.");
        }

        using var dialog = new GameFinderDialog(found, _settings.MonitoredGames, Icon);
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var added = 0;
        foreach (var exe in dialog.SelectedGames)
        {
            if (!_settings.MonitoredGames.Contains(exe, StringComparer.OrdinalIgnoreCase))
            {
                _settings.MonitoredGames.Add(exe);
                added++;
            }
        }

        if (added > 0)
        {
            SaveSettings();
            RefreshProtection();
            RebuildGameList();
            RebuildProcessRows();
            SafeLog(LogLevel.Success, added == 1
                ? "Added 1 found game to the auto-detect list."
                : $"Added {added} found games to the auto-detect list.");
        }
    }
}
