namespace YimyWalk.Core.Characters;

/// <summary>
/// Immutable, platform-neutral data shared by all instances of one role.
/// It deliberately contains no window, bitmap, or other desktop resource.
/// </summary>
public sealed class CharacterDefinition : IDisposable
{
    private int _disposed;

    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required int CellWidth { get; init; }
    public required int CellHeight { get; init; }
    public required float Scale { get; init; }
    public required Anchor Anchor { get; init; }
    private IReadOnlyList<CharacterFrame> _frames = Array.Empty<CharacterFrame>();
    private IReadOnlyDictionary<string, CharacterActionClip> _actions = EmptyActions;
    private static readonly IReadOnlyDictionary<string, CharacterActionClip> EmptyActions =
        new Dictionary<string, CharacterActionClip>(StringComparer.OrdinalIgnoreCase);

    public required IReadOnlyList<CharacterFrame> Frames { get => _frames; init => _frames = Array.AsReadOnly(value.ToArray()); }
    public IReadOnlyDictionary<string, CharacterActionClip> Actions
    {
        get => _actions;
        init => _actions = value is null || value.Count == 0
            ? EmptyActions
            : new Dictionary<string, CharacterActionClip>(value, StringComparer.OrdinalIgnoreCase);
    }
    public required CharacterMovement Movement { get; init; }
    public required CharacterDefaults Defaults { get; init; }
    public required DialogueSet Dialogue { get; init; }
    public CharacterAnimation Animation { get; init; } = new(3, 8);
    public SpriteSampling Sampling { get; init; } = SpriteSampling.Nearest;
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public CharacterFrame SelectFrame(FrameKind kind, float animationSeconds = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);

        var walking = kind is FrameKind.WalkRight or FrameKind.WalkLeft;
        var sequence = walking ? Animation.WalkFrames : Animation.IdleFrames;
        var seconds = float.IsFinite(animationSeconds) ? Math.Max(0, animationSeconds) : 0;
        var offset = (int)((double)seconds * (walking ? Animation.WalkFps : Animation.IdleFps) % sequence.Count);
        var index = kind switch { FrameKind.Idle => sequence[offset], FrameKind.WalkRight or FrameKind.WalkLeft => sequence[offset], FrameKind.Jump => 6, FrameKind.Apex => 7, _ => 8 };
        return kind == FrameKind.WalkLeft ? Frames[index] with { Kind = kind, Mirrored = true } : Frames[index];
    }

    public CharacterFrame? SelectActionFrame(string actionName, float elapsedSeconds = 0, bool mirrored = false)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (string.IsNullOrWhiteSpace(actionName) || !_actions.TryGetValue(actionName, out var clip) || clip.Frames.Count == 0)
            return null;
        var seconds = float.IsFinite(elapsedSeconds) ? Math.Max(0, elapsedSeconds) : 0;
        var raw = (int)((double)seconds * clip.Fps);
        var index = clip.Loop ? raw % clip.Frames.Count : Math.Min(clip.Frames.Count - 1, raw);
        var frame = clip.Frames[index];
        return mirrored ? frame with { Mirrored = true } : frame;
    }

    public CharacterFrame SelectEatFrame(float stateSeconds = 0, bool mirrored = false)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        if (SelectActionFrame("eat", stateSeconds, mirrored) is { } actionFrame)
            return actionFrame;
        if (Animation.EatFrames is { Count: > 0 } sequence)
        {
            var seconds = float.IsFinite(stateSeconds) ? Math.Max(0, stateSeconds) : 0;
            var offset = Math.Min(sequence.Count - 1, (int)((double)seconds * Animation.EatFps));
            var frame = Frames[sequence[offset]];
            return mirrored ? frame with { Mirrored = true } : frame;
        }
        return SelectFrame(FrameKind.Idle, stateSeconds);
    }

    /// <summary>
    /// Character frames are managed-memory snapshots. The method is idempotent
    /// so a catalog and its renderer leases can safely converge on disposal.
    /// </summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _disposed, 1);
        _frames = Array.Empty<CharacterFrame>();
        _actions = EmptyActions;
    }
}
