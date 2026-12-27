using System.Drawing.Drawing2D;

namespace GameOptimizer.UI;

/// <summary>Card / container with rounded corners and a subtle border.</summary>
internal class RoundedPanel : Panel
{
    private Color _fillColor = Theme.Surface;
    private int _radius = 14;

    public Color FillColor
    {
        get => _fillColor;
        set
        {
            _fillColor = value;
            BackColor = value;
            Invalidate();
        }
    }

    public Color BorderColor { get; set; } = Theme.Border;

    public int Radius
    {
        get => _radius;
        set
        {
            _radius = value;
            Invalidate();
        }
    }

    public bool ShowBorder { get; set; } = true;

    public RoundedPanel()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        BackColor = _fillColor;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        if (Width <= 1 || Height <= 1)
        {
            return;
        }

        var scale = DeviceDpi / 96f;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = Theme.RoundedRect(rect, Radius * scale);
        using var fill = new SolidBrush(FillColor);
        g.FillPath(fill, path);
        if (ShowBorder)
        {
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>Panel with an optional thin top or bottom line, used for the header and log bar.</summary>
internal sealed class LinePanel : Panel
{
    public Color LineColor { get; set; } = Theme.Border;
    public bool TopLine { get; set; }
    public bool BottomLine { get; set; }

    public LinePanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Bg;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(LineColor, 1f);
        if (TopLine)
        {
            e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }

        if (BottomLine)
        {
            e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }
}

internal enum ButtonKind
{
    Primary,
    Secondary,
    Ghost,
    Neutral,
    Success,
}

/// <summary>Owner-drawn rounded button with hover and pressed states.</summary>
internal sealed class AccentButton : Button
{
    private bool _hover;
    private bool _pressed;
    private ButtonKind _kind = ButtonKind.Primary;

    public ButtonKind Kind
    {
        get => _kind;
        set
        {
            if (_kind == value)
            {
                return;
            }

            _kind = value;
            Invalidate();
        }
    }

    public int CornerRadius { get; set; } = 9;

    public AccentButton()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Font = Theme.Button;
        Height = 38;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        if (Width <= 1 || Height <= 1)
        {
            return;
        }

        var (normal, hover, pressed, text, border) = ResolveColors();
        var background = !Enabled ? Theme.SurfaceAlt : _pressed ? pressed : _hover ? hover : normal;
        var foreground = Enabled ? text : Theme.TextMuted;

        var scale = DeviceDpi / 96f;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = Theme.RoundedRect(rect, CornerRadius * scale);
        if (background != Color.Empty)
        {
            using var brush = new SolidBrush(background);
            g.FillPath(brush, path);
        }

        var borderColor = Enabled ? border : (normal == Color.Empty ? Color.Empty : Theme.Border);
        if (borderColor != Color.Empty)
        {
            using var pen = new Pen(borderColor, 1f);
            g.DrawPath(pen, path);
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            var focusRect = RectangleF.Inflate(rect, -3.5f * scale, -3.5f * scale);
            using var focusPath = Theme.RoundedRect(focusRect, Math.Max(2f, (CornerRadius - 3) * scale));
            using var focusPen = new Pen(Color.FromArgb(170, Theme.Accent), 1.2f) { DashStyle = DashStyle.Dot };
            g.DrawPath(focusPen, focusPath);
        }

        var textRect = new Rectangle((int)(4 * scale), 0, Math.Max(0, Width - (int)(8 * scale)), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private (Color Normal, Color Hover, Color Pressed, Color Text, Color Border) ResolveColors()
    {
        return Kind switch
        {
            ButtonKind.Primary => (Theme.Accent, Theme.AccentHover, Theme.AccentPressed, Color.White, Color.Empty),
            ButtonKind.Success => (Theme.SuccessDark, Color.FromArgb(0x24, 0xA3, 0x78), Color.FromArgb(0x18, 0x7A, 0x57), Color.White, Color.Empty),
            ButtonKind.Neutral => (Color.FromArgb(0x2A, 0x32, 0x44), Color.FromArgb(0x35, 0x40, 0x5A), Color.FromArgb(0x23, 0x2A, 0x3A), Theme.Text, Color.FromArgb(0x3A, 0x45, 0x60)),
            ButtonKind.Secondary => (Theme.SurfaceAlt, Theme.SurfaceHover, Color.FromArgb(0x26, 0x2D, 0x3C), Theme.Text, Theme.Border),
            _ => (Color.Empty, Theme.SurfaceAlt, Theme.SurfaceHover, Theme.TextSecondary, Color.Empty),
        };
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }

        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Invalidate();
        base.OnEnabledChanged(e);
    }
}

/// <summary>Checkbox drawn in the app's dark style.</summary>
internal sealed class DarkCheckBox : Control
{
    private bool _checked;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
            {
                return;
            }

            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public DarkCheckBox(string text)
    {
        Text = text;
        Font = Theme.Base;
        ForeColor = Theme.TextSecondary;
        AccessibleName = text;
        AccessibleRole = AccessibleRole.CheckButton;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        Height = 24;
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var scale = DeviceDpi / 96f;
        var box = 16f * scale;
        var bx = 1f * scale;
        var by = (Height - box) / 2f;
        var rect = new RectangleF(bx, by, box, box);
        using var path = Theme.RoundedRect(rect, 4f * scale);

        if (_checked)
        {
            using var fill = new SolidBrush(Enabled ? Theme.Accent : Theme.TextMuted);
            g.FillPath(fill, path);
            using var tick = new Pen(Color.White, 1.9f * scale)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            g.DrawLines(tick, new[]
            {
                new PointF(bx + 4.0f * scale, by + 8.2f * scale),
                new PointF(bx + 6.8f * scale, by + 11.0f * scale),
                new PointF(bx + 12.0f * scale, by + 5.2f * scale),
            });
        }
        else
        {
            using var fill = new SolidBrush(Theme.Input);
            g.FillPath(fill, path);
            var border = Enabled ? (_hover ? Theme.TextSecondary : Color.FromArgb(0x4C, 0x58, 0x6E)) : Theme.Border;
            using var pen = new Pen(border, 1.4f * scale);
            g.DrawPath(pen, path);
        }

        var textX = (int)(box + 9f * scale);
        var textRect = new Rectangle(textX, 0, Math.Max(0, Width - textX), Height);
        var textColor = !Enabled ? Theme.TextMuted : (_checked || _hover ? Theme.Text : Theme.TextSecondary);
        TextRenderer.DrawText(g, Text, Font, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

        if (Focused && ShowFocusCues && Enabled)
        {
            using var focusPen = new Pen(Color.FromArgb(140, Theme.Accent), 1.2f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(focusPen, 0.5f, 0.5f, Width - 1f, Height - 1f);
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Checked = !Checked;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return (keyData & Keys.KeyCode) is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    }
}

/// <summary>Pill-shaped toggle switch.</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked;

    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
            {
                return;
            }

            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        Size = new Size(46, 24);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.CheckButton;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var scale = DeviceDpi / 96f;
        var track = new RectangleF(1f * scale, 2f * scale, Width - 2f * scale, Height - 4f * scale);
        var radius = track.Height / 2f;
        using (var path = Theme.RoundedRect(track, radius))
        {
            var trackColor = !Enabled ? Theme.Border : (_checked ? Theme.Accent : Color.FromArgb(0x34, 0x3D, 0x51));
            using var brush = new SolidBrush(trackColor);
            g.FillPath(brush, path);
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            using var focusPath = Theme.RoundedRect(RectangleF.Inflate(track, 2f * scale, 2f * scale), radius + 2f * scale);
            using var focusPen = new Pen(Color.FromArgb(170, Theme.Accent), 1.4f);
            g.DrawPath(focusPen, focusPath);
        }

        var knobSize = track.Height - 6f * scale;
        var knobX = _checked ? track.Right - knobSize - 3f * scale : track.Left + 3f * scale;
        var knob = new RectangleF(knobX, track.Top + 3f * scale, knobSize, knobSize);
        using var knobBrush = new SolidBrush(!Enabled ? Theme.TextMuted : (_checked ? Color.White : Color.FromArgb(0xC6, 0xCF, 0xDE)));
        g.FillEllipse(knobBrush, knob);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Checked = !Checked;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return (keyData & Keys.KeyCode) is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    }
}

/// <summary>Small header card that shows a live value such as CPU percentage or the power plan.</summary>
internal sealed class StatCard : Control
{
    public string Title { get; }
    public string Value { get; private set; } = "\u2014";
    public Color AccentColor { get; }

    public StatCard(string title, Color accentColor, int width)
    {
        Title = title;
        AccentColor = accentColor;
        Size = new Size(width, 64);
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        TabStop = false;
    }

    public void SetValue(string value)
    {
        if (Value == value)
        {
            return;
        }

        Value = value;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        if (Width <= 1 || Height <= 1)
        {
            return;
        }

        var scale = DeviceDpi / 96f;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = Theme.RoundedRect(rect, 10f * scale);
        using (var fill = new SolidBrush(Theme.Surface))
        {
            g.FillPath(fill, path);
        }

        using (var pen = new Pen(Theme.Border, 1f))
        {
            g.DrawPath(pen, path);
        }

        using (var dot = new SolidBrush(AccentColor))
        {
            g.FillEllipse(dot, 12f * scale, 14f * scale, 6f * scale, 6f * scale);
        }

        var titleRect = new Rectangle((int)(23f * scale), (int)(9f * scale), Math.Max(0, Width - (int)(32f * scale)), (int)(18f * scale));
        TextRenderer.DrawText(g, Title.ToUpperInvariant(), Theme.StatLabel, titleRect, Theme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        var valueRect = new Rectangle((int)(12f * scale), (int)(28f * scale), Math.Max(0, Width - (int)(24f * scale)), Math.Max(0, Height - (int)(34f * scale)));
        TextRenderer.DrawText(g, Value, Theme.StatValue, valueRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Rounded status badge, for example "GAME MODE ACTIVE".</summary>
internal sealed class StatusPill : Control
{
    private Color _fill = Theme.SurfaceAlt;
    private Color _foreground = Theme.TextMuted;
    private Color _dot = Theme.TextMuted;

    public StatusPill(string text)
    {
        Text = text;
        Font = Theme.StatLabel;
        Height = 24;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
            true);
        TabStop = false;
        AutoSizeToText();
    }

    public void SetStatus(string text, Color fill, Color foreground, Color dot)
    {
        Text = text;
        _fill = fill;
        _foreground = foreground;
        _dot = dot;
        AutoSizeToText();
        Invalidate();
    }

    private void AutoSizeToText()
    {
        var textWidth = TextRenderer.MeasureText(Text, Font).Width;
        Width = (int)(24 * DeviceDpi / 96f) + textWidth;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        if (Width <= 1 || Height <= 1)
        {
            return;
        }

        var scale = DeviceDpi / 96f;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = Theme.RoundedRect(rect, Height / 2f))
        {
            using var brush = new SolidBrush(_fill);
            g.FillPath(brush, path);
        }

        var dotSize = 6f * scale;
        using (var dot = new SolidBrush(_dot))
        {
            g.FillEllipse(dot, 11f * scale, (Height - dotSize) / 2f, dotSize, dotSize);
        }

        var textRect = new Rectangle((int)(21f * scale), 0, Math.Max(0, Width - (int)(27f * scale)), Height);
        TextRenderer.DrawText(g, Text, Font, textRect, _foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Tab button with an accent underline when selected.</summary>
internal sealed class NavTabButton : Control
{
    private bool _selected;
    private bool _hover;

    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
            {
                return;
            }

            _selected = value;
            Invalidate();
        }
    }

    public NavTabButton(string text)
    {
        Text = text;
        Font = Theme.SemiBold;
        Height = 38;
        Width = TextRenderer.MeasureText(text, Font).Width + 34;
        Margin = new Padding(0, 0, 4, 0);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTab;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var scale = DeviceDpi / 96f;
        var textColor = _selected || _hover ? Theme.Text : Theme.TextSecondary;
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        if (_selected)
        {
            var bar = new RectangleF(12f * scale, Height - 4f * scale, Width - 24f * scale, 3f * scale);
            using var path = Theme.RoundedRect(bar, 1.5f * scale);
            using var brush = new SolidBrush(Theme.Accent);
            g.FillPath(brush, path);
        }
        else if (_hover)
        {
            var bar = new RectangleF(18f * scale, Height - 4f * scale, Width - 36f * scale, 2f * scale);
            using var path = Theme.RoundedRect(bar, 1f * scale);
            using var brush = new SolidBrush(Theme.Border);
            g.FillPath(brush, path);
        }

        if (Focused && ShowFocusCues)
        {
            using var focusPen = new Pen(Color.FromArgb(130, Theme.Accent), 1f) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(focusPen, 2f, 2f, Width - 5f, Height - 7f);
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            OnClick(EventArgs.Empty);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return (keyData & Keys.KeyCode) is Keys.Space or Keys.Enter || base.IsInputKey(keyData);
    }
}

/// <summary>Rounded text box host with a placeholder.</summary>
internal sealed class InputHost : RoundedPanel
{
    public TextBox Box { get; }

    public InputHost(string placeholder)
    {
        FillColor = Theme.Input;
        BorderColor = Theme.Border;
        Radius = 8;
        ShowBorder = true;
        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Input,
            ForeColor = Theme.Text,
            Font = Theme.Base,
            PlaceholderText = placeholder,
            AccessibleName = placeholder,
        };
        Controls.Add(Box);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var scale = DeviceDpi / 96f;
        var pad = (int)Math.Round(10 * scale);
        var height = Box.PreferredHeight;
        Box.SetBounds(pad, Math.Max(1, (ClientSize.Height - height) / 2), Math.Max(10, ClientSize.Width - pad * 2), height);
    }
}
