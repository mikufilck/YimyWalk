using System.Numerics;

namespace YimyWalk.Core.Simulation;

public enum VirtualFoodState
{
    Available,
    Claimed,
    Consumed
}

public sealed class VirtualFoodTarget
{
    internal VirtualFoodTarget(Vector2 position) => Position = position;

    public Guid Id { get; } = Guid.NewGuid();
    public Vector2 Position { get; internal set; }
    public VirtualFoodState State { get; internal set; }
    public Guid? ClaimantId { get; internal set; }
    public float VisibleScale { get; internal set; } = 1f;
    internal double AgeSeconds { get; set; }
    internal double ConsumeSeconds { get; set; }
}

/// <summary>
/// Owns program-generated food targets only. It never reads or mutates desktop
/// files, shortcuts, or windows.
/// </summary>
public sealed class VirtualFoodSystem
{
    private const double TargetLifetimeSeconds = 8;
    private const double ClaimedLifetimeSeconds = 60;
    private const double ConsumeLifetimeSeconds = 0.35;
    private readonly List<VirtualFoodTarget> _targets = new();
    private readonly Dictionary<Guid, PetInstance> _petLookup = new();

    public VirtualFoodSystem(int maxTargets = 32)
        => MaxTargets = Math.Clamp(maxTargets, 1, 256);

    public int MaxTargets { get; }
    public IReadOnlyList<VirtualFoodTarget> Targets => _targets;
    public event Action<PetInstance, VirtualFoodTarget>? FoodConsumed;

    public VirtualFoodTarget Spawn(Vector2 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
            throw new ArgumentOutOfRangeException(nameof(position));
        if (_targets.Count >= MaxTargets)
            throw new InvalidOperationException("virtual food target limit reached");
        var target = new VirtualFoodTarget(position);
        _targets.Add(target);
        return target;
    }

    public bool TryClaim(PetInstance pet, Guid targetId)
    {
        ArgumentNullException.ThrowIfNull(pet);
        if (!pet.CanEat)
            return false;
        var target = _targets.FirstOrDefault(item => item.Id == targetId);
        if (target is null || target.State != VirtualFoodState.Available) return false;
        if (_targets.Any(item => item.State == VirtualFoodState.Claimed && item.ClaimantId == pet.InstanceId)) return false;
        Claim(pet, target);
        return true;
    }

    private static void Claim(PetInstance pet, VirtualFoodTarget target)
    {
        target.State = VirtualFoodState.Claimed;
        target.ClaimantId = pet.InstanceId;
        target.AgeSeconds = 0;
        pet.FoodTargetPosition = target.Position;
    }

    public void Prepare(IReadOnlyCollection<PetInstance> pets, bool defaultWalkEnabled)
    {
        foreach (var pet in pets)
            if (pet.FoodTargetPosition is not null) pet.FoodTargetPosition = null;
        if (_targets.Count == 0) return;
        _petLookup.Clear();
        foreach (var pet in pets) _petLookup[pet.InstanceId] = pet;
        foreach (var target in _targets)
        {
            if (target.State != VirtualFoodState.Claimed) continue;
            var pet = target.ClaimantId is { } id && _petLookup.TryGetValue(id, out var found) ? found : null;
            if (pet is not null && pet.FoodTargetPosition is null && pet.CanApproachFood(target.Position, defaultWalkEnabled))
                pet.FoodTargetPosition = target.Position;
            else Release(target, pet);
        }
        foreach (var target in _targets)
        {
            if (target.State != VirtualFoodState.Available) continue;
            PetInstance? nearest = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var pet in pets)
            {
                if (pet.FoodTargetPosition is not null || !pet.CanApproachFood(target.Position, defaultWalkEnabled)) continue;
                var distance = Vector2.DistanceSquared(pet.FootPosition, target.Position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = pet;
                }
            }
            if (nearest is not null) Claim(nearest, target);
        }
        _petLookup.Clear();
    }

    private static void Release(VirtualFoodTarget target, PetInstance? pet)
    {
        target.State = VirtualFoodState.Available;
        target.ClaimantId = null;
        target.AgeSeconds = 0;
        if (pet is not null) pet.FoodTargetPosition = null;
    }

    public void Tick(IEnumerable<PetInstance> pets, double deltaSeconds, bool defaultWalkEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(pets);
        var delta = double.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0, PetEngine.MaxDeltaSeconds) : 0;
        if (delta <= 0 || _targets.Count == 0) return;
        _petLookup.Clear();
        foreach (var pet in pets) _petLookup[pet.InstanceId] = pet;
        var byId = _petLookup;
        foreach (var target in _targets.ToArray())
        {
            target.AgeSeconds += delta;
            var lifetime = target.State == VirtualFoodState.Claimed
                ? ClaimedLifetimeSeconds
                : TargetLifetimeSeconds;
            if (target.State != VirtualFoodState.Consumed && target.AgeSeconds >= lifetime)
            {
                if (byId.TryGetValue(target.ClaimantId ?? Guid.Empty, out var expiredPet)) expiredPet.FoodTargetPosition = null;
                _targets.Remove(target);
                continue;
            }
            if (target.State == VirtualFoodState.Consumed)
            {
                target.ConsumeSeconds += delta;
                target.VisibleScale = Math.Max(0, 1f - (float)(target.ConsumeSeconds / ConsumeLifetimeSeconds));
                if (target.ConsumeSeconds >= ConsumeLifetimeSeconds) _targets.Remove(target);
                continue;
            }
            if (target.State != VirtualFoodState.Claimed || target.ClaimantId is not { } claimantId
                || !byId.TryGetValue(claimantId, out var pet)
                || !pet.CanApproachFood(target.Position, defaultWalkEnabled))
            {
                if (target.State == VirtualFoodState.Claimed)
                {
                    Release(target, byId.GetValueOrDefault(target.ClaimantId ?? Guid.Empty));
                }
                continue;
            }

            if (pet.IsWithinFoodReach(target.Position) && pet.Feed(0.5f))
            {
                pet.FoodTargetPosition = null;
                target.State = VirtualFoodState.Consumed;
                target.ClaimantId = pet.InstanceId;
                target.VisibleScale = 1f;
                FoodConsumed?.Invoke(pet, target);
            }
        }
        _petLookup.Clear();
    }

    public void Clear() => _targets.Clear();

    public void Cancel(Guid id) => _targets.RemoveAll(target => target.Id == id);
}
