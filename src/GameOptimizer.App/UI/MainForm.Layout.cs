namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    private LinePanel _header = null!;
    private PictureBox _logoBox = null!;
    private Label _brandLabel = null!;
    private Label _brandVersion = null!;
    private Label _hotkeyHint = null!;
    private StatusPill _statusPill = null!;
    private StatCard _cpuCard = null!;
    private StatCard _gpuCard = null!;
    private StatCard _vramCard = null!;
    private StatCard _memCard = null!;
    private StatCard _powerCard = null!;
    private FlowLayoutPanel _statsFlow = null!;
    private Label _pageTitleLabel = null!;
    private Label _pageDescLabel = null!;

    private RoundedPanel _recoveryBanner = null!;
    private Label _bannerLabel = null!;
    private AccentButton _bannerButton = null!;

    private Panel _content = null!;
    private Panel _sidebar = null!;
    private RoundedPanel _tabCard = null!;
    private SidebarButton[] _navButtons = null!;
    private Label[] _navGroupLabels = null!;
    private Panel[] _tabPanels = null!;
    private Panel _dashboardPage = null!;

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

    private LinePanel _logPanel = null!;
    private Label _logTitle = null!;
    private Label _logCountLabel = null!;
    private AccentButton _logToggleButton = null!;
    private AccentButton _logClearButton = null!;
    private TextBox _logBox = null!;

    private const int PageGameMode = 0;
    private const int PageProcesses = 1;
    private const int PageAutoDetect = 2;
    private const int PageBoost = 3;
    private const int PageStartup = 4;
    private const int PageWhitelist = 5;
    private const int PageHistory = 6;
    private const int PagePermission = 7;
    private const int PageUpdates = 8;

    private static readonly (string Title, string Description)[] PageInfo =
    {
        ("Game Mode", "Turn Windows toward play with one click. Restore puts every change back."),
        ("Processes", "Pick the apps Game Mode closes. Locked items are always protected."),
        ("Auto-Detect", "Game Mode starts and stops by itself when one of your games launches."),
        ("Boost", "Extra steps for more FPS, lower input delay and fewer stutters."),
        ("Startup", "Turn off apps that start with Windows. Turn them back on any time."),
        ("Whitelist", "Apps and processes that Game Mode never closes."),
        ("History", "A short report of each Game Mode session, with its FPS results."),
        ("Permission", "Check that Game Optimizer opens without a Windows permission prompt."),
        ("Updates", "Check for a newer Game Optimizer release on GitHub."),
    };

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
        ClientSize = new Size(1340, 840);
        MinimumSize = new Size(1180, 720);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        _sidebar = BuildSidebar();
        Controls.Add(_sidebar);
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

    /// <summary>Places the sidebar, the page header of the main area, the optional recovery banner, the page card and the log bar.</summary>
    private void LayoutRoot()
    {
        if (_header == null || _recoveryBanner == null || _content == null || _logPanel == null || _sidebar == null)
        {
            return;
        }

        var width = Math.Max(1, ClientSize.Width);
        var height = Math.Max(1, ClientSize.Height);
        var sidebarWidth = Math.Min(S(214), Math.Max(S(170), width / 6));
        _sidebar.SetBounds(0, 0, sidebarWidth, height);

        var mainX = _sidebar.Right;
        var mainWidth = Math.Max(1, width - mainX);
        _header.SetBounds(mainX, 0, mainWidth, S(90));

        var logHeight = S(_logExpanded ? 178 : 38);
        _logPanel.SetBounds(mainX, Math.Max(S(90), height - logHeight), mainWidth, logHeight);

        var top = _header.Bottom;
        if (_recoveryBanner.Visible)
        {
            _recoveryBanner.SetBounds(mainX + S(20), top + S(2), Math.Max(1, mainWidth - S(40)), S(44));
            PositionBannerButton();
            _bannerLabel.SetBounds(
                S(16),
                0,
                Math.Max(S(20), _recoveryBanner.ClientSize.Width - _bannerButton.Width - S(44)),
                _recoveryBanner.ClientSize.Height);
            top = _recoveryBanner.Bottom + S(4);
        }

        _content.SetBounds(mainX + S(20), top + S(8), Math.Max(S(200), mainWidth - S(40)), Math.Max(S(80), _logPanel.Top - top - S(14)));
        _tabCard.SetBounds(0, 0, _content.ClientSize.Width, _content.ClientSize.Height);
        PositionSidebar();
    }

    // ---- Sidebar ----

    private Panel BuildSidebar()
    {
        var bar = new Panel { BackColor = Theme.Sidebar };

        _logoBox = new PictureBox
        {
            Size = new Size(S(30), S(30)),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Theme.Sidebar,
            Image = AppResources.Logo,
            TabStop = false,
        };
        bar.Controls.Add(_logoBox);

        _brandLabel = new Label
        {
            Text = "Game Optimizer",
            Font = Theme.Heading,
            ForeColor = Theme.Accent,
            BackColor = Theme.Sidebar,
            AutoSize = true,
        };
        bar.Controls.Add(_brandLabel);

        _brandVersion = new Label
        {
            Text = "v1.4.0  \u00b7  Open source",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Sidebar,
            AutoSize = true,
        };
        bar.Controls.Add(_brandVersion);

        var groups = new (string Name, (string Text, GlyphKind Icon, int Page)[] Items)[]
        {
            ("HOME", new[]
            {
                ("Game Mode", GlyphKind.Play, PageGameMode),
                ("Processes", GlyphKind.List, PageProcesses),
                ("Auto-Detect", GlyphKind.Radar, PageAutoDetect),
            }),
            ("TOOLS", new[]
            {
                ("Boost", GlyphKind.Bolt, PageBoost),
                ("Startup", GlyphKind.Power, PageStartup),
                ("Whitelist", GlyphKind.Shield, PageWhitelist),
            }),
            ("SYSTEM", new[]
            {
                ("History", GlyphKind.Refresh, PageHistory),
                ("Permission", GlyphKind.Shield, PagePermission),
                ("Updates", GlyphKind.Bolt, PageUpdates),
            }),
        };

        var buttons = new List<SidebarButton>();
        var labels = new List<Label>();
        foreach (var group in groups)
        {
            labels.Add(new Label
            {
                Text = group.Name,
                Font = Theme.Section,
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Sidebar,
                AutoSize = true,
                Tag = group.Name,
            });
            bar.Controls.Add(labels[^1]);
            foreach (var item in group.Items)
            {
                var button = new SidebarButton(item.Text, item.Icon) { Tag = item.Page };
                var page = item.Page;
                button.Click += (_, _) => SelectPage(page);
                buttons.Add(button);
                bar.Controls.Add(button);
            }
        }

        _navGroupLabels = labels.ToArray();
        _navButtons = buttons.ToArray();
        foreach (var button in _navButtons)
        {
            button.Selected = (int)(button.Tag ?? -1) == PageGameMode;
        }

        _hotkeyHint = new Label
        {
            Text = "Ctrl+Alt+G  start / restore",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Sidebar,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        bar.Controls.Add(_hotkeyHint);

        bar.Resize += (_, _) => PositionSidebar();
        PositionSidebar();
        return bar;
    }

    private void PositionSidebar()
    {
        if (_sidebar == null || _logoBox == null || _navButtons == null)
        {
            return;
        }

        var w = _sidebar.ClientSize.Width;
        var h = _sidebar.ClientSize.Height;
        var pad = S(12);
        _logoBox.SetBounds(pad, S(18), S(30), S(30));
        _brandLabel.Location = new Point(pad + S(38), S(17));
        _brandVersion.Location = new Point(pad + S(39), S(36));

        var y = S(72);
        var buttonIndex = 0;
        for (var g = 0; g < _navGroupLabels.Length; g++)
        {
            var groupLabel = _navGroupLabels[g];
            groupLabel.Location = new Point(pad + S(10), y);
            y += S(20);
            for (var i = 0; i < 3 && buttonIndex < _navButtons.Length; i++, buttonIndex++)
            {
                var button = _navButtons[buttonIndex];
                button.SetBounds(pad, y, Math.Max(S(60), w - pad * 2), S(36));
                y += S(40);
            }

            y += S(10);
        }

        _hotkeyHint.SetBounds(pad + S(4), Math.Max(y + S(4), h - S(34)), Math.Max(S(40), w - pad * 2 - S(8)), S(24));
    }

    // ---- Page header and stats ----

    private LinePanel BuildHeader()
    {
        var header = new LinePanel
        {
            BottomLine = false,
            BackColor = Theme.Bg,
        };

        _pageTitleLabel = new Label
        {
            Text = PageInfo[0].Title,
            Font = Theme.PageTitle,
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(22, 14),
        };
        header.Controls.Add(_pageTitleLabel);

        _pageDescLabel = new Label
        {
            Text = PageInfo[0].Description,
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Bg,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        header.Controls.Add(_pageDescLabel);

        _statusPill = new StatusPill("GAME MODE OFF") { Location = new Point(180, 20) };
        header.Controls.Add(_statusPill);

        _cpuCard = new StatCard("CPU", Theme.Accent, 78);
        _gpuCard = new StatCard("GPU", Color.FromArgb(0xFF, 0x9F, 0x43), 100);
        _vramCard = new StatCard("VRAM", Color.FromArgb(0x5A, 0xD6, 0xE8), 120);
        _memCard = new StatCard("Memory", Color.FromArgb(0x9F, 0x8C, 0xFF), 136);
        _powerCard = new StatCard("Power plan", Theme.Warning, 150);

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
        _powerCard.Margin = new Padding(6, 0, 0, 0);
        _memCard.Margin = new Padding(6, 0, 0, 0);
        _vramCard.Margin = new Padding(6, 0, 0, 0);
        _gpuCard.Margin = new Padding(6, 0, 0, 0);
        _cpuCard.Margin = new Padding(6, 0, 0, 0);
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
        if (_header == null || _statsFlow == null || _statusPill == null || _pageTitleLabel == null)
        {
            return;
        }

        var left = S(20);
        var statsLeft = Math.Max(S(300), _header.ClientSize.Width - _statsFlow.Width - S(20));
        _statsFlow.Location = new Point(Math.Max(left, statsLeft), S(9));

        _pageTitleLabel.Location = new Point(left, S(12));
        var titleWidth = TextRenderer.MeasureText(_pageTitleLabel.Text, _pageTitleLabel.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        _statusPill.Location = new Point(Math.Min(_pageTitleLabel.Right + S(12), Math.Max(left, statsLeft - _statusPill.Width - S(8))), S(16));
        _pageDescLabel.SetBounds(left, S(52), Math.Max(S(120), statsLeft - left - S(12)), S(24));
    }

    private void SelectPage(int index, bool focusGrid = true)
    {
        if (_tabPanels == null || _tabPanels.Length == 0)
        {
            return;
        }

        _selectedTab = Math.Clamp(index, 0, _tabPanels.Length - 1);
        for (var i = 0; i < _tabPanels.Length; i++)
        {
            var panel = _tabPanels[i];
            panel.Visible = i == _selectedTab;
            if (panel.Visible)
            {
                panel.BringToFront();
            }
        }

        if (_navButtons != null)
        {
            foreach (var button in _navButtons)
            {
                button.Selected = (int)(button.Tag ?? -1) == _selectedTab;
            }
        }

        if (_pageTitleLabel != null && _selectedTab < PageInfo.Length)
        {
            _pageTitleLabel.Text = PageInfo[_selectedTab].Title;
            _pageDescLabel.Text = PageInfo[_selectedTab].Description;
            LayoutHeader();
        }

        if (_selectedTab == PageBoost)
        {
            LayoutBoostTab();
        }
        else if (_selectedTab == PageStartup)
        {
            LayoutStartupTab();
        }
        else if (_selectedTab == PageAutoDetect)
        {
            RefreshGameProfileUi();
        }
        else if (_selectedTab == PageHistory)
        {
            RefreshHistoryUi();
        }
        else if (_selectedTab == PagePermission)
        {
            _ = RefreshPermissionUiAsync();
        }
        else if (_selectedTab == PageUpdates)
        {
            RefreshUpdateUi();
        }

        if (focusGrid && _selectedTab == PageProcesses && _processGrid != null && _processGrid.CanFocus)
        {
            _processGrid.Focus();
        }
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

        _tabCard = new RoundedPanel
        {
            Padding = new Padding(16, 14, 16, 14),
            Radius = 14,
            FillColor = Theme.Surface,
        };
        content.Controls.Add(_tabCard);

        _dashboardPage = BuildDashboardPage();
        _tabPanels = new[]
        {
            _dashboardPage,
            BuildProcessesTab(),
            BuildAutoDetectTab(),
            BuildBoostTab(),
            BuildStartupTab(),
            BuildWhitelistTab(),
            BuildHistoryPage(),
            BuildPermissionPage(),
            BuildUpdatesPage(),
        };
        foreach (var panel in _tabPanels)
        {
            panel.Visible = false;
            panel.Dock = DockStyle.Fill;
            _tabCard.Controls.Add(panel);
        }

        _tabPanels[PageGameMode].Visible = true;
        return content;
    }

    private Panel BuildDashboardPage()
    {
        var page = new Panel { BackColor = Theme.Surface };
        _gameModeCard = BuildGameModeCard();
        _ramCard = BuildRamCard();
        page.Controls.Add(_gameModeCard);
        page.Controls.Add(_ramCard);
        page.Resize += (_, _) => LayoutDashboard(page);
        return page;
    }

    private void LayoutDashboard(Panel page)
    {
        if (_gameModeCard == null || _ramCard == null)
        {
            return;
        }

        var w = Math.Max(S(280), page.ClientSize.Width);
        var h = Math.Max(S(200), page.ClientSize.Height);
        var cardW = Math.Min(S(400), Math.Max(S(300), (w - S(16)) / 2));
        _gameModeCard.SetBounds(0, 0, cardW, Math.Min(S(320), h));
        _ramCard.SetBounds(cardW + S(16), 0, cardW, Math.Min(S(260), h));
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
            Size = new Size(342, 42),
        };
        card.Controls.Add(description);

        card.Controls.Add(MakeSectionLabel("PROFILE PRESET", 18, 110));

        _competitiveButton = new AccentButton
        {
            Text = "Competitive",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Location = new Point(18, 128),
            Size = new Size(165, 28),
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
            Location = new Point(193, 128),
            Size = new Size(165, 28),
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
            Size = new Size(342, 46),
            CornerRadius = 11,
        };
        _bigButton.Click += OnBigButtonClick;
        card.Controls.Add(_bigButton);

        _dryRunCheck = new DarkCheckBox("Dry run \u2014 preview changes first")
        {
            Location = new Point(18, 220),
            Size = new Size(342, 24),
        };
        _dryRunCheck.CheckedChanged += OnDryRunChanged;
        card.Controls.Add(_dryRunCheck);

        _autoCleanCheck = new DarkCheckBox("Auto RAM clean every 5 min in game")
        {
            Location = new Point(18, 246),
            Size = new Size(342, 24),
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
            Size = new Size(342, 36),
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
            Size = new Size(342, 38),
        };
        card.Controls.Add(description);

        _clearRamButton = new AccentButton
        {
            Text = "CLEAR RAM",
            Kind = ButtonKind.Primary,
            Icon = GlyphKind.Eraser,
            Location = new Point(18, 84),
            Size = new Size(160, 40),
        };
        _clearRamButton.Click += OnClearRamClick;
        card.Controls.Add(_clearRamButton);

        _ramResultLabel = new InfoPill
        {
            Text = "Free RAM right now: \u2014 MB",
            ForeColor = Theme.TextMuted,
            FillColor = Theme.SurfaceAlt,
            Location = new Point(18, 134),
            Size = new Size(342, 28),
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
