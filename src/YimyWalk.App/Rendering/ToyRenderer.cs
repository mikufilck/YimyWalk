using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YimyWalk.App.Rendering;

/// <summary>
/// Procedurally draws a warm, hand-drawn yarn/bell toy ball matching Yimy's
/// palette so no external artwork is required.
/// </summary>
internal static class ToyRenderer
{
    public const int LogicalSize = 36;

    public static Bitmap Render(int pixelSize, float rotationRadians)
    {
        var size = Math.Max(8, pixelSize);
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        var pad = Math.Max(2f, size * 0.08f);
        var diameter = size - pad * 2f;
        var rect = new RectangleF(pad, pad, diameter, diameter);
        var center = new PointF(size * 0.5f, size * 0.5f);
        var radius = diameter * 0.5f;

        // Soft warm sphere fill
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(rect);
            using var brush = new PathGradientBrush(path)
            {
                CenterPoint = new PointF(center.X - radius * 0.28f, center.Y - radius * 0.28f),
                CenterColor = Color.FromArgb(255, 255, 224, 232),
                SurroundColors = new[] { Color.FromArgb(255, 235, 134, 162) }
            };
            g.FillEllipse(brush, rect);

            // Rotating yarn stripes clipped to the ball
            var state = g.Save();
            g.SetClip(path);
            g.TranslateTransform(center.X, center.Y);
            g.RotateTransform(rotationRadians * (180f / MathF.PI));
            using var stripe = new Pen(Color.FromArgb(190, 255, 246, 226), Math.Max(1.6f, size * 0.075f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            using var accent = new Pen(Color.FromArgb(165, 198, 92, 125), Math.Max(1.2f, size * 0.055f))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawArc(stripe, -radius * 1.15f, -radius * 0.55f, radius * 2.3f, radius * 1.1f, 0, 180);
            g.DrawArc(stripe, -radius * 0.55f, -radius * 1.15f, radius * 1.1f, radius * 2.3f, 90, 180);
            g.DrawArc(accent, -radius * 0.9f, -radius * 0.85f, radius * 1.8f, radius * 1.7f, 200, 140);
            g.Restore(state);
        }

        // Cute specular highlight
        using (var highlight = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
        {
            g.FillEllipse(highlight, center.X - radius * 0.48f, center.Y - radius * 0.52f, radius * 0.42f, radius * 0.26f);
        }

        // Soft berry-brown outline matching Yimy's linework
        using (var outline = new Pen(Color.FromArgb(235, 112, 66, 76), Math.Max(1.4f, size * 0.055f)))
        {
            g.DrawEllipse(outline, rect);
        }

        return bitmap;
    }
}
