using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

internal sealed class JournalNote : Panel
{
    private readonly Color _paper;
    private readonly Color _tape;
    private readonly float _angle;
    private readonly JournalAccent? _accent;

    internal JournalNote(Control content, Color paper, Color tape, float angle, JournalAccent? accent = null)
    {
        _paper = paper;
        _tape = tape;
        _angle = angle;
        _accent = accent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Dock = DockStyle.Top;
        Margin = Padding.Empty;
        Padding = new Padding(19, 32, 19, 20);
        DoubleBuffered = true;
        ResizeRedraw = true;
        content.Dock = DockStyle.Top;
        content.BackColor = Color.Transparent;
        Controls.Add(content);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var s = DeviceDpi / 96f;
        if (Width < 28 * s || Height < 28 * s) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new RectangleF(2 * s, 12 * s, Width - 6 * s, Height - 17 * s);
        using var paper = new SolidBrush(_paper);
        using var shadow = new SolidBrush(Color.FromArgb(29, UiTheme.Ink));
        using var rule = new Pen(Color.FromArgb(110, _tape), s);
        using var cut = new SolidBrush(BackColor);
        g.FillRectangle(shadow, bounds.X + 2 * s, bounds.Y + 3 * s, bounds.Width, bounds.Height);
        g.FillRectangle(paper, bounds);
        g.DrawRectangle(rule, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        for (var x = bounds.Left + 14 * s; x < bounds.Right - 6 * s; x += 13 * s)
            g.FillEllipse(cut, x, bounds.Bottom - 2 * s, 4 * s, 4 * s);
        JournalDecor.Tape(g, new RectangleF(Width * .5f - 44 * s, 6 * s, 88 * s, 21 * s), _tape, _angle);
        if (_accent is { } accent && Width >= 212 * s)
            JournalDecor.Accent(g, accent, new RectangleF(Width - 56 * s, 1 * s, 33 * s, 33 * s), _tape, -_angle * 2);
    }
}
