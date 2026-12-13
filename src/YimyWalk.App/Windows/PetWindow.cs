using System.Numerics;
using YimyWalk.App.Rendering;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.Windows;

internal sealed class PetWindow : Form
{
    private const byte OpaqueThreshold = 12;
    private readonly PetSession _session;
    private readonly FrameSurfaceCache _cache;
    private float _globalScale;
    private RenderedSurface? _surface;
    private SurfaceLease? _surfaceLease;
    private RenderedSurface? _lastPresented;
    private Point _lastPresentedLocation;
    private float _renderedScale;
    private bool _renderedMirrored;
    private bool _visibleRequested = true;
    private bool _clickThrough;
    private bool _pressed;
    private bool _dragging;
    private Point _pressCursor;
    private Point _lastCursor;
    private double _lastCursorSeconds;
    private readonly Host.IMonotonicClock _clock;
    private Vector2 _dragVelocity;
    private Point _grabOffset;
    private bool _cacheDefinitionRetained;
    private float _dpiScale = 1f;
    public event Action<string>? Interaction;
    public event Action? ContextRequested;

    public PetWindow(PetInstance instance, PetSession session, FrameSurfaceCache cache, float globalScale = 1f, Host.IMonotonicClock? clock = null, bool clickThrough = false)
    {
        _clock = clock ?? Host.StopwatchClock.Instance;
        _clickThrough = clickThrough;
        Instance = instance;
        _session = session;
        _cache = cache;
        _cache.RetainDefinition(instance.Definition);
        _cacheDefinitionRetained = true;
        _globalScale = Math.Clamp(globalScale, 0.1f, 8f);
        FormBorderStyle = FormBorderStyle.None;
        // The window size is supplied in device pixels by the renderer. Dpi
        // scaling keeps WinForms from applying its default Font-based
        // AutoScale path each time a pet is created on another monitor.
        AutoScaleMode = AutoScaleMode.Dpi;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        DoubleBuffered = false;
        BackColor = Color.Magenta;
        MouseDown += HandleMouseDown;
        MouseMove += HandleMouseMove;
        MouseUp += HandleMouseUp;
        MouseCaptureChanged += (_, _) => EndGesture();
        Deactivate += (_, _) => EndGesture();
        try { RefreshFrame(); }
        catch { Dispose(); throw; }
    }

    public PetInstance Instance { get; }
    public bool ClickThroughEnabled
    {
        get => _clickThrough;
        set
        {
            if (_clickThrough == value) return;
            _clickThrough = value;
            if (value) EndGesture();
            if (IsHandleCreated) ApplyClickThroughStyle();
        }
    }
    internal int? PresentedFrameIndex => _lastPresented?.FrameIndex;
    internal Point? FoodMouth => _lastPresented is { } frame
        ? new Point(_lastPresentedLocation.X + frame.Bitmap.Width / 2,
            _lastPresentedLocation.Y + (int)Math.Round(frame.Bitmap.Height * .56f))
        : null;

    public void SetGlobalScale(float scale)
    {
        var previousEffective = EffectiveScale;
        _globalScale = Math.Clamp(scale, 0.1f, 8f);
        // A custom instance replaces the global multiplier. Keep the new
        // global value cached so clearing the override uses it, but do not
        // resize this window while the override is active.
        if (Math.Abs(previousEffective - EffectiveScale) > 0.0001f)
            RefreshFrame();
    }

    protected override void Dispose(bool disposing)
    {
        _surfaceLease?.Dispose();
        _surfaceLease = null;
        if (_cacheDefinitionRetained)
        {
            _cacheDefinitionRetained = false;
            _cache.ReleaseDefinition(Instance.Definition);
        }

        base.Dispose(disposing);
    }

