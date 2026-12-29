using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    // ---- Boost tab controls ----
    private Panel _boostTab = null!;
    private Label _boostTitle = null!;
    private Label _boostDesc = null!;
    private DarkCheckBox _boostGameCheck = null!;
    private DarkCheckBox _mouseCheck = null!;
    private DarkCheckBox _graphicsCheck = null!;
    private Label _graphicsTip = null!;

    private Label _prioritySection = null!;
    private ComboBox _gamePriorityCombo = null!;
    private ComboBox _gameCoreCombo = null!;
    private Label _priorityHint = null!;
    private DarkCheckBox _coreZeroCheck = null!;
    private bool _syncingCoreOptions;

    private Label _networkSection = null!;
    private DarkCheckBox _networkPriorityCheck = null!;
    private DarkCheckBox _cloudSyncCheck = null!;
    private AccentButton _pingButton = null!;
    private Label _pingResultLabel = null!;
    private int? _lastPingAvg;

    private Label _backgroundSection = null!;
    private DarkCheckBox _defenderCheck = null!;
    private DarkCheckBox _telemetryCheck = null!;
    private Label _lowPrioCaption = null!;
    private Label _lowPrioHint = null!;
    private RoundedPanel _lowPrioHost = null!;
    private ListBox _lowPrioList = null!;
    private InputHost _lowPrioInput = null!;
    private AccentButton _addLowPrioButton = null!;
    private AccentButton _removeLowPrioButton = null!;
    private Label _helperCaption = null!;
    private Label _helperHint = null!;
    private RoundedPanel _helperHost = null!;
    private CheckedListBox _helperList = null!;
    private bool _syncingHelpers;

    private Label _overlaySection = null!;
    private Label _overlayHint = null!;
    private RoundedPanel _overlayHost = null!;
    private CheckedListBox _overlayPresetsList = null!;
    private bool _syncingOverlays;

    private Label _gpuSection = null!;
    private Label _hagsStatus = null!;
    private AccentButton _hagsButton = null!;
    private Label _hagsNote = null!;
    private bool? _hagsCurrent;

    private Label _pageSection = null!;
    private Label _pageStatus = null!;
    private ComboBox _pageDriveCombo = null!;
    private ComboBox _pageSizeCombo = null!;
    private AccentButton _pageFileButton = null!;
    private AccentButton _restorePageFileButton = null!;
    private Label _pageNote = null!;

    private Label _driveSection = null!;
    private AccentButton _driveButton = null!;
    private Label _driveResultLabel = null!;

    private Label _benchSection = null!;
    private Label _benchHint = null!;
    private AccentButton _benchmarkButton = null!;
    private Label _benchmarkLabel = null!;

    private Label _cacheSection = null!;
    private Label _cacheHint = null!;
    private AccentButton _cacheButton = null!;
    private Label _cacheResultLabel = null!;

    private Label _windowSection = null!;
    private DarkCheckBox _runInBackgroundCheck = null!;
    private DarkCheckBox _fpsOverlayCheck = null!;
    private DarkCheckBox _batteryCheck = null!;
    private DarkCheckBox _restoreReminderCheck = null!;
    private Label _trayHint = null!;

    private sealed record CoreMaskOption(string Label, long Mask)
    {
        public override string ToString() => Label;
    }

    // ---- Startup tab controls ----
    private Label _startupTitle = null!;
    private Label _startupDesc = null!;
    private Label _startupEnabledSection = null!;
    private Label _startupDisabledSection = null!;
    private RoundedPanel _startupEnabledHost = null!;
    private CheckedListBox _startupEnabledList = null!;
    private RoundedPanel _startupDisabledHost = null!;
    private ListBox _startupDisabledList = null!;
    private AccentButton _startupEnableButton = null!;
    private AccentButton _startupRefreshButton = null!;
    private readonly List<StartupEntry> _startupEnabled = new();
    private readonly List<StartupEntry> _startupDisabled = new();
    private bool _syncingStartup;

    private static Label SectionCaption(string text)
    {
        return new Label
        {
            Text = text,
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
    }

    private static Label HintLabel(string text)
    {
        return new Label
        {
            Text = text,
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
        };
    }

    private Panel BuildBoostTab()
    {
        var tab = new Panel { BackColor = Theme.Surface, AutoScroll = true, Dock = DockStyle.Fill };
        _boostTab = tab;

        _boostTitle = new Label
        {
            Text = "Boost and extras",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        tab.Controls.Add(_boostTitle);

        _boostDesc = new Label
        {
            Text = "Extra steps for more FPS, lower input delay and fewer stutters. Game Mode changes are put back by Restore Windows.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        tab.Controls.Add(_boostDesc);

        _boostGameCheck = new DarkCheckBox("Boost running games: High priority, no power throttling, 0.5 ms system timer");
        tab.Controls.Add(_boostGameCheck);

        _mouseCheck = new DarkCheckBox("Turn off Windows mouse acceleration while Game Mode is active");
        tab.Controls.Add(_mouseCheck);

        _graphicsCheck = new DarkCheckBox("High-performance GPU and no fullscreen optimizations for running games");
        tab.Controls.Add(_graphicsCheck);

        _graphicsTip = HintLabel("Tip: in each game's video settings, pick Fullscreen (exclusive) for the lowest input delay.");
        tab.Controls.Add(_graphicsTip);

        _prioritySection = SectionCaption("GAME PRIORITY AND CPU CORES");
        tab.Controls.Add(_prioritySection);

        _gamePriorityCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            AccessibleName = "Game priority",
        };
        _gamePriorityCombo.Items.AddRange(new object[] { "High priority (recommended)", "Above Normal (safer)" });
        _gamePriorityCombo.SelectedIndex = 0;
        _gamePriorityCombo.SelectedIndexChanged += OnGamePriorityChanged;
        tab.Controls.Add(_gamePriorityCombo);

        _gameCoreCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            AccessibleName = "Game CPU cores",
        };
        _gameCoreCombo.SelectedIndexChanged += OnGameCoreChanged;
        tab.Controls.Add(_gameCoreCombo);

        _priorityHint = HintLabel("High gives the game CPU first. Above Normal is safer if audio or input stutters. Realtime is never used. Cores apply when Game Mode starts.");
        tab.Controls.Add(_priorityHint);

        _coreZeroCheck = new DarkCheckBox("Keep low-priority background apps off core 0 while Game Mode is active");
        tab.Controls.Add(_coreZeroCheck);

        _networkSection = SectionCaption("NETWORK");
        tab.Controls.Add(_networkSection);

        _networkPriorityCheck = new DarkCheckBox("Give game traffic high priority (DSCP 46) while Game Mode is active");
        tab.Controls.Add(_networkPriorityCheck);

        _cloudSyncCheck = new DarkCheckBox("Pause OneDrive, Dropbox and Drive while playing, and resume them after");
        tab.Controls.Add(_cloudSyncCheck);

        _pingButton = new AccentButton
        {
            Text = "Run ping test",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _pingButton.Click += OnPingClick;
        tab.Controls.Add(_pingButton);

        _pingResultLabel = new Label
        {
            Text = "Not tested yet. Run a test with Game Mode off and on to compare.",
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        tab.Controls.Add(_pingResultLabel);

        _backgroundSection = SectionCaption("BACKGROUND AND MEMORY");
        tab.Controls.Add(_backgroundSection);

        _defenderCheck = new DarkCheckBox("Pause Windows Defender scheduled scans while Game Mode is active");
        tab.Controls.Add(_defenderCheck);

        _telemetryCheck = new DarkCheckBox("Pause Windows tips and telemetry tasks while Game Mode is active");
        tab.Controls.Add(_telemetryCheck);

        _lowPrioCaption = SectionCaption("LOWER PRIORITY WHILE PLAYING");
        tab.Controls.Add(_lowPrioCaption);

        _lowPrioHint = HintLabel("These apps get Below Normal priority so the game gets CPU first.");
        tab.Controls.Add(_lowPrioHint);

        _lowPrioHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _lowPrioList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Low priority apps",
        };
        _lowPrioList.SelectedIndexChanged += (_, _) => _removeLowPrioButton.Enabled = _lowPrioList.SelectedIndex >= 0;
        _lowPrioHost.Controls.Add(_lowPrioList);
        tab.Controls.Add(_lowPrioHost);

        _lowPrioInput = new InputHost("Add app, e.g. chrome.exe");
        _lowPrioInput.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddLowPriorityFromInput();
            }
        };
        tab.Controls.Add(_lowPrioInput);

        _addLowPrioButton = new AccentButton
        {
            Text = "Add",
            Kind = ButtonKind.Primary,
            Font = Theme.SemiBoldSmall,
        };
        _addLowPrioButton.Click += (_, _) => AddLowPriorityFromInput();
        tab.Controls.Add(_addLowPrioButton);

        _removeLowPrioButton = new AccentButton
        {
            Text = "Remove selected",
            Kind = ButtonKind.Ghost,
            Font = Theme.SemiBoldSmall,
            Enabled = false,
        };
        _removeLowPrioButton.Click += (_, _) => RemoveSelectedLowPriority();
        tab.Controls.Add(_removeLowPrioButton);

        _helperCaption = SectionCaption("CLOSE HIDDEN HELPERS IN GAME MODE");
        tab.Controls.Add(_helperCaption);

        _helperHint = HintLabel("Updaters and crash reporters that run in the background. Check the ones Game Mode should close.");
        tab.Controls.Add(_helperHint);

        _helperHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _helperList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            CheckOnClick = true,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Hidden helpers to close",
        };
        _helperList.ItemCheck += OnHelperItemCheck;
        _helperHost.Controls.Add(_helperList);
        tab.Controls.Add(_helperHost);

        _overlaySection = SectionCaption("OVERLAY AND RECORDER PRESETS");
        tab.Controls.Add(_overlaySection);

        _overlayHint = HintLabel("One click adds a whole group to the apps Game Mode closes. Uncheck a group to keep it open.");
        tab.Controls.Add(_overlayHint);

        _overlayHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _overlayPresetsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            CheckOnClick = true,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Overlay and recorder presets",
        };
        _overlayPresetsList.ItemCheck += OnOverlayPresetCheck;
        _overlayHost.Controls.Add(_overlayPresetsList);
        tab.Controls.Add(_overlayHost);

        _gpuSection = SectionCaption("GPU HARDWARE SCHEDULING");
        tab.Controls.Add(_gpuSection);

        _hagsStatus = new Label
        {
            Text = "Hardware-Accelerated GPU Scheduling: checking...",
            Font = Theme.SemiBold,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        tab.Controls.Add(_hagsStatus);

        _hagsButton = new AccentButton
        {
            Text = "Turn on (needs restart)",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _hagsButton.Click += OnHagsClick;
        tab.Controls.Add(_hagsButton);

        _hagsNote = HintLabel("This is a Windows setting and is not changed by Game Mode. Restart the PC after changing it.");
        tab.Controls.Add(_hagsNote);

        _pageSection = SectionCaption("PAGE FILE");
        tab.Controls.Add(_pageSection);

        _pageStatus = new Label
        {
            Text = "Current: reading...",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        tab.Controls.Add(_pageStatus);

        _pageDriveCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            AccessibleName = "Page file drive",
        };
        tab.Controls.Add(_pageDriveCombo);

        _pageSizeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            AccessibleName = "Page file size",
        };
        _pageSizeCombo.Items.AddRange(new object[] { "8 GB", "16 GB", "24 GB", "32 GB" });
        _pageSizeCombo.SelectedIndex = 1;
        tab.Controls.Add(_pageSizeCombo);

        _pageFileButton = new AccentButton
        {
            Text = "Set page file",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _pageFileButton.Click += OnPageFileClick;
        tab.Controls.Add(_pageFileButton);

        _restorePageFileButton = new AccentButton
        {
            Text = "Restore old page file",
            Kind = ButtonKind.Ghost,
            Font = Theme.SemiBoldSmall,
            Enabled = false,
        };
        _restorePageFileButton.Click += OnRestorePageFileClick;
        tab.Controls.Add(_restorePageFileButton);

        _pageNote = HintLabel("Sets the initial and maximum size. Takes effect after a restart and stays until you click Restore old page file.");
        tab.Controls.Add(_pageNote);

        _driveSection = SectionCaption("GAME DRIVES (SSD OR HARD DISK)");
        tab.Controls.Add(_driveSection);

        _driveButton = new AccentButton
        {
            Text = "Check game drives",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _driveButton.Click += OnDriveCheckClick;
        tab.Controls.Add(_driveButton);

        _driveResultLabel = new Label
        {
            Text = "Start a game from your list, then click to see if it is on an SSD or a hard disk.",
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        tab.Controls.Add(_driveResultLabel);

        _benchSection = SectionCaption("FPS LOG AND BENCHMARK");
        tab.Controls.Add(_benchSection);

        _benchHint = HintLabel("FPS is logged to %APPDATA%\\GameOptimizer\\fps when Game Mode runs with a game from your list. The benchmark measures 30 seconds with Game Mode off, then 30 seconds with it on, and shows the difference.");
        tab.Controls.Add(_benchHint);

        _benchmarkButton = new AccentButton
        {
            Text = "Run 30 s + 30 s benchmark",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
        };
        _benchmarkButton.Click += async (_, _) => await RunBenchmarkAsync();
        tab.Controls.Add(_benchmarkButton);

        _benchmarkLabel = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
        };
        tab.Controls.Add(_benchmarkLabel);

        _cacheSection = SectionCaption("SHADER AND TEMP CACHE CLEANUP (ON DEMAND)");
        tab.Controls.Add(_cacheSection);

        _cacheHint = HintLabel("Clears DirectX, Vulkan and GPU shader caches plus temporary files older than 7 days. It fixes stutter after driver or game updates. It never runs during a game or in the auto loop.");
        tab.Controls.Add(_cacheHint);

        _cacheButton = new AccentButton
        {
            Text = "Clear shader and temp caches",
            Kind = ButtonKind.Secondary,
            Icon = GlyphKind.Eraser,
            Font = Theme.SemiBoldSmall,
        };
        _cacheButton.Click += OnClearCacheClick;
        tab.Controls.Add(_cacheButton);

        _cacheResultLabel = new Label
        {
            Text = "Not cleaned yet.",
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        tab.Controls.Add(_cacheResultLabel);

        _windowSection = SectionCaption("WINDOW AND TRAY");
        tab.Controls.Add(_windowSection);

        _runInBackgroundCheck = new DarkCheckBox("Keep running in the background when I click X (tray icon)")
        {
            AccessibleName = "Keep running in the background when I close the window",
        };
        _runInBackgroundCheck.CheckedChanged += OnRunInBackgroundChanged;
        tab.Controls.Add(_runInBackgroundCheck);

        _trayHint = HintLabel("When this is on, the X button hides the window in the notification area (system tray). Game Mode and Auto-Detect keep working there. Double-click the tray icon to open the window again, or right-click it and click Exit. Ctrl+Alt+G starts or restores Game Mode from anywhere.");
        tab.Controls.Add(_trayHint);

        _fpsOverlayCheck = new DarkCheckBox("Show a small FPS counter on top while Game Mode is on");
        _fpsOverlayCheck.CheckedChanged += OnFpsOverlayChanged;
        tab.Controls.Add(_fpsOverlayCheck);

        _batteryCheck = new DarkCheckBox("Battery-aware: skip heavy steps (Defender, telemetry, cloud sync) on battery power");
        _batteryCheck.CheckedChanged += OnBatteryAwareChanged;
        tab.Controls.Add(_batteryCheck);

        _restoreReminderCheck = new DarkCheckBox("Remind me when Game Mode has been on for 2 hours");
        _restoreReminderCheck.CheckedChanged += OnRestoreReminderChanged;
        tab.Controls.Add(_restoreReminderCheck);

        tab.Resize += (_, _) => LayoutBoostTab();
        return tab;
    }

    private void LayoutBoostTab()
    {
        if (_boostTab == null || _boostTitle == null)
        {
            return;
        }

        var scroll = _boostTab.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
        var w = Math.Max(S(340), _boostTab.ClientSize.Width - scroll - S(2));
        int y = 0;

        _boostTitle.SetBounds(0, y, w, S(28));
        y += S(30);
        _boostDesc.SetBounds(0, y, w, S(36));
        y += S(44);
        _boostGameCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _mouseCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _graphicsCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _graphicsTip.SetBounds(0, y, w, S(20));
        y += S(32);

        _prioritySection.SetBounds(0, y, w, S(18));
        y += S(24);
        var comboWidth = Math.Max(S(130), (w - S(10)) / 2);
        _gamePriorityCombo.SetBounds(0, y, comboWidth, S(28));
        _gameCoreCombo.SetBounds(comboWidth + S(10), y, comboWidth, S(28));
        y += S(34);
        _priorityHint.SetBounds(0, y, w, S(32));
        y += S(38);
        _coreZeroCheck.SetBounds(0, y, w, S(24));
        y += S(34);

        _networkSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _networkPriorityCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _cloudSyncCheck.SetBounds(0, y, w, S(24));
        y += S(30);
        _pingButton.SetBounds(0, y, S(130), S(34));
        _pingResultLabel.SetBounds(S(142), y, Math.Max(S(100), w - S(142)), S(34));
        y += S(46);

        _backgroundSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _defenderCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _telemetryCheck.SetBounds(0, y, w, S(24));
        y += S(34);

        _lowPrioCaption.SetBounds(0, y, w, S(18));
        y += S(20);
        _lowPrioHint.SetBounds(0, y, w, S(18));
        y += S(24);
        _lowPrioHost.SetBounds(0, y, w, S(92));
        y += S(100);
        var inputWidth = Math.Max(S(120), Math.Min(S(280), w - S(224)));
        _lowPrioInput.SetBounds(0, y, inputWidth, S(34));
        _addLowPrioButton.SetBounds(inputWidth + S(8), y, S(64), S(34));
        _removeLowPrioButton.SetBounds(Math.Max(inputWidth + S(80), w - S(140)), y, S(140), S(34));
        y += S(46);

        _helperCaption.SetBounds(0, y, w, S(18));
        y += S(20);
        _helperHint.SetBounds(0, y, w, S(18));
        y += S(24);
        _helperHost.SetBounds(0, y, w, S(150));
        y += S(162);

        _overlaySection.SetBounds(0, y, w, S(18));
        y += S(20);
        _overlayHint.SetBounds(0, y, w, S(18));
        y += S(24);
        _overlayHost.SetBounds(0, y, w, S(112));
        y += S(124);

        _gpuSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _hagsStatus.SetBounds(0, y, w, S(22));
        y += S(26);
        _hagsButton.SetBounds(0, y, S(210), S(34));
        y += S(42);
        _hagsNote.SetBounds(0, y, w, S(18));
        y += S(32);

        _pageSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _pageStatus.SetBounds(0, y, w, S(22));
        y += S(26);
        _pageDriveCombo.SetBounds(0, y, S(76), S(28));
        _pageSizeCombo.SetBounds(S(84), y, S(110), S(28));
        _pageFileButton.SetBounds(S(202), y, S(150), S(34));
        _restorePageFileButton.SetBounds(S(360), y, S(170), S(34));
        y += S(42);
        _pageNote.SetBounds(0, y, w, S(18));
        y += S(32);

        _driveSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _driveButton.SetBounds(0, y, S(150), S(34));
        _driveResultLabel.SetBounds(S(162), y - S(4), Math.Max(S(100), w - S(162)), S(84));
        y += S(92);

        _benchSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _benchHint.SetBounds(0, y, w, S(36));
        y += S(44);
        _benchmarkButton.SetBounds(0, y, S(210), S(34));
        _benchmarkLabel.SetBounds(S(222), y - S(4), Math.Max(S(100), w - S(222)), S(64));
        y += S(70);

        _cacheSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _cacheHint.SetBounds(0, y, w, S(32));
        y += S(40);
        _cacheButton.SetBounds(0, y, S(230), S(34));
        _cacheResultLabel.SetBounds(S(242), y - S(2), Math.Max(S(100), w - S(242)), S(52));
        y += S(58);

        _windowSection.SetBounds(0, y, w, S(18));
        y += S(24);
        _runInBackgroundCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _trayHint.SetBounds(0, y, w, S(48));
        y += S(54);
        _fpsOverlayCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _batteryCheck.SetBounds(0, y, w, S(24));
        y += S(28);
        _restoreReminderCheck.SetBounds(0, y, w, S(24));
        y += S(30);

        _boostTab.AutoScrollMinSize = new Size(0, y + S(12));
    }

    private Panel BuildStartupTab()
    {
        var tab = new Panel { BackColor = Theme.Surface, Dock = DockStyle.Fill };

        _startupTitle = new Label
        {
            Text = "Startup apps",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        tab.Controls.Add(_startupTitle);

        _startupDesc = new Label
        {
            Text = "Apps that start with Windows. Uncheck one to stop it from starting. Game Optimizer keeps a backup so you can turn it back on.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
        };
        tab.Controls.Add(_startupDesc);

        _startupRefreshButton = new AccentButton
        {
            Text = "Refresh",
            Kind = ButtonKind.Secondary,
            Icon = GlyphKind.Refresh,
            Font = Theme.SemiBoldSmall,
        };
        _startupRefreshButton.Click += (_, _) => RefreshStartup();
        tab.Controls.Add(_startupRefreshButton);

        _startupEnabledSection = SectionCaption("START WITH WINDOWS");
        tab.Controls.Add(_startupEnabledSection);

        _startupEnabledHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _startupEnabledList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            CheckOnClick = true,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Startup apps",
        };
        _startupEnabledList.ItemCheck += OnStartupItemCheck;
        _startupEnabledHost.Controls.Add(_startupEnabledList);
        tab.Controls.Add(_startupEnabledHost);

        _startupDisabledSection = SectionCaption("TURNED OFF BY GAME OPTIMIZER");
        tab.Controls.Add(_startupDisabledSection);

        _startupDisabledHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _startupDisabledList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Turned off startup apps",
        };
        _startupDisabledList.SelectedIndexChanged += (_, _) => _startupEnableButton.Enabled = _startupDisabledList.SelectedIndex >= 0;
        _startupDisabledHost.Controls.Add(_startupDisabledList);
        tab.Controls.Add(_startupDisabledHost);

        _startupEnableButton = new AccentButton
        {
            Text = "Turn back on",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Enabled = false,
        };
        _startupEnableButton.Click += (_, _) => EnableSelectedStartup();
        tab.Controls.Add(_startupEnableButton);

        tab.Resize += (_, _) => LayoutStartupTab();
        return tab;
    }

    private void LayoutStartupTab()
    {
        if (_startupTitle == null)
        {
            return;
        }

        var w = Math.Max(S(300), _startupEnabledHost.Parent?.ClientSize.Width ?? S(300));
        var h = Math.Max(S(200), _startupEnabledHost.Parent?.ClientSize.Height ?? S(200));
        _startupTitle.SetBounds(0, 0, Math.Max(S(100), w - S(100)), S(28));
        _startupDesc.SetBounds(0, S(30), Math.Max(S(100), w - S(100)), S(36));
        _startupRefreshButton.SetBounds(Math.Max(0, w - S(104)), 0, S(104), S(30));

        var buttonHeight = S(34);
        var disabledHeight = S(92);
        _startupEnableButton.SetBounds(Math.Max(0, w - S(150)), h - buttonHeight, S(150), buttonHeight);
        var disabledSectionY = h - buttonHeight - S(8) - S(18) - S(6) - disabledHeight;
        _startupDisabledSection.SetBounds(0, disabledSectionY, w, S(18));
        _startupDisabledHost.SetBounds(0, disabledSectionY + S(22), w, disabledHeight);

        var enabledTop = S(98);
        _startupEnabledSection.SetBounds(0, S(74), w, S(18));
        _startupEnabledHost.SetBounds(0, enabledTop, w, Math.Max(S(60), disabledSectionY - S(10) - enabledTop));
    }

    private void RefreshStartup()
    {
        if (_startupEnabledList == null || _startup == null)
        {
            return;
        }

        try
        {
            _startupEnabled.Clear();
            _startupEnabled.AddRange(_startup.GetEnabled());
            _startupDisabled.Clear();
            _startupDisabled.AddRange(_startup.GetDisabled());
        }
        catch (Exception ex)
        {
            SafeLog(LogLevel.Warning, "Could not read startup apps: " + ex.Message);
            return;
        }

        _syncingStartup = true;
        try
        {
            _startupEnabledList.BeginUpdate();
            _startupEnabledList.Items.Clear();
            foreach (var entry in _startupEnabled)
            {
                _startupEnabledList.Items.Add($"{entry.Name}  ({entry.Location})", true);
            }

            _startupEnabledList.EndUpdate();

            _startupDisabledList.BeginUpdate();
            _startupDisabledList.Items.Clear();
            foreach (var entry in _startupDisabled)
            {
                _startupDisabledList.Items.Add($"{entry.Name}  ({entry.Location})");
            }

            _startupDisabledList.EndUpdate();
        }
        finally
        {
            _syncingStartup = false;
        }

        _startupEnableButton.Enabled = _startupDisabledList.SelectedIndex >= 0;
    }

    private void OnStartupItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_syncingStartup || e.Index < 0 || e.Index >= _startupEnabled.Count)
        {
            return;
        }

        if (e.NewValue == CheckState.Checked)
        {
            return;
        }

        var entry = _startupEnabled[e.Index];
        BeginInvoke(new Action(() =>
        {
            if (IsDisposed || _closing)
            {
                return;
            }

            string? error = null;
            if (_startup != null && _startup.TryDisable(entry, out error))
            {
                SafeLog(LogLevel.Success, $"{entry.Name} will no longer start with Windows. You can turn it back on below.");
            }
            else
            {
                SafeLog(LogLevel.Warning, $"Could not turn off {entry.Name}: {error ?? "access denied"}");
            }

            RefreshStartup();
        }));
    }

    private void EnableSelectedStartup()
    {
        var index = _startupDisabledList.SelectedIndex;
        if (index < 0 || index >= _startupDisabled.Count || _startup == null)
        {
            return;
        }

        var entry = _startupDisabled[index];
        if (_startup.TryEnable(entry, out var error))
        {
            SafeLog(LogLevel.Success, $"{entry.Name} will start with Windows again.");
        }
        else
        {
            SafeLog(LogLevel.Warning, $"Could not turn {entry.Name} back on: {error ?? "access denied"}");
        }

        RefreshStartup();
    }

    // ---- Boost settings ----

    private void MarkCustomProfile()
    {
        if (_settings.Profile == ProfilePresets.Custom)
        {
            return;
        }

        _settings.Profile = ProfilePresets.Custom;
        UpdateProfileButtons();
    }

    private void BindCheck(DarkCheckBox box, Action<bool> apply)
    {
        box.CheckedChanged += (_, _) =>
        {
            if (_syncingUi)
            {
                return;
            }

            apply(box.Checked);
            MarkCustomProfile();
            SaveSettings();
        };
    }

    private void OnFpsOverlayChanged(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        _settings.ShowFpsOverlay = _fpsOverlayCheck.Checked;
        SaveSettings();
        SafeLog(LogLevel.Info, _settings.ShowFpsOverlay
            ? "FPS counter on: a small always-on-top window shows live FPS while Game Mode is on and a game from your list runs."
            : "FPS counter off.");
        UpdateFpsOverlay();
    }

    private void OnBatteryAwareChanged(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        _settings.SkipHeavyOnBattery = _batteryCheck.Checked;
        SaveSettings();
        SafeLog(LogLevel.Info, _settings.SkipHeavyOnBattery
            ? "Battery-aware mode on: on battery power, Game Mode skips cloud sync pause, Defender task pause and telemetry task pause."
            : "Battery-aware mode off: all Game Mode steps run on battery too.");
    }

    private void OnRestoreReminderChanged(object? sender, EventArgs e)
    {
        if (_syncingUi)
        {
            return;
        }

        _settings.RestoreReminderMinutes = _restoreReminderCheck.Checked ? 120 : 0;
        _restoreReminderShown = false;
        SaveSettings();
        SafeLog(LogLevel.Info, _settings.RestoreReminderMinutes > 0
            ? "Restore reminder on: a hint shows when Game Mode has been active for 2 hours."
            : "Restore reminder off.");
    }

    private void OnGamePriorityChanged(object? sender, EventArgs e)
    {
        if (_syncingUi || _syncingCoreOptions)
        {
            return;
        }

        _settings.UseAboveNormalForGames = _gamePriorityCombo.SelectedIndex == 1;
        MarkCustomProfile();
        SaveSettings();
        SafeLog(LogLevel.Info, _settings.UseAboveNormalForGames
            ? "Game priority set to Above Normal (high priority is not used)."
            : "Game priority set to High (Above Normal is an option if a game stutters).");
    }

    private void OnGameCoreChanged(object? sender, EventArgs e)
    {
        if (_syncingUi || _syncingCoreOptions || _gameCoreCombo.SelectedItem is not CoreMaskOption option)
        {
            return;
        }

        _settings.GameCoreMask = option.Mask;
        MarkCustomProfile();
        SaveSettings();
        SafeLog(LogLevel.Info, option.Mask == 0
            ? "Game cores: all cores."
            : $"Game cores: {option.Label} (CPU mask 0x{option.Mask:X}).");
    }

    private void RebuildCoreMaskOptions()
    {
        var cores = Environment.ProcessorCount;
        var selectedMask = _settings.GameCoreMask;
        var options = new List<CoreMaskOption>
        {
            new($"All cores ({cores})", 0),
        };
        if (cores > 1)
        {
            options.Add(new CoreMaskOption("All except core 0", CpuMasks.AllExceptCoreZero(cores)));
        }

        if (cores >= 4)
        {
            options.Add(new CoreMaskOption($"First half (0-{cores / 2 - 1})", CpuMasks.FirstHalf(cores)));
            options.Add(new CoreMaskOption($"Second half ({cores / 2}-{cores - 1})", CpuMasks.LastHalf(cores)));
        }

        _gameCoreCombo.BeginUpdate();
        _gameCoreCombo.Items.Clear();
        foreach (var option in options)
        {
            _gameCoreCombo.Items.Add(option);
        }

        _gameCoreCombo.EndUpdate();
        var match = options.FindIndex(o => o.Mask == selectedMask);
        if (match < 0)
        {
            // A mask saved on another PC with a different core count is not offered here.
            _settings.GameCoreMask = 0;
            match = 0;
        }

        _gameCoreCombo.SelectedIndex = match;
    }

    private void OnClearCacheClick(object? sender, EventArgs e)
    {
        if (_busy)
        {
            return;
        }

        _ = ClearCachesAsync();
    }

    private async Task ClearCachesAsync()
    {
        SetBusy(true, "Clearing shader caches...");
        _cacheResultLabel.Text = "Clearing shader and temp caches...";
        _cacheResultLabel.ForeColor = Theme.TextSecondary;
        CacheCleanResult result;
        try
        {
            result = await Task.Run(() => _cacheCleaner.Clean(includeTemp: true));
        }
        catch (Exception ex)
        {
            result = new CacheCleanResult(0, 0, 0, Array.Empty<string>(), ex.Message);
        }

        string text;
        LogLevel level;
        if (result.Error != null && result.FilesDeleted == 0)
        {
            text = "Cache clean failed: " + result.Error;
            level = LogLevel.Warning;
            _cacheResultLabel.ForeColor = Theme.Warning;
        }
        else if (result.FilesDeleted == 0)
        {
            text = result.FilesSkipped > 0
                ? $"No cache files could be removed. {result.FilesSkipped} file(s) were in use."
                : "No stale cache files were found.";
            level = LogLevel.Info;
            _cacheResultLabel.ForeColor = Theme.TextSecondary;
        }
        else
        {
            text = $"Cleared {result.FilesDeleted:N0} cache file(s). {result.MegabytesFreed:0.0} MB freed.";
            if (result.FilesSkipped > 0)
            {
                text += $" {result.FilesSkipped} file(s) were in use and were skipped.";
            }

            level = LogLevel.Success;
            _cacheResultLabel.ForeColor = Theme.Success;
        }

        _cacheResultLabel.Text = text;
        SafeLog(level, "Shader cache clean: " + text);
        SetBusy(false);
    }

    private void BindBoostChecks()
    {
        BindCheck(_boostGameCheck, v => _settings.BoostGameProcess = v);
        BindCheck(_coreZeroCheck, v => _settings.KeepBackgroundOffCoreZero = v);
        BindCheck(_mouseCheck, v => _settings.MouseTweaks = v);
        BindCheck(_graphicsCheck, v => _settings.ApplyGameGraphics = v);
        BindCheck(_networkPriorityCheck, v => _settings.NetworkPriority = v);
        BindCheck(_cloudSyncCheck, v => _settings.PauseCloudSync = v);
        BindCheck(_defenderCheck, v => _settings.PauseDefenderScans = v);
        BindCheck(_telemetryCheck, v => _settings.PauseTelemetryTasks = v);
        BindCheck(_autoCleanCheck, v =>
        {
            _settings.AutoCleanEnabled = v;
            _lastAutoClean = DateTime.MinValue;
            SafeLog(LogLevel.Info, v
                ? $"Auto RAM clean enabled: every {_settings.AutoCleanMinutes} minutes while a game runs."
                : "Auto RAM clean disabled.");
        });
    }

    private void RefreshBoostUi()
    {
        if (_boostGameCheck == null)
        {
            return;
        }

        _syncingUi = true;
        try
        {
            _boostGameCheck.Checked = _settings.BoostGameProcess;
            _mouseCheck.Checked = _settings.MouseTweaks;
            _graphicsCheck.Checked = _settings.ApplyGameGraphics;
            _networkPriorityCheck.Checked = _settings.NetworkPriority;
            _cloudSyncCheck.Checked = _settings.PauseCloudSync;
            _defenderCheck.Checked = _settings.PauseDefenderScans;
            _telemetryCheck.Checked = _settings.PauseTelemetryTasks;
            _autoCleanCheck.Checked = _settings.AutoCleanEnabled;
            _runInBackgroundCheck.Checked = _settings.RunInBackground;
            _fpsOverlayCheck.Checked = _settings.ShowFpsOverlay;
            _batteryCheck.Checked = _settings.SkipHeavyOnBattery;
            _restoreReminderCheck.Checked = _settings.RestoreReminderMinutes > 0;
            _syncingCoreOptions = true;
            try
            {
                _gamePriorityCombo.SelectedIndex = _settings.UseAboveNormalForGames ? 1 : 0;
                RebuildCoreMaskOptions();
                _coreZeroCheck.Checked = _settings.KeepBackgroundOffCoreZero;
            }
            finally
            {
                _syncingCoreOptions = false;
            }
        }
        finally
        {
            _syncingUi = false;
        }

        RebuildLowPriorityList();
        RebuildHelperList();
        RebuildOverlayPresets();
        RefreshHagsUi();
        RefreshPageFileUi();
    }

    private void RebuildOverlayPresets()
    {
        _syncingOverlays = true;
        try
        {
            _overlayPresetsList.BeginUpdate();
            _overlayPresetsList.Items.Clear();
            foreach (var group in OverlayCatalog.Groups)
            {
                var allOn = group.Apps.All(a => _settings.CloseApps.Contains(a, StringComparer.OrdinalIgnoreCase));
                _overlayPresetsList.Items.Add($"{group.Title}  ({group.Apps.Count})", allOn);
            }

            _overlayPresetsList.EndUpdate();
        }
        finally
        {
            _syncingOverlays = false;
        }
    }

    private void OnOverlayPresetCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_syncingOverlays || e.Index < 0 || e.Index >= OverlayCatalog.Groups.Count)
        {
            return;
        }

        var group = OverlayCatalog.Groups[e.Index];
        var on = e.NewValue == CheckState.Checked;
        if (on)
        {
            foreach (var app in group.Apps)
            {
                if (WhitelistPolicy.IsHardcodedProtected(app) ||
                    _settings.MonitoredGames.Contains(app, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!_settings.CloseApps.Contains(app, StringComparer.OrdinalIgnoreCase))
                {
                    _settings.CloseApps.Add(app);
                }
            }
        }
        else
        {
            var keep = new HashSet<string>(
                OverlayCatalog.Groups.Where(g => !ReferenceEquals(g, group)).SelectMany(g => g.Apps),
                StringComparer.OrdinalIgnoreCase);
            _settings.CloseApps.RemoveAll(app => group.Apps.Contains(app, StringComparer.OrdinalIgnoreCase) && !keep.Contains(app));
        }

        MarkCustomProfile();
        SaveSettings();
        RebuildProcessRows();
        SafeLog(LogLevel.Info, on
            ? $"{group.Title} will close in Game Mode ({group.Description})."
            : $"{group.Title} will stay open in Game Mode.");
    }

    private void RebuildHelperList()
    {
        _syncingHelpers = true;
        try
        {
            _helperList.BeginUpdate();
            _helperList.Items.Clear();
            foreach (var item in HelperCatalog.Items)
            {
                var on = _settings.CloseHelpers.Contains(item.Exe, StringComparer.OrdinalIgnoreCase);
                _helperList.Items.Add($"{item.Exe}  \u2014  {item.Description}", on);
            }

            _helperList.EndUpdate();
        }
        finally
        {
            _syncingHelpers = false;
        }
    }

    private void OnHelperItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_syncingHelpers || e.Index < 0 || e.Index >= HelperCatalog.Items.Length)
        {
            return;
        }

        var exe = HelperCatalog.Items[e.Index].Exe;
        var on = e.NewValue == CheckState.Checked;
        if (on)
        {
            if (!_settings.CloseHelpers.Contains(exe, StringComparer.OrdinalIgnoreCase))
            {
                _settings.CloseHelpers.Add(exe);
            }
        }
        else
        {
            _settings.CloseHelpers.RemoveAll(x => string.Equals(x, exe, StringComparison.OrdinalIgnoreCase));
        }

        MarkCustomProfile();
        SaveSettings();
        RebuildProcessRows();
        SafeLog(LogLevel.Info, on ? $"{exe} will be closed in Game Mode." : $"{exe} will not be closed in Game Mode.");
    }

    private void RebuildLowPriorityList()
    {
        _lowPrioList.BeginUpdate();
        _lowPrioList.Items.Clear();
        foreach (var app in _settings.LowerPriorityApps)
        {
            _lowPrioList.Items.Add(app);
        }

        _lowPrioList.EndUpdate();
        _removeLowPrioButton.Enabled = _lowPrioList.SelectedIndex >= 0;
    }

    private void AddLowPriorityFromInput()
    {
        var name = ProcessNameRules.Normalize(_lowPrioInput.Box.Text);
        if (name == null)
        {
            SafeLog(LogLevel.Warning, "Enter a valid process name, for example chrome.exe.");
            return;
        }

        if (_settings.MonitoredGames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            SafeLog(LogLevel.Warning, $"{name} is in your game list and is never lowered in priority.");
            return;
        }

        if (_settings.LowerPriorityApps.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            SafeLog(LogLevel.Info, $"{name} is already in the low priority list.");
            return;
        }

        if (_settings.LowerPriorityApps.Count >= 100)
        {
            SafeLog(LogLevel.Warning, "The low priority list is full (100 apps). Remove one first.");
            return;
        }

        _settings.LowerPriorityApps.Add(name);
        _lowPrioInput.Box.Clear();
        MarkCustomProfile();
        SaveSettings();
        RebuildLowPriorityList();
        SafeLog(LogLevel.Success, $"{name} will get Below Normal priority while Game Mode is active.");
    }

    private void RemoveSelectedLowPriority()
    {
        var index = _lowPrioList.SelectedIndex;
        if (index < 0 || index >= _settings.LowerPriorityApps.Count)
        {
            return;
        }

        var name = _settings.LowerPriorityApps[index];
        _settings.LowerPriorityApps.RemoveAt(index);
        MarkCustomProfile();
        SaveSettings();
        RebuildLowPriorityList();
        SafeLog(LogLevel.Info, $"Removed {name} from the low priority list.");
    }

    private void RefreshHagsUi()
    {
        if (_hagsButton == null || _registry == null)
        {
            return;
        }

        var on = _registry.IsHardwareSchedulingOn();
        _hagsCurrent = on;
        _hagsStatus.Text = on == null
            ? "Hardware-Accelerated GPU Scheduling: status unavailable"
            : on.Value ? "Hardware-Accelerated GPU Scheduling: On" : "Hardware-Accelerated GPU Scheduling: Off";
        _hagsStatus.ForeColor = on == true ? Theme.Success : Theme.Text;
        _hagsButton.Enabled = on != null;
        _hagsButton.Text = on == true ? "Turn off" : "Turn on (needs restart)";
    }

    private async void OnHagsClick(object? sender, EventArgs e)
    {
        if (_registry == null || _hagsCurrent == null)
        {
            return;
        }

        var turnOn = _hagsCurrent != true;
        _hagsButton.Enabled = false;
        var ok = false;
        string? error = null;
        await Task.Run(() =>
        {
            ok = _registry.TrySetHardwareScheduling(turnOn, out var runError);
            error = runError;
        });
        if (ok)
        {
            SafeLog(LogLevel.Success, turnOn
                ? "Hardware-Accelerated GPU Scheduling turned on. Restart the PC to apply it."
                : "Hardware-Accelerated GPU Scheduling turned off. Restart the PC to apply it.");
        }
        else
        {
            SafeLog(LogLevel.Warning, "Could not change GPU hardware scheduling: " + (error ?? "access denied"));
        }

        RefreshHagsUi();
    }

    private void RefreshPageFileUi()
    {
        if (_pageFileButton == null || _pageFile == null)
        {
            return;
        }

        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => d.Name.TrimEnd('\\'))
                .ToList();
            if (drives.Count == 0)
            {
                drives.Add("C:");
            }

            var selectedDrive = _pageDriveCombo.SelectedItem as string;
            _pageDriveCombo.BeginUpdate();
            _pageDriveCombo.Items.Clear();
            foreach (var item in drives)
            {
                _pageDriveCombo.Items.Add(item);
            }

            _pageDriveCombo.EndUpdate();
            if (selectedDrive != null && drives.Contains(selectedDrive))
            {
                _pageDriveCombo.SelectedItem = selectedDrive;
            }
            else
            {
                _pageDriveCombo.SelectedIndex = 0;
            }
        }
        catch
        {
            if (_pageDriveCombo.Items.Count == 0)
            {
                _pageDriveCombo.Items.Add("C:");
            }

            _pageDriveCombo.SelectedIndex = Math.Max(0, _pageDriveCombo.SelectedIndex);
        }

        try
        {
            var entries = _pageFile.GetEntries();
            _pageStatus.Text = entries.Count == 0
                ? "Current: no fixed page file entry found."
                : "Current: " + string.Join("; ", entries.Select(x => x.Describe()));
        }
        catch (Exception ex)
        {
            _pageStatus.Text = "Current: could not read the page file setting (" + ex.Message + ").";
        }

        _pageFileUndo = _pageFileUndoStore.Load();
        _restorePageFileButton.Enabled = _pageFileUndo != null;
        _pageFileButton.Text = _pageFileUndo != null ? "Change page file" : "Set page file";
    }

    private void OnPageFileClick(object? sender, EventArgs e)
    {
        if (_busy || _pageFile == null)
        {
            return;
        }

        var gb = 16;
        var selected = _pageSizeCombo.SelectedItem as string;
        if (selected != null && int.TryParse(selected.Split(' ')[0], out var parsed))
        {
            gb = parsed;
        }

        var drive = (_pageDriveCombo.SelectedItem as string ?? "C:").TrimEnd(':');
        var mb = gb * 1024;
        _ = ApplyPageFileFromUiAsync(drive, mb);
    }

    private async Task ApplyPageFileFromUiAsync(string drive, int sizeMb)
    {
        SetBusy(true, "Updating page file...");
        var result = (Ok: false, Undo: (PageFileUndo?)null, Error: (string?)"Unknown error");
        try
        {
            result = await Task.Run(() => ApplyPageFileChange(drive, sizeMb));
        }
        catch (Exception ex)
        {
            result = (false, null, ex.Message);
        }

        if (result.Ok)
        {
            _pageFileUndo = result.Undo;
            SafeLog(LogLevel.Success, $"Page file on {drive}: set to {sizeMb:N0} MB (initial and maximum). Restart the PC to apply it. Use Restore old page file to undo.");
        }
        else
        {
            SafeLog(LogLevel.Warning, "Could not change the page file: " + (result.Error ?? "access denied"));
        }

        SetBusy(false);
        RefreshPageFileUi();
    }

    private (bool Ok, PageFileUndo? Undo, string? Error) ApplyPageFileChange(string drive, int sizeMb)
    {
        if (_pageFile == null)
        {
            return (false, null, "Page file control is not available.");
        }

        try
        {
            var raw = _pageFile.ReadRaw();
            if (raw == null)
            {
                return (false, null, "Could not read the current page file setting.");
            }

            var updated = PageFileConfig.WithEntry(raw, drive, sizeMb, sizeMb, out var configError);
            if (updated == null)
            {
                return (false, null, configError ?? "Invalid page file size.");
            }

            var undo = new PageFileUndo
            {
                // Keep the oldest saved value so one undo always returns to the original Windows setting.
                PreviousRaw = _pageFileUndo?.PreviousRaw ?? raw,
                AppliedRaw = updated,
                ChangedAt = DateTimeOffset.Now,
            };

            if (!_pageFile.TryApplyRaw(updated, out var error))
            {
                return (false, null, error ?? "access denied");
            }

            if (!_pageFileUndoStore.Save(undo, out var saveError))
            {
                // Put the old value back so no change is left without an undo record.
                _pageFile.TryApplyRaw(raw, out _);
                return (false, null, "Could not save the undo record: " + saveError);
            }

            return (true, undo, null);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }

    private async void OnRestorePageFileClick(object? sender, EventArgs e)
    {
        if (_busy || _pageFile == null)
        {
            return;
        }

        var undo = _pageFileUndoStore.Load();
        if (undo == null)
        {
            RefreshPageFileUi();
            return;
        }

        SetBusy(true, "Restoring page file...");
        var ok = false;
        string? error = null;
        try
        {
            await Task.Run(() => ok = _pageFile.TryApplyRaw(undo.PreviousRaw, out error));
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (ok)
        {
            _pageFileUndoStore.Clear();
            SafeLog(LogLevel.Success, "Previous page file setting restored. Restart the PC to apply it.");
        }
        else
        {
            SafeLog(LogLevel.Warning, "Could not restore the previous page file setting: " + (error ?? "access denied"));
        }

        SetBusy(false);
        RefreshPageFileUi();
    }

    private async Task WarnOnSlowGameDrivesAsync()
    {
        if (_storage == null)
        {
            return;
        }

        var games = CurrentDetectedGames();
        if (games.Count == 0)
        {
            return;
        }

        try
        {
            var checks = await Task.Run(() => games.Select(g => _storage.Check(g)).ToList());
            foreach (var check in checks)
            {
                if (check.Kind == "HDD")
                {
                    SafeLog(LogLevel.Warning, check.Message);
                }
            }
        }
        catch
        {
            // The drive check is only advice. It never stops Game Mode.
        }
    }

    private async void OnPingClick(object? sender, EventArgs e)
    {
        if (_pingButton == null || _pingService == null)
        {
            return;
        }

        _pingButton.Enabled = false;
        _pingResultLabel.Text = "Testing ping to 1.1.1.1...";
        try
        {
            var result = await _pingService.MeasureAsync("1.1.1.1", 8);
            string text;
            if (result.Error != null || result.Received == 0)
            {
                text = "Ping failed: " + (result.Error ?? "no reply from 1.1.1.1");
            }
            else
            {
                text = $"Ping 1.1.1.1: {result.AvgMs} ms average (min {result.MinMs}, max {result.MaxMs}, {result.LossPercent}% loss)";
                if (_lastPingAvg.HasValue)
                {
                    var delta = result.AvgMs - _lastPingAvg.Value;
                    text += $"  \u00b7  {delta:+0;-0;0} ms vs last test";
                }

                _lastPingAvg = result.AvgMs;
            }

            _pingResultLabel.Text = text;
            SafeLog(result.Received > 0 ? LogLevel.Info : LogLevel.Warning, text);
        }
        catch (Exception ex)
        {
            _pingResultLabel.Text = "Ping failed: " + ex.Message;
            SafeLog(LogLevel.Warning, "Ping failed: " + ex.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                _pingButton.Enabled = true;
            }
        }
    }

    private async void OnDriveCheckClick(object? sender, EventArgs e)
    {
        if (_driveButton == null || _storage == null)
        {
            return;
        }

        var games = CurrentDetectedGames();
        if (games.Count == 0)
        {
            _driveResultLabel.Text = "Start one of your games first, then click again.";
            return;
        }

        _driveButton.Enabled = false;
        _driveResultLabel.Text = "Checking drives...";
        try
        {
            var checks = await Task.Run(() => games.Select(g => _storage.Check(g)).ToList());
            _driveResultLabel.Text = string.Join(Environment.NewLine, checks.Select(c => c.Message));
            foreach (var check in checks)
            {
                if (check.Kind == "HDD")
                {
                    SafeLog(LogLevel.Warning, check.Message);
                }
            }
        }
        catch (Exception ex)
        {
            _driveResultLabel.Text = "Drive check failed: " + ex.Message;
        }
        finally
        {
            if (!IsDisposed)
            {
                _driveButton.Enabled = true;
            }
        }
    }
}
