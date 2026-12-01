using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

/// <summary>Paper, perforation and postmark for the character selection postcard.</summary>
internal sealed class CharacterPostcard : Panel
{
    private readonly Panel _artwork = new ArtworkPanel { Dock = DockStyle.Fill };

    internal Panel Artwork => _artwork;

    internal CharacterPostcard(Control ticket)
    {
        BackColor = UiTheme.DeskEdge;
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
        var bounds = new RectangleF(3, 2, Width - 6, Height - 10);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var shadow = UiMotifs.Round(new RectangleF(bounds.X, bounds.Y + 6, bounds.Width, bounds.Height), 19);
        using var paperPath = UiMotifs.Round(bounds, 19);
        using var shadowBrush = new SolidBrush(Color.FromArgb(225, 207, 232));
        using var paper = new SolidBrush(UiTheme.DeskPaper);
        using var border = new Pen(Color.FromArgb(213, 188, 216));
        g.FillPath(shadowBrush, shadow);
        g.FillPath(paper, paperPath);
        g.DrawPath(border, paperPath);
        var seam = _artwork.Bounds.Right + _artwork.Parent!.Left;
        border.DashStyle = DashStyle.Dash;
        g.DrawLine(border, seam, 9, seam, Height - 15);
        g.FillEllipse(shadowBrush, seam - 8, -6, 16, 16);
        g.FillEllipse(shadowBrush, seam - 8, Height - 17, 16, 16);
    }

    private sealed class ArtworkPanel : Panel
    {
        internal ArtworkPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            Margin = new Padding(2, 2, 10, 2);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var wash = new LinearGradientBrush(ClientRectangle, Color.FromArgb(246, 218, 231), Color.FromArgb(227, 215, 246), 55f);
            g.FillRectangle(wash, ClientRectangle);
            var circle = Math.Min(Width, Height) * .80f;
            using var halo = new SolidBrush(Color.FromArgb(131, 255, 251, 242));
            g.FillEllipse(halo, (Width - circle) / 2, (Height - circle) * .47f, circle, circle);
            var unit = LogicalToDeviceUnits(1);
            var stamp = LogicalToDeviceUnits(50);
            var stampBounds = new RectangleF(Width - stamp - 15 * unit, 15 * unit, stamp, stamp);
            using var ink = new Pen(Color.FromArgb(166, 103, 142), Math.Max(1, unit));
            ink.DashStyle = DashStyle.Dot;
            g.DrawEllipse(ink, stampBounds);
            UiMotifs.Paw(g, RectangleF.Inflate(stampBounds, -stamp * .25f, -stamp * .25f), ink.Color);
            for (var i = 0; i < 3; i++)
                g.DrawBezier(ink, new PointF(stampBounds.Left - 48 * unit, stampBounds.Top + (14 + i * 8) * unit),
                    new PointF(stampBounds.Left - 27 * unit, stampBounds.Top + (4 + i * 8) * unit),
                    new PointF(stampBounds.Left - 14 * unit, stampBounds.Top + (28 + i * 8) * unit),
                    new PointF(stampBounds.Left + 3 * unit, stampBounds.Top + (17 + i * 8) * unit));
        }
    }
}
