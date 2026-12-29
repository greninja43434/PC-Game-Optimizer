using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- Settings-driven UI ----

    private void RefreshSettingsUi()
    {
        RefreshProtection();
        _dryRunCheck.Checked = _settings.DryRun;
        _autoToggle.Checked = _settings.AutoDetectEnabled;
        RebuildGameList();
        RebuildWhitelistList();
        RefreshBoostUi();
        UpdateProfileButtons();
    }

    // ---- Profile presets ----

    private void UpdateProfileButtons()
    {
        if (_competitiveButton == null || _chillButton == null)
        {
            return;
        }

        _competitiveButton.Kind = string.Equals(_settings.Profile, ProfilePresets.Competitive, StringComparison.OrdinalIgnoreCase)
            ? ButtonKind.Primary
            : ButtonKind.Secondary;
        _competitiveButton.AccentBorder = _competitiveButton.Kind == ButtonKind.Primary ? Theme.AccentHover : null;
        _chillButton.Kind = string.Equals(_settings.Profile, ProfilePresets.Chill, StringComparison.OrdinalIgnoreCase)
            ? ButtonKind.Primary
            : ButtonKind.Secondary;
        _chillButton.AccentBorder = _chillButton.Kind == ButtonKind.Primary ? Theme.AccentHover : null;
    }

    private void OnCompetitiveProfileClick(object? sender, EventArgs e) => ApplyProfile(ProfilePresets.Competitive);

    private void OnChillProfileClick(object? sender, EventArgs e) => ApplyProfile(ProfilePresets.Chill);

    private void ApplyProfile(string profile)
    {
        if (_busy)
        {
            return;
        }

        var competitive = string.Equals(profile, ProfilePresets.Competitive, StringComparison.OrdinalIgnoreCase);
        if (competitive)
        {
            ProfilePresets.ApplyCompetitive(_settings);
        }
        else
        {
            ProfilePresets.ApplyChill(_settings);
        }

        SaveSettings();
        _syncingUi = true;
        try
        {
            RefreshSettingsUi();
        }
        finally
        {
            _syncingUi = false;
        }

        RebuildProcessRows();
        SafeLog(LogLevel.Success, competitive
            ? "Profile applied: Competitive / Max FPS. Browsers, chat, overlays, RGB apps and hidden helpers close in Game Mode. Low-priority apps stay off core 0."
            : "Profile applied: Chill / Keep Discord and Browser. Browsers, chat, voice and overlays stay open. Discord, Steam and Epic stay protected.");
    }

    private BoostOptions BuildBoostOptions() => BuildBoostOptions(_settings);

    private static BoostOptions BuildBoostOptions(AppSettings source)
    {
        return new BoostOptions
        {
            HelperApps = source.CloseHelpers.ToList(),
            PauseCloudSync = source.PauseCloudSync,
            CloudSyncApps = CloudSyncCatalog.Apps,
            LowerPriorityApps = source.LowerPriorityApps.ToList(),
            BoostGameProcess = source.BoostGameProcess,
            UseAboveNormalForGames = source.UseAboveNormalForGames,
            GameCoreMask = source.GameCoreMask,
            KeepBackgroundOffCoreZero = source.KeepBackgroundOffCoreZero,
            MouseTweaks = source.MouseTweaks,
            PauseDefenderScans = source.PauseDefenderScans,
            PauseTelemetryTasks = source.PauseTelemetryTasks,
            ApplyGameGraphics = source.ApplyGameGraphics,
            NetworkPriority = source.NetworkPriority,
        };
    }

    private void SaveSettings()
    {
        if (!_settingsStore.Save(_settings, out var error) && error != null)
        {
            SafeLog(LogLevel.Warning, "Could not save settings: " + error);
        }
    }

    private void UpdateModeUi()
    {
        if (_bigButton == null)
        {
            return;
        }

        var state = _engine.GetState();
        var active = state.IsActive;

        _statusPill.SetStatus(
            active ? "GAME MODE ACTIVE" : "GAME MODE OFF",
            active ? Theme.SuccessSoft : Theme.SurfaceAlt,
            active ? Theme.Success : Theme.TextMuted,
            active ? Theme.Success : Theme.TextMuted);

        if (_trayIcon != null)
        {
            _trayIcon.Text = TrayTooltip(active);
        }

        if (_busy)
        {
            _bigButton.Kind = ButtonKind.Neutral;
            _bigButton.AccentBorder = null;
            _bigButton.Icon = GlyphKind.None;
            _bigButton.Text = _busyText.ToUpperInvariant();
        }
        else if (active)
        {
            // Green fill with a crisp green border so RESTORE WINDOWS is the clear main action while Game Mode is on.
            _bigButton.Kind = ButtonKind.Success;
            _bigButton.AccentBorder = Color.FromArgb(0x6E, 0xF2, 0xC0);
            _bigButton.Icon = GlyphKind.Restore;
            _bigButton.Text = "RESTORE WINDOWS";
        }
        else if (_settings.DryRun)
        {
            _bigButton.Kind = ButtonKind.Primary;
            _bigButton.AccentBorder = Theme.AccentHover;
            _bigButton.Icon = GlyphKind.Radar;
            _bigButton.Text = "PREVIEW GAME MODE";
        }
        else
        {
            // Indigo fill with a crisp indigo border when idle.
            _bigButton.Kind = ButtonKind.Primary;
            _bigButton.AccentBorder = Theme.AccentHover;
            _bigButton.Icon = GlyphKind.Play;
            _bigButton.Text = "START GAME MODE";
        }

        _dryRunCheck.Enabled = !active && !_busy;
        _modeTitle.Text = active ? "Game Mode is active" : "Game Mode is off";
        _modeTitle.ForeColor = active ? Theme.Success : Theme.Text;

        string summary;
        if (_busy)
        {
            summary = _busyText;
        }
        else if (active)
        {
            var parts = new List<string>
            {
                state.ActivatedAt.HasValue ? $"Active since {state.ActivatedAt.Value.ToLocalTime():HH:mm}" : "Active",
                state.PausedServices.Count == 1 ? "1 service paused" : $"{state.PausedServices.Count} services paused",
            };
            if (state.SuspendedProcesses.Count > 0)
            {
                parts.Add("cloud sync paused");
            }

            if (state.AutoStarted && !string.IsNullOrEmpty(state.AutoStartedBy))
            {
                parts.Add($"started by {state.AutoStartedBy}");
            }

            summary = string.Join("  \u00b7  ", parts);
        }
        else if (_recoveryNeeded && _engine.HasPendingRestore)
        {
            summary = "A restore from an earlier session is still pending. Use Restore now above.";
        }
        else if (_settings.DryRun)
        {
            summary = "Dry run is on. Preview shows the exact plan before anything changes.";
        }
        else
        {
            summary = "Ready. Switches the power plan, pauses services, closes selected apps and trims RAM.";
        }

        _modeSummary.Text = summary;
        UpdateRecoveryBanner();
    }

    private static List<string> PendingRestoreBits(StateBackup state)
    {
        var bits = new List<string>();
        if (state.PausedServices.Count > 0)
        {
            bits.Add(state.PausedServices.Count == 1 ? "1 service still paused" : $"{state.PausedServices.Count} services still paused");
        }

        if (state.PreviousPowerPlanGuid.HasValue)
        {
            bits.Add("power plan not restored");
        }

        if (state.SuspendedProcesses.Count > 0)
        {
            bits.Add(state.SuspendedProcesses.Count == 1 ? "1 paused app not resumed" : $"{state.SuspendedProcesses.Count} paused apps not resumed");
        }

        if (state.LoweredPriorityApps.Count > 0)
        {
            bits.Add(state.LoweredPriorityApps.Count == 1 ? "1 app priority not restored" : $"{state.LoweredPriorityApps.Count} app priorities not restored");
        }

        if (state.LoweredAffinity.Count > 0)
        {
            bits.Add(state.LoweredAffinity.Count == 1 ? "1 app CPU affinity not restored" : $"{state.LoweredAffinity.Count} app CPU affinities not restored");
        }

        if (state.DefenderTasksPaused.Count > 0)
        {
            bits.Add(state.DefenderTasksPaused.Count == 1 ? "1 Defender task not enabled" : $"{state.DefenderTasksPaused.Count} Defender tasks not enabled");
        }

        if (state.TelemetryTasksPaused.Count > 0)
        {
            bits.Add(state.TelemetryTasksPaused.Count == 1 ? "1 Windows task not enabled" : $"{state.TelemetryTasksPaused.Count} Windows tasks not enabled");
        }

        if (state.RegistryChanges.Count > 0)
        {
            bits.Add(state.RegistryChanges.Count == 1 ? "1 game graphics setting not restored" : $"{state.RegistryChanges.Count} game graphics settings not restored");
        }

        if (state.QosPolicies.Count > 0)
        {
            bits.Add(state.QosPolicies.Count == 1 ? "1 network policy not removed" : $"{state.QosPolicies.Count} network policies not removed");
        }

        if (state.MouseTweaksApplied)
        {
            bits.Add("mouse acceleration not restored");
        }

        if (state.TimerResolutionRaised)
        {
            bits.Add("timer resolution not restored");
        }

        return bits;
    }

    private void UpdateRecoveryBanner()
    {
        if (_recoveryBanner == null)
        {
            return;
        }

        var show = _recoveryNeeded && _engine.HasPendingRestore;
        if (show)
        {
            var state = _engine.GetState();
            var bits = PendingRestoreBits(state);
            string message;
            if (state.IsActive)
            {
                message = "Recovery: Game Mode from an earlier run is still active.";
                if (bits.Count > 0)
                {
                    message += " Left to restore: " + string.Join(", ", bits) + ".";
                }
            }
            else
            {
                message = bits.Count > 0
                    ? "The last restore did not finish: " + string.Join(", ", bits) + "."
                    : "The last restore did not finish.";
            }

            _bannerLabel.Text = message + " Click Restore now to fix it.";
        }

        if (_recoveryBanner.Visible != show)
        {
            _recoveryBanner.Visible = show;
            LayoutRoot();
        }
    }

    private void UpdateRamResultLabel()
    {
        if (_ramResultLabel == null || _ramResultText == null)
        {
            return;
        }

        _ramResultLabel.Text = _ramResultText;
        _ramResultLabel.ForeColor = _ramResultPositive ? Theme.Success : Theme.TextSecondary;
        _ramResultLabel.FillColor = _ramResultPositive ? Theme.SuccessSoft : Theme.SurfaceAlt;
    }

    private void OnDryRunChanged(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        _settings.DryRun = _dryRunCheck.Checked;
        SaveSettings();
        UpdateModeUi();
    }

    // ---- Game Mode actions ----

    private async void OnBigButtonClick(object? sender, EventArgs e)
    {
        if (_busy)
        {
            return;
        }

        if (_engine.IsActive)
        {
            await RestoreAsync(manual: true);
            return;
        }

        if (_settings.DryRun)
        {
            await PreviewThenStartAsync();
            return;
        }

        await ActivateAsync(autoStarted: false, autoGame: null);
    }

    private async Task PreviewThenStartAsync()
    {
        SetBusy(true, "Preparing preview...");
        PreviewPlan? plan = null;
        try
        {
            var closeApps = _settings.CloseApps.Concat(_settings.CloseHelpers).ToList();
            var whitelist = EnabledWhitelist();
            var games = _settings.MonitoredGames.ToList();
            plan = await Task.Run(() => _engine.BuildPreview(closeApps, whitelist, games));
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "Could not build the preview: " + ex.Message);
        }

        var closeWasRequested = _closeRequested;
        SetBusy(false);
        if (plan == null || closeWasRequested || _closing || IsDisposed)
        {
            return;
        }

        bool start;
        using (var dialog = new PreviewDialog(plan, Icon))
        {
            start = dialog.ShowDialog(this) == DialogResult.OK;
        }

        if (start)
        {
            await ActivateAsync(autoStarted: false, autoGame: null);
        }
    }

    private async Task ActivateAsync(bool autoStarted, string? autoGame)
    {
        if (_busy || _engine.IsActive)
        {
            return;
        }

        SetBusy(true, autoStarted ? "Starting Game Mode (auto)..." : "Starting Game Mode...");
        SafeLog(LogLevel.Info, autoStarted && autoGame != null
            ? $"Auto-detect: {autoGame} started. Applying Game Mode..."
            : "Starting Game Mode...");

        // A saved per-game profile changes the close list and boost choices for this game only.
        var profileGame = autoGame ?? CurrentDetectedGames().FirstOrDefault();
        var effective = GameProfileRules.EffectiveForGame(_settings, profileGame);
        var profileChoice = GameProfileRules.ProfileFor(_settings, profileGame);
        if (profileGame != null && profileChoice != GameProfileRules.Default)
        {
            SafeLog(LogLevel.Info, $"Game profile for {profileGame}: {profileChoice}. This game uses its own close list and boost choices.");
        }

        var closeApps = effective.CloseApps.ToList();
        var whitelist = EnabledWhitelist(effective);
        var games = _settings.MonitoredGames.ToList();
        var boost = BuildBoostOptions(effective);

        // Battery-aware mode: on battery power, skip the heavy steps unless the user turned it off.
        var battery = _battery.Read();
        var skipHeavy = BatteryPolicy.ShouldSkipHeavy(battery, effective.SkipHeavyOnBattery);
        if (battery.OnBattery)
        {
            var notice = BatteryPolicy.Notice(battery, skipHeavy);
            SafeLog(skipHeavy ? LogLevel.Warning : LogLevel.Info, notice);
            if (skipHeavy)
            {
                boost = BatteryPolicy.LightForBattery(boost);
            }
        }

        ActivationResult? result = null;
        try
        {
            result = await Task.Run(() => _engine.Activate(closeApps, whitelist, games, autoStarted, autoGame, boost));
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "Game Mode failed: " + ex.Message);
        }

        _recoveryNeeded = _engine.HasPendingRestore && !_engine.IsActive;
        if (result != null && result.Started)
        {
            _ramResultText = Theme.FormatMemoryResult(result.RamTrim);
            _ramResultPositive = result.RamTrim.FreedMb > 0;
            _lastAutoClean = DateTime.UtcNow;
            _sessionStartedAt = DateTimeOffset.Now;
            _sessionAutoStarted = autoStarted;
            _sessionGame = profileGame;
            _sessionRamFreedMb = result.RamTrim.FreedMb;
            _sessionRecorded = false;
            _lastFpsFile = null;
            _restoreReminderShown = false;
            StartFpsLogging();
            _ = WarnOnSlowGameDrivesAsync();
        }

        SetBusy(false);
        RefreshPowerPlanLabel();
        UpdateModeUi();
        await RefreshLiveAsync();
    }

    private async Task RestoreAsync(bool manual)
    {
        if (_busy || !_engine.HasPendingRestore)
        {
            UpdateModeUi();
            return;
        }

        if (manual)
        {
            // A manual restore keeps Game Mode off while the same game is still running,
            // even when this session was started manually. Suppression clears when the game exits.
            foreach (var game in CurrentDetectedGames())
            {
                _autoSuppressedGames.Add(game);
            }
        }

        SetBusy(true, "Restoring Windows...");
        SafeLog(LogLevel.Info, manual ? "Restoring Windows..." : "Game closed. Restoring Windows...");
        var fpsResult = StopFpsLogging(save: true);
        try
        {
            await Task.Run(() => _engine.Restore(emergency: false));
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "Restore failed: " + ex.Message);
        }

        _recoveryNeeded = _engine.HasPendingRestore;
        RecordSession(fpsResult);
        SetBusy(false);
        RefreshPowerPlanLabel();
        UpdateModeUi();
        await RefreshLiveAsync();
    }

    private async void OnClearRamClick(object? sender, EventArgs e)
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true, "Cleaning RAM...");
        var result = new MemoryCleanResult(0, 0, 0, 0);
        try
        {
            var whitelist = EnabledWhitelist();
            var games = _settings.MonitoredGames.ToList();
            result = await Task.Run(() => _engine.CleanMemory(whitelist, games));
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Error, "RAM clean failed: " + ex.Message);
        }

        _ramResultText = Theme.FormatMemoryResult(result);
        _ramResultPositive = result.FreedMb > 0;
        SetBusy(false);
        UpdateRamResultLabel();
        await RefreshLiveAsync();
    }

    // ---- Auto-detect ----

    private List<string> CurrentDetectedGames()
    {
        var detected = new List<string>();
        var names = _lastSnapshot?.AllProcessNames;
        if (names == null)
        {
            return detected;
        }

        foreach (var game in _settings.MonitoredGames)
        {
            if (names.Contains(game))
            {
                detected.Add(game);
            }
        }

        return detected;
    }

    private async Task CheckAutoDetectAsync(LiveSnapshot snapshot)
    {
        var games = _settings.MonitoredGames;
        if (games.Count == 0)
        {
            _autoSuppressedGames.Clear();
            return;
        }

        var detected = new List<string>();
        foreach (var game in games)
        {
            if (snapshot.AllProcessNames.Contains(game))
            {
                detected.Add(game);
            }
        }

        AutoDetectPolicy.PruneSuppressed(_autoSuppressedGames, detected);

        var state = _engine.GetState();
        var action = AutoDetectPolicy.Decide(
            _settings.AutoDetectEnabled,
            state.IsActive,
            state.AutoStarted,
            detected,
            _autoSuppressedGames,
            _busy || _benchmarking,
            out var triggerGame);

        if (action == AutoDetectAction.Activate)
        {
            await ActivateAsync(autoStarted: true, autoGame: triggerGame);
        }
        else if (action == AutoDetectAction.Restore)
        {
            await RestoreAsync(manual: false);
        }
    }

    private void OnAutoDetectToggled(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        _settings.AutoDetectEnabled = _autoToggle.Checked;
        SaveSettings();
        if (_settings.AutoDetectEnabled)
        {
            SafeLog(LogLevel.Info, _settings.MonitoredGames.Count == 0
                ? "Auto-detect enabled. Add at least one game .exe below."
                : $"Auto-detect enabled. Watching {_settings.MonitoredGames.Count} game(s).");
        }
        else
        {
            SafeLog(LogLevel.Info, "Auto-detect disabled.");
        }
    }

    private void AddGameFromInput()
    {
        var name = ProcessNameRules.Normalize(_gameInput.Box.Text);
        if (name == null)
        {
            SafeLog(LogLevel.Warning, "Enter a valid game executable, for example cs2.exe.");
            return;
        }

        if (_settings.MonitoredGames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            SafeLog(LogLevel.Info, $"{name} is already in your game list.");
            return;
        }

        _settings.MonitoredGames.Add(name);
        _gameInput.Box.Clear();
        SaveSettings();
        RefreshProtection();
        RebuildGameList();
        RebuildProcessRows();
        SafeLog(LogLevel.Success, $"Added {name} to the auto-detect game list.");
    }

    private void RemoveSelectedGame()
    {
        var index = _gameList.SelectedIndex;
        if (index < 0 || index >= _settings.MonitoredGames.Count)
        {
            return;
        }

        var name = _settings.MonitoredGames[index];
        _settings.MonitoredGames.RemoveAt(index);
        SaveSettings();
        RefreshProtection();
        RebuildGameList();
        RebuildProcessRows();
        SafeLog(LogLevel.Info, $"Removed {name} from the auto-detect game list.");
    }

    private void RebuildGameList()
    {
        _gameList.BeginUpdate();
        _gameList.Items.Clear();
        foreach (var game in _settings.MonitoredGames)
        {
            _gameList.Items.Add(game);
        }

        _gameList.EndUpdate();
        _gameListHint.Visible = _settings.MonitoredGames.Count == 0;
        _removeGameButton.Enabled = _gameList.SelectedIndex >= 0;
        RefreshGameProfileUi();
    }

    private void RefreshGameProfileUi()
    {
        if (_gameProfileCombo == null || _gameProfileLabel == null)
        {
            return;
        }

        var index = _gameList.SelectedIndex;
        var game = index >= 0 && index < _settings.MonitoredGames.Count ? _settings.MonitoredGames[index] : null;
        _syncingGameProfile = true;
        try
        {
            _gameProfileCombo.Enabled = game != null;
            _gameProfileLabel.Text = game == null
                ? "PROFILE FOR THE SELECTED GAME"
                : "PROFILE FOR " + game.ToUpperInvariant();
            if (game == null)
            {
                _gameProfileCombo.SelectedIndex = -1;
            }
            else
            {
                var choice = GameProfileRules.ProfileFor(_settings, game);
                var choiceIndex = Array.IndexOf(GameProfileRules.Choices, choice);
                _gameProfileCombo.SelectedIndex = Math.Max(0, choiceIndex);
            }
        }
        finally
        {
            _syncingGameProfile = false;
        }
    }

    private void OnGameProfileChanged(object? sender, EventArgs e)
    {
        if (_syncingGameProfile || _syncingUi || _gameProfileCombo.SelectedIndex < 0)
        {
            return;
        }

        var index = _gameList.SelectedIndex;
        if (index < 0 || index >= _settings.MonitoredGames.Count)
        {
            return;
        }

        var game = _settings.MonitoredGames[index];
        var choice = GameProfileRules.Choices[Math.Clamp(_gameProfileCombo.SelectedIndex, 0, GameProfileRules.Choices.Length - 1)];
        GameProfileRules.SetProfile(_settings, game, choice);
        SaveSettings();
        SafeLog(LogLevel.Info, choice == GameProfileRules.Default
            ? $"{game} uses the global settings again."
            : $"{game} now uses the {choice} profile when Auto-Detect starts Game Mode. The global settings do not change.");
    }

    // ---- Whitelist editor ----

    private void OnWhitelistItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_syncingWhitelist || _syncingUi || e.Index < 0 || e.Index >= _settings.Whitelist.Count)
        {
            return;
        }

        var entry = _settings.Whitelist[e.Index];
        var enabled = e.NewValue == CheckState.Checked;
        if (entry.Enabled == enabled)
        {
            return;
        }

        entry.Enabled = enabled;
        SaveSettings();
        RefreshProtection();
        RebuildProcessRows();
        SafeLog(LogLevel.Info, enabled
            ? $"{entry.Name} is protected again."
            : $"{entry.Name} is no longer protected and can be selected to close in Game Mode.");
    }

    private void AddWhitelistFromInput()
    {
        var name = ProcessNameRules.Normalize(_whitelistInput.Box.Text);
        if (name == null)
        {
            SafeLog(LogLevel.Warning, "Enter a valid process name, for example obs64.exe.");
            return;
        }

        if (_settings.Whitelist.Any(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            SafeLog(LogLevel.Info, $"{name} is already in your whitelist.");
            return;
        }

        _settings.Whitelist.Add(new WhitelistEntry { Name = name, Enabled = true });
        _whitelistInput.Box.Clear();
        SaveSettings();
        RefreshProtection();
        RebuildWhitelistList();
        RebuildProcessRows();
        SafeLog(LogLevel.Success, $"Added {name} to your protected whitelist.");
    }

    private void RemoveSelectedWhitelist()
    {
        var index = _whitelistList.SelectedIndex;
        if (index < 0 || index >= _settings.Whitelist.Count)
        {
            return;
        }

        var name = _settings.Whitelist[index].Name;
        _settings.Whitelist.RemoveAt(index);
        SaveSettings();
        RefreshProtection();
        RebuildWhitelistList();
        RebuildProcessRows();
        SafeLog(LogLevel.Info, $"Removed {name} from your protected whitelist.");
    }

    private void RebuildWhitelistList()
    {
        _syncingWhitelist = true;
        try
        {
            _whitelistList.BeginUpdate();
            _whitelistList.Items.Clear();
            foreach (var entry in _settings.Whitelist)
            {
                _whitelistList.Items.Add(entry.Name, entry.Enabled);
            }

            _whitelistList.EndUpdate();
        }
        finally
        {
            _syncingWhitelist = false;
        }

        _removeWhitelistButton.Enabled = _whitelistList.SelectedIndex >= 0;
    }

    // ---- Process list events ----

    private void OnProcessClosePreferenceChanged(string name, bool close)
    {
        if (close)
        {
            if (!_settings.CloseApps.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                _settings.CloseApps.Add(name);
            }

            SafeLog(LogLevel.Info, $"Marked {name} to close when Game Mode starts.");
        }
        else
        {
            _settings.CloseApps.RemoveAll(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            SafeLog(LogLevel.Info, $"Removed {name} from the apps Game Mode closes.");
        }

        SaveSettings();
        RebuildProcessRows();
    }

    private void OnProtectedCheckAttempted(ProcessRow row)
    {
        var reason = row.ProtectedReason.Replace("Protected \u2014 ", string.Empty);
        SafeLog(LogLevel.Info, $"{row.Name} is protected ({reason}) and cannot be closed.");
    }
}
