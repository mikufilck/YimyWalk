using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

internal readonly record struct JournalStyle(Color Paper, Color Bookmark, Color Ink)
{
    internal static JournalStyle For(ManagerPageId page) => page switch
    {
        ManagerPageId.Pets => new(Color.FromArgb(255, 247, 242), Color.FromArgb(250, 196, 186), Color.FromArgb(103, 54, 57)),
        ManagerPageId.Characters => new(Color.FromArgb(250, 246, 255), Color.FromArgb(222, 199, 245), Color.FromArgb(79, 54, 102)),
        ManagerPageId.Interactions => new(Color.FromArgb(255, 252, 240), Color.FromArgb(249, 219, 156), Color.FromArgb(102, 69, 40)),
        ManagerPageId.Settings => new(Color.FromArgb(241, 249, 250), Color.FromArgb(189, 228, 229), Color.FromArgb(53, 86, 100)),
        _ => new(Color.FromArgb(255, 249, 239), Color.FromArgb(246, 183, 210), Color.FromArgb(112, 51, 79))
    };
}

internal static class JournalDecor
{
    internal static void Sticker(Graphics graphics, ManagerPageId page, RectangleF bounds)
    {
        var style = JournalStyle.For(page);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var state = graphics.Save();
        graphics.TranslateTransform(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        graphics.RotateTransform(page is ManagerPageId.Pets or ManagerPageId.Settings ? -8 : 7);
        graphics.ScaleTransform(bounds.Width / 44f, bounds.Height / 44f);
        using var shape = UiMotifs.Round(new RectangleF(-21, -18, 42, 36), 8);
        using var rim = new Pen(Color.White, 3);
        using var fill = new SolidBrush(style.Bookmark);
        using var ink = new Pen(style.Ink, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        graphics.FillPath(fill, shape);
        graphics.DrawPath(rim, shape);
        switch (page)
        {
            case ManagerPageId.Pets:
                UiMotifs.Paw(graphics, new RectangleF(-13, -13, 26, 26), style.Ink);
                break;
            case ManagerPageId.Characters:
                graphics.DrawRectangle(ink, -12, -9, 24, 18);
                graphics.DrawLines(ink, new[] { new Point(-11, 6), new Point(-3, -2), new Point(3, 4), new Point(8, 0), new Point(12, 5) });
                graphics.DrawEllipse(ink, 4, -6, 3, 3);
                break;
            case ManagerPageId.Interactions:
                using (var heart = new GraphicsPath())
                {
                    heart.AddBezier(0, 11, -25, -4, -11, -17, 0, -7);
                    heart.AddBezier(0, -7, 11, -17, 25, -4, 0, 11);
                    graphics.DrawPath(ink, heart);
                }
                break;
            case ManagerPageId.Settings:
                for (var row = 0; row < 3; row++)
                {
                    var y = -8 + row * 8;
                    var x = row == 1 ? 5 : -4;
                    graphics.DrawLine(ink, -12, y, 12, y);
                    using var knob = new SolidBrush(style.Bookmark);
                    graphics.FillEllipse(knob, x - 3, y - 3, 6, 6);
                    graphics.DrawEllipse(ink, x - 3, y - 3, 6, 6);
                }
                break;
        }
        graphics.Restore(state);
    }

    internal static void Tape(Graphics graphics, RectangleF bounds, Color color, float angle)
    {
        var saved = graphics.Save();
        graphics.TranslateTransform(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        graphics.RotateTransform(angle);
        var w = bounds.Width / 2;
        var h = bounds.Height / 2;
        using var tape = new SolidBrush(Color.FromArgb(192, color));
        graphics.FillPolygon(tape, new[]
        {
            new PointF(-w, -h), new PointF(w, -h), new PointF(w - h / 3, 0),
            new PointF(w, h), new PointF(-w, h), new PointF(-w + h / 3, 0)
        });
        using var stripe = new Pen(Color.FromArgb(145, Color.White), Math.Max(1, h / 8));
        for (var x = -w + h / 2; x < w - h / 2; x += h)
            graphics.DrawLine(stripe, x - h / 3, h - 2, x + h / 3, -h + 2);
        graphics.Restore(saved);
    }
}
