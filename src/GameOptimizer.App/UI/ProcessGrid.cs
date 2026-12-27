using System.Drawing.Drawing2D;

namespace GameOptimizer.UI;

internal sealed class ProcessRow
{
    public int Pid { get; init; }
    public string Name { get; init; } = string.Empty;
    public double RamMb { get; init; }
    public double CpuPercent { get; init; }
    public bool Checked { get; set; }
    public bool IsProtected { get; init; }
    public string Status { get; init; } = string.Empty;
    public string ProtectedReason { get; init; } = string.Empty;

    /// <summary>Small 16 x 16 icon of the executable, or null when it cannot be read.</summary>
    public Bitmap? Icon { get; init; }
}

internal enum ProcessSortColumn
{
    Name,
    Ram,
    Cpu,
    Status,
}

/// <summary>Owner-drawn, sortable process table. Draws only visible rows, so refreshes stay cheap.</summary>
internal sealed class ProcessGrid : Control
{
    private sealed class Columns
    {
        public int CheckW;
        public int NameX;
        public int NameW;
        public int RamX;
        public int RamW;
        public int CpuX;
        public int CpuW;
        public int StatusX;
        public int StatusW;
    }

    private readonly List<ProcessRow> _view = new();
    private ProcessSortColumn _sortColumn = ProcessSortColumn.Ram;
    private bool _sortAscending;
    private int _scrollOffset;
    private int _hoverRow = -1;
    private ProcessSortColumn? _hoverHeader;
    private bool _draggingThumb;
    private int _dragGrabOffset;

    public event Action<string, bool>? ClosePreferenceChanged;
    public event Action<ProcessRow>? ProtectedCheckAttempted;

    public string EmptyText { get; set; } = "No processes to show.";

