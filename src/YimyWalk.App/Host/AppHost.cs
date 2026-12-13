using YimyWalk.App.Rendering;
using YimyWalk.App.Settings;
using YimyWalk.App.Startup;
using YimyWalk.App.UI;
using YimyWalk.App.UI.Controls;
using YimyWalk.App.Windows;
using YimyWalk.Core.Characters;
using YimyWalk.Core.Display;
using YimyWalk.Core.Settings;
using YimyWalk.Core.Startup;
using YimyWalk.Core.Simulation;
using System.Numerics;

namespace YimyWalk.App.Host;

internal sealed class AppHost : ApplicationContext, IPetCommands, ISceneCommands, ISettingsCommands, IAppQueries, ICommandTarget
{
    private readonly DesktopWorldSurface _surface;
    private readonly IMonotonicClock _clock;
    private readonly IAppLog _log;
    private readonly PetWindowRegistry _windows = new();
    private readonly FrameSurfaceCache _surfaceCache = new();
    private readonly CharacterCatalog _catalog = new();
    private readonly SettingsStore _settingsStore;
    private readonly SettingsSaveCoordinator _settingsSave;
    private readonly PetSession _session;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly BatchCreationQueue _batch;
    private readonly ManagerForm _manager;
    private readonly TrayIconHost _tray;
    private readonly DialogueScheduler _dialogue = new();
    private readonly DialogueEventTracker _eventTracker = new();
    private readonly PetSocialSystem _social = new();
    private readonly List<DialogueEventSignal> _eventSignals = new();
    private readonly List<SocialEncounter> _socialEncounters = new();
    private readonly IRandomSource _speechRandom = new SystemRandomSource();
    private PetContextMenu? _petMenu;
    private readonly Dictionary<Guid, BubbleWindow> _bubbleWindows = new();
    private readonly VirtualFoodSystem _virtualFood;
    private readonly Dictionary<Guid, FoodWindow> _foodWindows = new();
    private readonly VirtualToySystem _virtualToys = new();
    private readonly Dictionary<Guid, ToyWindow> _toyWindows = new();
    private FoodKind _nextFoodKind;
    private readonly HashSet<string> _registeredDefinitionIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _restoreStartupPets;
    private bool _sentinelWritten;
    private SettingsDocument _settings = SettingsDocument.Defaults;
    private SettingsLoadResult _settingsLoad = new(SettingsDocument.Defaults, UsedDefaults: true, UsedBackup: false, null);
    private bool _disposed;
    private bool _manualHide;
    private bool _fullscreenHide;
    private bool _restoringRoster;
    private bool _rosterDirty;
    private readonly List<PetRosterEntry> _unavailableRoster = new();
    private Guid? _temporaryStartupPet;
    private double _lastTickSeconds;
    private double _dialogueClock;
    private uint _lastForegroundProcess;
    private double _nextForegroundCheckSeconds;
    internal bool IsExiting { get; private set; }

    public AppHost() : this(null, StopwatchClock.Instance, null, restoreStartupPets: true) { }

    public AppHost(string? settingsRoot) : this(settingsRoot, StopwatchClock.Instance, null) { }

