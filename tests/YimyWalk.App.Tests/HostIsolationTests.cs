using System.Reflection;
using System.Runtime.ExceptionServices;
using YimyWalk.App.Host;
using YimyWalk.App.Settings;
using YimyWalk.App.Windows;
using YimyWalk.Core.Imaging;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.Tests;

public sealed class HostIsolationTests
{
    [Fact]
    public void ALoadedRoleWithALongDirectoryNameCanBeSavedAsDefault()
    {
        StaTest.Run(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkLongRole-" + Guid.NewGuid().ToString("N"));
            try
            {
                var roleId = new string('a', 80);
                var characters = WriteRoleFixture(root);
                WriteRoleFixture(root, roleId);
                var settings = new SettingsStore(Path.Combine(root, "settings"));
                using var host = new AppHost(settings.RootDirectory) { CharacterRootOverride = characters };
                host.Start();
                host.SetSelectedRole(roleId);
                Assert.Equal(roleId, settings.Load().Settings.SelectedRoleId);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void MissingRoleSurvivesFallbackAndAnUnrelatedSettingsSave()
    {
        StaTest.Run(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkMissingRole-" + Guid.NewGuid().ToString("N"));
            try
            {
                var characters = WriteRoleFixture(root);
                var settings = new SettingsStore(Path.Combine(root, "settings"));
                Directory.CreateDirectory(settings.RootDirectory);
                File.WriteAllText(settings.SettingsPath, """{"selectedRoleId":"slime","petRoster":[{"roleId":"missing","scaleOverride":1.7}]}""");
                using (var host = new AppHost(settings.RootDirectory, StopwatchClock.Instance, null, restoreStartupPets: true))
                {
                    host.CharacterRootOverride = characters;
                    host.Start();
                    Assert.Equal("slime", Assert.Single(host.ActivePets).Definition.Id);
                    host.GlobalScale = 1.4f;
                }
                var saved = settings.Load().Settings;
                var original = Assert.Single(saved.PetRoster!);
                Assert.Equal("missing", original.RoleId);
                Assert.Equal(1.7f, original.ScaleOverride);
                Assert.Equal(1.4f, saved.Scale);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void FailedFoodWindowDoesNotPausePetsOrLeaveAnInvisibleServing()
    {
        StaTest.Run(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkFoodFailure-" + Guid.NewGuid().ToString("N"));
            try
            {
                using var host = new AppHost(Path.Combine(root, "settings")) { CharacterRootOverride = WriteRoleFixture(root) };
                host.Start();
                host.CreateMany("slime", 1);
                host.SpawnVirtualFood();
                const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
                var windows = (Dictionary<Guid, FoodWindow>)typeof(AppHost).GetField("_foodWindows", privateInstance)!.GetValue(host)!;
                Assert.Single(windows).Value.Dispose();

                typeof(AppHost).GetMethod("Tick", privateInstance)!.Invoke(host, null);

                Assert.Empty(windows);
                Assert.Equal(0, host.VirtualFoodCount);
                Assert.Equal(1, host.ActivePetCount);
                Assert.False(host.IsPaused);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void UncleanShutdownTriggersSafeRecoveryAndPreservesFullRoster()
    {
        StaTest.Run(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkSafeRecovery-" + Guid.NewGuid().ToString("N"));
            try
            {
                var characters = WriteRoleFixture(root);
                var settingsRoot = Path.Combine(root, "settings");
                var store = new SettingsStore(settingsRoot);
                Directory.CreateDirectory(settingsRoot);
                var entries = string.Join(',', Enumerable.Range(0, 8).Select(_ => """{"roleId":"slime"}"""));
                File.WriteAllText(store.SettingsPath, $$"""{"selectedRoleId":"slime","petRoster":[{{entries}}]}""");
                var sentinel = Path.Combine(settingsRoot, "session.active");
                File.WriteAllText(sentinel, "99999");

                using (var host = new AppHost(settingsRoot, StopwatchClock.Instance, null, restoreStartupPets: true))
                {
                    host.CharacterRootOverride = characters;
                    host.Start();
                    Assert.Equal(1, host.PendingCreationCount);
                    Assert.Contains("安全模式", host.RuntimeDiagnostic);
                    var deadline = Environment.TickCount64 + 3000;
                    while (host.PendingCreationCount > 0 && Environment.TickCount64 < deadline)
                    {
                        System.Windows.Forms.Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    Assert.Equal(1, host.ActivePetCount);
                    host.GlobalScale = 1.3f;
                }

                Assert.False(File.Exists(sentinel));
                var saved = store.Load().Settings;
                Assert.Equal(8, saved.PetRoster!.Count);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void HostSupportsUserRoleImportCommandsToysClickThroughAndRoleRemoval()
    {
        StaTest.Run(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkFeatures-" + Guid.NewGuid().ToString("N"));
            try
            {
                var characters = WriteRoleFixture(root);
                var settingsRoot = Path.Combine(root, "settings");
                var importPng = Path.Combine(root, "buddy.png");
                using (var png = new PngImage(96, 96, new Rgba32(90, 120, 240, 255)))
                    png.SaveAsPng(importPng);

                using var host = new AppHost(settingsRoot) { CharacterRootOverride = characters };
                host.Start();

                var imported = host.ImportCharacterFile(importPng);
                Assert.True(imported.Succeeded);
                Assert.True(host.Catalog.TryGet("buddy", out _));

                host.CreateMany("slime", 2);
                host.CreateMany("buddy", 1);
                Assert.Equal(2, host.RemovePetsByRole("slime"));
                Assert.Equal(1, host.ActivePetCount);

                Assert.True(host.ExecuteCommand("/toy").Succeeded);
                Assert.Equal(1, host.VirtualToyCount);

                Assert.True(host.ExecuteCommand("/clickthrough on").Succeeded);
                Assert.True(host.ClickThroughEnabled);
                Assert.All(host.Windows.Windows, w => Assert.True(w.ClickThroughEnabled));

                Assert.True(host.ExecuteCommand("/clickthrough off").Succeeded);
                Assert.False(host.ClickThroughEnabled);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
    }

    private static string WriteRoleFixture(string root, string roleId = "slime")
    {
        var characters = Path.Combine(root, "characters");
        var role = Path.Combine(characters, roleId);
        Directory.CreateDirectory(role);
        using var png = new PngImage(96, 96, new Rgba32(40, 180, 80));
        png.SaveAsPng(Path.Combine(role, "sprite.png"));
        return characters;
    }

    [Fact]
    public void RestartRestoresTheRosterAndItsOverridesAndRespectsAnEmptyDesktop()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkRosterTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var characters = Path.Combine(root, "characters");
                foreach (var name in new[] { "slime", "咿米_Yimy" })
                {
                    var role = Path.Combine(characters, name);
                    Directory.CreateDirectory(role);
                    using var image = new PngImage(96, 96, new Rgba32(40, 180, 80));
                    image.SaveAsPng(Path.Combine(role, "sprite.png"));
                }
                var settings = Path.Combine(root, "settings");
                AppHost Open()
                {
                    var host = new AppHost(settings, StopwatchClock.Instance, log: null, restoreStartupPets: true)
                    {
                        CharacterRootOverride = characters
                    };
                    host.Start();
                    return host;
                }

                Guid originalId;
                using (var host = Open())
                {
                    var yimy = Assert.Single(host.ActivePets);
                    originalId = yimy.InstanceId;
                    host.SetPetScaleOverride(originalId, 1.4f);
                    host.SetPetBehaviorOverrides(originalId, new PetBehaviorOverrides(WalkOverride: BooleanOverride.Disabled));
                    host.CreateMany("slime", 10);
                    host.HideInFullscreen = true;
                }
                using (var host = Open())
                {
                    Assert.Equal(11, host.PendingCreationCount);
                    host.ExitApplication(); // A cancelled startup batch must keep the prior roster.
                }
                using (var host = Open())
                {
                    var deadline = Environment.TickCount64 + 3000;
                    while (host.PendingCreationCount > 0 && Environment.TickCount64 < deadline)
                    {
                        System.Windows.Forms.Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    Assert.Equal(0, host.PendingCreationCount);
                    Assert.Equal(11, host.ActivePetCount);
                    Assert.Equal(10, host.ActivePets.Count(pet => pet.Definition.Id == "slime"));
                    var yimy = Assert.Single(host.ActivePets, pet => pet.Definition.Id == "咿米_Yimy");
                    Assert.NotEqual(originalId, yimy.InstanceId);
                    Assert.Equal(1.4f, yimy.ScaleOverride);
                    Assert.Equal(BooleanOverride.Disabled, yimy.BehaviorOverrides.WalkOverride);
                    Assert.True(host.HideInFullscreen);
                    host.ClearPets();
                }
                using (var host = Open())
                {
                    Assert.Equal(0, host.ActivePetCount);
                    Assert.Equal(0, host.PendingCreationCount);
                    Assert.Empty(host.Settings.PetRoster!);
                }
            }
            catch (Exception error) { failure = error; }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Host test thread must terminate");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [Fact]
    public void HostSavesOnlyToItsInjectedDirectoryAndStopsFailedCreationBatches()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "YimyWalkHostTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var role = Path.Combine(root, "characters", "slime");
                Directory.CreateDirectory(role);
                using (var png = new PngImage(96, 96, new Rgba32(40, 180, 80))) png.SaveAsPng(Path.Combine(role, "sprite.png"));
                var settingsRoot = Path.Combine(root, "settings");
                using (var host = new AppHost(settingsRoot))
                {
                    host.CharacterRootOverride = Path.Combine(root, "characters");
                    host.Start();
                    host.GlobalScale = 1.4f;
                    host.RetrySettingsSave();
                    Assert.Equal(1.4f, host.Settings.Scale);
                    Assert.True(File.Exists(Path.Combine(settingsRoot, "settings.json")));
                    for (var i = 0; i < 33; i++) host.SpawnVirtualFood();
                    Assert.Equal(32, host.VirtualFoodCount);
                    Assert.Contains("上限", host.RuntimeDiagnostic);
                    var errors = 0;
                    host.Batch.Failed += _ => errors++;
                    host.Batch.Enqueue(() => throw new InvalidOperationException("injected failure"), 100);
                    var drain = typeof(BatchCreationQueue).GetMethod("DrainBatch", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    drain.Invoke(host.Batch, new object?[] { null, EventArgs.Empty });
                    drain.Invoke(host.Batch, new object?[] { null, EventArgs.Empty });
                    Assert.Equal(1, errors);
                    Assert.Equal(0, host.PendingCreationCount);
                    Assert.NotNull(host.RuntimeDiagnostic);
                    Assert.True(File.Exists(Path.Combine(settingsRoot, "logs", "runtime.log")));
                }
            }
            catch (Exception error) { failure = error; }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Host test thread must terminate");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
