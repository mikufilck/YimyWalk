using System.Numerics;
using System.Text;
using YimyWalk.CharacterTools;
using YimyWalk.Core.Characters;
using YimyWalk.Core.Display;
using YimyWalk.Core.Imaging;
using YimyWalk.Core.Settings;
using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Tests;

public sealed class ExtendedFeatureTests
{
    [Fact]
    public void RosterPlannerHandlesNormalMissingEmptyAndUncleanShutdownSafeRecovery()
    {
        var firstRun = RosterPlanner.PlanStartup(null, _ => true);
        Assert.True(firstRun.CreateDefaultPet);
        Assert.False(firstRun.IsTemporaryDefaultPet);

        var cleared = RosterPlanner.PlanStartup(Array.Empty<PetRosterEntry>(), _ => true);
        Assert.False(cleared.CreateDefaultPet);
        Assert.Empty(cleared.ToRestore);

        var missingOnly = RosterPlanner.PlanStartup(new[] { new PetRosterEntry("ghost", 1.5f, null) }, id => id == "slime");
        Assert.True(missingOnly.CreateDefaultPet);
        Assert.True(missingOnly.IsTemporaryDefaultPet);
        Assert.Single(missingOnly.PreservedUnavailable);

        var many = Enumerable.Range(0, 8).Select(_ => new PetRosterEntry("slime", 1.2f, null)).ToArray();
        var normal = RosterPlanner.PlanStartup(many, id => id == "slime", uncleanShutdown: false);
        Assert.Equal(8, normal.ToRestore.Count);
        Assert.False(normal.EnteredSafeRecovery);

        var safe = RosterPlanner.PlanStartup(many, id => id == "slime", uncleanShutdown: true);
        Assert.True(safe.EnteredSafeRecovery);
        Assert.Single(safe.ToRestore);
        Assert.Equal(7, safe.PreservedUnavailable.Count);
        Assert.NotNull(safe.Diagnostic);
    }

    [Fact]
    public void CharacterLoaderSupportsEatFramesAndExtendedActionsSheet()
    {
        var directory = TestSpriteFactory.WriteSprite(96, 96, fullyTransparent: false);
        try
        {
            using (var actionSheet = new PngImage(128, 64, new Rgba32(10, 120, 220, 255)))
                actionSheet.SaveAsPng(Path.Combine(directory, "actions.png"));
            File.WriteAllText(Path.Combine(directory, "character.json"), """
            {
              "schemaVersion": 1,
              "animation": { "eatFrames": [0, 1, 2], "eatFps": 5 },
              "actions": {
                "file": "actions.png",
                "cellWidth": 64,
                "cellHeight": 64,
                "clips": {
                  "dragged": { "frames": [0, 1], "fps": 4, "loop": true, "anchor": { "x": 0.5, "y": 0.8 } }
                }
              }
            }
            """);

            using var report = CharacterValidator.Validate(directory);
            Assert.True(report.IsValid);
            Assert.Contains(report.Diagnostics, line => line.Contains("actions=dragged", StringComparison.Ordinal));
            var def = report.Definition!;
            Assert.Equal(0, def.SelectEatFrame(0f).Index);
            Assert.Equal(1, def.SelectEatFrame(0.25f).Index);
            Assert.Equal(2, def.SelectEatFrame(0.9f).Index);

            var drag0 = def.SelectActionFrame("dragged", 0f);
            var drag1 = def.SelectActionFrame("dragged", 0.3f);
            Assert.NotNull(drag0);
            Assert.NotNull(drag1);
            Assert.Equal(9, drag0!.Index);
            Assert.Equal(10, drag1!.Index);
            Assert.Equal(64, drag0.Width);
        }
        finally { TestSpriteFactory.DeleteFixture(directory); }
    }

    [Fact]
    public void CharacterLoaderRejectsPathTraversalInActionsFile()
    {
        var directory = TestSpriteFactory.WriteSprite(96, 96, fullyTransparent: false);
        try
        {
            File.WriteAllText(Path.Combine(directory, "character.json"), """
            {
              "actions": {
                "file": "../outside.png",
                "cellWidth": 32,
                "cellHeight": 32,
                "clips": { "eat": { "frames": [0] } }
              }
            }
            """);
            Assert.Throws<CharacterLoadException>(() => CharacterLoader.LoadDirectory(directory));
        }
        finally { TestSpriteFactory.DeleteFixture(directory); }
    }