    internal AppHost(string? settingsRoot, IMonotonicClock clock, IAppLog? log, bool restoreStartupPets = false)
    {
        _restoreStartupPets = restoreStartupPets;
        _clock = clock;
        _settingsStore = new SettingsStore(settingsRoot);
        _log = log ?? new AppLog(Path.Combine(_settingsStore.RootDirectory, "logs"), clock);
        _surface = new DesktopWorldSurface(clock, _log);
        _session = new PetSession(_surface, new SystemRandomSource());
        _virtualFood = _session.VirtualFood;
        _virtualFood.FoodConsumed += OnFoodConsumed;
        _session.InstanceAdded += OnInstanceAdded;
        _session.InstanceRemoved += OnInstanceRemoved;
        _session.InstanceFaulted += (pet, error) =>
        {
            PreserveRosterEntry(pet);
            ReportRuntimeFailure("SIMULATION", error);
        };
        _timer = new System.Windows.Forms.Timer { Interval = 16 };
        _timer.Tick += (_, _) =>
        {
            try { Tick(); }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                _timer.Stop();
                _session.Pause();
                ReportRuntimeFailure("FRAME_LOOP_STOPPED", error);
            }
        };
        _settingsSave = new SettingsSaveCoordinator(SaveSettingsCore);
        _batch = new BatchCreationQueue(() =>
        {
            if (!_catalog.TryGet(_settings.SelectedRoleId, out var definition))
                definition = _catalog.Definitions.Values.FirstOrDefault()
                    ?? throw new InvalidOperationException("no character role is loaded");
            return _session.Create(definition.Id);
        });
        _manager = new ManagerForm(this);
        _batch.Failed += error => ReportRuntimeFailure("CREATION_CANCELLED", error);
        _batch.Changed += OnBatchChanged;
        // ApplicationContext owns the message loop independently of manager visibility.
        _settingsSave.Changed += OnSettingsSaveChanged;
        _tray = new TrayIconHost(this);
    }

    public PetSession Session => _session;
    public PetWindowRegistry Windows => _windows;
    public CharacterCatalog Catalog => _catalog;
    internal FrameSurfaceCache SurfaceCache => _surfaceCache;
    public string CharacterRoot { get; private set; } = string.Empty;
    public string UserCharacterRoot => Path.Combine(_settingsStore.RootDirectory, "Characters");
    private string SentinelPath => Path.Combine(_settingsStore.RootDirectory, "session.active");
    internal string? CharacterRootOverride { get; set; }
    public BatchCreationQueue Batch => _batch;
    public SettingsDocument Settings => _settings;
    public SettingsLoadResult SettingsLoad => _settingsLoad;
    public string SelectedRoleId => _settings.SelectedRoleId;
    public float GlobalScale
    {
        get => _settings.Scale;
        set
        {
            if (!float.IsFinite(value)) return;
            var next = _session.Settings with { GlobalScale = value };
            if (Math.Abs(_settings.Scale - next.GlobalScale) < 0.0001f) return;
            UpdateRuntimeSettings(next, debounce: true);
            foreach (var window in _windows.Windows) RenderSafely(window, () => window.SetGlobalScale(next.GlobalScale));
        }
    }
    public string? PreferredDisplayId => _settings.PreferredDisplayId;
    public SettingsSaveState SettingsSaveState => _settingsSave.State;
    public string? SettingsSaveError => _settingsSave.Error;
    public int ActivePetCount => _session.ActiveCount;
    public int PendingCreationCount => _batch.PendingCount;
    public bool IsPaused => _session.IsPaused;
    internal bool SceneVisible => !_manualHide && !_fullscreenHide;
    public string? RuntimeDiagnostic { get; private set; }
    private void ReportRuntimeFailure(string code, Exception error)
    {
        _log.Record(code, error);
        RuntimeDiagnostic = code == "FRAME_LOOP_STOPPED"
            ? "已暂停。可清空后继续，或重新启动程序。"
            : "部分操作失败，其他桌宠不受影响。";
    }

    private void RenderSafely(PetWindow window, Action render)
    {
        try { render(); }
        catch (RenderBudgetExceededException error) { ReportRuntimeFailure("RENDER_BUDGET", error); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            ReportRuntimeFailure("PET_RENDER_REMOVED", error);
            PreserveRosterEntry(window.Instance);
            _session.Remove(window.Instance.InstanceId);
        }
    }
    public IReadOnlyCollection<PetInstance> ActivePets => _session.Instances;
    // Simulation, creation, deletion and UI sampling all run serially on the WinForms thread.
    // Copy values before controls are updated; no queued or mutable snapshots reach the page.
    internal PetListItem[] CapturePets() => _session.Instances.Select(PetListItem.Capture).ToArray();
    PetListItem[] IAppQueries.CapturePets() => CapturePets();
    IReadOnlyDictionary<string, CharacterDefinition> IAppQueries.CharacterDefinitions => _catalog.Definitions;
    PetBehaviorOverrides? IAppQueries.FindPetBehavior(Guid id) => FindPet(id)?.BehaviorOverrides;
    public bool DefaultWalkEnabled
    {
        get => _session.Settings.DefaultWalkEnabled;
        set
        {
            UpdateRuntimeSettings(_session.Settings with { DefaultWalkEnabled = value }, debounce: false);
        }
    }
    public float ActivityRate
    {
        get => _session.Settings.ActivityRate;
        set
        {
            if (float.IsNaN(value)) return;
            UpdateRuntimeSettings(_session.Settings with { ActivityRate = value }, debounce: true);
        }
    }
    public float JumpDesire
    {
        get => _session.Settings.JumpDesire;
        set
        {
            UpdateRuntimeSettings(_session.Settings with { JumpDesire = value }, debounce: true);
        }
    }
    public float ClimbDesire
    {
        get => _session.Settings.ClimbDesire;
        set
        {
            UpdateRuntimeSettings(_session.Settings with { ClimbDesire = value }, debounce: true);
        }
    }
    public float WindowJumpDesire
    {
        get => _session.Settings.WindowJumpDesire;
        set
        {
            UpdateRuntimeSettings(_session.Settings with { WindowJumpDesire = value }, debounce: true);
        }
    }
    public bool DefaultDialogueEnabled
    {
        get => _settings.DefaultDialogueEnabled;
        set
        {
            if (_settings.DefaultDialogueEnabled == value) return;
            _settings = _settings with { DefaultDialogueEnabled = value };
            if (!_disposed && CharacterRoot.Length > 0) SaveSettings();
        }
    }
    public IDisplayProvider DisplayProvider => _surface.DisplayProvider;
    public IReadOnlyList<DisplayInfo> Displays => _surface.Snapshot.Displays;
    public bool WindowLandingEnabled
    {
        get => _surface.WindowLandingEnabled;
        set
        {
            if (_surface.WindowLandingEnabled == value) return;
            _surface.WindowLandingEnabled = value;
            if (!_disposed && CharacterRoot.Length > 0)
            {
                _settings = _settings with { WindowLandingEnabled = value };
                SaveSettings();
            }
        }
    }
    public bool HideInFullscreen
    {
        get => _settings.HideInFullscreen;
        set
        {
            if (_settings.HideInFullscreen == value) return;
            _settings = _settings with { HideInFullscreen = value };
            _nextForegroundCheckSeconds = 0;
            if (value) PollForegroundApplication();
            else SetFullscreenHide(false);
            SaveSettings();
        }
    }
    public bool ClickThroughEnabled
    {
        get => _settings.ClickThroughEnabled;
        set
        {
            if (_settings.ClickThroughEnabled == value) return;
            _settings = _settings with { ClickThroughEnabled = value };
            if (value) _petMenu?.Close();
            foreach (var window in _windows.Windows) window.ClickThroughEnabled = value;
            _tray.SyncState();
            SaveSettings();
        }
    }
    public bool SocialEnabled
    {
        get => _settings.SocialEnabled;
        set
        {
            if (_settings.SocialEnabled == value) return;
            _settings = _settings with { SocialEnabled = value };
            if (!value) _social.Clear();
            SaveSettings();
        }
    }
    public bool HungerEnabled
    {
        get => _session.Settings.HungerEnabled;
        set
        {
            UpdateRuntimeSettings(_session.Settings with { HungerEnabled = value }, debounce: false);
        }
    }
    public bool WindowSurfaceSnapshotValid => _surface.WindowSurfaceSnapshotValid;
    public IReadOnlyList<WindowSurfaceCandidate> WindowSurfaceCandidates => _surface.WindowSurfaceCandidates;
    public int CachedSurfaceCount => _surfaceCache.Count;
    public long CachedSurfaceBytes => _surfaceCache.AllocatedBytes;
    public long SurfaceBudgetBytes => _surfaceCache.BudgetBytes;
    public int DialogueBubbleCount => _dialogue.Active.Count;
    public int VirtualFoodCount => _virtualFood.Targets.Count;
    public int VirtualToyCount => _virtualToys.Targets.Count;
    public bool DialogueEnabled
    {
        get => _settings.DialogueEnabled;
        set
        {
            if (_settings.DialogueEnabled == value) return;
            _settings = _settings with { DialogueEnabled = value };
            if (!value) ClearDialogues();
            if (!_disposed && CharacterRoot.Length > 0) SaveSettings();
        }
    }
    public bool ExternalEventsEnabled
    {
        get => _settings.ExternalEventsEnabled;
        set
        {
            if (_settings.ExternalEventsEnabled == value) return;
            _settings = _settings with { ExternalEventsEnabled = value };
            if (!value) _lastForegroundProcess = 0;
            if (!_disposed && CharacterRoot.Length > 0) SaveSettings();
        }
    }

    public void RefreshWindowSurfaces() => _surface.RefreshWindowSurfaces();

    public void SetPreferredDisplay(string? displayId)
    {
        var normalized = string.IsNullOrWhiteSpace(displayId) ? null : displayId;
        if (string.Equals(_settings.PreferredDisplayId, normalized, StringComparison.OrdinalIgnoreCase)) return;
        _surface.SetPreferredDisplay(normalized);
        _settings = _settings with { PreferredDisplayId = normalized };
        if (!_disposed && CharacterRoot.Length > 0) SaveSettings();
    }

    public void Start()
    {
        _surface.ExcludeWindow = IsHostWindow;
        _surface.RefreshNow();
        _surface.RefreshWindowSurfaces();
        _settingsLoad = _settingsStore.Load();
        _settings = _settingsLoad.Settings;
        _surface.SetPreferredDisplay(_settings.PreferredDisplayId);
        _surface.WindowLandingEnabled = _settings.WindowLandingEnabled;
        _session.ApplySettings(new PetRuntimeSettings
        {
            HungerEnabled = _settings.HungerEnabled,
            NeedRate = _settings.HungerRate,
            DefaultWalkEnabled = _settings.DefaultWalkEnabled,
            ActivityRate = _settings.ActivityRate,
            JumpDesire = _settings.JumpDesire,
            ClimbDesire = _settings.ClimbDesire,
            WindowJumpDesire = _settings.WindowJumpDesire,
            GlobalScale = _settings.Scale
        });
        var root = CharacterRootOverride;
        if (string.IsNullOrWhiteSpace(root)) root = Path.Combine(AppContext.BaseDirectory, "Characters");
        if (!Directory.Exists(root)) root = Path.Combine(Environment.CurrentDirectory, "Characters");
        CharacterRoot = root;
        var definitions = _catalog.Scan(GetCharacterRoots());
        var startupDiagnostic = StartupDiagnostics.ValidateCharacters(
            root,
            definitions,
            _catalog.LastFailures);
        if (startupDiagnostic is not null)
            throw new StartupFailureException(startupDiagnostic);
        ApplyDefinitions(definitions);
        EnsureSelectedRole();
        _tray.SyncState();
        if (HideInFullscreen) PollForegroundApplication();
        RestoreStartupPets();
        _timer.Start();
        _lastTickSeconds = _clock.Seconds;
        _dialogueClock = 0;
        _nextForegroundCheckSeconds = _clock.Seconds;
        _manager.RefreshCharacters();
        _manager.SetReloadStatus(definitions.Count, _catalog.LastFailures.Count);
        _manager.SetSettingsStatus(GetSettingsStatus());
        // The tray is the primary entry. Do not show and then hide a startup window.
    }

    public IReadOnlyList<CharacterScanFailure> ReloadCharacters()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(CharacterRoot))
            throw new InvalidOperationException("The host has not been started.");

        var definitions = _catalog.Scan(GetCharacterRoots());
        ApplyDefinitions(definitions);
        EnsureSelectedRole();
        _manager.RefreshCharacters();
        _manager.SetReloadStatus(definitions.Count, _catalog.LastFailures.Count);
        return _catalog.LastFailures;
    }

    public CharacterImportResult ImportCharacterFile(string pngPath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var result = CharacterImporter.ImportSpriteFile(pngPath, UserCharacterRoot);
        if (result.Succeeded) ReloadCharacters();
        return result;
    }

    public CharacterImportResult ImportCharacterDirectory(string directory)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var result = CharacterImporter.ImportDirectory(directory, UserCharacterRoot);
        if (result.Succeeded) ReloadCharacters();
        return result;
    }

    private IReadOnlyList<string> GetCharacterRoots() => new[] { CharacterRoot, UserCharacterRoot };

    public void CreateMany(string id, int count)
    {
        _session.CreateMany(_catalog.TryGet(id, out var definition) ? definition : throw new KeyNotFoundException(id), count);
    }

    public void ClearPets()
    {
        _restoringRoster = false;
        _unavailableRoster.Clear();
        _temporaryStartupPet = null;
        _batch.Cancel();
        _session.Clear();
        ClearVirtualFood();
        ClearVirtualToys();
        _eventTracker.Clear();
        _social.Clear();
        ScheduleRosterSave();
    }

    public PetInstance? FindPet(Guid instanceId)
        => _session.Instances.FirstOrDefault(instance => instance.InstanceId == instanceId);

    public bool RemovePet(Guid instanceId)
        => _session.Remove(instanceId);

    public int RemovePetsByRole(string roleId)
        => _session.RemoveByRole(roleId);

    public CommandResult ExecuteCommand(string command)
        => CommandDispatcher.Execute(command, this);

    bool ICommandTarget.HasRole(string roleId) => _catalog.TryGet(roleId, out _);
    int ICommandTarget.RemoveByRole(string roleId) => RemovePetsByRole(roleId);
    void ICommandTarget.SetClickThrough(bool enabled) => ClickThroughEnabled = enabled;
    void ICommandTarget.SetSocialEnabled(bool enabled) => SocialEnabled = enabled;

    private void OnFoodConsumed(PetInstance pet, VirtualFoodTarget target)
    {
        try
        {
            var reactionGroup = _foodWindows.TryGetValue(target.Id, out var food)
                ? food.Kind switch
                {
                    FoodKind.BoneBiscuit => "ate_bone",
                    FoodKind.StrawberryCake => "ate_cake",
                    FoodKind.PawCookie => "ate_cookie",
                    _ => null
                }
                : null;
            var hasSpecificLine = reactionGroup is not null && pet.Definition.Dialogue.GetDefined(reactionGroup).Count > 0;
            PublishDialogue(pet, hasSpecificLine ? reactionGroup! : "ate", immediateReaction: hasSpecificLine);
        }
        catch (Exception error) when (error is not OutOfMemoryException) { ReportRuntimeFailure("FOOD_DIALOGUE", error); }
    }

    public bool SetPetBehaviorOverrides(Guid instanceId, PetBehaviorOverrides overrides)
    {
        var pet = FindPet(instanceId);
        if (pet is null) return false;
        if (pet.BehaviorOverrides != overrides)
        {
            pet.BehaviorOverrides = overrides;
            ScheduleRosterSave();
        }
        return true;
    }

    public bool ResetPetBehaviorOverrides(Guid instanceId)
        => SetPetBehaviorOverrides(instanceId, PetBehaviorOverrides.Inherit);

    public bool SetPetScaleOverride(Guid instanceId, float? scale)
    {
        var pet = FindPet(instanceId);
        if (pet is null) return false;
        var previous = pet.ScaleOverride;
        pet.ScaleOverride = scale;
        if (previous != pet.ScaleOverride) ScheduleRosterSave();
        if (_windows.TryGet(instanceId, out var window) && window is not null)
            RenderSafely(window, window.RefreshFrame);
        return true;
    }

    public bool ResetPetScaleOverride(Guid instanceId)
        => SetPetScaleOverride(instanceId, null);

    public bool ResetPetOverrides(Guid instanceId)
    {
        return ResetPetBehaviorOverrides(instanceId) && ResetPetScaleOverride(instanceId);
    }

    private void ClearVirtualFood()
    {
        _virtualFood.Clear();
        foreach (var foodWindow in _foodWindows.Values) foodWindow.Dispose();
        _foodWindows.Clear();
    }

    private void ClearVirtualToys()
    {
        _virtualToys.Clear();
        foreach (var toyWindow in _toyWindows.Values) toyWindow.Dispose();
        _toyWindows.Clear();
    }

    public void SpawnVirtualFood()
    {
        if (_virtualFood.Targets.Count >= _virtualFood.MaxTargets)
        {
            RuntimeDiagnostic = "食物已达上限，请稍后再试。";
            return;
        }
        var area = _surface.SpawnArea;
        var target = _virtualFood.Spawn(new Vector2(area.Left + area.Width * 0.5f, area.Bottom));
        PresentFoodSafely(target.Id, () => CreateFoodWindow(target.Id, FoodGround(target)));
    }

    public void SpawnVirtualToy()
    {
        if (_virtualToys.Targets.Count >= _virtualToys.MaxTargets)
        {
            RuntimeDiagnostic = "玩具球已达上限，请稍后再试。";
            return;
        }
        var area = _surface.SpawnArea;
        var vx = (float)(_speechRandom.NextDouble() * 240.0 - 120.0);
        var spawn = new Vector2(area.Left + area.Width * 0.5f, area.Top + MathF.Min(160f, area.Height * 0.25f));
        var toy = _virtualToys.Spawn(spawn, new Vector2(vx, 0f));
        PresentToySafely(toy.Id, () =>
        {
            var window = new ToyWindow(ToyCenter(toy));
            _toyWindows.Add(toy.Id, window);
            window.SetSceneVisible(SceneVisible);
        });
    }

    public void QueueCreate(string id, int count)
    {
        if (!_catalog.TryGet(id, out var definition)) return;
        try { _batch.Enqueue(() => _session.Create(definition.Id), count); }
        catch (Exception error) when (error is InvalidOperationException or OverflowException)
        { ReportRuntimeFailure("CREATION_REQUEST_REJECTED", error); }
    }

    public void SetSelectedRole(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !_catalog.TryGet(id, out _)) return;
        if (_settings.SelectedRoleId.Equals(id, StringComparison.OrdinalIgnoreCase)) return;
        _settings = _settings with { SelectedRoleId = id };
        SaveSettings();
    }

    public void RetrySettingsSave() => _settingsSave.Flush();

    public void ShowManager()
    {
        if (IsExiting || _disposed) return;
        if (_manager.WindowState == FormWindowState.Minimized)
            _manager.WindowState = FormWindowState.Normal;
        _manager.Show();
        _manager.RefreshAllPages();
        _manager.BringToFront();
        _manager.Activate();
    }

    public void HideManagerToTray()
    {
        if (!IsExiting && !_disposed) _manager.HideToTray();
    }

    public void SetPetsVisible(bool visible)
    {
        var wasVisible = SceneVisible;
        _manualHide = !visible;
        if (wasVisible != SceneVisible) ApplySceneVisibility();
    }

    private void SetFullscreenHide(bool hide)
    {
        var wasVisible = SceneVisible;
        _fullscreenHide = hide;
        if (wasVisible != SceneVisible) ApplySceneVisibility();
    }

    private void ApplySceneVisibility()
    {
        if (!SceneVisible)
        {
            _petMenu?.Close();
            ClearDialogues();
        }
        foreach (var window in _windows.Windows)
            RenderSafely(window, () => window.SetVisibleWithoutActivation(SceneVisible));
        foreach (var (id, window) in _foodWindows.ToArray())
            PresentFoodSafely(id, () => window.SetSceneVisible(SceneVisible));
        foreach (var (id, window) in _toyWindows.ToArray())
            PresentToySafely(id, () => window.SetSceneVisible(SceneVisible));
    }

    public void ExitApplication()
    {
        if (_disposed) return;
        MarkExiting();
        _timer.Stop();
        _manager.StopRefreshing();
        _batch.Cancel();
        _manager.AllowClose();
        if (!_manager.IsDisposed) _manager.Close();
        ExitThread();
    }

    internal void MarkExiting() => IsExiting = true;

    public void PausePets() => _session.Pause();

    public void ResumePets()
    {
        _session.Resume();
        _lastTickSeconds = _clock.Seconds;
        _timer.Start();
    }

    private void Tick()
    {
        var now = _clock.Seconds;
        var delta = Math.Clamp(now - _lastTickSeconds, 0, PetEngine.MaxDeltaSeconds);
        _lastTickSeconds = now;
        if ((ExternalEventsEnabled || HideInFullscreen) && now >= _nextForegroundCheckSeconds)
        {
            _nextForegroundCheckSeconds = now + 0.25;
            PollForegroundApplication();
        }
        _session.Tick(delta);
        if (!_session.IsPaused)
        {
            var pets = _session.Instances;
            if (_virtualToys.Targets.Count > 0)
                _virtualToys.Tick(pets, _surface, _speechRandom, delta, _session.Settings.DefaultWalkEnabled);
            if (_settings.SocialEnabled && pets.Count >= 2)
            {
                _socialEncounters.Clear();
                _social.Tick(pets, _dialogueClock, enabled: true, _socialEncounters);
                foreach (var encounter in _socialEncounters)
                    PublishDialogue(encounter.First, "social");
            }
            if (pets.Count > 0 && SceneVisible && DialogueEnabled)
            {
                _eventSignals.Clear();
                _eventTracker.Sample(pets, _eventSignals);
                foreach (var signal in _eventSignals)
                    if (FindPet(signal.PetId) is { } speaker)
                        PublishDialogue(speaker, signal.Group);
            }
        }
        foreach (var window in _windows.Windows)
            RenderSafely(window, window.RefreshFrame);

        if (_virtualFood.Targets.Count > 0 || _foodWindows.Count > 0)
        {
            if (_foodWindows.Count > 0)
            {
                foreach (var stale in _foodWindows.Keys.ToArray())
                    if (!_virtualFood.Targets.Any(target => target.Id == stale))
                    {
                        _foodWindows[stale].Dispose();
                        _foodWindows.Remove(stale);
                    }
            }
            foreach (var target in _virtualFood.Targets.ToArray())
            {
                PresentFoodSafely(target.Id, () =>
                {
                    var ground = FoodGround(target);
                    if (!_foodWindows.TryGetValue(target.Id, out var foodWindow))
                        foodWindow = CreateFoodWindow(target.Id, ground);
                    Point? mouth = target.State == VirtualFoodState.Consumed && target.ClaimantId is { } owner
                        && _windows.TryGet(owner, out var petWindow) ? petWindow?.FoodMouth : null;
                    foodWindow.UpdateTarget(ground, target.VisibleScale, mouth);
                    foodWindow.SetSceneVisible(SceneVisible);
                });
            }
        }

        if (_virtualToys.Targets.Count > 0 || _toyWindows.Count > 0)
        {
            if (_toyWindows.Count > 0)
            {
                foreach (var stale in _toyWindows.Keys.ToArray())
                    if (!_virtualToys.Targets.Any(target => target.Id == stale))
                    {
                        _toyWindows[stale].Dispose();
                        _toyWindows.Remove(stale);
                    }
            }
            foreach (var toy in _virtualToys.Targets.ToArray())
            {
                PresentToySafely(toy.Id, () =>
                {
                    var center = ToyCenter(toy);
                    if (!_toyWindows.TryGetValue(toy.Id, out var toyWindow))
                    {
                        toyWindow = new ToyWindow(center);
                        _toyWindows.Add(toy.Id, toyWindow);
                    }
                    toyWindow.UpdateTarget(center, toy.RotationRadians);
                    toyWindow.SetSceneVisible(SceneVisible);
                });
            }
        }

        _dialogueClock += delta;
        if (_dialogue.Active.Count > 0 || _bubbleWindows.Count > 0)
        {
            _dialogue.Advance(_dialogueClock);
            PruneBubbleWindows();
            foreach (var bubble in _dialogue.Active.ToArray())
                if (_bubbleWindows.TryGetValue(bubble.Id, out var bubbleWindow)
                    && _windows.TryGet(bubble.PetId, out var petWindow) && petWindow is not null)
                    PresentBubbleSafely(bubble.Id, () => bubbleWindow.MoveAbove(petWindow.Bounds, petWindow.DeviceDpi));
        }
        _petMenu?.FollowTarget();
    }

    private void PresentToySafely(Guid id, Action present)
    {
        try { present(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _virtualToys.Cancel(id);
            if (_toyWindows.Remove(id, out var window)) window.Dispose();
            ReportRuntimeFailure("TOY_WINDOW", error);
        }
    }

    private static Point ToyCenter(VirtualToyTarget target) =>
        new((int)Math.Round(target.Position.X), (int)Math.Round(target.Position.Y));

    private void PresentFoodSafely(Guid id, Action present)
    {
        try { present(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _virtualFood.Cancel(id);
            if (_foodWindows.Remove(id, out var window)) window.Dispose();
            ReportRuntimeFailure("FOOD_WINDOW", error);
        }
    }

    private void PresentBubbleSafely(Guid id, Action present)
    {
        try { present(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _dialogue.Dismiss(id);
            if (_bubbleWindows.Remove(id, out var window)) window.Dispose();
            ReportRuntimeFailure("BUBBLE_WINDOW", error);
        }
    }

    private static Point FoodGround(VirtualFoodTarget target) =>
        new((int)Math.Round(target.Position.X), (int)Math.Round(target.Position.Y));

    private FoodWindow CreateFoodWindow(Guid id, Point ground)
    {
        var window = new FoodWindow(ground, _nextFoodKind);
        _foodWindows.Add(id, window);
        _nextFoodKind = _nextFoodKind switch
        {
            FoodKind.BoneBiscuit => FoodKind.StrawberryCake,
            FoodKind.StrawberryCake => FoodKind.PawCookie,
            _ => FoodKind.BoneBiscuit
        };
        return window;
    }

    private void OnInstanceAdded(PetInstance instance)
    {
        var window = new PetWindow(instance, _session, _surfaceCache, _settings.Scale, _clock, _settings.ClickThroughEnabled);
        window.Interaction += group => PublishDialogue(instance, group);
        window.ContextRequested += () => (_petMenu ??= new PetContextMenu(this)).ToggleFor(window);
        _windows.Add(window, SceneVisible);
        try
        {
            if (!_restoringRoster)
            {
                PublishDialogue(instance, "created");
                ScheduleRosterSave();
            }
        }
        catch { _windows.Remove(instance.InstanceId); _dialogue.RemovePet(instance.InstanceId); throw; }
    }

    private void OnInstanceRemoved(PetInstance instance)
    {
        _petMenu?.CloseFor(instance.InstanceId);
        _windows.Remove(instance.InstanceId);
        _dialogue.RemovePet(instance.InstanceId);
        _eventTracker.RemovePet(instance.InstanceId);
        _social.RemovePet(instance.InstanceId);
        PruneBubbleWindows();
        _batch.NotifyRemoved();
        ScheduleRosterSave();
    }

    private void PruneBubbleWindows()
    {
        foreach (var bubbleId in _bubbleWindows.Keys.Where(id => !_dialogue.Active.Any(bubble => bubble.Id == id)).ToArray())
        {
            _bubbleWindows[bubbleId].Dispose();
            _bubbleWindows.Remove(bubbleId);
        }
    }

    internal void ShowPetDetails(Guid id)
    {
        if (FindPet(id) is null) return;
        ShowManager();
        _manager.SelectPet(id);
    }

    private void PublishDialogue(PetInstance instance, string group, bool immediateReaction = false)
    {
        if (!SceneVisible || !DialogueEnabled) return;
        var isClick = group == "clicked";
        if (!isClick && !instance.BehaviorOverrides.ResolveDialogueEnabled(DefaultDialogueEnabled)) return;
        if (!_windows.TryGet(instance.InstanceId, out var petWindow) || petWindow is null || !petWindow.Visible) return;
        var result = isClick
            ? _dialogue.TryPublishClick(instance, _dialogueClock, _speechRandom)
            : immediateReaction ? _dialogue.TryPublishReaction(instance, group, _dialogueClock)
            : _dialogue.TryPublish(instance, group, _dialogueClock);
        if (!result.Accepted || result.Bubble is not { } bubble) return;
        if (isClick || immediateReaction) PruneBubbleWindows();
        PresentBubbleSafely(bubble.Id, () =>
        {
            var bubbleWindow = new BubbleWindow(bubble.Text, petWindow.Location);
            _bubbleWindows[bubble.Id] = bubbleWindow;
            bubbleWindow.MoveAbove(petWindow.Bounds, petWindow.DeviceDpi);
            bubbleWindow.ShowPassive();
        });
    }

    private void ClearDialogues()
    {
        _dialogue.Clear();
        foreach (var bubble in _bubbleWindows.Values) bubble.Dispose();
        _bubbleWindows.Clear();
    }

    private void PollForegroundApplication()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        var external = NativeMethods.GetWindowThreadProcessId(foreground, out var processId) != 0
            && processId != (uint)Environment.ProcessId;
        if (HideInFullscreen) SetFullscreenHide(external && ForegroundFullscreen.IsFullscreen(foreground));
        if (!ExternalEventsEnabled || !external || processId == _lastForegroundProcess)
            return;
        _lastForegroundProcess = processId;
        var instance = _session.Instances.FirstOrDefault();
        if (instance is not null) PublishDialogue(instance, "program_opened");
    }

    private bool IsHostWindow(IntPtr handle)
    {
        if (_manager.IsHandleCreated && _manager.Handle == handle) return true;
        if (_petMenu is { IsHandleCreated: true } menu && menu.Handle == handle) return true;
        if (_bubbleWindows.Values.Any(window => window.IsHandleCreated && window.Handle == handle)) return true;
        if (_foodWindows.Values.Any(window => window.IsHandleCreated && window.Handle == handle)) return true;
        if (_toyWindows.Values.Any(window => window.IsHandleCreated && window.Handle == handle)) return true;
        return _windows.Windows.Any(window => window.IsHandleCreated && window.Handle == handle);
    }

    private void ApplyDefinitions(IReadOnlyDictionary<string, CharacterDefinition> definitions)
    {
        foreach (var definition in definitions.Values)
            _session.ReplaceDefinition(definition.Id, definition);

        foreach (var removedId in _registeredDefinitionIds.Where(id => !definitions.ContainsKey(id)).ToArray())
            _session.RemoveDefinition(removedId);

        _registeredDefinitionIds.Clear();
        foreach (var id in definitions.Keys)
            _registeredDefinitionIds.Add(id);
    }

    private void EnsureSelectedRole()
    {
        if (_catalog.TryGet(_settings.SelectedRoleId, out _)) return;
        var fallback = _catalog.Definitions.Values
            .OrderByDescending(definition => definition.Id.Equals(SettingsDocument.DefaultRoleId, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(definition => definition.Id.Equals("slime", StringComparison.OrdinalIgnoreCase))
            .ThenBy(definition => definition.Id)
            .FirstOrDefault();
        if (fallback is null) return;
        _settings = _settings with { SelectedRoleId = fallback.Id };
        SaveSettings();
    }

    private void RestoreStartupPets()
    {
        if (!_restoreStartupPets) return;
        var uncleanShutdown = File.Exists(SentinelPath);
        WriteSessionSentinel();
        var plan = RosterPlanner.PlanStartup(_settings.PetRoster, id => _catalog.TryGet(id, out _), uncleanShutdown);
        if (plan.PreservedUnavailable.Count > 0) _unavailableRoster.AddRange(plan.PreservedUnavailable);
        if (plan.Diagnostic is not null) RuntimeDiagnostic = plan.Diagnostic;

        if (plan.ToRestore.Count > 0)
        {
            _restoringRoster = true;
            var index = 0;
            _batch.Enqueue(() =>
            {
                var offset = index++;
                return _session.Restore(plan.ToRestore[offset], offset);
            }, plan.ToRestore.Count);
            return;
        }
        if (!plan.CreateDefaultPet || !_catalog.TryGet(_settings.SelectedRoleId, out _)) return;
        try
        {
            if (!plan.IsTemporaryDefaultPet) _session.Create(_settings.SelectedRoleId);
            else
            {
                _restoringRoster = true;
                try { _temporaryStartupPet = _session.Create(_settings.SelectedRoleId).InstanceId; }
                finally { _restoringRoster = false; }
            }
        }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException)
        {
            ReportRuntimeFailure("STARTUP_PET_FAILED", error);
        }
    }

    private void WriteSessionSentinel()
    {
        try
        {
            Directory.CreateDirectory(_settingsStore.RootDirectory);
            File.WriteAllText(SentinelPath, Environment.ProcessId.ToString());
            _sentinelWritten = true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log.Record("SENTINEL_WRITE_FAILED", error);
        }
    }

    private void ClearSessionSentinel()
    {
        if (!_sentinelWritten) return;
        _sentinelWritten = false;
        try { if (File.Exists(SentinelPath)) File.Delete(SentinelPath); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _log.Record("SENTINEL_CLEAR_FAILED", error);
        }
    }

    private void OnBatchChanged()
    {
        if (!_restoringRoster || _batch.PendingCount != 0 || IsExiting) return;
        _restoringRoster = false;
        if (_rosterDirty) SaveSettings(debounce: true);
    }

    private void ScheduleRosterSave()
    {
        if (!_restoreStartupPets || _disposed || IsExiting) return;
        _rosterDirty = true;
        if (!_restoringRoster && _settingsSave.State != SettingsSaveState.Applied) SaveSettings(debounce: true);
    }

    private void PreserveRosterEntry(PetInstance pet)
    {
        if (_restoreStartupPets && !_restoringRoster && pet.InstanceId != _temporaryStartupPet)
            _unavailableRoster.Add(PetRosterEntry.Capture(pet));
    }

    private string GetSettingsStatus()
    {
        if (_settingsLoad.UsedBackup) return "已从备份恢复设置";
        if (_settingsLoad.UsedDefaults)
            return string.IsNullOrWhiteSpace(_settingsLoad.Diagnostic)
                ? "使用默认设置"
                : $"使用默认设置（{_settingsLoad.Diagnostic}）";
        return "设置已加载";
    }

    private void SaveSettings(bool debounce = false)
    {
        if (!_disposed && CharacterRoot.Length > 0)
            _settingsSave.Request(debounce);
    }

    private void SaveSettingsCore()
    {
        var captureRoster = _rosterDirty && !_restoringRoster;
        var settings = captureRoster
            ? _settings with
            {
                PetRoster = RosterPlanner.BuildSavedRoster(_session.Instances, _temporaryStartupPet, _unavailableRoster)
            }
            : _settings;
        try { _settingsStore.Save(settings); }
        catch (Exception error) { _log.Record("SETTINGS_SAVE_FAILED", error); throw; }
        _settings = settings;
        if (captureRoster) _rosterDirty = false;
        _settingsLoad = new SettingsLoadResult(_settings, UsedDefaults: false, UsedBackup: false, null);
    }

    private void OnSettingsSaveChanged()
    {
        if (_disposed) return;
        var status = _settingsSave.State switch
        {
            SettingsSaveState.Applied => "设置已应用，保存中",
            SettingsSaveState.Saving => "正在保存设置",
            SettingsSaveState.Saved => "设置已保存",
            SettingsSaveState.Failed => $"设置已应用，但保存失败（{_settingsSave.Error}）",
            _ => "设置状态未知"
        };
        _manager.SetSettingsStatus(status);
    }

    private void UpdateRuntimeSettings(PetRuntimeSettings settings, bool debounce)
    {
        if (settings == _session.Settings) return;
        _session.ApplySettings(settings);
        _settings = _settings with
        {
            HungerEnabled = settings.HungerEnabled,
            DefaultWalkEnabled = settings.DefaultWalkEnabled,
            ActivityRate = settings.ActivityRate,
            JumpDesire = settings.JumpDesire,
            ClimbDesire = settings.ClimbDesire,
            WindowJumpDesire = settings.WindowJumpDesire,
            Scale = settings.GlobalScale
        };
        SaveSettings(debounce);
    }

    protected override void Dispose(bool disposing)
    {
        if (_disposed) return;
        if (disposing)
        {
            if (CharacterRoot.Length > 0) _settingsSave.Flush();
            _disposed = true;
            _timer.Stop();
            _timer.Dispose();
            _batch.Changed -= OnBatchChanged;
            _batch.Dispose();
            _virtualFood.FoodConsumed -= OnFoodConsumed;
            ClearDialogues();
            ClearVirtualFood();
            ClearVirtualToys();
            _eventTracker.Clear();
            _social.Clear();
            ClearSessionSentinel();
            _petMenu?.Dispose();
            _petMenu = null;
            _tray.Dispose();
            _manager.Dispose();
            _session.Dispose();
            _catalog.Dispose();
            _registeredDefinitionIds.Clear();
            _windows.Dispose();
            _surfaceCache.Dispose();
            _surface.Dispose();
            _settingsSave.Dispose();
        }
        base.Dispose(disposing);
    }
}
