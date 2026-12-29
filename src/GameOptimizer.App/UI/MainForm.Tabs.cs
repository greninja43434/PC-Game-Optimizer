using GameOptimizer.Core;

namespace GameOptimizer.UI;

internal sealed partial class MainForm
{
    private Panel _processToolbar = null!;
    private InputHost _processSearch = null!;
    private AccentButton _refreshButton = null!;
    private Label _processCountLabel = null!;
    private ProcessGrid _processGrid = null!;

    private ToggleSwitch _autoToggle = null!;
    private Label _autoDesc = null!;
    private ListBox _gameList = null!;
    private Label _gameListHint = null!;
    private InputHost _gameInput = null!;
    private AccentButton _addGameButton = null!;
    private AccentButton _removeGameButton = null!;
    private AccentButton _findGamesButton = null!;
    private ComboBox _gameProfileCombo = null!;
    private Label _gameProfileLabel = null!;
    private bool _syncingGameProfile;

    private RichTextBox _hardcodedView = null!;
    private CheckedListBox _whitelistList = null!;
    private InputHost _whitelistInput = null!;
    private AccentButton _addWhitelistButton = null!;
    private AccentButton _removeWhitelistButton = null!;
    private bool _syncingWhitelist;

    private Panel BuildProcessesTab()
    {
        var tab = new Panel { BackColor = Theme.Surface, Dock = DockStyle.Fill };

        _processToolbar = new Panel { BackColor = Theme.Surface };
        _processSearch = new InputHost("Filter processes...")
        {
            Location = new Point(0, 0),
            Size = new Size(250, 34),
        };
        _processSearch.Box.TextChanged += (_, _) =>
        {
            _processFilter = _processSearch.Box.Text.Trim();
            ApplyProcessFilter();
        };
        _processToolbar.Controls.Add(_processSearch);

        _refreshButton = new AccentButton
        {
            Text = "Refresh",
            Kind = ButtonKind.Secondary,
            Icon = GlyphKind.Refresh,
            Size = new Size(98, 34),
            Font = Theme.SemiBoldSmall,
        };
        _refreshButton.Click += async (_, _) => await RefreshLiveAsync();
        _processToolbar.Controls.Add(_refreshButton);

        _processCountLabel = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = true,
        };
        _processToolbar.Controls.Add(_processCountLabel);
        _processToolbar.Resize += (_, _) => PositionProcessToolbar();
        tab.Controls.Add(_processToolbar);

        _processGrid = new ProcessGrid
        {
            EmptyText = "Scanning processes...",
        };
        _processGrid.ClosePreferenceChanged += OnProcessClosePreferenceChanged;
        _processGrid.ProtectedCheckAttempted += OnProtectedCheckAttempted;
        tab.Controls.Add(_processGrid);

        var hint = new Label
        {
            Text = "Check an app to close it when Game Mode starts. Locked items are protected. Click a column title to sort.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        tab.Controls.Add(hint);

        tab.Resize += (_, _) =>
        {
            var width = tab.ClientSize.Width;
            var height = tab.ClientSize.Height;
            _processToolbar.SetBounds(0, 0, width, S(34));
            var hintHeight = S(26);
            var gridTop = S(42);
            _processGrid.SetBounds(0, gridTop, width, Math.Max(S(40), height - gridTop - hintHeight - S(4)));
            hint.SetBounds(0, Math.Max(0, height - hintHeight), width, hintHeight);
        };
        return tab;
    }

    private void PositionProcessToolbar()
    {
        if (_processToolbar == null || _processCountLabel == null || _refreshButton == null)
        {
            return;
        }

        var width = _processToolbar.ClientSize.Width;
        var height = _processToolbar.ClientSize.Height;
        _refreshButton.Location = new Point(Math.Max(0, width - _refreshButton.Width), Math.Max(0, (height - _refreshButton.Height) / 2));
        _processCountLabel.Location = new Point(
            Math.Max(0, _refreshButton.Left - S(12) - _processCountLabel.Width),
            Math.Max(0, (height - _processCountLabel.Height) / 2));
    }

