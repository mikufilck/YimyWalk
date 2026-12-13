namespace YimyWalk.Core.Simulation;

public readonly record struct DialogueEventSignal(Guid PetId, string Group);

/// <summary>
/// Tracks pet-level and local-clock dialogue event triggers (hungry, idle_long,
/// fall, morning, night) with per-event deduplication and sleep-jump protection.
/// </summary>
public sealed class DialogueEventTracker
{
    public const float HungryThreshold = 0.7f;
    public const float HungryRearmThreshold = 0.4f;
    public const float IdleLongSeconds = 25f;
    public const float HighFallSpeedThreshold = 650f;
    public const float HighFallDistanceThreshold = 220f;
    private static readonly TimeSpan SleepJumpThreshold = TimeSpan.FromMinutes(5);

    private readonly Func<DateTimeOffset> _localNow;
    private readonly Dictionary<Guid, PetEventState> _states = new();
    private DateTimeOffset? _lastObservedLocalTime;
    private (DateOnly Date, string Period)? _lastTimeGreeting;

    public DialogueEventTracker(Func<DateTimeOffset>? localNow = null)
        => _localNow = localNow ?? (() => DateTimeOffset.Now);

    public void Sample(IReadOnlyCollection<PetInstance> pets, List<DialogueEventSignal> output)
    {
        ArgumentNullException.ThrowIfNull(pets);
        ArgumentNullException.ThrowIfNull(output);
        if (pets.Count == 0)
        {
            _states.Clear();
            return;
        }

        // 1. Local time-of-day greeting (morning/night), deduplicated per day and never replayed after sleep.
        var now = _localNow();
        if (_lastObservedLocalTime is null)
        {
            _lastObservedLocalTime = now;
        }
        else
        {
            var wallJump = now - _lastObservedLocalTime.Value;
            _lastObservedLocalTime = now;
            if (wallJump >= TimeSpan.Zero && wallJump <= SleepJumpThreshold)
            {
                var period = GetTimePeriod(now.Hour);
                if (period is not null)
                {
                    var key = (DateOnly.FromDateTime(now.Date), period);
                    if (_lastTimeGreeting != key)
                    {
                        _lastTimeGreeting = key;
                        var speaker = pets.FirstOrDefault(pet => pet.State != PetState.Dragged);
                        if (speaker is not null) output.Add(new DialogueEventSignal(speaker.InstanceId, period));
                    }
                }
            }
        }

        // 2. Per-pet state/need signals.
        foreach (var pet in pets)
        {
            if (!_states.TryGetValue(pet.InstanceId, out var state))
            {
                state = new PetEventState { LastState = pet.State, FallStartY = pet.FootPosition.Y };
                _states[pet.InstanceId] = state;
            }

            if (pet.Hunger >= HungryThreshold && !state.HungrySignaled)
            {
                state.HungrySignaled = true;
                output.Add(new DialogueEventSignal(pet.InstanceId, "hungry"));
            }
            else if (pet.Hunger <= HungryRearmThreshold)
            {
                state.HungrySignaled = false;
            }

            if (pet.State == PetState.Idle)
            {
                if (pet.StateTime >= IdleLongSeconds && !state.IdleLongSignaled)
                {
                    state.IdleLongSignaled = true;
                    output.Add(new DialogueEventSignal(pet.InstanceId, "idle_long"));
                }
            }
            else
            {
                state.IdleLongSignaled = false;
            }

            if (pet.State == PetState.Fall)
            {
                if (state.LastState != PetState.Fall)
                {
                    state.FallStartY = pet.FootPosition.Y;
                    state.FallSignaled = false;
                }
                if (!state.FallSignaled
                    && (pet.Velocity.Y >= HighFallSpeedThreshold
                        || pet.FootPosition.Y - state.FallStartY >= HighFallDistanceThreshold))
                {
                    state.FallSignaled = true;
                    output.Add(new DialogueEventSignal(pet.InstanceId, "fall"));
                }
            }
            else
            {
                state.FallSignaled = false;
            }

            state.LastState = pet.State;
        }
    }

    public void RemovePet(Guid petId) => _states.Remove(petId);

    public void Clear()
    {
        _states.Clear();
        _lastObservedLocalTime = null;
        _lastTimeGreeting = null;
    }

    private static string? GetTimePeriod(int hour)
        => hour is >= 6 and < 11 ? "morning"
            : hour >= 22 || hour < 5 ? "night"
            : null;

    private sealed class PetEventState
    {
        public PetState LastState;
        public float FallStartY;
        public bool HungrySignaled;
        public bool IdleLongSignaled;
        public bool FallSignaled;
    }
}
