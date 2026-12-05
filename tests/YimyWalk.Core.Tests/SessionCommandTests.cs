using System.Numerics;
using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Tests;

public sealed class SessionCommandTests
{
    [Fact]
    public void AValidatedSettingsSnapshotCanBeBuiltWithoutAnEngine()
    {
        var settings = PetRuntimeSettings.Defaults with
        {
            ActivityRate = 50,
            NeedRate = -1,
            GlobalScale = 0,
            JumpDesire = .4f,
            WindowJumpDesire = float.NaN
        };

        Assert.Equal(4f, settings.ActivityRate);
        Assert.Equal(0f, settings.NeedRate);
        Assert.Equal(PetInstance.MinScale, settings.GlobalScale);
        Assert.Equal(.4f, settings.JumpDesire);
        Assert.Equal(.2f, settings.WindowJumpDesire);
        Assert.Equal(1f, PetRuntimeSettings.Defaults.ActivityRate);
    }

    [Fact]
    public void DirectDragStillWorksWhileTheSessionIsPaused()
    {
        using var definition = TestSpriteFactory.LoadSpriteOnly("session-drag");
        using var session = new PetSession(new Surface(), new RandomSource());
        session.RegisterDefinition(definition.Id, definition);
        var pet = session.Create(definition.Id, new Vector2(100, 300));
        session.Pause();

        Assert.False(session.BeginDrag(Guid.NewGuid()));
        Assert.True(session.BeginDrag(pet.InstanceId));
        session.MoveDraggedPet(pet.InstanceId, new Vector2(420, 100));
        session.Tick(.1);
        Assert.Equal(PetState.Dragged, pet.State);
        Assert.Equal(new Vector2(420, 100), pet.FootPosition);
        session.EndDrag(pet.InstanceId, new Vector2(0, -200));
        session.Tick(.1);
        Assert.Equal(PetState.Jump, pet.State);
        Assert.Equal(new Vector2(420, 100), pet.FootPosition);
        session.Resume();
        session.Tick(.1);
        Assert.True(pet.FootPosition.Y < 100);
    }

    [Fact]
    public void AClaimedServingWithinHorizontalToleranceStillGetsEaten()
    {
        using var definition = TestSpriteFactory.LoadSpriteOnly("serving-reach");
        using var session = new PetSession(new Surface(), new RandomSource());
        session.RegisterDefinition(definition.Id, definition);
        var pet = session.Create(definition.Id, new Vector2(100, 720));
        pet.TransitionTo(PetState.Idle);
        var food = session.VirtualFood.Spawn(new Vector2(101.8f, 719));

        session.Tick(.1);

        Assert.Equal(VirtualFoodState.Consumed, food.State);
        Assert.Equal(PetState.Eat, pet.State);
    }

    private sealed class Surface : IWorldSurface
    {
        public WorldRect WorkingArea => new(0, 0, 1280, 720);
        public bool IsValid => true;
    }

    private sealed class RandomSource : IRandomSource
    {
        public double NextDouble() => .5;
        public int Next(int minInclusive, int maxExclusive) => minInclusive;
    }
}
