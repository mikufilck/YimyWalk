using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

/// <summary>The pasted photo and detachable creation ticket on the first sheet.</summary>
internal sealed class CharacterPostcard : Panel
{
    private readonly Panel _artwork = new ArtworkPanel { Dock = DockStyle.Fill };
    private readonly Control _ticket;
    private readonly Control _create;

    internal Panel Artwork => _artwork;

    internal CharacterPostcard(Control ticket, Control create)
    {
        _ticket = ticket;
        _create = create;
        BackColor = JournalStyle.For(ManagerPageId.Overview).Paper;
        DoubleBuffered = true;
        ResizeRedraw = true;
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
            Padding = new Padding(12, 12, 12, 18), Margin = Padding.Empty, BackColor = Color.Transparent
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        content.Controls.Add(_artwork, 0, 0);
        content.Controls.Add(ticket, 1, 0);
        Controls.Add(content);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_ticket.Width < 12 || _ticket.Height < 12) return;
        var s = DeviceDpi / 96f;
        var bounds = RectangleF.Inflate(_ticket.Bounds, 8 * s, 5 * s);
        bounds.Offset(_ticket.Parent!.Left, _ticket.Parent.Top);
        var seam = bounds.Top + bounds.Height * .76f;
        if (_create.Top > 0 && bounds.Height >= 90 * s)
            seam = Math.Clamp(_create.Top + _ticket.Top + _ticket.Parent!.Top - 11 * s,
                bounds.Top + bounds.Height * .6f, bounds.Bottom - 31 * s);
        using var shadowBrush = new SolidBrush(Color.FromArgb(56, 138, 71, 103));
        using var shadow = UiMotifs.Round(new RectangleF(bounds.X + 4 * s, bounds.Y + 7 * s, bounds.Width, bounds.Height), 20 * s);
        g.FillPath(shadowBrush, shadow);
        using var paper = UiMotifs.Round(bounds, 20 * s);
        using var blush = new LinearGradientBrush(bounds, Color.FromArgb(255, 233, 239), Color.FromArgb(253, 204, 218), 40f);
        using var stroke = new Pen(Color.FromArgb(190, 123, 145), 1.3f * s);
        g.FillPath(blush, paper);
        var clip = g.Save();
        g.SetClip(paper);
        using var stub = new SolidBrush(Color.FromArgb(255, 224, 209));
        g.FillRectangle(stub, bounds.Left, seam, bounds.Width, bounds.Bottom - seam);
        using var lines = new Pen(Color.FromArgb(155, 124, 65, 99), s) { DashStyle = DashStyle.Dash };
        g.DrawLine(lines, bounds.Left + 10 * s, seam, bounds.Right - 10 * s, seam);
        var stamp = new RectangleF(bounds.Right - 70 * s, bounds.Top + 16 * s, 42 * s, 42 * s);
        using var stampInk = new Pen(Color.FromArgb(135, 147, 69, 111), 1.2f * s) { DashStyle = DashStyle.Dot };
        g.DrawEllipse(stampInk, stamp);
        UiMotifs.Paw(g, RectangleF.Inflate(stamp, -10 * s, -10 * s), stampInk.Color);
        var emblem = new RectangleF(bounds.Left + 18 * s, bounds.Top + 17 * s, 58 * s, 39 * s);
        DrawBow(g, emblem);
        if (seam - bounds.Top > 230 * s)
            JournalDecor.Accent(g, JournalAccent.Bone, new RectangleF(bounds.Right - 70 * s, seam - 57 * s, 48 * s, 48 * s),
                Color.FromArgb(248, 194, 165), -17);
        g.Restore(clip);
        g.DrawPath(stroke, paper);
        using var cutOut = new SolidBrush(BackColor);
        foreach (var x in new[] { bounds.Left, bounds.Right })
            g.FillEllipse(cutOut, x - 8 * s, seam - 8 * s, 16 * s, 16 * s);
    }

    private static void DrawBow(Graphics g, RectangleF bounds)
    {
        var saved = g.Save();
        g.TranslateTransform(bounds.Left, bounds.Top);
        g.ScaleTransform(bounds.Width / 58f, bounds.Height / 39f);
        using var loops = new GraphicsPath();
        loops.AddBezier(29, 15, 20, 1, 3, 1, 5, 11);
        loops.AddBezier(5, 11, 2, 26, 18, 28, 29, 17);
        loops.AddBezier(29, 17, 39, 28, 55, 26, 53, 11);
        loops.AddBezier(53, 11, 54, 1, 39, 1, 29, 15);
        loops.CloseFigure();
        using var pink = new SolidBrush(Color.FromArgb(230, 157, 183));
        using var ink = new Pen(Color.FromArgb(169, 104, 135), 1.3f);
        using var gold = new Pen(Color.FromArgb(198, 137, 69), 1.2f);
        using var bell = new SolidBrush(Color.FromArgb(255, 227, 164));
        g.FillPolygon(pink, new[] { new Point(26, 16), new Point(13, 33), new Point(23, 32), new Point(25, 36), new Point(31, 17), new Point(41, 32), new Point(46, 28), new Point(32, 16) });
        g.FillPath(pink, loops);
        g.DrawPath(ink, loops);
        g.FillEllipse(bell, 24, 21, 11, 11);
        g.DrawEllipse(gold, 24, 21, 11, 11);
        g.DrawLine(gold, 26, 26, 33, 26);
        g.FillEllipse(pink, 25, 12, 8, 8);
        g.DrawEllipse(ink, 25, 12, 8, 8);
        g.Restore(saved);
    }

    private sealed class ArtworkPanel : Panel
    {
        internal ArtworkPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            Margin = new Padding(4, 18, 8, 12);
            BackColor = JournalStyle.For(ManagerPageId.Overview).Paper;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var s = DeviceDpi / 96f;
            g.Clear(BackColor);
            var print = RectangleF.Inflate(ClientRectangle, -8 * s, -10 * s);
            if (print.Width <= 0 || print.Height <= 0) return;
            using var shadow = new SolidBrush(Color.FromArgb(42, 138, 71, 103));
            var state = g.Save();
            g.TranslateTransform(Width / 2f, Height / 2f);
            g.RotateTransform(-3);
            g.TranslateTransform(-Width / 2f, -Height / 2f);
            g.FillRectangle(shadow, print.X + 4 * s, print.Y + 6 * s, print.Width, print.Height);
            using var mount = new SolidBrush(Color.White);
            g.FillRectangle(mount, print);
            var image = RectangleF.Inflate(print, -9 * s, -9 * s);
            image.Height -= 13 * s;
            if (image.Width <= 0 || image.Height <= 0) { g.Restore(state); return; }
            using var wash = new LinearGradientBrush(image, Color.FromArgb(251, 211, 223), Color.FromArgb(227, 213, 249), 45f);
            g.FillRectangle(wash, image);
            var circle = Math.Min(image.Width, image.Height) * .84f;
            using var halo = new SolidBrush(Color.FromArgb(131, 255, 251, 242));
            g.FillEllipse(halo, (Width - circle) / 2, (Height - circle) * .43f, circle, circle);
            g.Restore(state);
            JournalDecor.Tape(g, new RectangleF(8 * s, 13 * s, 93 * s, 23 * s), Color.FromArgb(223, 168, 203), -12);
            JournalDecor.Tape(g, new RectangleF(Width - 100 * s, Height - 42 * s, 87 * s, 23 * s), Color.FromArgb(244, 184, 169), -9);
            JournalDecor.Accent(g, JournalAccent.Sparkle, new RectangleF(Width - 79 * s, 44 * s, 43 * s, 43 * s),
                Color.FromArgb(255, 223, 170), 10);
        }
    }
}
