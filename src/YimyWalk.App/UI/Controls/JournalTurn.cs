using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YimyWalk.App.UI.Controls;

internal sealed class JournalTurn : Control
{
    private const int Duration = 225;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private Bitmap? _outgoing;
    private Bitmap? _incoming;
    private bool _forward;

    internal event Action? Ending;

    internal JournalTurn()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque
            | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        Visible = false;
        TabStop = false;
        _timer.Tick += (_, _) =>
        {
            if (_clock.ElapsedMilliseconds >= Duration) Finish();
            else Invalidate();
        };
    }

    internal Bitmap CopyCompletePage() => (Bitmap)(_incoming ?? _outgoing!).Clone();

    internal void Hold(Bitmap outgoing)
    {
        _timer.Stop();
        _outgoing?.Dispose();
        _incoming?.Dispose();
        _outgoing = outgoing;
        _incoming = null;
        BringToFront();
        Show();
        Invalidate();
        Update();
    }

    internal void Play(Bitmap incoming, bool forward)
    {
        _incoming = incoming;
        _forward = forward;
        _clock.Restart();
        Invalidate();
        _timer.Start();
    }

    internal void Finish()
    {
        _timer.Stop();
        if (_outgoing is null) return;
        Ending?.Invoke();
        Hide();
        _outgoing?.Dispose();
        _incoming?.Dispose();
        _outgoing = _incoming = null;
    }

    protected override void OnPaint(PaintEventArgs e)
        => DrawFrame(e.Graphics, Math.Clamp(_clock.ElapsedMilliseconds / (float)Duration, 0, 1));

    private void DrawFrame(Graphics g, float time)
    {
        if (_outgoing is null) return;
        if (_incoming is null || time <= 0)
        {
            g.DrawImageUnscaled(_outgoing, 0, 0);
            return;
        }
        if (time >= 1)
        {
            g.DrawImageUnscaled(_incoming, 0, 0);
            return;
        }

        // Both turns share the left hinge. Returning opens the earlier sheet
        // over the current one, reversing the motion of turning that sheet away.
        var basePage = _forward ? _incoming : _outgoing;
        var turningPage = _forward ? _outgoing : _incoming;
        var foldProgress = _forward ? time : 1 - time;
        var edge = Math.Max(1, Width * MathF.Cos(foldProgress * MathF.PI / 2));
        var lift = MathF.Sin(foldProgress * MathF.PI);
        var curl = Math.Min(Height * .12f, lift * 34 * DeviceDpi / 96f);
        g.DrawImageUnscaled(basePage, 0, 0);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        var shadow = new RectangleF(edge, 0, Math.Max(1, 28 * lift), Height);
        var dark = Color.FromArgb(68, 99, 54, 78);
        using var shade = new LinearGradientBrush(shadow, dark, Color.Transparent, LinearGradientMode.Horizontal);
        g.FillRectangle(shade, shadow);
        using var edges = new ImageAttributes();
        edges.SetWrapMode(WrapMode.TileFlipXY);
        var corners = new[] { new PointF(0, 0), new PointF(edge, curl), new PointF(0, Height) };
        g.DrawImage(turningPage, corners, new RectangleF(0, 0, turningPage.Width, turningPage.Height), GraphicsUnit.Pixel, edges);
        using var fold = new Pen(Color.FromArgb(165, 255, 248, 235), Math.Max(1, 3 * lift));
        g.DrawLine(fold, edge, curl, edge, Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Finish(); _timer.Dispose(); }
        base.Dispose(disposing);
    }
}