    private Panel BuildAutoDetectTab()
    {
        var tab = new Panel { BackColor = Theme.Surface, Dock = DockStyle.Fill };

        var header = new Panel { BackColor = Theme.Surface };
        header.Controls.Add(new Label
        {
            Text = "Auto-Detect Game Mode",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(0, 0),
        });
        _autoDesc = new Label
        {
            Text = "Watch for your games automatically. Game Mode starts when one of these games launches, and Windows is restored when it closes. Games are always protected from being closed.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(0, 30),
            Size = new Size(560, 54),
        };
        header.Controls.Add(_autoDesc);
        _autoToggle = new ToggleSwitch
        {
            AccessibleName = "Auto-detect game mode",
        };
        _autoToggle.CheckedChanged += OnAutoDetectToggled;
        header.Controls.Add(_autoToggle);
        header.Resize += (_, _) =>
        {
            _autoToggle.Location = new Point(Math.Max(0, header.ClientSize.Width - _autoToggle.Width), 0);
            _autoDesc.Width = Math.Max(S(160), header.ClientSize.Width - _autoToggle.Width - S(16));
        };
        tab.Controls.Add(header);

        var section = new Label
        {
            Text = "YOUR GAME LIST",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        tab.Controls.Add(section);

        var listHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _gameList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Monitored games",
        };
        _gameList.SelectedIndexChanged += (_, _) =>
        {
            _removeGameButton.Enabled = _gameList.SelectedIndex >= 0;
            RefreshGameProfileUi();
        };
        listHost.Controls.Add(_gameList);
        _gameListHint = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Input,
            ForeColor = Theme.TextMuted,
            Font = Theme.Base,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "No games added yet. Add a game .exe below.",
        };
        listHost.Controls.Add(_gameListHint);
        _gameListHint.BringToFront();
        tab.Controls.Add(listHost);

