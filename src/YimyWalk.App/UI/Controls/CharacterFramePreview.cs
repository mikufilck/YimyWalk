using YimyWalk.App.Rendering;
using YimyWalk.Core.Characters;

namespace YimyWalk.App.UI.Controls;

internal enum PreviewActionMode
{
    StaticIdle,
    IdleLoop,
    WalkLoop,
    JumpLoop
}

internal sealed class CharacterFramePreview : UserControl
{
    private readonly FrameSurfaceCache _cache;
    private readonly System.Windows.Forms.Timer _animationTimer = new() { Interval = 50 };
    private CharacterDefinition? _definition;
    private RenderedSurface? _surface;
    private SurfaceLease? _surfaceLease;
    private PreviewActionMode _actionMode = PreviewActionMode.StaticIdle;
    private float _elapsedSeconds;
    private bool _mirrored;

    public CharacterFramePreview(FrameSurfaceCache cache)
    {
        _cache = cache;
        BackColor = UiTheme.Preview;
        BorderStyle = BorderStyle.None;
        MinimumSize = new Size(120, 120);
        Size = new Size(180, 180);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor, true);
        Resize += (_, _) => Invalidate();
        VisibleChanged += (_, _) => UpdateTimerState();
        _animationTimer.Tick += (_, _) => AdvanceAnimation();
    }

    public CharacterDefinition? Definition => _definition;
    public int? CurrentFrameIndex => _surface?.FrameIndex;
    public PreviewActionMode ActionMode => _actionMode;

    public void SetActionMode(PreviewActionMode mode)
    {
        if (_actionMode == mode) return;
        _actionMode = mode;
        _elapsedSeconds = 0;
        if (_definition is not null && !_definition.IsDisposed)
            ApplyCurrentFrame();
        UpdateTimerState();
    }

    public void ShowIdleFrame(CharacterDefinition? definition)
    {
        if (ReferenceEquals(_definition, definition) && _surface is not null) return;
        ReleaseCurrent();
        if (definition is null || definition.IsDisposed || definition.Frames.Count == 0) return;

        _definition = definition;
        _elapsedSeconds = 0;
        _cache.RetainDefinition(definition);
        try
        {
            ApplyCurrentFrame();
            UpdateTimerState();
        }
        catch
        {
            ReleaseCurrent();
            throw;
        }
    }

    private void AdvanceAnimation()
    {
        if (_definition is null || _definition.IsDisposed || _actionMode == PreviewActionMode.StaticIdle)
        {
            _animationTimer.Stop();
            return;
        }
        _elapsedSeconds += 0.05f;
        ApplyCurrentFrame();
    }

    private void ApplyCurrentFrame()
    {
        if (_definition is null || _definition.IsDisposed) return;
        var frame = _actionMode switch
        {
            PreviewActionMode.IdleLoop => _definition.SelectFrame(FrameKind.Idle, _elapsedSeconds),
            PreviewActionMode.WalkLoop => _definition.SelectFrame(FrameKind.WalkRight, _elapsedSeconds),
            PreviewActionMode.JumpLoop => SelectJumpPreviewFrame(_definition, _elapsedSeconds),
            _ => _definition.SelectFrame(FrameKind.Idle, 0)
        };
        if (_surface is not null && _surface.FrameIndex == frame.Index && _mirrored == frame.Mirrored) return;
        var nextLease = _cache.Acquire(_definition, frame, mirrored: frame.Mirrored, 1f);
        var previous = _surfaceLease;
        _surfaceLease = nextLease;
        _surface = nextLease.Surface;
        _mirrored = frame.Mirrored;
        previous?.Dispose();
        Invalidate();
    }

    private static CharacterFrame SelectJumpPreviewFrame(CharacterDefinition definition, float seconds)
    {
        var phase = seconds % 1.2f;
        var kind = phase < 0.45f ? FrameKind.Jump : phase < 0.65f ? FrameKind.Apex : FrameKind.Fall;
        return definition.SelectFrame(kind, seconds);
    }

    private void UpdateTimerState()
    {
        _animationTimer.Enabled = !IsDisposed && Visible && _definition is not null && _actionMode != PreviewActionMode.StaticIdle;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animationTimer.Stop();
            _animationTimer.Dispose();
            ReleaseCurrent();
        }
        base.Dispose(disposing);
    }

    private void ReleaseCurrent()
    {
        _animationTimer.Stop();
        _surfaceLease?.Dispose();
        _surfaceLease = null;
        if (_definition is not null) _cache.ReleaseDefinition(_definition);
        _definition = null;
        _surface = null;
        _mirrored = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_surface is null || _surface.Bitmap.Width <= 0 || _surface.Bitmap.Height <= 0) return;

        var client = ClientRectangle;
        client.Inflate(-Padding.Horizontal / 2, -Padding.Vertical / 2);
        const int margin = 4;
        client.Inflate(-margin, -margin);
        if (client.Width <= 0 || client.Height <= 0) return;
        var source = _surface.Bitmap;
        var ratio = Math.Min(client.Width / (float)source.Width, client.Height / (float)source.Height);
        if (ratio <= 0) return;
        var destinationWidth = Math.Max(1, (int)Math.Round(source.Width * ratio));
        var destinationHeight = Math.Max(1, (int)Math.Round(source.Height * ratio));
        var destination = new Rectangle(
            client.X + (client.Width - destinationWidth) / 2,
            client.Y + (client.Height - destinationHeight) / 2,
            destinationWidth,
            destinationHeight);

        var state = e.Graphics.Save();
        try
        {
            e.Graphics.InterpolationMode = _definition?.Sampling == SpriteSampling.Smooth
                ? System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic
                : System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            e.Graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
            e.Graphics.DrawImage(source, destination, 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        }
        finally { e.Graphics.Restore(state); }
    }
}
