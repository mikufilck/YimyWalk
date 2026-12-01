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

    protected override void OnPaint(PaintEventArgs e) => DrawFrame(e.Graphics);

    private void DrawFrame(Graphics g)
    {
        if (_outgoing is null) return;
        if (_incoming is null)
        {
            g.DrawImageUnscaled(_outgoing, 0, 0);
            return;
        }

        g.DrawImageUnscaled(_incoming, 0, 0);
        var time = Math.Clamp(_clock.ElapsedMilliseconds / (float)Duration, 0, 1);
        if (time >= 1) return;
        var width = Math.Max(1, Width * MathF.Cos(time * MathF.PI / 2));
        var curl = Math.Min(Height * .12f, MathF.Sin(time * MathF.PI) * 34 * DeviceDpi / 96f);
        var edge = _forward ? width : Width - width;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        var shadowWidth = Math.Max(1, 28 * MathF.Sin(time * MathF.PI));
        var shadow = new RectangleF(_forward ? edge : edge - shadowWidth, 0, shadowWidth, Height);
        var dark = Color.FromArgb(68, 99, 54, 78);
        using var shade = new LinearGradientBrush(shadow, _forward ? dark : Color.Transparent,
            _forward ? Color.Transparent : dark, LinearGradientMode.Horizontal);
        g.FillRectangle(shade, shadow);
        using var edges = new ImageAttributes();
        edges.SetWrapMode(WrapMode.TileFlipXY);
        var corners = _forward
            ? new[] { new PointF(0, 0), new PointF(edge, curl), new PointF(0, Height) }
            : new[] { new PointF(edge, curl), new PointF(Width, 0), new PointF(edge, Height + curl) };
        g.DrawImage(_outgoing, corners, new RectangleF(0, 0, _outgoing.Width, _outgoing.Height), GraphicsUnit.Pixel, edges);
        using var fold = new Pen(Color.FromArgb(165, 255, 248, 235), Math.Max(1, 3 * MathF.Sin(time * MathF.PI)));
        g.DrawLine(fold, edge, curl, edge, Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Finish(); _timer.Dispose(); }
        base.Dispose(disposing);
    }
}
