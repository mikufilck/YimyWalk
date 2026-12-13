using YimyWalk.App.Rendering;

namespace YimyWalk.App.Windows;

internal sealed class ToyWindow : PassiveLayeredWindow
{
    private Point _center;
    private float _rotation;
    private bool _shown;
    private Bitmap? _artwork;

    public ToyWindow(Point center)
    {
        _center = center;
        ClientSize = new Size(ToyRenderer.LogicalSize, ToyRenderer.LogicalSize);
        Location = new Point(center.X - ToyRenderer.LogicalSize / 2, center.Y - ToyRenderer.LogicalSize / 2);
    }

    public void UpdateTarget(Point center, float rotationRadians)
    {
        var quantizedRotation = MathF.Round(rotationRadians * 12f) / 12f;
        if (_center == center && MathF.Abs(_rotation - quantizedRotation) < 0.001f) return;
        var rotated = MathF.Abs(_rotation - quantizedRotation) >= 0.001f;
        _center = center;
        _rotation = quantizedRotation;
        if (!_shown) return;
        if (!rotated && _artwork is not null)
        {
            var size = _artwork.Width;
            LayeredWindowRenderer.Move(Handle, new Point(_center.X - size / 2, _center.Y - size / 2));
            return;
        }
        Present(DeviceDpi);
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
        ShowAtCurrentPosition(topMost: true);
        _shown = true;
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_shown) Present(e.DeviceDpiNew);
    }

    private void Present(int dpi)
    {
        var size = Math.Max(8, (int)Math.Round(ToyRenderer.LogicalSize * dpi / 96f));
        var next = ToyRenderer.Render(size, _rotation);
        _artwork?.Dispose();
        _artwork = next;
        LayeredWindowRenderer.Present(Handle, _artwork, new Point(_center.X - size / 2, _center.Y - size / 2));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _artwork?.Dispose();
        base.Dispose(disposing);
    }
}
