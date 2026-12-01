using YimyWalk.App.Rendering;

namespace YimyWalk.App.Windows;

internal sealed class FoodWindow : Form
{
    private float _scale = 1f;
    private Point _ground;
    private readonly FoodKind _kind;
    private Bitmap? _artwork;

    public FoodWindow(Point ground) : this(ground, FoodKind.BoneBiscuit) { }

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

    public void UpdateTarget(Point ground, float scale)
    {
        var nextScale = Math.Clamp(scale, 0f, 1f);
        if (_ground == ground && _scale == nextScale) return;
        _ground = ground;
        _scale = nextScale;
        if (_scale <= 0 && IsHandleCreated) NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
        else if (IsHandleCreated) Present(DeviceDpi);
    }

    internal void ShowPassive()
    {
        var handle = Handle;
        Present(DeviceDpi);
        var zOrder = TopMost ? NativeMethods.HWND_TOPMOST : IntPtr.Zero;
        uint flags = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE;
        if (!TopMost) flags |= NativeMethods.SWP_NOZORDER;
        if (!NativeMethods.SetWindowPos(handle, zOrder, 0, 0, 0, 0, flags))
            throw new System.ComponentModel.Win32Exception();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (IsHandleCreated) Present(e.DeviceDpiNew);
    }

    private void Present(int dpi)
    {
        var size = Math.Max(1, (int)Math.Round(FoodRenderer.LogicalSize * dpi / 96f * _scale));
        if (_artwork?.Width != size)
        {
            var next = FoodRenderer.Render(_kind, size);
            _artwork?.Dispose();
            _artwork = next;
        }
        LayeredWindowRenderer.Present(Handle, _artwork!, new Point(_ground.X - size / 2, _ground.Y - size));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _artwork?.Dispose();
        base.Dispose(disposing);
    }
}
