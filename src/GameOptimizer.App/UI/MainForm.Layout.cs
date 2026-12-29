namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    private LinePanel _header = null!;
    private PictureBox _logoBox = null!;
    private Label _appTitle = null!;
    private Label _appSubtitle = null!;
    private StatusPill _statusPill = null!;
    private StatCard _cpuCard = null!;
    private StatCard _gpuCard = null!;
    private StatCard _vramCard = null!;
    private StatCard _memCard = null!;
    private StatCard _powerCard = null!;
    private FlowLayoutPanel _statsFlow = null!;

    private RoundedPanel _recoveryBanner = null!;
    private Label _bannerLabel = null!;
    private AccentButton _bannerButton = null!;

    private Panel _content = null!;
    private Panel _sidebar = null!;
    private Panel _tabArea = null!;
    private FlowLayoutPanel _tabStrip = null!;

    private RoundedPanel _gameModeCard = null!;
    private Label _modeTitle = null!;
    private Label _modeSummary = null!;
    private AccentButton _bigButton = null!;
    private AccentButton _competitiveButton = null!;
    private AccentButton _chillButton = null!;
    private DarkCheckBox _dryRunCheck = null!;
    private DarkCheckBox _autoCleanCheck = null!;
    private RoundedPanel _ramCard = null!;
    private AccentButton _clearRamButton = null!;
    private InfoPill _ramResultLabel = null!;

    private RoundedPanel _tabCard = null!;
    private NavTabButton[] _tabButtons = null!;
    private Panel[] _tabPanels = null!;

    private LinePanel _logPanel = null!;
    private Label _logTitle = null!;
    private Label _logCountLabel = null!;
    private AccentButton _logToggleButton = null!;
    private AccentButton _logClearButton = null!;
    private TextBox _logBox = null!;

    private float UiScale => DeviceDpi / 96f;
    private int S(float value) => (int)Math.Round(value * UiScale);

    private void BuildUi()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Game Optimizer";
        Icon = AppResources.AppIcon;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Base;
        ClientSize = new Size(1240, 780);
        MinimumSize = new Size(1120, 680);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        _header = BuildHeader();
        Controls.Add(_header);
        _recoveryBanner = BuildBanner();
        Controls.Add(_recoveryBanner);
        _content = BuildContent();
        Controls.Add(_content);
        _logPanel = BuildLog();
        Controls.Add(_logPanel);

        Resize += (_, _) => LayoutRoot();
        LayoutRoot();
        ResumeLayout(true);
    }

    /// <summary>Places the four main bands: header, optional recovery banner, content and log bar.</summary>
    private void LayoutRoot()
    {
        if (_header == null || _recoveryBanner == null || _content == null || _logPanel == null)
        {
            return;
        }

        var width = Math.Max(1, ClientSize.Width);
        var height = Math.Max(1, ClientSize.Height);

        _header.SetBounds(0, 0, width, S(92));

        var logHeight = S(_logExpanded ? 178 : 38);
        _logPanel.SetBounds(0, Math.Max(S(92), height - logHeight), width, logHeight);

        var top = _header.Bottom;
        if (_recoveryBanner.Visible)
        {
            _recoveryBanner.SetBounds(S(20), _header.Bottom + S(10), Math.Max(1, width - S(40)), S(44));
            PositionBannerButton();
            _bannerLabel.SetBounds(
                S(16),
                0,
                Math.Max(S(20), _recoveryBanner.ClientSize.Width - _bannerButton.Width - S(44)),
                _recoveryBanner.ClientSize.Height);
            top = _recoveryBanner.Bottom;
        }

        _content.SetBounds(0, top, width, Math.Max(1, _logPanel.Top - top));
        LayoutContent();
    }

    private LinePanel BuildHeader()
    {
        var header = new LinePanel
        {
            BottomLine = true,
            LineColor = Theme.Border,
            BackColor = Theme.Bg,
        };

        _logoBox = new PictureBox
        {
            Location = new Point(22, 22),
            Size = new Size(48, 48),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Theme.Bg,
            Image = AppResources.Logo,
            TabStop = false,
        };
        header.Controls.Add(_logoBox);

        _appTitle = new Label
        {
            Text = "Game Optimizer",
            Font = Theme.Title,
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(82, 18),
        };
        header.Controls.Add(_appTitle);

        _appSubtitle = new Label
        {
            Text = "Lightweight game booster  \u00b7  Open source  \u00b7  v1.3.0",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(83, 47),
        };
        header.Controls.Add(_appSubtitle);

        _statusPill = new StatusPill("GAME MODE OFF") { Location = new Point(230, 20) };
        header.Controls.Add(_statusPill);

        _cpuCard = new StatCard("CPU", Theme.Accent, 88);
        _gpuCard = new StatCard("GPU", Color.FromArgb(0xFF, 0x9F, 0x43), 118);
        _vramCard = new StatCard("VRAM", Color.FromArgb(0x5A, 0xD6, 0xE8), 142);
        _memCard = new StatCard("Memory", Color.FromArgb(0x9F, 0x8C, 0xFF), 158);
        _powerCard = new StatCard("Power plan", Theme.Warning, 172);

        _statsFlow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        _powerCard.Margin = new Padding(8, 0, 0, 0);
        _memCard.Margin = new Padding(8, 0, 0, 0);
        _vramCard.Margin = new Padding(8, 0, 0, 0);
        _gpuCard.Margin = new Padding(8, 0, 0, 0);
        _cpuCard.Margin = new Padding(8, 0, 0, 0);
        _statsFlow.Controls.Add(_powerCard);
        _statsFlow.Controls.Add(_memCard);
        _statsFlow.Controls.Add(_vramCard);
        _statsFlow.Controls.Add(_gpuCard);
        _statsFlow.Controls.Add(_cpuCard);
        header.Controls.Add(_statsFlow);

        header.Resize += (_, _) => LayoutHeader();
        return header;
    }

    private void LayoutHeader()
    {
        if (_header == null || _statsFlow == null || _statusPill == null || _appTitle == null)
        {
            return;
        }

        _statusPill.Location = new Point(_appTitle.Right + S(14), _appTitle.Top + S(2));
        _statsFlow.Location = new Point(
            Math.Max(S(430), _header.ClientSize.Width - _statsFlow.Width - S(22)),
            S(14));
    }

    private RoundedPanel BuildBanner()
    {
        var banner = new RoundedPanel
        {
            FillColor = Theme.WarningSoft,
            BorderColor = Theme.WarningBorder,
            Radius = 10,
            Visible = false,
        };

        _bannerLabel = new Label
        {
            AutoSize = false,
            BackColor = Theme.WarningSoft,
            ForeColor = Color.FromArgb(0xFF, 0xDD, 0x99),
            Font = Theme.Base,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = string.Empty,
        };
        banner.Controls.Add(_bannerLabel);

        _bannerButton = new AccentButton
        {
            Text = "Restore now",
            Kind = ButtonKind.Secondary,
            Size = new Size(118, 30),
        };
        _bannerButton.Click += async (_, _) => await RestoreAsync(manual: true);
        banner.Controls.Add(_bannerButton);

        return banner;
    }

    private void PositionBannerButton()
    {
        if (_recoveryBanner == null || _bannerButton == null)
        {
            return;
        }

        _bannerButton.Location = new Point(
            Math.Max(0, _recoveryBanner.ClientSize.Width - _bannerButton.Width - S(12)),
            Math.Max(0, (_recoveryBanner.ClientSize.Height - _bannerButton.Height) / 2));
        _bannerButton.BringToFront();
    }

    private Panel BuildContent()
    {
        var content = new Panel { BackColor = Theme.Bg };

        _sidebar = new Panel { BackColor = Theme.Bg, AutoScroll = true };
        _gameModeCard = BuildGameModeCard();
        _ramCard = BuildRamCard();
        _sidebar.Controls.Add(_gameModeCard);
        _sidebar.Controls.Add(_ramCard);
        content.Controls.Add(_sidebar);

        _tabArea = new Panel { BackColor = Theme.Bg };

        _tabStrip = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Bg,
            Margin = new Padding(0),
            Padding = new Padding(0),
        };
        var processesTab = new NavTabButton("Processes", GlyphKind.List);
        var autoTab = new NavTabButton("Auto-Detect", GlyphKind.Radar);
        var boostTab = new NavTabButton("Boost", GlyphKind.Bolt);
        var startupTab = new NavTabButton("Startup", GlyphKind.Power);
        var whitelistTab = new NavTabButton("Whitelist", GlyphKind.Shield);
        _tabButtons = new[] { processesTab, autoTab, boostTab, startupTab, whitelistTab };
        processesTab.Click += (_, _) => SelectTab(0);
        autoTab.Click += (_, _) => SelectTab(1);
        boostTab.Click += (_, _) => SelectTab(2);
        startupTab.Click += (_, _) => SelectTab(3);
        whitelistTab.Click += (_, _) => SelectTab(4);
        _tabStrip.Controls.Add(processesTab);
        _tabStrip.Controls.Add(autoTab);
        _tabStrip.Controls.Add(boostTab);
        _tabStrip.Controls.Add(startupTab);
        _tabStrip.Controls.Add(whitelistTab);
        _tabArea.Controls.Add(_tabStrip);

        _tabCard = new RoundedPanel
        {
            Padding = new Padding(16, 14, 16, 14),
            Radius = 14,
        };
        _tabPanels = new[] { BuildProcessesTab(), BuildAutoDetectTab(), BuildBoostTab(), BuildStartupTab(), BuildWhitelistTab() };
        foreach (var panel in _tabPanels)
        {
            panel.Visible = false;
            _tabCard.Controls.Add(panel);
        }

        _tabArea.Controls.Add(_tabCard);
        content.Controls.Add(_tabArea);

        content.Resize += (_, _) => LayoutContent();
        return content;
    }

    private void LayoutContent()
    {
        if (_content == null || _sidebar == null || _tabArea == null)
        {
            return;
        }

        var width = _content.ClientSize.Width;
        var height = _content.ClientSize.Height;
        var padX = S(20);
        var padTop = S(16);
        var innerHeight = Math.Max(1, height - padTop - S(14));
        var sidebarWidth = S(322);
        var tabX = padX + sidebarWidth + S(16);

        _sidebar.SetBounds(padX, padTop, sidebarWidth, innerHeight);
        _tabArea.SetBounds(tabX, padTop, Math.Max(S(200), width - tabX - padX), innerHeight);

        // Game Mode card (320) + gap (14) + RAM card (178). When the window is short, the sidebar scrolls.
        var cardsHeight = S(512);
        var reserveForScrollbar = innerHeight < cardsHeight ? SystemInformation.VerticalScrollBarWidth + S(2) : 0;
        var cardWidth = Math.Max(S(200), sidebarWidth - reserveForScrollbar);
        _gameModeCard.SetBounds(0, 0, cardWidth, S(320));
        _ramCard.SetBounds(0, S(334), cardWidth, S(178));
        _sidebar.AutoScrollMinSize = new Size(0, cardsHeight + S(2));

        var stripHeight = S(42);
        _tabStrip.SetBounds(0, 0, _tabArea.ClientSize.Width, stripHeight);
        _tabCard.SetBounds(0, stripHeight, _tabArea.ClientSize.Width, Math.Max(S(80), _tabArea.ClientSize.Height - stripHeight));
    }

    private RoundedPanel BuildGameModeCard()
    {
        var card = new RoundedPanel();

        card.Controls.Add(MakeSectionLabel("GAME MODE", 18, 16));

        _modeTitle = new Label
        {
            Text = "Game Mode is off",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(18, 34),
            Size = new Size(282, 26),
            TextAlign = ContentAlignment.MiddleLeft,
        };
        card.Controls.Add(_modeTitle);

        var description = new Label
        {
            Text = "Tune Windows for play: power plan, background services, selected apps and memory. Everything is restored when you finish.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(18, 62),
            Size = new Size(282, 42),
        };
        card.Controls.Add(description);

        card.Controls.Add(MakeSectionLabel("PROFILE PRESET", 18, 110));

        _competitiveButton = new AccentButton
        {
            Text = "Competitive",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Location = new Point(18, 128),
            Size = new Size(135, 28),
            CornerRadius = 8,
            AccessibleName = "Competitive profile: max FPS, close everything extra",
        };
        _competitiveButton.Click += OnCompetitiveProfileClick;
        card.Controls.Add(_competitiveButton);

        _chillButton = new AccentButton
        {
            Text = "Chill",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Location = new Point(161, 128),
            Size = new Size(135, 28),
            CornerRadius = 8,
            AccessibleName = "Chill profile: keep Discord and the browser open",
        };
        _chillButton.Click += OnChillProfileClick;
        card.Controls.Add(_chillButton);

        _bigButton = new AccentButton
        {
            Text = "START GAME MODE",
            Font = Theme.ButtonBig,
            Kind = ButtonKind.Primary,
            Location = new Point(18, 166),
            Size = new Size(282, 46),
            CornerRadius = 11,
        };
        _bigButton.Click += OnBigButtonClick;
        card.Controls.Add(_bigButton);

        _dryRunCheck = new DarkCheckBox("Dry run \u2014 preview changes first")
        {
            Location = new Point(18, 220),
            Size = new Size(282, 24),
        };
        _dryRunCheck.CheckedChanged += OnDryRunChanged;
        card.Controls.Add(_dryRunCheck);

        _autoCleanCheck = new DarkCheckBox("Auto RAM clean every 5 min in game")
        {
            Location = new Point(18, 246),
            Size = new Size(282, 24),
        };
        card.Controls.Add(_autoCleanCheck);

        _modeSummary = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(18, 274),
            Size = new Size(282, 36),
        };
        card.Controls.Add(_modeSummary);
        return card;
    }

    private RoundedPanel BuildRamCard()
    {
        var card = new RoundedPanel();

        card.Controls.Add(MakeSectionLabel("MEMORY CLEANER", 18, 16));

        var description = new Label
        {
            Text = "Trims background app memory and clears the Windows standby memory list.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(18, 38),
            Size = new Size(282, 38),
        };
        card.Controls.Add(description);

        _clearRamButton = new AccentButton
        {
            Text = "CLEAR RAM",
            Kind = ButtonKind.Secondary,
            Icon = GlyphKind.Eraser,
            Location = new Point(18, 84),
            Size = new Size(148, 40),
        };
        _clearRamButton.Click += OnClearRamClick;
        card.Controls.Add(_clearRamButton);

        _ramResultLabel = new InfoPill
        {
            Text = "Free RAM right now: \u2014 MB",
            ForeColor = Theme.TextMuted,
            FillColor = Theme.SurfaceAlt,
            Location = new Point(18, 134),
            Size = new Size(282, 28),
            AccessibleName = "RAM clean result",
        };
        card.Controls.Add(_ramResultLabel);
        return card;
    }

    private LinePanel BuildLog()
    {
        _logPanel = new LinePanel
        {
            TopLine = true,
            LineColor = Theme.Border,
            BackColor = Theme.Bg,
        };

        _logTitle = new Label
        {
            Text = "ACTIVITY LOG",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(22, 14),
            Cursor = Cursors.Hand,
        };
        _logTitle.Click += (_, _) => ToggleLog();
        _logPanel.Controls.Add(_logTitle);

        _logCountLabel = new Label
        {
            Text = "0 entries",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Bg,
            AutoSize = true,
            Cursor = Cursors.Hand,
        };
        _logCountLabel.Click += (_, _) => ToggleLog();
        _logPanel.Controls.Add(_logCountLabel);

        _logBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = false,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.LogBack,
            ForeColor = Color.FromArgb(0xC9, 0xD2, 0xE2),
            Font = Theme.Mono,
            Visible = false,
            TabStop = false,
        };
        _logPanel.Controls.Add(_logBox);

        _logClearButton = new AccentButton
        {
            Text = "Clear",
            Kind = ButtonKind.Ghost,
            Size = new Size(58, 28),
            Font = Theme.SemiBoldSmall,
        };
        _logClearButton.Click += (_, _) => ClearLog();
        _logPanel.Controls.Add(_logClearButton);

        _logToggleButton = new AccentButton
        {
            Text = "Show log",
            Kind = ButtonKind.Ghost,
            Size = new Size(82, 28),
            Font = Theme.SemiBoldSmall,
        };
        _logToggleButton.Click += (_, _) => ToggleLog();
        _logPanel.Controls.Add(_logToggleButton);

        _logPanel.Resize += (_, _) => LayoutLogPanel();
        LayoutLogPanel();
        return _logPanel;
    }

    private void LayoutLogPanel()
    {
        if (_logPanel == null || _logCountLabel == null || _logToggleButton == null)
        {
            return;
        }

        var width = _logPanel.ClientSize.Width;
        var height = _logPanel.ClientSize.Height;
        _logCountLabel.Location = new Point(_logTitle.Right + S(10), _logTitle.Top + S(2));
        _logToggleButton.Location = new Point(Math.Max(0, width - S(20) - _logToggleButton.Width), S(5));
        _logClearButton.Location = new Point(Math.Max(0, _logToggleButton.Left - S(4) - _logClearButton.Width), S(5));
        _logBox.SetBounds(S(22), S(42), Math.Max(S(60), width - S(44)), Math.Max(S(10), height - S(56)));
    }

    private static Label MakeSectionLabel(string text, int x, int y)
    {
        return new Label
        {
            Text = text,
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(x, y),
        };
    }
}
