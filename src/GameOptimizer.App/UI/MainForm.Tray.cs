using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- Tray icon and background mode ----

    private NotifyIcon? _trayIcon;
    private ContextMenuStrip? _trayMenu;
    private ToolStripMenuItem? _trayBackgroundItem;
    private bool _exitRequested;
    private bool _trayHintShown;
    private bool _trayHintLogged;

    private static string TrayTooltip(bool active) => active ? "Game Optimizer - Game Mode is active" : "Game Optimizer";

    private void BuildTrayIcon()
    {
        if (_trayIcon != null)
        {
            return;
        }

        _trayMenu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Open Game Optimizer") { Font = new Font(SystemFonts.MenuFont ?? Font, FontStyle.Bold) };
        openItem.Click += (_, _) => ShowFromTray();
        _trayMenu.Items.Add(openItem);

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
            try
            {
                _trayIcon.ShowBalloonTip(3000, "Game Optimizer", "Still running in the background. Double-click the tray icon to open it.", ToolTipIcon.Info);
            }
            catch
            {
                // The hint is optional.
            }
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
