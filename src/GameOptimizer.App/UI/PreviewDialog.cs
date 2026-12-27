using GameOptimizer.Core;

namespace GameOptimizer.UI;

/// <summary>Dry-run preview. Lists exactly what Game Mode will change before anything is touched.</summary>
internal sealed class PreviewDialog : Form
{
    private readonly PreviewPlan _plan;
    private RichTextBox _previewBox = null!;

    public PreviewDialog(PreviewPlan plan, Icon? icon)
    {
        _plan = plan;
        Text = "Game Mode Preview";
        Icon = icon;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(640, 590);
        MinimumSize = new Size(540, 440);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Base;
        DoubleBuffered = true;

        BuildUi();
        BuildContent();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowsThemeInterop.TryEnableDarkTitleBar(Handle);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        var maxWidth = Math.Max(480, area.Width - 40);
        var maxHeight = Math.Max(400, area.Height - 40);
        if (Width > maxWidth || Height > maxHeight)
        {
            Size = new Size(Math.Min(Width, maxWidth), Math.Min(Height, maxHeight));
        }
    }

    private void BuildUi()
    {
        var title = new Label
        {
            Text = "Game Mode Preview",
            Font = Theme.Title,
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            AutoSize = true,
            Location = new Point(24, 18),
        };
        Controls.Add(title);

        var subtitle = new Label
        {
            Text = "Dry run: nothing has been changed yet. Review the plan, then choose Start Game Mode or Close.",
            Font = Theme.Base,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Bg,
            AutoSize = false,
            Location = new Point(24, 50),
            Size = new Size(592, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        Controls.Add(subtitle);

        var host = new RoundedPanel
        {
            Location = new Point(24, 96),
            Size = new Size(592, 416),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            FillColor = Theme.Surface,
            BorderColor = Theme.Border,
            Radius = 12,
            Padding = new Padding(14, 12, 8, 12),
        };
        Controls.Add(host);

        _previewBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            ReadOnly = true,
            DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            TabStop = false,
            ShortcutsEnabled = true,
        };
        host.Controls.Add(_previewBox);

        var closeButton = new AccentButton
        {
            Text = "Close",
            Kind = ButtonKind.Secondary,
            Size = new Size(96, 38),
            Location = new Point(346, 528),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };
        closeButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(closeButton);
        CancelButton = closeButton;

        var startButton = new AccentButton
        {
            Text = "Start Game Mode",
            Kind = ButtonKind.Primary,
            Size = new Size(164, 38),
            Location = new Point(452, 528),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };
        startButton.Click += (_, _) =>
        {
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(startButton);
    }

    private void BuildContent()
    {
        _previewBox.ReadOnly = false;
        _previewBox.Clear();

        AddHeading("POWER PLAN");
        if (_plan.TargetPowerPlanName == null)
        {
            AddLine($"No High Performance or Ultimate Performance plan is available. Keeping {_plan.CurrentPowerPlanName}.", Theme.Warning);
        }
        else if (_plan.PowerPlanWillSwitch)
        {
            AddLine($"{_plan.CurrentPowerPlanName}  \u2192  {_plan.TargetPowerPlanName}", Theme.Text, bold: true);
        }
        else
        {
            AddLine($"Already using {_plan.TargetPowerPlanName}. No change needed.", Theme.TextSecondary);
        }

        AddSpacer();

        AddHeading($"SERVICES TO PAUSE ({_plan.ServicesToPause.Count})");
        if (_plan.ServicesToPause.Count == 0)
        {
            AddLine("No running background services need to be paused.", Theme.TextSecondary);
        }
        else
        {
            foreach (var service in _plan.ServicesToPause)
            {
                AddBullet($"{service.DisplayName}  ({service.Name})");
            }
        }

        AddSpacer();

        AddHeading($"APPS TO CLOSE ({_plan.AppsToClose.Count})");
        if (_plan.AppsToClose.Count == 0)
        {
            AddLine("None of the apps you selected for closing are running.", Theme.TextSecondary);
        }
        else
        {
            foreach (var app in _plan.AppsToClose)
            {
                AddBullet($"{app.ExeName}  \u00d7 {app.Instances}  ({app.RamMb:N0} MB)");
            }
        }

        if (_plan.ProtectedSkippedApps.Count > 0)
        {
            AddLine("Skipped because they are protected: " + string.Join(", ", _plan.ProtectedSkippedApps), Theme.TextMuted);
        }

        AddSpacer();

        AddHeading("MEMORY");
        AddBullet($"Working sets of up to {_plan.ProcessesToTrim} background processes will be trimmed after the apps close, and the standby memory list will be cleared.");
        AddSpacer();
        AddLine("Extra steps follow the Boost tab: game priority and timer, mouse acceleration, game graphics, network priority, cloud sync, Defender scans and lower priority apps.", Theme.TextMuted);
        AddSpacer();
        AddLine("Restore puts the power plan, paused services and Boost changes back the way they were. Closed apps are not reopened.", Theme.TextMuted);

        _previewBox.ReadOnly = true;
        _previewBox.SelectionStart = 0;
        _previewBox.SelectionLength = 0;
        _previewBox.ScrollToCaret();
    }

    private void AddHeading(string text)
    {
        Append(text + Environment.NewLine, Theme.SemiBoldSmall, Theme.AccentHover);
    }

    private void AddLine(string text, Color color, bool bold = false)
    {
        Append(text + Environment.NewLine, bold ? Theme.SemiBold : Theme.Base, color);
    }

    private void AddBullet(string text)
    {
        Append("\u2022  " + text + Environment.NewLine, Theme.Base, Theme.Text);
    }

    private void AddSpacer()
    {
        Append(Environment.NewLine, Theme.Small, Theme.TextMuted);
    }

    private void Append(string text, Font font, Color color)
    {
        _previewBox.SelectionStart = _previewBox.TextLength;
        _previewBox.SelectionLength = 0;
        _previewBox.SelectionFont = font;
        _previewBox.SelectionColor = color;
        _previewBox.AppendText(text);
    }
}
