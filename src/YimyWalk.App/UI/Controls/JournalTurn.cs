using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace YimyWalk.App.UI.Controls;

internal sealed class JournalTurn : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private Bitmap? _outgoing;
    private Bitmap? _incoming;
    private bool _forward;

    internal JournalTurn()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        Visible = false;
        TabStop = false;
        _timer.Tick += (_, _) =>
        {
            if (_clock.ElapsedMilliseconds >= 225) Finish();
            else Invalidate();
        };
    }

    internal void Play(Bitmap outgoing, Bitmap incoming, bool forward)
    {
        _outgoing = outgoing;
        _incoming = incoming;
        _forward = forward;
        _clock.Restart();
        BringToFront();
        Show();
        _timer.Start();
    }

    internal void Finish()
    {
        _timer.Stop();
        Hide();
        _outgoing?.Dispose();
        _incoming?.Dispose();
        _outgoing = _incoming = null;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_outgoing is null || _incoming is null) return;
        var g = e.Graphics;
        var time = Math.Clamp(_clock.ElapsedMilliseconds / 225f, 0, 1);
        var width = Math.Max(1, Width * MathF.Cos(time * MathF.PI / 2));
        var curl = Math.Min(Height * .12f, MathF.Sin(time * MathF.PI) * 34 * DeviceDpi / 96f);
        var edge = _forward ? width : Width - width;
        g.DrawImage(_incoming, ClientRectangle);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        var shadowWidth = Math.Max(1, 28 * MathF.Sin(time * MathF.PI));
        var shadow = new RectangleF(_forward ? edge : edge - shadowWidth, 0, shadowWidth, Height);
        var dark = Color.FromArgb(68, 99, 54, 78);
        using var shade = new LinearGradientBrush(shadow, _forward ? dark : Color.Transparent,
            _forward ? Color.Transparent : dark, LinearGradientMode.Horizontal);
        g.FillRectangle(shade, shadow);
        g.DrawImage(_outgoing, _forward
            ? new[] { new PointF(0, 0), new PointF(edge, curl), new PointF(0, Height) }
            : new[] { new PointF(edge, curl), new PointF(Width, 0), new PointF(edge, Height + curl) });
        using var fold = new Pen(Color.FromArgb(165, 255, 248, 235), Math.Max(1, 3 * MathF.Sin(time * MathF.PI)));
        g.DrawLine(fold, edge, curl, edge, Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Finish(); _timer.Dispose(); }
        base.Dispose(disposing);
    }
}
