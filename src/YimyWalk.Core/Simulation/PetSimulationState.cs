namespace YimyWalk.Core.Simulation;

internal struct AutonomousMotion
{
    public bool TimersInitialized;
    public float JumpAttemptDelay;
    public float ClimbAttemptDelay;
    public float WalkTargetSeconds;
    public float IdleTargetSeconds;
}

internal struct JumpCharge
{
    public float Elapsed;
    public float Duration;
    public float LaunchSpeed;
    public float MaxLaunchSpeed;
}

internal struct ClimbMotion
{
    public bool EdgeArmed;
    public string? LastAttemptDisplayId;
    public FacingDirection Side;
    public float TopY;
    public float EdgeX;
    public float TopDropDelay;
}

internal struct DisplayAttachment
{
    public string? Id;
    public WorldRect Area;
    public float Scale;
    public float EffectiveScale;
}
