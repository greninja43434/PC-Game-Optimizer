using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- Tray icon, background mode, quick actions and hotkey ----

    private NotifyIcon? _trayIcon;
    private ContextMenuStrip? _trayMenu;
    private ToolStripMenuItem? _trayBackgroundItem;
    private ToolStripMenuItem? _trayToggleItem;
    private bool _exitRequested;
    private bool _trayHintShown;
    private bool _trayHintLogged;

    private const int HotkeyId = 0x474F;
    private bool _hotkeyRegistered;

    private static string TrayTooltip(bool active) => active ? "Game Optimizer - Game Mode is active" : "Game Optimizer";

    private void BuildTrayIcon()
    {
        if (_trayIcon != null)
        {
            return;
        }

        _trayMenu = new ContextMenuStrip();
        _trayToggleItem = new ToolStripMenuItem("Start Game Mode") { Font = new Font(SystemFonts.MenuFont ?? Font, FontStyle.Bold) };
        _trayToggleItem.Click += async (_, _) => await ToggleGameModeFromTrayAsync();
        _trayMenu.Items.Add(_trayToggleItem);

        var openItem = new ToolStripMenuItem("Open Game Optimizer");
        openItem.Click += (_, _) => ShowFromTray();
        _trayMenu.Items.Add(openItem);
        _trayMenu.Items.Add(new ToolStripSeparator());

        _trayBackgroundItem = new ToolStripMenuItem("Keep running in the background when I close the window")
        {
            CheckOnClick = true,
            Checked = _settings.RunInBackground,
        };
        _trayBackgroundItem.Click += (_, _) => ApplyRunInBackground(_trayBackgroundItem.Checked, fromTray: true);
        _trayMenu.Items.Add(_trayBackgroundItem);
        _trayMenu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit Game Optimizer");
        exitItem.Click += (_, _) => ExitFromTray();
        _trayMenu.Items.Add(exitItem);

        _trayMenu.Opening += (_, _) =>
        {
            if (_trayBackgroundItem != null)
            {
                _trayBackgroundItem.Checked = _settings.RunInBackground;
            }

            if (_trayToggleItem != null)
            {
                var active = _engine.IsActive;
                _trayToggleItem.Enabled = !_busy;
                _trayToggleItem.Text = _busy
                    ? "Working..."
                    : active
                        ? "Restore Windows"
                        : "Start Game Mode";
            }
        };

        _trayIcon = new NotifyIcon
        {
            Icon = AppResources.AppIcon,
            Text = TrayTooltip(_engine.IsActive),
            ContextMenuStrip = _trayMenu,
            Visible = _settings.RunInBackground,
        };
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
        _trayIcon.BalloonTipClicked += (_, _) => ShowFromTray();
    }

    private void UpdateTrayIcon()
    {
        if (_trayBackgroundItem != null)
        {
            _trayBackgroundItem.Checked = _settings.RunInBackground;
        }

        if (_trayIcon != null)
        {
            _trayIcon.Text = TrayTooltip(_engine.IsActive);
            _trayIcon.Visible = _settings.RunInBackground;
        }

        if (_trayToggleItem != null)
        {
            _trayToggleItem.Text = _engine.IsActive ? "Restore Windows" : "Start Game Mode";
        }
    }

    private void DisposeTrayIcon()
    {
        if (_trayIcon != null)
        {
            try
            {
                _trayIcon.Visible = false;
            }
            catch
            {
                // The shell may already be gone during logoff.
            }

            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _trayMenu?.Dispose();
        _trayMenu = null;
        _trayBackgroundItem = null;
        _trayToggleItem = null;
    }

    private void ShowTrayBalloon(string title, string text)
    {
        if (_trayIcon == null || !_trayIcon.Visible)
        {
            return;
        }

        try
        {
            _trayIcon.ShowBalloonTip(5000, title, text, ToolTipIcon.Info);
        }
        catch
        {
            // The hint is optional.
        }
    }

    /// <summary>Start or restore Game Mode from the tray menu or the Ctrl+Alt+G hotkey.</summary>
    private async Task ToggleGameModeFromTrayAsync()
    {
        if (_busy || _closing || IsDisposed)
        {
            return;
        }

        if (_engine.IsActive)
        {
            await RestoreAsync(manual: true);
            return;
        }

        if (_engine.HasPendingRestore)
        {
            await RestoreAsync(manual: true);
            return;
        }

        await ActivateAsync(autoStarted: false, autoGame: null);
    }

    private void RegisterHotkey()
    {
        if (_hotkeyRegistered || !IsHandleCreated)
        {
            return;
        }

        _hotkeyRegistered = WindowsHotkey.TryRegister(
            Handle,
            HotkeyId,
            WindowsHotkey.ModControl | WindowsHotkey.ModAlt,
            WindowsHotkey.KeyG);
        if (!_hotkeyRegistered)
        {
            SafeLog(LogLevel.Info, "Ctrl+Alt+G is used by another app, so the quick start/restore hotkey is off. Use the tray menu instead.");
        }
    }

    private void DisposeHotkey()
    {
        if (_hotkeyRegistered && IsHandleCreated)
        {
            WindowsHotkey.Unregister(Handle, HotkeyId);
        }

        _hotkeyRegistered = false;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WindowsHotkey.HotkeyMessage && m.WParam.ToInt64() == HotkeyId && !_busy && !_closing)
        {
            // The hotkey works while the window is hidden in the tray.
            _ = ToggleGameModeFromTrayAsync();
        }
    }

    /// <summary>Shows the window again from the tray or the taskbar.</summary>
    private void ShowFromTray()
    {
        if (_closing || IsDisposed)
        {
            return;
        }

        if (!Visible)
        {
            Show();
        }

        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }

        ShowInTaskbar = true;
        Activate();
        BringToFront();
    }

    /// <summary>Hides the window but keeps the app running: Game Mode, Auto-Detect and RAM clean keep working.</summary>
    private void HideToTray()
    {
        Hide();
        if (!_trayHintLogged)
        {
            _trayHintLogged = true;
            SafeLog(LogLevel.Info, "Game Optimizer is still running in the background. Double-click the tray icon to open it, or right-click the tray icon and click Exit.");
        }

        if (!_trayHintShown && _trayIcon != null)
        {
            _trayHintShown = true;
            ShowTrayBalloon("Game Optimizer", "Still running in the background. Double-click the tray icon to open it.");
        }
    }

    /// <summary>Real exit from the tray menu. Goes through the normal restore-before-exit path.</summary>
    private void ExitFromTray()
    {
        _exitRequested = true;
        Close();
    }

    private void OnRunInBackgroundChanged(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        ApplyRunInBackground(_runInBackgroundCheck.Checked, fromTray: false);
    }

    private void ApplyRunInBackground(bool value, bool fromTray)
    {
        var changed = _settings.RunInBackground != value;
        _settings.RunInBackground = value;
        if (changed)
        {
            SaveSettings();
        }

        if (!fromTray && _runInBackgroundCheck != null && _runInBackgroundCheck.Checked != value)
        {
            _syncingUi = true;
            try
            {
                _runInBackgroundCheck.Checked = value;
            }
            finally
            {
                _syncingUi = false;
            }
        }

        UpdateTrayIcon();

        // Turning the option off from the tray must not leave a hidden window with no tray icon.
        if (!value && fromTray && !Visible)
        {
            ShowFromTray();
        }

        if (changed)
        {
            SafeLog(LogLevel.Info, value
                ? "Background mode on: clicking X hides Game Optimizer to the tray. Game Mode and Auto-Detect keep working."
                : "Background mode off: clicking X now exits Game Optimizer.");
        }
    }

    /// <summary>When a second launch happens (for example a tray click on the shortcut), the running copy shows its window.</summary>
    private void HandleShowRequest()
    {
        if (AppPaths.TryConsumeShowRequest())
        {
            ShowFromTray();
        }
    }
}
