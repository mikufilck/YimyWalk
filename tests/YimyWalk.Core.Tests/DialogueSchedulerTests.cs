using System.Numerics;
using YimyWalk.Core.Characters;
using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Tests;

public sealed class DialogueSchedulerTests
{
    [Fact]
    public void MissingGroupFallsBackAndPerPetCooldownIsEnforced()
    {
        var pet = new PetInstance(TestSpriteFactory.LoadSpriteOnly("talker"), new Vector2(10, 720));
        var scheduler = new DialogueScheduler(maxVisible: 3);

        var first = scheduler.TryPublish(pet, "clicked", 0);
        var blocked = scheduler.TryPublish(pet, "clicked", 1);
        var next = scheduler.TryPublish(pet, "clicked", 46);

        Assert.True(first.Accepted);
        Assert.Equal("……", first.Bubble!.Text);
        Assert.False(blocked.Accepted);
        Assert.True(next.Accepted);
    }

    [Fact]
    public void ActiveBubbleLimitAndExpiryAreEnforced()
    {
        var scheduler = new DialogueScheduler(maxVisible: 2, lifetimeSeconds: 2);
        var pets = Enumerable.Range(0, 3)
            .Select(index => new PetInstance(TestSpriteFactory.LoadSpriteOnly($"talker-{index}"), new Vector2(index, 720)))
            .ToArray();

        Assert.True(scheduler.TryPublish(pets[0], "idle", 0).Accepted);
        Assert.True(scheduler.TryPublish(pets[1], "idle", 0).Accepted);
        Assert.False(scheduler.TryPublish(pets[2], "idle", 0).Accepted);
        Assert.Equal(2, scheduler.Active.Count);
        scheduler.Advance(2.1);
        Assert.Empty(scheduler.Active);
        Assert.True(scheduler.TryPublish(pets[2], "idle", 2.1).Accepted);
    }

    [Fact]
    public void ClearRemovesAllBubblesAndCooldowns()
    {
        var pet = new PetInstance(TestSpriteFactory.LoadSpriteOnly("talker-clear"), new Vector2(10, 720));
        var scheduler = new DialogueScheduler();
        Assert.True(scheduler.TryPublish(pet, "idle", 0).Accepted);
        scheduler.Clear();
        Assert.Empty(scheduler.Active);
        Assert.True(scheduler.TryPublish(pet, "idle", 0.1).Accepted);
    }

    [Fact]
    public void DirectClickUsesRandomChoiceAndPrioritizesTheClickedPetAtCapacity()
    {
        var directory = TestSpriteFactory.WriteSprite(96, 96, fullyTransparent: false);
        try
        {
            File.WriteAllText(Path.Combine(directory, "dialogue.txt"), "[clicked]\n汪呜\n汪？\n遇见你是非常幸运的事情！\n");
            using var definition = CharacterLoader.LoadDirectory(directory);
            var pet = new PetInstance(definition, Vector2.Zero);
            var other = new PetInstance(definition, Vector2.Zero);
            var third = new PetInstance(definition, Vector2.Zero);
            var scheduler = new DialogueScheduler(maxVisible: 2);
            Assert.True(scheduler.TryPublish(other, "created", 0).Accepted);
            Assert.Equal("遇见你是非常幸运的事情！", scheduler.TryPublishClick(pet, 0, new PickLast()).Bubble!.Text);
            Assert.Equal("汪？", scheduler.TryPublishClick(pet, 0.1, new PickLast()).Bubble!.Text);
            Assert.Equal(2, scheduler.Active.Count);
            Assert.Single(scheduler.Active, bubble => bubble.PetId == other.InstanceId);
            Assert.False(scheduler.TryPublish(pet, "dragged", 0.2).Accepted);
            Assert.True(scheduler.TryPublishClick(third, 0.3, new PickLast()).Accepted);
            Assert.Equal(new[] { pet.InstanceId, third.InstanceId }, scheduler.Active.Select(bubble => bubble.PetId));
        }
        finally { TestSpriteFactory.DeleteFixture(directory); }
    }

    private sealed class PickLast : IRandomSource
    {
        public double NextDouble() => 0;
        public int Next(int minInclusive, int maxExclusive) => maxExclusive - 1;
    }
}