    [Fact]
    public void CharacterCatalogMultiRootScanAndImporterSkipUnsafeFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "YimyWalkMultiRoot-" + Guid.NewGuid().ToString("N"));
        try
        {
            var builtIn = Path.Combine(root, "builtin");
            var userRoot = Path.Combine(root, "user");
            var sourceDir = Path.Combine(root, "external_role");
            Directory.CreateDirectory(Path.Combine(builtIn, "slime"));
            Directory.CreateDirectory(sourceDir);
            using (var png = new PngImage(96, 96, new Rgba32(50, 200, 90, 255)))
            {
                png.SaveAsPng(Path.Combine(builtIn, "slime", "sprite.png"));
                png.SaveAsPng(Path.Combine(sourceDir, "sprite.png"));
            }
            File.WriteAllText(Path.Combine(sourceDir, "dialogue.txt"), "[ate_bone]\n好吃！\n");
            File.WriteAllText(Path.Combine(sourceDir, "untrusted.bat"), "echo should not copy");

            var dirImport = CharacterImporter.ImportDirectory(sourceDir, userRoot);
            Assert.True(dirImport.Succeeded);
            Assert.Equal("external_role", dirImport.RoleId);
            Assert.True(File.Exists(Path.Combine(dirImport.DestinationDirectory!, "sprite.png")));
            Assert.True(File.Exists(Path.Combine(dirImport.DestinationDirectory!, "dialogue.txt")));
            Assert.False(File.Exists(Path.Combine(dirImport.DestinationDirectory!, "untrusted.bat")));

            var pngSource = Path.Combine(root, "solo.png");
            File.Copy(Path.Combine(sourceDir, "sprite.png"), pngSource);
            var pngImport = CharacterImporter.ImportSpriteFile(pngSource, userRoot);
            Assert.True(pngImport.Succeeded);
            Assert.Equal("solo", pngImport.RoleId);

            using var catalog = new CharacterCatalog();
            var defs = catalog.Scan(new[] { builtIn, userRoot });
            Assert.Equal(3, defs.Count);
            Assert.True(defs.ContainsKey("slime"));
            Assert.True(defs.ContainsKey("external_role"));
            Assert.True(defs.ContainsKey("solo"));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void DialogueEventTrackerEmitsSignalsAndSuppressesSleepBurst()
    {
        var clock = new DateTimeOffset(2026, 12, 13, 8, 0, 0, TimeSpan.FromHours(8));
        var tracker = new DialogueEventTracker(() => clock);
        using var def = TestSpriteFactory.LoadSpriteOnly("tracker-role");
        var pet = new PetInstance(def, new Vector2(100, 700));
        var signals = new List<DialogueEventSignal>();

        // First sample initializes wall clock without firing immediately.
        tracker.Sample(new[] { pet }, signals);
        Assert.Empty(signals);

        // Normal 1-minute progression in morning emits morning once.
        clock = clock.AddMinutes(1);
        tracker.Sample(new[] { pet }, signals);
        Assert.Single(signals, s => s.Group == "morning");

        // Second morning sample on same day does not repeat.
        signals.Clear();
        clock = clock.AddMinutes(1);
        tracker.Sample(new[] { pet }, signals);
        Assert.Empty(signals);

        // 15-minute jump (simulating sleep into night) must NOT fire stale greeting.
        clock = new DateTimeOffset(2026, 12, 13, 23, 0, 0, TimeSpan.FromHours(8));
        tracker.Sample(new[] { pet }, signals);
        Assert.Empty(signals);

        // High hunger triggers hungry signal once.
        pet.AdvanceNeeds(60 * 100, hungerEnabled: true, needRate: 1f);
        clock = clock.AddSeconds(1);
        tracker.Sample(new[] { pet }, signals);
        Assert.Contains(signals, s => s.Group == "hungry");
        Assert.Contains(signals, s => s.Group == "night");
    }

    [Fact]
    public void PetSocialSystemTriggersGreetingAndRespectsCooldown()
    {
        using var def = TestSpriteFactory.LoadSpriteOnly("social-role");
        var a = new PetInstance(def, new Vector2(100, 700));
        var b = new PetInstance(def, new Vector2(140, 700));
        a.StartWalking(FacingDirection.Right);
        b.StartWalking(FacingDirection.Left);

        var social = new PetSocialSystem();
        var encounters = new List<SocialEncounter>();
        social.Tick(new[] { a, b }, nowSeconds: 10, enabled: true, encounters);

        Assert.Single(encounters);
        Assert.Equal(FacingDirection.Right, a.Facing);
        Assert.Equal(FacingDirection.Left, b.Facing);
        Assert.Equal(PetState.Idle, a.State);
        Assert.Equal(PetState.Idle, b.State);

        encounters.Clear();
        social.Tick(new[] { a, b }, nowSeconds: 15, enabled: true, encounters);
        Assert.Empty(encounters);

        social.Tick(new[] { a, b }, nowSeconds: 35, enabled: true, encounters);
        Assert.Single(encounters);
    }

    [Fact]
    public void VirtualToySystemBouncesAndPetsCanChaseAndBatIt()
    {
        var surface = new FlatSurface(new WorldRect(0, 0, 1000, 700));
        var random = new FixedRandom(0.5);
        var toys = new VirtualToySystem();
        var batted = 0;
        toys.ToyBatted += (_, _) => batted++;

        using var def = TestSpriteFactory.LoadSpriteOnly("toy-role");
        var pet = new PetInstance(def, new Vector2(200, 700));
        pet.TransitionTo(PetState.Idle);

        var toy = toys.Spawn(new Vector2(215, 685), Vector2.Zero);
        toys.Tick(new[] { pet }, surface, random, 0.05);

        Assert.Equal(1, batted);
        Assert.True(toy.Velocity.Y < 0);
        Assert.True(MathF.Abs(toy.Velocity.X) > 100f);
    }

    [Fact]
    public void CommandDispatcherParsesAndValidatesAllCommands()
    {
        var target = new FakeCommandTarget();
        Assert.True(CommandDispatcher.Execute("/help", target).Succeeded);
        Assert.True(CommandDispatcher.Execute("/create slime 5", target).Succeeded);
        Assert.Equal(("slime", 5), target.LastCreate);
        Assert.False(CommandDispatcher.Execute("/create ghost 2", target).Succeeded);
        Assert.False(CommandDispatcher.Execute("/create slime 9999", target).Succeeded);
        Assert.True(CommandDispatcher.Execute("/delete-all slime", target).Succeeded);
        Assert.Equal("slime", target.LastDeleteRole);
        Assert.True(CommandDispatcher.Execute("/toy", target).Succeeded);
        Assert.Equal(1, target.ToyCount);
        Assert.True(CommandDispatcher.Execute("/clickthrough on", target).Succeeded);
        Assert.True(target.ClickThrough);
        Assert.True(CommandDispatcher.Execute("/social on", target).Succeeded);
        Assert.True(target.Social);
        Assert.False(CommandDispatcher.Execute("/unknown", target).Succeeded);
    }

    [Fact]
    public void PetSessionRemoveByRoleAndSettingsDocumentNewFlagsWork()
    {
        var surface = new FlatSurface(new WorldRect(0, 0, 1000, 700));
        using var session = new PetSession(surface, new FixedRandom(0.2));
        using var slime = TestSpriteFactory.LoadSpriteOnly("slime");
        using var other = TestSpriteFactory.LoadSpriteOnly("other");
        session.RegisterDefinition("slime", slime);
        session.RegisterDefinition("other", other);
        session.CreateMany(slime, 3);
        session.CreateMany(other, 2);

        Assert.Equal(3, session.RemoveByRole("slime"));
        Assert.Equal(2, session.ActiveCount);

        var settings = SettingsDocument.Defaults with { ClickThroughEnabled = true, SocialEnabled = true };
        var bytes = SettingsDocument.Serialize(settings);
        Assert.True(SettingsDocument.TryParse(bytes, out var parsed, out _));
        Assert.True(parsed.ClickThroughEnabled);
        Assert.True(parsed.SocialEnabled);

        var defaultJson = Encoding.UTF8.GetString(SettingsDocument.Serialize(SettingsDocument.Defaults));
        Assert.DoesNotContain("clickThroughEnabled", defaultJson);
        Assert.DoesNotContain("socialEnabled", defaultJson);
    }

    private sealed class FlatSurface(WorldRect area) : IWorldSurface
    {
        public WorldRect WorkingArea => area;
        public WorldRect SpawnArea => area;
        public WorldRect HorizontalTravelBounds => area;
        public bool IsValid => true;
        public WorldRect WorkingAreaForPoint(Vector2 point) => area;
    }

    private sealed class FixedRandom(double value) : IRandomSource
    {
        public double NextDouble() => value;
        public int Next(int minInclusive, int maxExclusive) => minInclusive;
    }

    private sealed class FakeCommandTarget : ICommandTarget
    {
        public (string Role, int Count) LastCreate;
        public string? LastDeleteRole;
        public int ToyCount;
        public bool ClickThrough;
        public bool Social;
        public bool HasRole(string roleId) => roleId == "slime";
        public void QueueCreate(string roleId, int count) => LastCreate = (roleId, count);
        public int RemoveByRole(string roleId) { LastDeleteRole = roleId; return 2; }
        public void ClearPets() { }
        public void PausePets() { }
        public void ResumePets() { }
        public void SpawnVirtualFood() { }
        public void SpawnVirtualToy() => ToyCount++;
        public void SetClickThrough(bool enabled) => ClickThrough = enabled;
        public void SetSocialEnabled(bool enabled) => Social = enabled;
    }
}