        var addRow = new Panel { BackColor = Theme.Surface };
        _gameInput = new InputHost("Game executable, e.g. cs2.exe")
        {
            Location = new Point(0, 0),
            Size = new Size(240, 36),
        };
        _gameInput.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddGameFromInput();
            }
        };
        addRow.Controls.Add(_gameInput);
        _addGameButton = new AccentButton
        {
            Text = "Add game",
            Kind = ButtonKind.Primary,
            Size = new Size(100, 36),
            Location = new Point(248, 0),
        };
        _addGameButton.Click += (_, _) => AddGameFromInput();
        addRow.Controls.Add(_addGameButton);
        _findGamesButton = new AccentButton
        {
            Text = "Find installed games",
            Kind = ButtonKind.Secondary,
            Icon = GlyphKind.Radar,
            Size = new Size(170, 36),
            Location = new Point(356, 0),
            Font = Theme.SemiBoldSmall,
        };
        _findGamesButton.Click += async (_, _) => await FindInstalledGamesAsync();
        addRow.Controls.Add(_findGamesButton);
        _removeGameButton = new AccentButton
        {
            Text = "Remove selected",
            Kind = ButtonKind.Ghost,
            Size = new Size(136, 36),
            Enabled = false,
        };
        _removeGameButton.Click += (_, _) => RemoveSelectedGame();
        addRow.Controls.Add(_removeGameButton);
        addRow.Resize += (_, _) => _removeGameButton.Location = new Point(Math.Max(0, addRow.ClientSize.Width - _removeGameButton.Width), 0);
        tab.Controls.Add(addRow);

        _gameProfileLabel = new Label
        {
            Text = "PROFILE FOR THE SELECTED GAME",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        tab.Controls.Add(_gameProfileLabel);
        _gameProfileCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            Enabled = false,
            AccessibleName = "Profile for the selected game",
        };
        _gameProfileCombo.Items.AddRange(new object[]
        {
            "Use global settings",
            "Competitive (max FPS)",
            "Chill (keep Discord and browser)",
        });
        _gameProfileCombo.SelectedIndexChanged += OnGameProfileChanged;
        tab.Controls.Add(_gameProfileCombo);

        var hint = new Label
        {
            Text = "Tip: typing a full path is fine. The .exe ending is added for you if it is missing.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        tab.Controls.Add(hint);

        tab.Resize += (_, _) =>
        {
            var width = tab.ClientSize.Width;
            var height = tab.ClientSize.Height;
            header.SetBounds(0, 0, width, S(84));
            var listTop = S(116);
            section.SetBounds(0, S(88), width, S(22));
            var hintHeight = S(26);
            var addHeight = S(36);
            var profileHeight = S(34);
            hint.SetBounds(0, Math.Max(0, height - hintHeight), width, hintHeight);
            addRow.SetBounds(0, Math.Max(0, height - hintHeight - S(6) - addHeight), width, addHeight);
            var profileTop = Math.Max(listTop + S(40), addRow.Top - S(6) - profileHeight);
            _gameProfileLabel.SetBounds(0, profileTop, Math.Min(S(290), Math.Max(S(80), width - S(240))), S(28));
            _gameProfileCombo.SetBounds(Math.Min(S(300), Math.Max(S(0), width - S(220))), profileTop, Math.Min(S(220), Math.Max(S(100), width - S(300))), S(28));
            listHost.SetBounds(0, listTop, width, Math.Max(S(60), profileTop - S(6) - listTop));
        };
        return tab;
    }

    private Panel BuildWhitelistTab()
    {
        var tab = new Panel { BackColor = Theme.Surface, Dock = DockStyle.Fill };

        var header = new Panel { BackColor = Theme.Surface };
        header.Controls.Add(new Label
        {
            Text = "Protected whitelist",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(0, 0),
        });
        header.Controls.Add(new Label
        {
            Text = "Protected apps are never closed by Game Mode. Uncheck an app to allow it to be closed.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(0, 28),
        });
        tab.Controls.Add(header);

        // Left column: locked list.
        var left = new Panel { BackColor = Theme.Surface };
        var leftSection = new Label
        {
            Text = "ALWAYS PROTECTED (LOCKED)",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.BottomLeft,
        };
        left.Controls.Add(leftSection);
        var hardHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(10, 8, 4, 8),
        };
        _hardcodedView = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.TextSecondary,
            Font = Theme.Small,
            ReadOnly = true,
            DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            TabStop = false,
            ShortcutsEnabled = true,
        };
        hardHost.Controls.Add(_hardcodedView);
        left.Controls.Add(hardHost);
        left.Resize += (_, _) =>
        {
            var width = left.ClientSize.Width;
            var height = left.ClientSize.Height;
            leftSection.SetBounds(0, 0, width, S(24));
            hardHost.SetBounds(0, S(28), width, Math.Max(S(40), height - S(28)));
        };
        tab.Controls.Add(left);

        // Right column: user-editable list.
        var right = new Panel { BackColor = Theme.Surface };
        var rightSection = new Label
        {
            Text = "YOUR PROTECTED APPS",
            Font = Theme.Section,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.BottomLeft,
        };
        right.Controls.Add(rightSection);

        var userHost = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
        };
        _whitelistList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            CheckOnClick = true,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Your protected apps",
        };
        _whitelistList.ItemCheck += OnWhitelistItemCheck;
        _whitelistList.SelectedIndexChanged += (_, _) => _removeWhitelistButton.Enabled = _whitelistList.SelectedIndex >= 0;
        userHost.Controls.Add(_whitelistList);
        right.Controls.Add(userHost);

        var addRow = new Panel { BackColor = Theme.Surface };
        _whitelistInput = new InputHost("Add process, e.g. obs64.exe")
        {
            Location = new Point(0, 0),
            Size = new Size(210, 36),
        };
        _whitelistInput.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddWhitelistFromInput();
            }
        };
        addRow.Controls.Add(_whitelistInput);
        _addWhitelistButton = new AccentButton
        {
            Text = "Add",
            Kind = ButtonKind.Primary,
            Size = new Size(70, 36),
            Location = new Point(220, 0),
        };
        _addWhitelistButton.Click += (_, _) => AddWhitelistFromInput();
        addRow.Controls.Add(_addWhitelistButton);
        right.Controls.Add(addRow);

        var removeRow = new Panel { BackColor = Theme.Surface };
        _removeWhitelistButton = new AccentButton
        {
            Text = "Remove selected",
            Kind = ButtonKind.Ghost,
            Size = new Size(140, 34),
            Enabled = false,
            Location = new Point(0, 0),
        };
        _removeWhitelistButton.Click += (_, _) => RemoveSelectedWhitelist();
        removeRow.Controls.Add(_removeWhitelistButton);
        right.Controls.Add(removeRow);

        var hint = new Label
        {
            Text = "Steam, Epic and Discord are protected by default. Uncheck one to allow Game Mode to close it.",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Surface,
            AutoSize = false,
            TextAlign = ContentAlignment.TopLeft,
        };
        right.Controls.Add(hint);

        right.Resize += (_, _) =>
        {
            var width = right.ClientSize.Width;
            var height = right.ClientSize.Height;
            rightSection.SetBounds(0, 0, width, S(24));
            var hintHeight = S(40);
            var removeHeight = S(34);
            var addHeight = S(36);
            hint.SetBounds(0, Math.Max(0, height - hintHeight), width, hintHeight);
            removeRow.SetBounds(0, Math.Max(0, height - hintHeight - S(2) - removeHeight), width, removeHeight);
            addRow.SetBounds(0, Math.Max(0, removeRow.Top - S(6) - addHeight), width, addHeight);
            var top = S(28);
            userHost.SetBounds(0, top, width, Math.Max(S(40), addRow.Top - S(8) - top));
        };
        tab.Controls.Add(right);

        tab.Resize += (_, _) =>
        {
            var width = tab.ClientSize.Width;
            var height = tab.ClientSize.Height;
            header.SetBounds(0, 0, width, S(56));
            var top = S(64);
            var columnWidth = Math.Max(S(160), (width - S(20)) / 2);
            var columnHeight = Math.Max(S(80), height - top);
            left.SetBounds(0, top, columnWidth, columnHeight);
            right.SetBounds(columnWidth + S(20), top, Math.Max(S(160), width - columnWidth - S(20)), columnHeight);
        };

        PopulateHardcodedWhitelist();
        return tab;
    }

    private void PopulateHardcodedWhitelist()
    {
        _hardcodedView.ReadOnly = false;
        _hardcodedView.Clear();
        var first = true;
        foreach (var group in WhitelistPolicy.HardcodedGroups)
        {
            if (!first)
            {
                _hardcodedView.AppendText(Environment.NewLine);
            }

            first = false;
            AppendHardcodedText($"{group.Title.ToUpperInvariant()}  \u00b7  {group.Names.Count} processes{Environment.NewLine}", Theme.SemiBoldSmall, Theme.AccentHover);
            AppendHardcodedText(group.Description + Environment.NewLine, Theme.Small, Theme.TextMuted);
            AppendHardcodedText(string.Join(", ", group.Names) + Environment.NewLine, Theme.Small, Theme.TextSecondary);
        }

        AppendHardcodedText(Environment.NewLine + "GameOptimizer.exe (this app) is always protected too.", Theme.Small, Theme.TextMuted);
        _hardcodedView.ReadOnly = true;
        _hardcodedView.SelectionStart = 0;
        _hardcodedView.SelectionLength = 0;
    }

    private void AppendHardcodedText(string text, Font font, Color color)
    {
        _hardcodedView.SelectionStart = _hardcodedView.TextLength;
        _hardcodedView.SelectionLength = 0;
        _hardcodedView.SelectionFont = font;
        _hardcodedView.SelectionColor = color;
        _hardcodedView.AppendText(text);
    }
}
