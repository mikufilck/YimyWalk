using YimyWalk.App.Rendering;

namespace YimyWalk.App.Windows;

internal sealed class FoodWindow : Form
{
    private float _scale = 1f;
    private Point _ground;
    private Point? _mouth;
    private bool _shown;
    private readonly FoodKind _kind;
    private Bitmap? _artwork;
    private Bitmap? _biteArtwork;

    public FoodWindow(Point ground) : this(ground, FoodKind.BoneBiscuit) { }
    internal FoodKind Kind => _kind;

    internal FoodWindow(Point ground, FoodKind kind)
    {
        _ground = ground;
        _kind = kind;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = false;
        ClientSize = new Size(FoodRenderer.LogicalSize, FoodRenderer.LogicalSize);
        Location = new Point(ground.X - FoodRenderer.LogicalSize / 2, ground.Y - FoodRenderer.LogicalSize);
    }

    protected override bool ShowWithoutActivation => true;

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == NativeMethods.WM_NCHITTEST)
        {
            message.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
            return;
        }
        if (message.Msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            message.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
            return;
        }
        base.WndProc(ref message);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT;
            return parameters;
        }
    }

    public void UpdateTarget(Point ground, float scale, Point? mouth)
    {
        var nextScale = Math.Clamp(scale, 0f, 1f);
        mouth ??= _mouth;
        if (_ground == ground && _scale == nextScale && _mouth == mouth) return;
        var startedBite = _mouth is null && mouth is not null;
        _ground = ground;
        _scale = nextScale;
        _mouth = mouth;
        if (!_shown) return;
        Present(DeviceDpi);
        if (startedBite) ShowAtCurrentPosition();
    }

    internal void SetSceneVisible(bool visible)
    {
        if (visible == _shown) return;
        if (visible) ShowPassive();
        else
        {
            _shown = false;
            NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
        }
    }

    internal void ShowPassive()
    {
        _ = Handle;
        Present(DeviceDpi);
        ShowAtCurrentPosition();
        _shown = true;
    }

    private void ShowAtCurrentPosition()
    {
        var topMost = TopMost || _mouth is not null;
        var zOrder = topMost ? NativeMethods.HWND_TOPMOST : IntPtr.Zero;
        uint flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE;
        if (!topMost) flags |= NativeMethods.SWP_NOZORDER;
        if (!NativeMethods.SetWindowPos(Handle, zOrder, 0, 0, 0, 0, flags))
            throw new System.ComponentModel.Win32Exception();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_shown) Present(e.DeviceDpiNew);
    }

    private void Present(int dpi)
    {
        if (_mouth is { } mouth)
        {
            PresentBite(dpi, mouth);
            return;
        }
        var size = Math.Max(1, (int)Math.Round(FoodRenderer.LogicalSize * dpi / 96f * _scale));
        if (_artwork?.Width != size)
        {
            var next = FoodRenderer.Render(_kind, size);
            _artwork?.Dispose();
            _artwork = next;
        }
        LayeredWindowRenderer.Present(Handle, _artwork!, new Point(_ground.X - size / 2, _ground.Y - size));
    }

    private void PresentBite(int dpi, Point mouth)
    {
        var size = Math.Max(1, (int)Math.Round(FoodRenderer.LogicalSize * dpi / 96f));
        if (_biteArtwork?.Width != size)
        {
            var next = FoodRenderer.Render(_kind, size, drawShadow: false);
            _biteArtwork?.Dispose();
            _biteArtwork = next;
        }
        var progress = 1 - _scale;
        var flight = FoodRenderer.BiteFlight(progress);
        var ease = flight * flight * (3 - 2 * flight);
        var foodY = _ground.Y - (int)Math.Round(size * .44f);
        var x = _ground.X + (int)Math.Round((mouth.X - _ground.X) * ease);
        var y = foodY + (int)Math.Round((mouth.Y - foodY) * ease);
        using var bitmap = FoodRenderer.RenderBite(_biteArtwork!, progress);
        LayeredWindowRenderer.Present(Handle, bitmap, new Point(x - size / 2, y - size / 2));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _artwork?.Dispose();
            _biteArtwork?.Dispose();
        }
        base.Dispose(disposing);
    }
}
