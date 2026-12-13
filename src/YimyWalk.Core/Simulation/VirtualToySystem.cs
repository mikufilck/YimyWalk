using System.Numerics;

namespace YimyWalk.Core.Simulation;

public sealed class VirtualToyTarget
{
    internal VirtualToyTarget(Vector2 position, Vector2 velocity, float radius)
    {
        Position = position;
        Velocity = velocity;
        Radius = radius;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public Vector2 Position { get; internal set; }
    public Vector2 Velocity { get; internal set; }
    public float Radius { get; }
    public float RotationRadians { get; internal set; }
    public double AgeSeconds { get; internal set; }
    internal double BatCooldownSeconds { get; set; }
}

/// <summary>
/// Program-generated bouncy toy ball that obeys desktop working-area bounds
/// and invites grounded pets to chase and playfully bat it.
/// </summary>
public sealed class VirtualToySystem
{
    public const float Gravity = 980f;
    public const float BounceRestitution = 0.68f;
    public const float GroundFrictionPerSecond = 2.2f;
    public const double DefaultLifetimeSeconds = 28.0;
    public const float ChaseRangePixels = 340f;
    public const float BatReachPixels = 28f;
    public const float DefaultRadius = 15f;

    private readonly List<VirtualToyTarget> _targets = new();

    public VirtualToySystem(int maxTargets = 8) => MaxTargets = Math.Clamp(maxTargets, 1, 32);

    public int MaxTargets { get; }
    public IReadOnlyList<VirtualToyTarget> Targets => _targets;
    public event Action<PetInstance, VirtualToyTarget>? ToyBatted;

    public VirtualToyTarget Spawn(Vector2 position, Vector2 velocity, float radius = DefaultRadius)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y)
            || !float.IsFinite(velocity.X) || !float.IsFinite(velocity.Y))
            throw new ArgumentOutOfRangeException(nameof(position));
        if (_targets.Count >= MaxTargets)
            throw new InvalidOperationException("virtual toy limit reached");
        var toy = new VirtualToyTarget(position, velocity, Math.Clamp(radius, 8f, 40f));
        _targets.Add(toy);
        return toy;
    }

    public void Tick(
        IReadOnlyCollection<PetInstance> pets,
        IWorldSurface surface,
        IRandomSource random,
        double deltaSeconds,
        bool defaultWalkEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(pets);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(random);
        var elapsed = double.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0, PetEngine.MaxDeltaSeconds) : 0;
        var delta = (float)elapsed;
        if (delta <= 0 || _targets.Count == 0) return;

        foreach (var toy in _targets.ToArray())
        {
            toy.AgeSeconds += elapsed;
            if (toy.AgeSeconds >= DefaultLifetimeSeconds)
            {
                _targets.Remove(toy);
                continue;
            }
            if (toy.BatCooldownSeconds > 0)
                toy.BatCooldownSeconds = Math.Max(0, toy.BatCooldownSeconds - elapsed);

            var area = surface.WorkingAreaForPoint(toy.Position);
            var vy = toy.Velocity.Y + Gravity * delta;
            var vx = toy.Velocity.X;
            var nextX = toy.Position.X + vx * delta;
            var nextY = toy.Position.Y + vy * delta;
            var floorY = area.Bottom - toy.Radius;
            var leftX = area.Left + toy.Radius;
            var rightX = area.Right - toy.Radius;

            if (nextY >= floorY)
            {
                nextY = floorY;
                vy = MathF.Abs(vy) > 55f ? -vy * BounceRestitution : 0f;
                vx *= MathF.Max(0f, 1f - GroundFrictionPerSecond * delta);
                if (MathF.Abs(vx) < 4f) vx = 0f;
            }
            if (nextX <= leftX)
            {
                nextX = leftX;
                vx = MathF.Abs(vx) * BounceRestitution;
            }
            else if (nextX >= rightX)
            {
                nextX = rightX;
                vx = -MathF.Abs(vx) * BounceRestitution;
            }

            toy.Position = new Vector2(nextX, nextY);
            toy.Velocity = new Vector2(vx, vy);
            toy.RotationRadians = (toy.RotationRadians + vx * delta / MathF.Max(1f, toy.Radius)) % (MathF.PI * 2f);

            // Let nearby grounded pets chase or bat the ball when it is close to the floor.
            if (MathF.Abs(toy.Position.Y - floorY) > 26f) continue;

            PetInstance? chaser = null;
            var bestDist = ChaseRangePixels * ChaseRangePixels;
            foreach (var pet in pets)
            {
                if (!pet.State.IsGroundedLocomotion() || pet.FoodTargetPosition is not null) continue;
                if (!pet.BehaviorOverrides.ResolveWalkEnabled(defaultWalkEnabled)) continue;
                if (MathF.Abs(pet.FootPosition.Y - area.Bottom) > 6f) continue;
                var dx = toy.Position.X - pet.FootPosition.X;
                var distSq = dx * dx;
                if (distSq < bestDist)
                {
                    bestDist = distSq;
                    chaser = pet;
                }
            }

            if (chaser is null) continue;
            var deltaX = toy.Position.X - chaser.FootPosition.X;
            if (MathF.Abs(deltaX) <= BatReachPixels)
            {
                if (toy.BatCooldownSeconds <= 0)
                {
                    var dir = deltaX >= 0 ? 1f : -1f;
                    var kickX = dir * (180f + (float)random.NextDouble() * 180f);
                    var kickY = -(240f + (float)random.NextDouble() * 140f);
                    toy.Velocity = new Vector2(kickX, kickY);
                    toy.BatCooldownSeconds = 0.6;
                    toy.AgeSeconds = Math.Max(0, toy.AgeSeconds - 4.0);
                    chaser.Facing = dir >= 0 ? FacingDirection.Right : FacingDirection.Left;
                    ToyBatted?.Invoke(chaser, toy);
                }
            }
            else if (chaser.State == PetState.Idle)
            {
                chaser.StartWalking(deltaX >= 0 ? FacingDirection.Right : FacingDirection.Left, 2.5f);
            }
            else if (chaser.State == PetState.Walk)
            {
                chaser.Facing = deltaX >= 0 ? FacingDirection.Right : FacingDirection.Left;
            }
        }
    }

    public void Cancel(Guid id) => _targets.RemoveAll(t => t.Id == id);

    public void Clear() => _targets.Clear();
}
