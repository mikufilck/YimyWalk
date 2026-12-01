using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YimyWalk.App.Rendering;

internal enum FoodKind { BoneBiscuit, StrawberryCake, PawCookie }

internal static class FoodRenderer
{
    internal const int LogicalSize = 40;
    private static readonly Color Ink = Color.FromArgb(130, 88, 103);
    private static readonly Color Rose = Color.FromArgb(246, 174, 199);
    private static readonly Color Cream = Color.FromArgb(255, 246, 235);

    internal static Bitmap Render(FoodKind kind, int size, bool drawShadow = true)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / (float)LogicalSize, size / (float)LogicalSize);
        using var outline = new Pen(Ink, 1.75f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        if (drawShadow)
        {
            using var shadow = new SolidBrush(Color.FromArgb(46, Ink));
            g.FillEllipse(shadow, 5, 33, 30, 5);
        }
        switch (kind)
        {
            case FoodKind.BoneBiscuit:
                DrawBone(g, outline);
                break;
            case FoodKind.StrawberryCake:
                DrawCake(g, outline);
                break;
            case FoodKind.PawCookie:
                DrawPaw(g, outline);
                break;
        }
        return bitmap;
    }

    internal static float BiteFlight(float progress) => Math.Clamp((progress - .13f) / .49f, 0, 1);

    internal static Bitmap RenderBite(Bitmap food, float progress)
    {
        var bitmap = new Bitmap(food.Width, food.Height, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.ScaleTransform(bitmap.Width / (float)LogicalSize, bitmap.Height / (float)LogicalSize);
        if (progress < .62f)
        {
            var flight = BiteFlight(progress);
            var size = LogicalSize * (1 - flight * flight * .92f);
            var sway = (1 - flight) * MathF.Sin(progress * 8 * MathF.PI);
            graphics.TranslateTransform(20 + 2 * sway, 20);
            graphics.RotateTransform(sway * 12);
            graphics.DrawImage(food, -size / 2, -size * .56f, size, size);
        }
        else
        {
            var crumbs = Math.Clamp((progress - .62f) / .38f, 0, 1);
            using var butter = new SolidBrush(Color.FromArgb((int)((1 - crumbs) * 255), 247, 199, 148));
            using var pink = new SolidBrush(Color.FromArgb((int)((1 - crumbs) * 255), Rose));
            var fall = 8 * crumbs * crumbs;
            graphics.FillEllipse(butter, 17 - 10 * crumbs, 18 - 6 * crumbs + fall, 3.2f, 2.8f);
            graphics.FillEllipse(pink, 22 + 10 * crumbs, 16 - 9 * crumbs + fall, 3, 2.6f);
            graphics.FillEllipse(butter, 21 + 5 * crumbs, 22 - 2 * crumbs + fall, 2.5f, 2.3f);
        }
        return bitmap;
    }

    private static void DrawBone(Graphics g, Pen outline)
    {
        var saved = g.Save();
        g.TranslateTransform(20, 23);
        g.RotateTransform(-13);
        using var biscuit = new GraphicsPath();
        biscuit.AddBezier(-9, -4, -16, -12, -21, -1, -16, 0);
        biscuit.AddBezier(-16, 0, -22, 1, -16, 12, -9, 4);
        biscuit.AddLine(-9, 4, 9, 4);
        biscuit.AddBezier(9, 4, 16, 12, 22, 1, 16, 0);
        biscuit.AddBezier(16, 0, 21, -1, 16, -12, 9, -4);
        biscuit.CloseFigure();
        Fill(g, biscuit, Color.FromArgb(238, 192, 143), outline);
        using var tint = new SolidBrush(Color.FromArgb(201, 138, 127));
        g.FillEllipse(tint, -17, 2, 6, 3);
        g.FillEllipse(tint, 10, 2, 7, 3);
        using var icing = new GraphicsPath();
        icing.AddBezier(-13, -4, -17, -8, -9, -7, -7, -3);
        icing.AddBezier(-7, -3, -2, -4, 5, -4, 8, -3);
        icing.AddBezier(8, -3, 11, -8, 17, -7, 15, -2);
        icing.AddBezier(15, -2, 18, 0, 15, 4, 12, 2);
        icing.AddBezier(12, 2, 5, 1, 1, 5, -2, 2);
        icing.AddBezier(-2, 2, -5, 0, -10, 3, -13, 2);
        icing.AddBezier(-13, 2, -17, 1, -17, -1, -13, -4);
        Fill(g, icing, Cream);
        using var blush = new SolidBrush(Rose);
        g.FillEllipse(blush, -13.5f, -4.2f, 4, 2.3f);
        g.FillEllipse(blush, 10, -4.1f, 4, 2.2f);
        g.Restore(saved);
    }

    private static void DrawCake(Graphics g, Pen outline)
    {
        using var baseLayer = new GraphicsPath();
        baseLayer.AddBezier(6, 21, 5, 26, 6, 32, 10, 33);
        baseLayer.AddBezier(10, 33, 16, 35, 28, 35, 32, 32);
        baseLayer.AddBezier(32, 32, 35, 29, 35, 24, 33, 21);
        baseLayer.CloseFigure();
        Fill(g, baseLayer, Color.FromArgb(237, 192, 150), outline);
        using var filling = new Pen(Color.FromArgb(194, 109, 138), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(filling, 8, 28, 16, 30, 24, 30, 32, 27);
        using var icing = new GraphicsPath();
        icing.AddBezier(6, 23, 7, 12, 29, 11, 34, 22);
        icing.AddBezier(34, 22, 33, 27, 28, 24, 26, 26);
        icing.AddBezier(26, 26, 24, 29, 21, 24, 18, 26);
        icing.AddBezier(18, 26, 15, 28, 12, 24, 10, 26);
        icing.AddBezier(10, 26, 8, 27, 6, 26, 6, 23);
        Fill(g, icing, Cream, outline);
        using var berry = new GraphicsPath();
        berry.AddBezier(20, 8, 29, 3, 29, 14, 20, 19);
        berry.AddBezier(20, 19, 11, 14, 11, 3, 20, 8);
        Fill(g, berry, Rose, outline);
        using var berryShade = new SolidBrush(Color.FromArgb(223, 122, 157));
        g.FillEllipse(berryShade, 19.5f, 13, 4.3f, 3);
        using var leaf = new SolidBrush(Color.FromArgb(159, 191, 133));
        g.FillPolygon(leaf, new[] { new Point(14, 8), new Point(20, 4), new Point(27, 8), new Point(21, 10) });
        g.DrawLines(outline, new[] { new Point(16, 7), new Point(20, 4), new Point(24, 7) });
        using var seeds = new SolidBrush(Cream);
        g.FillEllipse(seeds, 15.4f, 10.7f, 2.8f, 2.1f);
        g.FillEllipse(seeds, 21.9f, 12.5f, 1.7f, 2.3f);
    }

    private static void DrawPaw(Graphics g, Pen outline)
    {
        using var cookie = new GraphicsPath();
        cookie.AddBezier(8, 21, 3, 17, 10, 9, 15, 13);
        cookie.AddBezier(15, 13, 17, 7, 23, 9, 25, 12);
        cookie.AddBezier(25, 12, 31, 9, 36, 16, 32, 21);
        cookie.AddBezier(32, 21, 38, 27, 31, 35, 23, 34);
        cookie.AddBezier(23, 34, 14, 36, 3, 30, 8, 21);
        Fill(g, cookie, Color.FromArgb(238, 198, 158), outline);
        var saved = g.Save();
        g.TranslateTransform(3.8f, 1.6f);
        g.ScaleTransform(.81f, .85f);
        Fill(g, cookie, Cream);
        g.Restore(saved);
        using var pink = new SolidBrush(Rose);
        g.FillEllipse(pink, 10.5f, 17.5f, 4.1f, 5.1f);
        g.FillEllipse(pink, 16.5f, 14.1f, 4.2f, 5.5f);
        g.FillEllipse(pink, 22.2f, 14.4f, 4.3f, 5);
        g.FillEllipse(pink, 27.2f, 17.6f, 3.8f, 4.7f);
        using var pad = new GraphicsPath();
        pad.AddBezier(15, 26, 15.5f, 23, 18, 23, 18.8f, 21.6f);
        pad.AddBezier(18.8f, 21.6f, 20.8f, 19.8f, 24.6f, 22, 25, 24);
        pad.AddBezier(25, 24, 29.4f, 29, 22.2f, 29, 20.6f, 28.1f);
        pad.AddBezier(20.6f, 28.1f, 19, 28.6f, 14.1f, 29.1f, 15, 26);
        g.FillPath(pink, pad);
        using var glint = new Pen(Color.FromArgb(255, 218, 229), 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(glint, 18, 25.6f, 18.3f, 23.6f, 20, 23, 21, 22.8f);
    }

    private static void Fill(Graphics g, GraphicsPath path, Color color, Pen? outline = null)
    {
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        if (outline is not null) g.DrawPath(outline, path);
    }
}
