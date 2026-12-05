using System.Numerics;
using YimyWalk.Core.Characters;

namespace YimyWalk.Core.Simulation;

public sealed class PetInstance
{
    public const float MinScale = 0.1f;
    public const float MaxScale = 8f;

    private float? _scaleOverride;
    private double _satietySeconds;
    internal AutonomousMotion Autonomy;
    internal JumpCharge Charge;
    internal ClimbMotion Climb = new() { EdgeArmed = true };
    internal DisplayAttachment Attachment = new() { Scale = 1f, EffectiveScale = 1f };

    public PetInstance(CharacterDefinition definition, Vector2 footPosition, Guid? instanceId = null)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        InstanceId = instanceId ?? Guid.NewGuid();
        FootPosition = footPosition;
        State = PetState.Fall;
        Facing = FacingDirection.Right;
    }

    public Guid InstanceId { get; }
    public CharacterDefinition Definition { get; }
    public Vector2 FootPosition { get; internal set; }
    public Vector2 Velocity { get; internal set; }
    public FacingDirection Facing { get; internal set; }
    public PetState State { get; private set; }

    internal void TransitionTo(PetState state)
    {
        if (State == state) return;
        State = state;
        StateTime = 0;
        AnimationTime = 0;
        Autonomy.WalkTargetSeconds = 0;
        Autonomy.IdleTargetSeconds = 0;
    }
    public float StateTime { get; internal set; }
    public float AnimationTime { get; internal set; }
    public bool IsDragging => State == PetState.Dragged;
    internal Vector2? FoodTargetPosition { get; set; }
    public float Hunger { get; private set; }
    public bool IsSatiated => _satietySeconds > 0;
    public float Boredom { get; private set; }
    public PetBehaviorOverrides BehaviorOverrides { get; set; } = PetBehaviorOverrides.Inherit;

    /// <summary>
    /// Per-instance display multiplier. Null means this instance follows the
    /// application-wide display scale. A saved roster can carry the override.
    /// </summary>
    public float? ScaleOverride
    {
        get => _scaleOverride;
        set => _scaleOverride = value is { } custom && float.IsFinite(custom)
            ? Math.Clamp(custom, MinScale, MaxScale)
            : null;
    }

    public float ResolveScale(float globalScale)
    {
        var global = float.IsFinite(globalScale)
            ? Math.Clamp(globalScale, MinScale, MaxScale)
            : 1f;
        return ScaleOverride ?? global;
    }

    public void StartWalking(FacingDirection direction, float durationSeconds = 0)
    {
        Facing = direction;
        TransitionTo(PetState.Walk);
        StateTime = 0;
        Velocity = Vector2.Zero;
        Autonomy.WalkTargetSeconds = float.IsFinite(durationSeconds) && durationSeconds > 0 ? durationSeconds : 0;
    }

    public void StartJump()
    {
        ClearJumpCharge();
        TransitionTo(PetState.Jump);
        StateTime = 0;
        Velocity = new Vector2(Velocity.X, -Definition.Movement.JumpSpeed);
    }

    internal void StartJumpCharge(float duration, float launchSpeed, float maxLaunchSpeed = 0)
    {
        Charge = new JumpCharge
        {
            Duration = float.IsFinite(duration) ? Math.Max(0, duration) : 0,
            LaunchSpeed = float.IsFinite(launchSpeed) ? Math.Max(0, launchSpeed) : Definition.Movement.JumpSpeed,
            MaxLaunchSpeed = float.IsFinite(maxLaunchSpeed) ? Math.Max(0, maxLaunchSpeed) : 0
        };
        TransitionTo(PetState.JumpCharge);
        StateTime = 0;
        Velocity = new Vector2(Velocity.X, 0);
    }

    internal void ClearJumpCharge() => Charge = default;

    internal bool CanEat => State.IsGroundedLocomotion() && !IsSatiated;

    internal bool CanApproachFood(Vector2 position, bool defaultWalkEnabled)
        => CanEat && BehaviorOverrides.ResolveWalkEnabled(defaultWalkEnabled)
            && Math.Abs(FootPosition.Y - position.Y) <= 2f;

    internal bool IsWithinFoodReach(Vector2 position)
        => Vector2.DistanceSquared(FootPosition, position) <= 4f;

    public bool Feed(float amount = 0.35f)
    {
        if (!CanEat)
            return false;
        if (!float.IsFinite(amount) || amount <= 0) return false;
        Hunger = Math.Clamp(Hunger - amount, 0f, 1f);
        _satietySeconds = 30;
        TransitionTo(PetState.Eat);
        StateTime = 0;
        Velocity = Vector2.Zero;
        return true;
    }

    internal void AdvanceNeeds(double deltaSeconds, bool hungerEnabled, float needRate)
    {
        var delta = (float)deltaSeconds;
        _satietySeconds -= deltaSeconds;
        if (_satietySeconds < 1e-9) _satietySeconds = 0;
        if (hungerEnabled)
            Hunger = Math.Clamp(Hunger + Definition.Defaults.HungerIncreasePerMinute / 60f * delta * needRate, 0f, 1f);

        var boredomDelta = State == PetState.Eat ? -0.01f * delta : 0.001f * delta;
        Boredom = Math.Clamp(Boredom + boredomDelta, 0f, 1f);
    }

    public FrameKind GetFrameKind()
        => State switch
        {
            PetState.Walk when Facing == FacingDirection.Left => FrameKind.WalkLeft,
            PetState.Walk => FrameKind.WalkRight,
            PetState.JumpCharge => FrameKind.Jump,
            PetState.Jump => FrameKind.Jump,
            PetState.Apex => FrameKind.Apex,
            PetState.Fall => FrameKind.Fall,
            PetState.Climb => FrameKind.Apex,
            PetState.TopWalk when Facing == FacingDirection.Left => FrameKind.WalkLeft,
            PetState.TopWalk => FrameKind.WalkRight,
            _ => FrameKind.Idle
        };
}
