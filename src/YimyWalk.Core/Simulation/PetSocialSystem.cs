using System.Numerics;

namespace YimyWalk.Core.Simulation;

public readonly record struct SocialEncounter(PetInstance First, PetInstance Second);

/// <summary>
/// Lightweight spatial-partitioned pet-to-pet greetings and anti-stacking separation.
/// Uses 1D X-bucketing so encounter queries stay O(N) even at 100+ active pets.
/// </summary>
public sealed class PetSocialSystem
{
    public const float CellSize = 96f;
    public const float MinGreetingDistance = 16f;
    public const float MaxGreetingDistance = 72f;
    public const float SeparationDistance = 14f;
    public const float SamePlaneToleranceY = 6f;
    public const double PerPetCooldownSeconds = 20.0;

    private readonly Dictionary<int, List<PetInstance>> _buckets = new();
    private readonly Dictionary<Guid, double> _lastSocial = new();
    private readonly List<int> _usedBuckets = new();

    public void Tick(IReadOnlyCollection<PetInstance> pets, double nowSeconds, bool enabled, List<SocialEncounter> encounters)
    {
        ArgumentNullException.ThrowIfNull(pets);
        ArgumentNullException.ThrowIfNull(encounters);
        if (!enabled || pets.Count < 2 || !double.IsFinite(nowSeconds)) return;

        // Populate spatial buckets with eligible grounded, non-eating pets.
        foreach (var bucket in _usedBuckets) _buckets[bucket].Clear();
        _usedBuckets.Clear();

        foreach (var pet in pets)
        {
            if (!IsSocialCandidate(pet)) continue;
            var key = (int)MathF.Floor(pet.FootPosition.X / CellSize);
            if (!_buckets.TryGetValue(key, out var list))
                _buckets[key] = list = new List<PetInstance>(4);
            if (list.Count == 0) _usedBuckets.Add(key);
            list.Add(pet);
        }

        foreach (var bucketKey in _usedBuckets)
        {
            var primary = _buckets[bucketKey];
            for (var i = 0; i < primary.Count; i++)
            {
                var a = primary[i];
                // Same bucket pairs (j > i avoids duplicates).
                for (var j = i + 1; j < primary.Count; j++)
                    TryInteract(a, primary[j], nowSeconds, encounters);

                // Right neighbor bucket (bucketKey + 1 covers cross-boundary pairs without duplicates).
                if (_buckets.TryGetValue(bucketKey + 1, out var right))
                {
                    for (var j = 0; j < right.Count; j++)
                        TryInteract(a, right[j], nowSeconds, encounters);
                }
            }
        }
    }

    public void RemovePet(Guid id) => _lastSocial.Remove(id);

    public void Clear()
    {
        _lastSocial.Clear();
        foreach (var list in _buckets.Values) list.Clear();
        _usedBuckets.Clear();
    }

    private void TryInteract(PetInstance a, PetInstance b, double nowSeconds, List<SocialEncounter> encounters)
    {
        if (MathF.Abs(a.FootPosition.Y - b.FootPosition.Y) > SamePlaneToleranceY) return;
        var dx = b.FootPosition.X - a.FootPosition.X;
        var absDx = MathF.Abs(dx);

        // Gentle anti-stacking: if two walking pets overlap too closely, reverse one.
        if (absDx < SeparationDistance)
        {
            if (a.State == PetState.Walk && b.State == PetState.Walk && a.Facing == b.Facing)
            {
                b.Facing = b.Facing == FacingDirection.Left ? FacingDirection.Right : FacingDirection.Left;
            }
            return;
        }

        if (absDx < MinGreetingDistance || absDx > MaxGreetingDistance) return;
        if (IsOnCooldown(a.InstanceId, nowSeconds) || IsOnCooldown(b.InstanceId, nowSeconds)) return;

        // Face each other and pause briefly to greet.
        a.Facing = dx >= 0 ? FacingDirection.Right : FacingDirection.Left;
        b.Facing = dx >= 0 ? FacingDirection.Left : FacingDirection.Right;
        if (a.State == PetState.Walk) { a.TransitionTo(PetState.Idle); a.Velocity = Vector2.Zero; }
        if (b.State == PetState.Walk) { b.TransitionTo(PetState.Idle); b.Velocity = Vector2.Zero; }

        _lastSocial[a.InstanceId] = nowSeconds;
        _lastSocial[b.InstanceId] = nowSeconds;
        encounters.Add(new SocialEncounter(a, b));
    }

    private bool IsOnCooldown(Guid petId, double nowSeconds)
        => _lastSocial.TryGetValue(petId, out var last) && nowSeconds - last < PerPetCooldownSeconds;

    private static bool IsSocialCandidate(PetInstance pet)
        => pet.State.IsGroundedLocomotion() && pet.FoodTargetPosition is null;
}
