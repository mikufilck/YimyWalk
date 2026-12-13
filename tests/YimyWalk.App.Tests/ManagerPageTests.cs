using System.Reflection;
using YimyWalk.App.Rendering;
using YimyWalk.App.Settings;
using YimyWalk.App.UI;
using YimyWalk.App.UI.Pages;
using YimyWalk.Core.Characters;
using YimyWalk.Core.Display;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.Tests;

public sealed class ManagerPageTests
{
    [Fact]
    public void OverviewMenuRoutesFoodToyAndPauseCommandsWithoutAnAppHost()
    {
        StaTest.Run(() =>
        {
            var model = new OverviewModel();
            using var cache = new FrameSurfaceCache();
            using var page = new OverviewPage(model, model, model, cache);
            page.RefreshFromHost();
            var menu = (ContextMenuStrip)typeof(OverviewPage).GetField("_desktopMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page)!;
            menu.Items.Cast<ToolStripItem>().Single(item => item.Text == UiText.DropFood).PerformClick();
            Assert.Equal(1, model.Servings);
            menu.Items.Cast<ToolStripItem>().Single(item => item.Text == UiText.DropToy).PerformClick();
            Assert.Equal(1, model.Toys);
            menu.Items.Cast<ToolStripItem>().Single(item => item.Text == "暂停全部").PerformClick();
            Assert.True(model.IsPaused);
            menu.Items.Cast<ToolStripItem>().Single(item => item.Text == "继续全部").PerformClick();
            Assert.False(model.IsPaused);
        });
    }

    private sealed class OverviewModel : IPetCommands, ISceneCommands, IAppQueries
    {
        public int Servings { get; private set; }
        public int Toys { get; private set; }
        public bool IsPaused { get; private set; }
        public int ActivePetCount => 0;
        public int PendingCreationCount => 0;
        public string? RuntimeDiagnostic => null;
        public string SelectedRoleId => "slime";
        public string UserCharacterRoot => string.Empty;
        public IReadOnlyDictionary<string, CharacterDefinition> CharacterDefinitions { get; } = new Dictionary<string, CharacterDefinition>();
        public IReadOnlyList<DisplayInfo> Displays => [];
        public string? PreferredDisplayId => null;
        public SettingsLoadResult SettingsLoad => throw new NotSupportedException();
        public SettingsSaveState SettingsSaveState => SettingsSaveState.Saved;
        public string? SettingsSaveError => null;
        public PetListItem[] CapturePets() => [];
        public PetBehaviorOverrides? FindPetBehavior(Guid instanceId) => null;
        public void PausePets() => IsPaused = true;
        public void ResumePets() => IsPaused = false;
        public void SpawnVirtualFood() => Servings++;
        public void SpawnVirtualToy() => Toys++;
        public CommandResult ExecuteCommand(string command) => new(true, command);
        public void SetPetsVisible(bool visible) => throw new NotSupportedException();
        public void ClearPets() => throw new NotSupportedException();
        public void QueueCreate(string id, int count) => throw new NotSupportedException();
        public bool RemovePet(Guid instanceId) => throw new NotSupportedException();
        public int RemovePetsByRole(string roleId) => throw new NotSupportedException();
        public bool SetPetScaleOverride(Guid instanceId, float? scale) => throw new NotSupportedException();
        public bool SetPetBehaviorOverrides(Guid instanceId, PetBehaviorOverrides overrides) => throw new NotSupportedException();
        public bool ResetPetOverrides(Guid instanceId) => throw new NotSupportedException();
        public IReadOnlyList<CharacterScanFailure> ReloadCharacters() => throw new NotSupportedException();
        public CharacterImportResult ImportCharacterFile(string pngPath) => throw new NotSupportedException();
        public CharacterImportResult ImportCharacterDirectory(string directory) => throw new NotSupportedException();
        public void SetSelectedRole(string id) => throw new NotSupportedException();
    }
}
