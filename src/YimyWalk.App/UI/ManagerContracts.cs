using YimyWalk.App.Settings;
using YimyWalk.Core.Characters;
using YimyWalk.Core.Display;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.UI;

internal interface IPetCommands
{
    void QueueCreate(string id, int count);
    bool RemovePet(Guid instanceId);
    int RemovePetsByRole(string roleId);
    bool SetPetScaleOverride(Guid instanceId, float? scale);
    bool SetPetBehaviorOverrides(Guid instanceId, PetBehaviorOverrides overrides);
    bool ResetPetOverrides(Guid instanceId);
    IReadOnlyList<CharacterScanFailure> ReloadCharacters();
    CharacterImportResult ImportCharacterFile(string pngPath);
    CharacterImportResult ImportCharacterDirectory(string directory);
    void SetSelectedRole(string id);
}

internal interface ISceneCommands
{
    bool IsPaused { get; }
    void PausePets();
    void ResumePets();
    void SetPetsVisible(bool visible);
    void ClearPets();
    void SpawnVirtualFood();
    void SpawnVirtualToy();
    CommandResult ExecuteCommand(string command);
}

internal interface ISettingsCommands
{
    float GlobalScale { get; set; }
    float ActivityRate { get; set; }
    float JumpDesire { get; set; }
    float ClimbDesire { get; set; }
    float WindowJumpDesire { get; set; }
    bool DefaultWalkEnabled { get; set; }
    bool DefaultDialogueEnabled { get; set; }
    bool DialogueEnabled { get; set; }
    bool HungerEnabled { get; set; }
    bool ExternalEventsEnabled { get; set; }
    bool WindowLandingEnabled { get; set; }
    bool HideInFullscreen { get; set; }
    bool ClickThroughEnabled { get; set; }
    bool SocialEnabled { get; set; }
    void SetPreferredDisplay(string? displayId);
    void RetrySettingsSave();
}

internal interface IAppQueries
{
    int ActivePetCount { get; }
    int PendingCreationCount { get; }
    string? RuntimeDiagnostic { get; }
    string SelectedRoleId { get; }
    string UserCharacterRoot { get; }
    IReadOnlyDictionary<string, CharacterDefinition> CharacterDefinitions { get; }
    IReadOnlyList<DisplayInfo> Displays { get; }
    string? PreferredDisplayId { get; }
    SettingsLoadResult SettingsLoad { get; }
    SettingsSaveState SettingsSaveState { get; }
    string? SettingsSaveError { get; }
    PetListItem[] CapturePets();
    PetBehaviorOverrides? FindPetBehavior(Guid instanceId);
}
