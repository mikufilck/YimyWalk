using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace YimyWalk.App.Rendering;

/// <summary>App-owned artwork; neither the skin nor drawing resources enter Core.</summary>
internal sealed record BubbleArtwork(Bitmap Pixels, RectangleF TextBounds, bool TextTruncated) : IDisposable
{
    public void Dispose() => Pixels.Dispose();
}

internal static class BubbleRenderer
{
    internal static BubbleArtwork Render(string text, int dpi, Size available)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(available.Width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(available.Height, 1);
        // Scale the whole frame down when the work area cannot fit the margins.
        var scale = Math.Min(Math.Clamp(dpi / 96f, 0.5f, 8f),
            Math.Min(available.Width / 114f, available.Height / 56f));
        using var font = new Font("Microsoft YaHei UI", Math.Max(1, 13.5f * scale), FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat(StringFormat.GenericDefault)
        {
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.LineLimit
        };
        using var measurement = new Bitmap(1, 1);
        using var metrics = Graphics.FromImage(measurement);
        var maxTextWidth = Math.Max(1, Math.Min(280 * scale, available.Width - 55 * scale));
        var measured = metrics.MeasureString(text, font, new SizeF(maxTextWidth, float.MaxValue), format);
        var width = Math.Min(available.Width, Math.Max(1, (int)Math.Ceiling(Math.Max(114 * scale, measured.Width + 55 * scale))));
        var height = Math.Min(available.Height, Math.Max(1, (int)Math.Ceiling(measured.Height + 37 * scale)));
        var textBounds = new RectangleF(37 * scale, 17 * scale,
            Math.Max(1, width - 55 * scale), Math.Max(1, height - 37 * scale));
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        try
        {
            using var graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var devicePixels = graphics.Save();
            graphics.ScaleTransform(scale, scale);
            DrawSkin(graphics, width / scale, height / scale);
            graphics.Restore(devicePixels);
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using var ink = new SolidBrush(Color.FromArgb(91, 59, 76));
            graphics.DrawString(text, font, ink, textBounds, format);
            return new BubbleArtwork(bitmap, textBounds, measured.Height > textBounds.Height + 1);
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static void DrawSkin(Graphics graphics, float width, float height)
    {
        var right = width - 4;
        var lower = height - 11;
        using var rim = new GraphicsPath();
        rim.AddBezier(21, 7, 38, 7, 38, 8, 47, 8);
        rim.AddLine(47, 8, right - 17, 8);
        rim.AddBezier(right - 17, 8, right - 2, 7, right + 1, 17, right, 23);
        rim.AddLine(right, 23, right, lower - 12);
        rim.AddBezier(right, lower - 12, right, lower - 4, right - 7, lower, right - 18, lower);
        rim.AddLine(right - 18, lower, 42, lower);
        rim.AddBezier(42, lower, 39, lower + 5, 35, lower + 7, 28, lower + 8);
        rim.AddBezier(28, lower + 8, 31, lower + 5, 32, lower + 3, 31, lower);
        rim.AddBezier(31, lower, 13, lower, 5, lower, 5, lower - 13);
        rim.AddLine(5, lower - 13, 5, 21);
        rim.AddBezier(5, 21, 5, 10, 13, 7, 21, 7);
        rim.CloseFigure();
        using var shadow = new SolidBrush(Color.FromArgb(45, 111, 70, 91));
        graphics.TranslateTransform(.6f, 1.7f);
        graphics.FillPath(shadow, rim);
        graphics.TranslateTransform(-.6f, -1.7f);
        using var pink = new SolidBrush(Color.FromArgb(251, 190, 211));
        using var outline = new Pen(Color.FromArgb(143, 91, 112), 1.45f) { LineJoin = LineJoin.Round };
        graphics.FillPath(pink, rim);
        graphics.DrawPath(outline, rim);

        using var paper = new GraphicsPath();
        paper.AddBezier(22, 11, 29, 11, 37, 12, 48, 12);
        paper.AddLine(48, 12, right - 17, 12);
        paper.AddBezier(right - 17, 12, right - 8, 12, right - 4, 16, right - 4, 23);
        paper.AddLine(right - 4, 23, right - 4, lower - 12);
        paper.AddBezier(right - 4, lower - 12, right - 4, lower - 7, right - 8, lower - 4, right - 19, lower - 4);
        paper.AddLine(right - 19, lower - 4, 22, lower - 4);
        paper.AddBezier(22, lower - 4, 12, lower - 4, 9, lower - 8, 9, lower - 15);
        paper.AddLine(9, lower - 15, 9, 22);
        paper.AddBezier(9, 22, 9, 15, 14, 11, 22, 11);
        paper.CloseFigure();
        using var cream = new SolidBrush(Color.FromArgb(255, 249, 245));
        graphics.FillPath(cream, paper);
        using var lace = new Pen(Color.FromArgb(225, 147, 180), .9f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawBezier(lace, right - 38, lower - 4.5f, right - 29, lower + .4f, right - 25, lower - 1, right - 22, lower - 4.5f);
        graphics.DrawBezier(lace, right - 22, lower - 4.5f, right - 17, lower - .3f, right - 11, lower - 2, right - 8, lower - 7);
        using var sky = new SolidBrush(Color.FromArgb(146, 195, 217));
        graphics.FillEllipse(sky, right - 13, 14, 3.6f, 3.6f);
        DrawRibbonBell(graphics);
    }

    private static void DrawRibbonBell(Graphics graphics)
    {
        using var ribbon = new GraphicsPath();
        ribbon.AddBezier(17, 10, 11, 4, 6, 3, 4, 7);
        ribbon.AddBezier(4, 7, 2, 12, 6, 17, 12, 15);
        ribbon.AddLine(12, 15, 9, 23);
        ribbon.AddLine(9, 23, 16, 22);
        ribbon.AddLine(16, 22, 19, 16);
        ribbon.AddLine(19, 16, 24, 21);
        ribbon.AddLine(24, 21, 29, 17);
        ribbon.AddLine(29, 17, 25, 13);
        ribbon.AddBezier(25, 13, 31, 14, 32, 8, 29, 4);
        ribbon.AddBezier(29, 4, 26, 1, 21, 5, 17, 10);
        ribbon.CloseFigure();
        using var silk = new SolidBrush(Color.FromArgb(245, 164, 193));
        using var ink = new Pen(Color.FromArgb(151, 92, 122), 1.25f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.FillPath(silk, ribbon);
        graphics.DrawPath(ink, ribbon);
        using var shine = new Pen(Color.FromArgb(255, 224, 232), 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawBezier(shine, 7, 7, 10, 6, 12, 8, 15, 11);
        graphics.DrawBezier(shine, 21, 9, 24, 6, 26, 5, 28, 6);
        using var gold = new SolidBrush(Color.FromArgb(244, 207, 133));
        using var brass = new Pen(Color.FromArgb(163, 113, 93), 1f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.FillEllipse(gold, 13, 11, 11, 11);
        graphics.DrawEllipse(brass, 13, 11, 11, 11);
        graphics.DrawBezier(brass, 14, 17, 17, 19, 20, 18.8f, 23, 16.8f);
        graphics.DrawLine(brass, 18.5f, 18.5f, 18.7f, 20);
        graphics.DrawArc(shine, 15, 13, 5, 4, 200, 105);
    }

    internal static Point Place(Rectangle petBounds, Size bubbleSize, Rectangle workingArea, int dpi)
    {
        var scale = Math.Clamp(dpi / 96f, 0.5f, 8f);
        var x = petBounds.Left + petBounds.Width / 2 - (int)Math.Round(32 * scale);
        var y = petBounds.Top - bubbleSize.Height - (int)Math.Round(4 * scale);
        return new Point(Math.Clamp(x, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - bubbleSize.Width)),
            Math.Clamp(y, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - bubbleSize.Height)));
    }
}
