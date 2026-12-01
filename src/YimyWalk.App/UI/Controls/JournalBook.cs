using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

internal sealed class JournalBook : Panel
{
    private readonly Panel _pages;
    private readonly LinkLabel _notice;
    private readonly PictureBox _logo;
    private readonly List<JournalBookmark> _bookmarks = new();
    private readonly JournalTurn _turn = new();
    private Rectangle _paper;
    private Color _paperColor = UiTheme.DeskPaper;

    internal JournalBook(Panel pages, LinkLabel notice, PictureBox logo)
    {
        _pages = pages;
        _notice = notice;
        _logo = logo;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Controls.AddRange(new Control[] { pages, notice, logo, _turn });
        notice.VisibleChanged += (_, _) => PerformLayout();
    }

    internal void AddBookmark(ManagerPageId page, string label, Action turn)
    {
        var bookmark = new JournalBookmark(page, label);
        bookmark.Click += (_, _) => turn();
        _bookmarks.Add(bookmark);
        Controls.Add(bookmark);
    }

    internal void ShowPage(ManagerPageId page)
    {
        _paperColor = JournalStyle.For(page).Paper;
        _pages.BackColor = _paperColor;
        _notice.BackColor = _paperColor;
        foreach (var bookmark in _bookmarks) bookmark.IsCurrent = bookmark.Page == page;
        PerformLayout();
        Invalidate();
    }

    internal void Turn(Action changePage, bool forward)
    {
        _turn.Finish();
        if (!Visible || !SystemInformation.IsMenuAnimationEnabled || _pages.Width < 1 || _pages.Height < 1)
        {
            changePage();
            return;
        }

        var outgoing = CapturePage();
        try
        {
            changePage();
            _turn.Bounds = _pages.Bounds;
            _turn.Play(outgoing, CapturePage(), forward);
        }
        catch
        {
            outgoing.Dispose();
            throw;
        }
    }

    private Bitmap CapturePage()
    {
        var image = new Bitmap(_pages.Width, _pages.Height);
        try { _pages.DrawToBitmap(image, _pages.ClientRectangle); return image; }
        catch { image.Dispose(); throw; }
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int Px(int logical) => LogicalToDeviceUnits(logical);
        _paper = new Rectangle(Px(35), Px(12), Math.Max(1, Width - Px(144)), Math.Max(1, Height - Px(34)));
        var inset = Px(13);
        var noticeHeight = _notice.Visible ? _notice.GetPreferredSize(new Size(_paper.Width - inset * 2, 0)).Height : 0;
        _pages.SetBounds(_paper.X + inset, _paper.Y + inset, Math.Max(1, _paper.Width - inset * 2),
            Math.Max(1, _paper.Height - inset * 2 - noticeHeight));
        _notice.SetBounds(_pages.Left, _pages.Bottom, _pages.Width, noticeHeight);
        var tabTop = _paper.Top + Px(28);
        var count = Math.Max(1, _bookmarks.Count);
        var showLogo = _paper.Bottom - tabTop >= Px(42) * count + Px(70);
        var railBottom = _paper.Bottom - Px(showLogo ? 72 : 10);
        var step = Math.Clamp((railBottom - tabTop) / count, 1, Px(56));
        var tabHeight = Math.Clamp(step - Px(8), 1, Px(46));
        for (var i = 0; i < _bookmarks.Count; i++)
        {
            var tab = _bookmarks[i];
            var x = _paper.Right - Px(tab.IsCurrent ? 10 : 1);
            tab.SetBounds(x, tabTop + i * step, Px(100), tabHeight);
        }
        _logo.SetBounds(_paper.Right + Px(15), _paper.Bottom - Px(59), Px(70), showLogo ? Px(50) : 0);
        if (_turn.Visible && _turn.Bounds != _pages.Bounds) _turn.Finish();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2 || _paper.Width < 10 || _paper.Height < 10) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;
        using var cover = new LinearGradientBrush(ClientRectangle, Color.FromArgb(199, 156, 175), Color.FromArgb(143, 99, 128), 32f);
        g.FillRectangle(cover, ClientRectangle);
        using var seam = new Pen(Color.FromArgb(135, 255, 231, 237), s) { DashStyle = DashStyle.Dash };
        using var edge = UiMotifs.Round(RectangleF.Inflate(ClientRectangle, -5 * s, -5 * s), 11 * s);
        g.DrawPath(seam, edge);
        for (var layer = 3; layer >= 0; layer--)
        {
            var bounds = new RectangleF(_paper.X - layer * s, _paper.Y + layer * 3 * s, _paper.Width + layer * 2 * s, _paper.Height);
            using var sheet = UiMotifs.Round(bounds, 12 * s);
            using var fill = new SolidBrush(layer == 0 ? _paperColor : Color.FromArgb(243 - layer * 6, 221 - layer * 6, 218 - layer * 4));
            using var line = new Pen(Color.FromArgb(72, 106, 58, 87), s);
            g.FillPath(fill, sheet);
            g.DrawPath(line, sheet);
        }

        using var hole = new SolidBrush(Color.FromArgb(148, 92, 120));
        using var metal = new Pen(Color.FromArgb(239, 207, 158), 3.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var shine = new Pen(Color.FromArgb(255, 244, 213), s);
        for (var i = 1; i <= 5; i++)
        {
            var y = _paper.Y + _paper.Height * i / 6f;
            g.FillEllipse(hole, _paper.X + 6 * s, y - 5 * s, 10 * s, 10 * s);
            var ring = new RectangleF(_paper.X - 23 * s, y - 8 * s, 36 * s, 16 * s);
            g.DrawArc(metal, ring, 12, 319);
            ring.Offset(0, -s);
            g.DrawArc(shine, ring, 175, 145);
        }
    }
}

internal sealed class JournalBookmark : Button
{
    private bool _hovered;
    private bool _current;

    internal JournalBookmark(ManagerPageId page, string label)
    {
        Page = page;
        Name = $"{page}Bookmark";
        Text = label;
        AccessibleName = $"翻到{label}";
        Font = UiTheme.NavFont;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
    }

    internal ManagerPageId Page { get; }
    internal bool IsCurrent
    {
        get => _current;
        set
        {
            if (_current == value) return;
            _current = value;
            AccessibleDescription = value ? "当前页" : string.Empty;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var s = DeviceDpi / 96f;
        var style = JournalStyle.For(Page);
        using var tag = new GraphicsPath();
        tag.AddPolygon(new[]
        {
            new PointF(0, s), new PointF(Width - 2 * s, s),
            new PointF(Width - 13 * s, Height / 2f), new PointF(Width - 2 * s, Height - 3 * s),
            new PointF(0, Height - 3 * s)
        });
        using var paper = new SolidBrush(IsCurrent || _hovered ? style.Bookmark : Color.FromArgb(230, style.Bookmark));
        using var stroke = new Pen(Color.FromArgb(65, style.Ink), s);
        g.FillPath(paper, tag);
        g.DrawPath(stroke, tag);
        using var stitch = new Pen(Color.FromArgb(125, style.Ink), s) { DashStyle = DashStyle.Dot };
        if (IsCurrent) g.DrawLine(stitch, 6 * s, Height - 9 * s, Width - 19 * s, Height - 9 * s);
        var textBounds = Rectangle.Inflate(ClientRectangle, -(int)(12 * s), -(int)(6 * s));
        TextRenderer.DrawText(g, Text, Font, textBounds, style.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, textBounds);
    }
}