    public void SetVisibleWithoutActivation(bool visible)
    {
        if (!visible) EndGesture();
        _visibleRequested = visible;
        if (!IsHandleCreated)
        {
            if (visible)
            {
                RefreshFrame();
                Show();
                RefreshFrame();
            }
            return;
        }

        if (visible) RefreshFrame();
        NativeMethods.ShowWindow(Handle, visible ? NativeMethods.SW_SHOWNOACTIVATE : NativeMethods.SW_HIDE);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            if (_clickThrough) parameters.ExStyle |= NativeMethods.WS_EX_TRANSPARENT;
            return parameters;
        }
    }

    public void RefreshFrame()
    {
        if (IsDisposed || !_visibleRequested) return;
        var nextDpiScale = _session.Surface.DisplayScaleForPoint(Instance.FootPosition);
        if (float.IsFinite(nextDpiScale) && nextDpiScale > 0)
            _dpiScale = nextDpiScale;
        var definition = Instance.Definition;
        var eating = Instance.State == PetState.Eat;
        var frame = eating
            ? definition.SelectEatFrame(Instance.StateTime)
            : Instance.State == PetState.Dragged && definition.SelectActionFrame("dragged", Instance.StateTime) is { } draggedFrame
                ? draggedFrame
                : definition.SelectFrame(Instance.GetFrameKind(), Instance.AnimationTime);
        var scale = EffectiveScale;
        var anchor = eating && definition.Actions.TryGetValue("eat", out var eatClip)
            ? eatClip.Anchor
            : Instance.State == PetState.Dragged && definition.Actions.TryGetValue("dragged", out var dragClip)
                ? dragClip.Anchor
                : definition.Anchor;
        var x = (int)Math.Round(Instance.FootPosition.X - anchor.X * scale);
        var y = (int)Math.Round(Instance.FootPosition.Y - anchor.Y * scale);
        if (eating && Instance.StateTime < .48f)
            y += (int)Math.Round((1 - Math.Cos(Instance.StateTime * 2 * Math.PI / .24)) * _dpiScale * 1.25);
        var location = new Point(x, y);
        var sameSurface = _surface is not null && ReferenceEquals(_surface, _lastPresented)
            && _surface.FrameIndex == frame.Index && _renderedMirrored == frame.Mirrored
            && _renderedScale == scale;
        if (sameSurface && _lastPresentedLocation == location) return;
        if (sameSurface && IsHandleCreated)
        {
            LayeredWindowRenderer.Move(Handle, location);
            _lastPresentedLocation = location;
            return;
        }
        var nextLease = _cache.Acquire(Instance.Definition, frame, frame.Mirrored, scale);
        var previousLease = _surfaceLease;
        _surfaceLease = nextLease;
        _surface = nextLease.Surface;
        _renderedScale = scale;
        _renderedMirrored = frame.Mirrored;
        previousLease?.Dispose();
        if (!IsHandleCreated)
        {
            // Set the target monitor before creating/resizing the native handle so
            // WinForms can apply that monitor's DPI instead of the primary screen's.
            if (Location != location) Location = location;
            if (ClientSize != _surface.Bitmap.Size) ClientSize = _surface.Bitmap.Size;
            return;
        }
        if (Location != location) Location = location;
        if (ClientSize != _surface.Bitmap.Size) ClientSize = _surface.Bitmap.Size;
        if (ReferenceEquals(_lastPresented, _surface))
        {
            _lastPresentedLocation = location;
            return;
        }
        LayeredWindowRenderer.Present(Handle, _surface, location);
        _lastPresented = _surface;
        _lastPresentedLocation = location;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            m.Result = (IntPtr)NativeMethods.MA_NOACTIVATE;
            return;
        }
        if (m.Msg == NativeMethods.WM_NCHITTEST && _surface is not null)
        {
            if (_clickThrough)
            {
                m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                return;
            }
            // WM_NCHITTEST supplies the screen coordinate being queried in
            // lParam. Do not read the mutable global cursor here: Windows can
            // probe a point while the cursor is elsewhere (for example during
            // hit-test routing or on a negative-coordinate display).
            var screenPoint = new Point(
                unchecked((short)m.LParam.ToInt64()),
                unchecked((short)(m.LParam.ToInt64() >> 16)));
            var point = PointToClient(screenPoint);
            if (!IsOpaque(point))
            {
                m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                return;
            }
            m.Result = (IntPtr)NativeMethods.HTCLIENT;
            return;
        }
        base.WndProc(ref m);
    }

    private void HandleMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !IsOpaque(e.Location)) return;
        _pressed = true;
        _grabOffset = new Point(e.X, e.Y);
        _pressCursor = _lastCursor = Cursor.Position;
        _lastCursorSeconds = _clock.Seconds;
        Capture = true;
    }

    private void HandleMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_pressed) return;
        var cursor = Cursor.Position;
        if (!_dragging)
        {
            var threshold = SystemInformation.DragSize;
            var deadZone = new Rectangle(_pressCursor.X - threshold.Width / 2, _pressCursor.Y - threshold.Height / 2,
                threshold.Width, threshold.Height);
            if (deadZone.Contains(cursor)) return;
            _dragging = _session.BeginDrag(Instance.InstanceId);
            if (!_dragging) return;
        }
        var now = _clock.Seconds;
        var delta = (float)Math.Max(0.001, now - _lastCursorSeconds);
        var scale = EffectiveScale;
        var toss = new Vector2((cursor.X - _lastCursor.X) / delta, (cursor.Y - _lastCursor.Y) / delta);
        _lastCursor = cursor;
        _lastCursorSeconds = now;
        _session.MoveDraggedPet(Instance.InstanceId, new Vector2(
            cursor.X - _grabOffset.X + Instance.Definition.Anchor.X * (float)scale,
            cursor.Y - _grabOffset.Y + Instance.Definition.Anchor.Y * (float)scale));
        _dragVelocity = toss;
    }

    private void HandleMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right && !_pressed && IsOpaque(e.Location))
            ContextRequested?.Invoke();
        else if (e.Button == MouseButtons.Left)
        {
            var clicked = _pressed && !_dragging && IsOpaque(e.Location);
            EndGesture();
            if (clicked) Interaction?.Invoke("clicked");
        }
    }

    private void EndGesture()
    {
        if (!_pressed) return;
        _pressed = false;
        var dragged = _dragging;
        _dragging = false;
        Capture = false;
        if (!dragged) return;
        _session.EndDrag(Instance.InstanceId, _dragVelocity);
        Interaction?.Invoke("dragged");
        _dragVelocity = Vector2.Zero;
    }

    private bool IsOpaque(Point point) => _surface is { } surface
        && point.X >= 0 && point.Y >= 0 && point.X < surface.Bitmap.Width && point.Y < surface.Bitmap.Height
        && surface.Alpha[point.Y * surface.Bitmap.Width + point.X] >= OpaqueThreshold;

    private void ApplyClickThroughStyle()
    {
        var style = NativeMethods.GetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        var updated = _clickThrough
            ? style | NativeMethods.WS_EX_TRANSPARENT
            : style & ~NativeMethods.WS_EX_TRANSPARENT;
        if (updated != style)
            NativeMethods.SetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE, new IntPtr(updated));
    }

    private float EffectiveScale
        => PetLimits.EffectiveScale(Instance.Definition.CellWidth, Instance.Definition.CellHeight,
            Instance.Definition.Scale * Instance.ResolveScale(_globalScale) * _dpiScale);
}
