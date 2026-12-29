using GameOptimizer.Core;

namespace GameOptimizer.UI;

/// <summary>Shows the games found on the PC in Steam, Epic and picked folders. The user checks the ones to watch.</summary>
internal sealed class GameFinderDialog : Form
{
    private readonly CheckedListBox _list;
    private readonly Label _status;
    private readonly List<FoundGame> _games = new();
    private readonly HashSet<string> _alreadyAdded;

    public List<string> SelectedGames { get; } = new();

    public GameFinderDialog(IReadOnlyList<FoundGame> found, IEnumerable<string> alreadyAdded, Icon? icon)
    {
        Text = "Find installed games";
        Icon = icon;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 460);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = Theme.Base;
        _alreadyAdded = new HashSet<string>(alreadyAdded, StringComparer.OrdinalIgnoreCase);

        var title = new Label
        {
            Text = "Installed games found",
            Font = Theme.Heading,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 14),
        };
        Controls.Add(title);

        var hint = new Label
        {
            Text = "Check the games Game Optimizer should watch. You can type a game name by hand on the Auto-Detect page too.",
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            Location = new Point(18, 40),
            Size = new Size(524, 32),
        };
        Controls.Add(hint);

        var host = new RoundedPanel
        {
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 8,
            Padding = new Padding(6),
            Location = new Point(18, 78),
            Size = new Size(524, 316),
        };
        _list = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            CheckOnClick = true,
            IntegralHeight = false,
            HorizontalScrollbar = false,
            AccessibleName = "Found games",
        };
        host.Controls.Add(_list);
        Controls.Add(host);

        _status = new Label
        {
            Text = string.Empty,
            Font = Theme.Small,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Surface,
            AutoSize = false,
            AutoEllipsis = true,
            Location = new Point(18, 402),
            Size = new Size(330, 42),
        };
        Controls.Add(_status);

        var addFolder = new AccentButton
        {
            Text = "Add folder...",
            Kind = ButtonKind.Ghost,
            Font = Theme.SemiBoldSmall,
            Location = new Point(352, 406),
            Size = new Size(96, 34),
        };
        addFolder.Click += OnAddFolderClick;
        Controls.Add(addFolder);

        var ok = new AccentButton
        {
            Text = "Add checked",
            Kind = ButtonKind.Primary,
            Font = Theme.SemiBoldSmall,
            Location = new Point(454, 406),
            Size = new Size(88, 34),
        };
        ok.Click += (_, _) =>
        {
            SelectedGames.Clear();
            foreach (var game in _games)
            {
                var index = _list.Items.IndexOf(Display(game));
                if (index >= 0 && _list.GetItemChecked(index) && !game.AlreadyAdded)
                {
                    SelectedGames.Add(game.ExeName);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(ok);

        var cancel = new AccentButton
        {
            Text = "Cancel",
            Kind = ButtonKind.Secondary,
            Font = Theme.SemiBoldSmall,
            Location = new Point(454, 14),
            Size = new Size(88, 30),
        };
        cancel.Click += (_, _) => Close();
        Controls.Add(cancel);

        foreach (var game in found)
        {
            AddGame(game);
        }

        _status.Text = _games.Count == 0
            ? "No games were found. Use Add folder... or type the game .exe name on the Auto-Detect page."
            : $"{_games.Count} game(s) found. Already added games are marked.";
    }

    private void AddGame(FoundGame game)
    {
        if (_games.Any(g => string.Equals(g.ExeName, game.ExeName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var added = _alreadyAdded.Contains(game.ExeName);
        _games.Add(game with { AlreadyAdded = added });
        var index = _list.Items.Add(Display(game with { AlreadyAdded = added }));
        _list.SetItemChecked(index, !added);
    }

    private static string Display(FoundGame game)
    {
        return $"{game.DisplayName}  ({game.ExeName})  \u00b7  {game.Source}" + (game.AlreadyAdded ? "  \u00b7  already added" : string.Empty);
    }

    private void OnAddFolderClick(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Pick the folder with the game .exe file",
            UseDescriptionForTitle = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var folder = dialog.SelectedPath;
        var exe = GameLibraryScanner.FindLikelyExe(folder, Path.GetFileName(folder.TrimEnd('\\', '/')));
        if (exe == null)
        {
            _status.Text = "No game .exe was found in that folder.";
            return;
        }

        AddGame(new FoundGame(Path.GetFileName(exe).ToLowerInvariant(), Path.GetFileName(folder.TrimEnd('\\', '/')), folder, "Folder"));
        _status.Text = $"Added {Path.GetFileName(exe)} to the list. Check it, then click Add checked.";
    }
}
