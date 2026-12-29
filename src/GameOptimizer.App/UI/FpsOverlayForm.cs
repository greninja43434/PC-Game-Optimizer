using System.Drawing.Drawing2D;

namespace GameOptimizer.UI;

/// <summary>Small always-on-top FPS counter. It is a plain window with a label: it never touches the game process.</summary>
internal sealed class FpsOverlayForm : Form
{
    private readonly Label _label;
    private bool _dragging;
    private Point _dragOffset;
    private bool _positioned;

    public FpsOverlayForm()
    {
        Text = "Game Optimizer FPS";
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(126, 42);
        BackColor = Theme.LogBack;
        Opacity = 0.92;
        Cursor = Cursors.SizeAll;

        _label = new Label
        {
            Dock = DockStyle.Fill,
            Text = "\u2014 FPS",
            Font = Theme.SemiBold,
            ForeColor = Theme.Accent,
            BackColor = Theme.LogBack,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.SizeAll,
        };
        _label.MouseDown += OnDragStart;
        _label.MouseMove += OnDragMove;
        _label.MouseUp += (_, _) => _dragging = false;
        Controls.Add(_label);

        MouseDown += OnDragStart;
        MouseMove += OnDragMove;
        MouseUp += (_, _) => _dragging = false;
        Resize += (_, _) => ApplyShape();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 | 0x08000000; // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyShape();
        if (!_positioned)
        {
            _positioned = true;
            var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
            Location = new Point(area.Right - Width - 24, area.Top + 24);
        }
    }

    public void SetFps(double? fps)
    {
        var text = fps.HasValue ? $"{fps.Value:0} FPS" : "\u2014 FPS";
        if (_label.Text != text)
        {
            _label.Text = text;
        }
    }

    private void ApplyShape()
    {
        if (Width <= 1 || Height <= 1)
        {
            return;
        }

        using var path = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), 10f * DeviceDpi / 96f);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    private void OnDragStart(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = true;
        _dragOffset = e.Location;
        if (sender == _label)
        {
            _dragOffset = new Point(e.X + _label.Left, e.Y + _label.Top);
        }
    }

    private void OnDragMove(object? sender, MouseEventArgs e)
    {
        if (_dragging)
        {
            var screen = PointToScreen(e.Location);
            Location = new Point(screen.X - _dragOffset.X, screen.Y - _dragOffset.Y);
        }
    }
}