    public ProcessGrid()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        TabStop = true;
        Font = Theme.Base;
        BackColor = Theme.Surface;
        AccessibleName = "Running processes";
    }

    private float UiScale => DeviceDpi / 96f;
    private int Px(float value) => (int)Math.Round(value * UiScale);
    private int HeaderHeight => Px(36);
    private int RowHeight => Px(34);

    public void SetRows(IEnumerable<ProcessRow> rows)
    {
        _view.Clear();
        _view.AddRange(rows);
        ApplySort();
        ClampScroll();
        Invalidate();
    }

    private void ApplySort()
    {
        _view.Sort((a, b) =>
        {
            int result = _sortColumn switch
            {
                ProcessSortColumn.Name => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase),
                ProcessSortColumn.Ram => a.RamMb.CompareTo(b.RamMb),
                ProcessSortColumn.Cpu => a.CpuPercent.CompareTo(b.CpuPercent),
                ProcessSortColumn.Status => string.Compare(a.Status, b.Status, StringComparison.OrdinalIgnoreCase),
                _ => 0,
            };
            if (result == 0 && _sortColumn != ProcessSortColumn.Name)
            {
                result = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            }

            if (result == 0)
            {
                result = a.Pid.CompareTo(b.Pid);
            }

            return _sortAscending ? result : -result;
        });
    }

    private (int BarWidth, int MaxScroll, bool HasScroll) GetScrollInfo()
    {
        int viewHeight = Math.Max(1, Height - HeaderHeight);
        int maxScroll = Math.Max(0, _view.Count * RowHeight - viewHeight);
        return (maxScroll > 0 ? Px(10) : 0, maxScroll, maxScroll > 0);
    }

    private Columns GetColumns(int available)
    {
        // Fixed-width number columns and a compact STATUS column keep the gap between CPU (%) and STATUS small.
        int checkW = Px(44);
        int ramW = Px(94);
        int cpuW = Px(74);
        int remaining = Math.Max(0, available - checkW - ramW - cpuW);
        int statusW = Math.Min(Px(186), Math.Max(0, remaining - Px(120)));
        int nameW = Math.Max(0, remaining - statusW);
        return new Columns
        {
            CheckW = checkW,
            NameX = checkW,
            NameW = nameW,
            RamX = checkW + nameW,
            RamW = ramW,
            CpuX = checkW + nameW + ramW,
            CpuW = cpuW,
            StatusX = checkW + nameW + ramW + cpuW,
            StatusW = statusW,
        };
    }

    private Rectangle GetTrackRect()
    {
        int w = Px(6);
        int top = HeaderHeight + Px(6);
        return new Rectangle(Width - w - Px(3), top, w, Math.Max(Px(20), Height - top - Px(6)));
    }

    private Rectangle GetThumbRect(Rectangle track, int maxScroll)
    {
        int viewHeight = Math.Max(1, Height - HeaderHeight);
        int total = Math.Max(1, _view.Count * RowHeight);
        int thumbHeight = Math.Min(track.Height, Math.Max(Px(28), (int)(track.Height * (viewHeight / (float)total))));
        int range = Math.Max(0, track.Height - thumbHeight);
        float ratio = maxScroll <= 0 ? 0f : Math.Clamp(_scrollOffset / (float)maxScroll, 0f, 1f);
        return new Rectangle(track.X, track.Y + (int)(range * ratio), track.Width, thumbHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Surface);

        var (barWidth, maxScroll, hasScroll) = GetScrollInfo();
        var cols = GetColumns(Math.Max(0, Width - barWidth));
        int headerHeight = HeaderHeight;
        int rowHeight = RowHeight;

        using (var headerBrush = new SolidBrush(Theme.Header))
        {
            g.FillRectangle(headerBrush, 0, 0, Width, headerHeight);
        }

        DrawHeader(g, cols);

        if (_view.Count == 0)
        {
            var textRect = new Rectangle(Px(14), headerHeight, Math.Max(0, Width - Px(28)), Math.Max(0, Height - headerHeight));
            TextRenderer.DrawText(g, EmptyText, Theme.Base, textRect, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
        else
        {
            int first = Math.Max(0, _scrollOffset / rowHeight);
            int y = headerHeight - (_scrollOffset % rowHeight);
            for (int i = first; i < _view.Count && y < Height; i++, y += rowHeight)
            {
                if (y + rowHeight <= headerHeight)
                {
                    continue;
                }

                DrawRow(g, cols, _view[i], i, y, rowHeight);
            }
        }

        if (hasScroll)
        {
            var track = GetTrackRect();
            var thumb = GetThumbRect(track, maxScroll);
            using (var trackPath = Theme.RoundedRect(track, track.Width / 2f))
            using (var trackBrush = new SolidBrush(Color.FromArgb(0x17, 0x1C, 0x26)))
            {
                g.FillPath(trackBrush, trackPath);
            }

            using var thumbPath = Theme.RoundedRect(thumb, thumb.Width / 2f);
            using var thumbBrush = new SolidBrush(_draggingThumb ? Theme.Accent : Color.FromArgb(0x3C, 0x47, 0x5C));
            g.FillPath(thumbBrush, thumbPath);
        }

        using var line = new Pen(Theme.Border, 1f);
        g.DrawLine(line, 0, headerHeight - 1, Width, headerHeight - 1);
    }

    private void DrawHeader(Graphics g, Columns cols)
    {
        int pad = Px(10);

        TextRenderer.DrawText(g, "CLOSE", Theme.Section, new Rectangle(0, 0, cols.CheckW, HeaderHeight), Theme.TextMuted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        DrawHeaderCell(g, ProcessSortColumn.Name, "PROCESS", cols.NameX + pad, cols.NameW - pad * 2, false);
        DrawHeaderCell(g, ProcessSortColumn.Ram, "RAM (MB)", cols.RamX, cols.RamW - pad, true);
        DrawHeaderCell(g, ProcessSortColumn.Cpu, "CPU (%)", cols.CpuX, cols.CpuW - pad, true);
        DrawHeaderCell(g, ProcessSortColumn.Status, "STATUS", cols.StatusX + pad, cols.StatusW - pad * 2, false);
    }

    private void DrawHeaderCell(Graphics g, ProcessSortColumn column, string title, int x, int width, bool alignRight)
    {
        if (width <= 0)
        {
            return;
        }

        var rect = new Rectangle(x, 0, width, HeaderHeight);
        var active = _sortColumn == column;
        var color = active || _hoverHeader == column ? Theme.Text : Theme.TextMuted;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                    (alignRight ? TextFormatFlags.Right : TextFormatFlags.Left);
        TextRenderer.DrawText(g, title, Theme.Section, rect, color, flags);

        if (!active)
        {
            return;
        }

        int textWidth = TextRenderer.MeasureText(g, title, Theme.Section, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        float half = 4f * UiScale;
        float height = 5f * UiScale;
        float centerX = alignRight ? rect.Right - textWidth - 9f * UiScale : rect.X + textWidth + 9f * UiScale;
        if (centerX - half < Px(2) || centerX + half > Width - Px(4))
        {
            return;
        }

        float centerY = HeaderHeight / 2f;
        var points = _sortAscending
            ? new[] { new PointF(centerX, centerY - height / 2f), new PointF(centerX - half, centerY + height / 2f), new PointF(centerX + half, centerY + height / 2f) }
            : new[] { new PointF(centerX - half, centerY - height / 2f), new PointF(centerX + half, centerY - height / 2f), new PointF(centerX, centerY + height / 2f) };
        using var brush = new SolidBrush(Theme.Accent);
        g.FillPolygon(brush, points);
    }

    private void DrawRow(Graphics g, Columns cols, ProcessRow row, int index, int y, int rowHeight)
    {
        bool hover = index == _hoverRow;
        var rowColor = hover ? Theme.SurfaceHover : index % 2 == 1 ? Theme.RowAlt : Theme.Surface;
        using (var brush = new SolidBrush(rowColor))
        {
            g.FillRectangle(brush, 0, y, Width, rowHeight);
        }

        if (row.Checked && !row.IsProtected)
        {
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 0, y, Px(3), rowHeight);
        }

        float scale = UiScale;
        float box = 16f * scale;
        float bx = cols.CheckW / 2f - box / 2f;
        float by = y + (rowHeight - box) / 2f;
        if (row.IsProtected)
        {
            DrawLock(g, cols.CheckW / 2f, y + rowHeight / 2f, scale, hover ? Theme.TextSecondary : Theme.TextMuted);
        }
        else
        {
            using var boxPath = Theme.RoundedRect(new RectangleF(bx, by, box, box), 4f * scale);
            if (row.Checked)
            {
                using var fill = new SolidBrush(Theme.Accent);
                g.FillPath(fill, boxPath);
                DrawTick(g, bx, by, scale, Color.White);
            }
            else
            {
                using var fill = new SolidBrush(hover ? Theme.SurfaceAlt : Theme.Input);
                g.FillPath(fill, boxPath);
                using var pen = new Pen(hover ? Theme.TextSecondary : Color.FromArgb(0x48, 0x53, 0x68), 1.4f * scale);
                g.DrawPath(pen, boxPath);
            }
        }

        int pad = Px(10);
        var secondary = hover ? Theme.Text : Theme.TextSecondary;

        // Subtle separator line so wide rows are easy to follow from left to right.
        using (var separator = new Pen(Theme.BorderSoft, 1f))
        {
            g.DrawLine(separator, 0, y + rowHeight - 1, Width, y + rowHeight - 1);
        }

        var textX = cols.NameX + pad;
        if (row.Icon != null)
        {
            var iconSize = Px(16);
            var iconRect = new Rectangle(textX, y + (rowHeight - iconSize) / 2, iconSize, iconSize);
            var previousMode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            try
            {
                g.DrawImage(row.Icon, iconRect);
            }
            catch
            {
                // A broken icon never blocks the row.
            }

            g.InterpolationMode = previousMode;
            textX += iconSize + Px(7);
        }

        TextRenderer.DrawText(g, row.Name, Theme.Base, new Rectangle(textX, y, Math.Max(0, cols.NameX + cols.NameW - pad - textX), rowHeight), Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(g, row.RamMb.ToString("N0"), Theme.Number, new Rectangle(cols.RamX, y, Math.Max(0, cols.RamW - pad), rowHeight), secondary,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(g, row.CpuPercent.ToString("0.0"), Theme.Number, new Rectangle(cols.CpuX, y, Math.Max(0, cols.CpuW - pad), rowHeight), secondary,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var statusColor = row.IsProtected ? Theme.TextMuted : row.Checked ? Theme.AccentHover : Theme.TextMuted;
        TextRenderer.DrawText(g, row.Status, Theme.Base, new Rectangle(cols.StatusX + pad, y, Math.Max(0, cols.StatusW - pad * 2), rowHeight), statusColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    internal static void DrawTick(Graphics g, float bx, float by, float scale, Color color)
    {
        using var tick = new Pen(color, 1.9f * scale)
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

    private static void DrawLock(Graphics g, float cx, float cy, float scale, Color color)
    {
        float w = 12f * scale;
        float h = 9f * scale;
        float x = cx - w / 2f;
        float y = cy - h / 2f + 2.5f * scale;
        using (var brush = new SolidBrush(color))
        using (var body = Theme.RoundedRect(new RectangleF(x, y, w, h), 2.2f * scale))
        {
            g.FillPath(brush, body);
        }

        float r = 4.2f * scale;
        using var pen = new Pen(color, 1.8f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, cx - r, y - 2f * r + 2f * scale, 2f * r, 2f * r, 180f, 180f);
    }

    // ---- Scrolling and input ----

    private void ClampScroll()
    {
        var (_, maxScroll, _) = GetScrollInfo();
        _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);
    }

    private void SetScroll(int offset)
    {
        var (_, maxScroll, _) = GetScrollInfo();
        offset = Math.Clamp(offset, 0, maxScroll);
        if (offset != _scrollOffset)
        {
            _scrollOffset = offset;
            Invalidate();
        }
    }

    private void SetScrollFromThumbTop(Rectangle track, int thumbHeight, int newTop, int maxScroll)
    {
        int range = track.Height - thumbHeight;
        if (range <= 0)
        {
            SetScroll(0);
            return;
        }

        int offset = (int)Math.Round((newTop - track.Top) * (maxScroll / (double)range));
        SetScroll(offset);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ClampScroll();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var (_, maxScroll, hasScroll) = GetScrollInfo();
        if (!hasScroll)
        {
            return;
        }

        int lines = SystemInformation.MouseWheelScrollLines;
        if (lines <= 0)
        {
            lines = 3;
        }

        SetScroll(_scrollOffset - (e.Delta / 120) * lines * RowHeight);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return (keyData & Keys.KeyCode) is Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int page = Math.Max(RowHeight, (Height - HeaderHeight) - RowHeight);
        switch (e.KeyCode)
        {
            case Keys.PageDown:
                SetScroll(_scrollOffset + page);
                e.Handled = true;
                break;
            case Keys.PageUp:
                SetScroll(_scrollOffset - page);
                e.Handled = true;
                break;
            case Keys.Home:
                SetScroll(0);
                e.Handled = true;
                break;
            case Keys.End:
                SetScroll(int.MaxValue);
                e.Handled = true;
                break;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Focused)
        {
            Focus();
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var (barWidth, maxScroll, hasScroll) = GetScrollInfo();
        if (hasScroll && e.X >= Width - Px(14) && e.Y >= HeaderHeight)
        {
            var track = GetTrackRect();
            var thumb = GetThumbRect(track, maxScroll);
            if (e.Y >= thumb.Top && e.Y <= thumb.Bottom)
            {
                _dragGrabOffset = e.Y - thumb.Top;
            }
            else
            {
                int newTop = Math.Clamp(e.Y - thumb.Height / 2, track.Top, track.Bottom - thumb.Height);
                SetScrollFromThumbTop(track, thumb.Height, newTop, maxScroll);
                _dragGrabOffset = Math.Clamp(e.Y - newTop, 0, thumb.Height);
            }

            _draggingThumb = true;
            Capture = true;
            Invalidate();
            return;
        }

        if (e.Y < HeaderHeight)
        {
            var cols = GetColumns(Math.Max(0, Width - barWidth));
            ProcessSortColumn? clicked = null;
            if (e.X >= cols.NameX && e.X < cols.RamX)
            {
                clicked = ProcessSortColumn.Name;
            }
            else if (e.X >= cols.RamX && e.X < cols.CpuX)
            {
                clicked = ProcessSortColumn.Ram;
            }
            else if (e.X >= cols.CpuX && e.X < cols.StatusX)
            {
                clicked = ProcessSortColumn.Cpu;
            }
            else if (e.X >= cols.StatusX)
            {
                clicked = ProcessSortColumn.Status;
            }

            if (clicked is ProcessSortColumn column)
            {
                if (_sortColumn == column)
                {
                    _sortAscending = !_sortAscending;
                }
                else
                {
                    _sortColumn = column;
                    _sortAscending = column is ProcessSortColumn.Name or ProcessSortColumn.Status;
                }

                _scrollOffset = 0;
                ApplySort();
                Invalidate();
            }

            return;
        }

        int index = RowIndexAt(e.Y);
        if (index < 0 || index >= _view.Count)
        {
            return;
        }

        if (e.X <= Px(46))
        {
            var row = _view[index];
            if (row.IsProtected)
            {
                ProtectedCheckAttempted?.Invoke(row);
                return;
            }

            row.Checked = !row.Checked;
            ClosePreferenceChanged?.Invoke(row.Name, row.Checked);
            Invalidate();
        }
    }

    private int RowIndexAt(int y)
    {
        int viewY = y - HeaderHeight + _scrollOffset;
        if (viewY < 0)
        {
            return -1;
        }

        return viewY / RowHeight;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var (barWidth, maxScroll, hasScroll) = GetScrollInfo();
        if (_draggingThumb)
        {
            if (!hasScroll)
            {
                _draggingThumb = false;
                Capture = false;
                return;
            }

            var track = GetTrackRect();
            var thumb = GetThumbRect(track, maxScroll);
            int newTop = Math.Clamp(e.Y - _dragGrabOffset, track.Top, track.Bottom - thumb.Height);
            SetScrollFromThumbTop(track, thumb.Height, newTop, maxScroll);
            return;
        }

        int row = -1;
        ProcessSortColumn? header = null;
        if (e.Y < HeaderHeight)
        {
            var cols = GetColumns(Math.Max(0, Width - barWidth));
            if (e.X >= cols.NameX && e.X < cols.RamX)
            {
                header = ProcessSortColumn.Name;
            }
            else if (e.X >= cols.RamX && e.X < cols.CpuX)
            {
                header = ProcessSortColumn.Ram;
            }
            else if (e.X >= cols.CpuX && e.X < cols.StatusX)
            {
                header = ProcessSortColumn.Cpu;
            }
            else if (e.X >= cols.StatusX)
            {
                header = ProcessSortColumn.Status;
            }
        }
        else
        {
            int index = RowIndexAt(e.Y);
            if (index >= 0 && index < _view.Count)
            {
                row = index;
            }
        }

        bool overCheck = row >= 0 && e.X <= Px(46) && !_view[row].IsProtected;
        bool overScrollbar = hasScroll && e.X >= Width - Px(14) && e.Y >= HeaderHeight;
        Cursor = overCheck || header != null || overScrollbar ? Cursors.Hand : Cursors.Default;
        if (row != _hoverRow || header != _hoverHeader)
        {
            _hoverRow = row;
            _hoverHeader = header;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_draggingThumb)
        {
            _draggingThumb = false;
            Capture = false;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_draggingThumb)
        {
            return;
        }

        if (_hoverRow != -1 || _hoverHeader != null)
        {
            _hoverRow = -1;
            _hoverHeader = null;
            Invalidate();
        }

        Cursor = Cursors.Default;
    }
}
