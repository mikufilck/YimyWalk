using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

/// <summary>Paints the desk and the backdrop for the existing character preview.</summary>
internal sealed class TabletopScene : Panel
{
    private Rectangle _portraitBounds;

    public TabletopScene()
    {
        BackColor = UiTheme.DeskPaper;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    public int DeskTop => Math.Max(0, Height - LogicalToDeviceUnits(58));

    public void SetPortraitBounds(Rectangle bounds)
    {
        if (_portraitBounds == bounds) return;
        _portraitBounds = bounds;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width <= 0 || Height <= 0) return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var wash = new LinearGradientBrush(ClientRectangle, UiTheme.DeskPaper, UiTheme.Sidebar, 90f);
        graphics.FillRectangle(wash, ClientRectangle);

        if (_portraitBounds.Width > 0)
        {
            var center = _portraitBounds.X + _portraitBounds.Width / 2f;
            var size = _portraitBounds.Width * .92f;
            var top = _portraitBounds.Top + size * .07f;
            var circle = new RectangleF(center - size / 2, top, size, size);
            using var mat = new SolidBrush(Color.FromArgb(249, 219, 229));
            using var outline = new Pen(UiTheme.DeskSeam) { DashStyle = DashStyle.Dot };
            graphics.FillEllipse(mat, circle);
            graphics.DrawEllipse(outline, circle);
            var pawSize = LogicalToDeviceUnits(22);
            UiMotifs.Paw(graphics, new RectangleF(circle.Right - pawSize / 2, circle.Top + pawSize, pawSize, pawSize), UiTheme.Coral);
        }

        var edge = DeskTop;
        using var desk = new SolidBrush(UiTheme.DeskEdge);
        using var seam = new Pen(UiTheme.DeskSeam);
        graphics.FillRectangle(desk, 0, edge, Width, Height - edge);
        graphics.DrawLine(seam, 0, edge, Width, edge);
        seam.DashStyle = DashStyle.Dash;
        graphics.DrawLine(seam, 0, edge + LogicalToDeviceUnits(10), Width, edge + LogicalToDeviceUnits(10));
    }
}
