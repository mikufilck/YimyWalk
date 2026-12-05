using YimyWalk.App.Rendering;

namespace YimyWalk.App.Windows;

internal sealed class BubbleWindow : PassiveLayeredWindow
{
    private readonly string _text;
    private BubbleArtwork? _artwork;
    private int _renderedDpi;
    private Size _available;
    private Rectangle? _petBounds;

    public BubbleWindow(string text, Point anchor)
    {
        _text = text;
        Location = anchor;
        try { Rebuild(DeviceDpi, Screen.FromPoint(anchor).WorkingArea.Size); }
        catch { Dispose(); throw; }
    }

    internal void ShowPassive()
    {
        _ = Handle;
        Rebuild(DeviceDpi, Screen.FromRectangle(_petBounds ?? Bounds).WorkingArea.Size);
        if (_petBounds is { } pet) PositionAbove(pet, DeviceDpi);
        Present();
        ShowAtCurrentPosition(topMost: true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Rebuild(e.DeviceDpiNew, Screen.FromRectangle(_petBounds ?? Bounds).WorkingArea.Size);
        if (_petBounds is { } pet) PositionAbove(pet, e.DeviceDpiNew);
        Present();
    }

    public void MoveAbove(Rectangle petBounds, int dpi)
    {
        _petBounds = petBounds;
        var changed = Rebuild(dpi, Screen.FromRectangle(petBounds).WorkingArea.Size);
        PositionAbove(petBounds, dpi);
        if (changed) Present();
    }

    private bool Rebuild(int dpi, Size available)
    {
        if (_artwork is not null && dpi == _renderedDpi && available == _available) return false;
        var next = BubbleRenderer.Render(_text, dpi, available);
        var previous = _artwork;
        _artwork = next;
        _renderedDpi = dpi;
        _available = available;
        ClientSize = next.Pixels.Size;
        previous?.Dispose();
        return true;
    }

    private void PositionAbove(Rectangle petBounds, int dpi)
        => Location = BubbleRenderer.Place(petBounds, Size, Screen.FromRectangle(petBounds).WorkingArea, dpi);

    private void Present()
    {
        if (IsHandleCreated && !IsDisposed && _artwork is not null)
            LayeredWindowRenderer.Present(Handle, _artwork.Pixels, Location);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _artwork?.Dispose(); _artwork = null; }
        base.Dispose(disposing);
    }
}
