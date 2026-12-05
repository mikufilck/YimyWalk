using YimyWalk.Core.Settings;

namespace YimyWalk.Core.Simulation;

/// <summary>A validated snapshot of the options used for one simulation tick.</summary>
public sealed record PetRuntimeSettings
{
    public static PetRuntimeSettings Defaults { get; } = new();

    private float _needRate = 1f;
    private float _activityRate = 1f;
    private float _jumpDesire = SettingsDocument.DefaultJumpDesire;
    private float _climbDesire = SettingsDocument.DefaultClimbDesire;
    private float _windowJumpDesire = SettingsDocument.DefaultWindowJumpDesire;
    private float _globalScale = 1f;

    public bool HungerEnabled { get; init; } = true;
    public bool DefaultWalkEnabled { get; init; } = true;
    public float NeedRate { get => _needRate; init => _needRate = Bound(value, 0f, SettingsDocument.MaxActivityRate, 1f); }
    public float ActivityRate { get => _activityRate; init => _activityRate = Bound(value, SettingsDocument.MinActivityRate, SettingsDocument.MaxActivityRate, 1f); }
    public float JumpDesire { get => _jumpDesire; init => _jumpDesire = Desire(value, SettingsDocument.DefaultJumpDesire); }
    public float ClimbDesire { get => _climbDesire; init => _climbDesire = Desire(value, SettingsDocument.DefaultClimbDesire); }
    public float WindowJumpDesire { get => _windowJumpDesire; init => _windowJumpDesire = Desire(value, SettingsDocument.DefaultWindowJumpDesire); }
    public float GlobalScale { get => _globalScale; init => _globalScale = Bound(value, PetInstance.MinScale, PetInstance.MaxScale, 1f); }

    private static float Desire(float value, float fallback)
        => Bound(value, SettingsDocument.MinDesire, SettingsDocument.MaxDesire, fallback);

    private static float Bound(float value, float minimum, float maximum, float fallback)
        => float.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
