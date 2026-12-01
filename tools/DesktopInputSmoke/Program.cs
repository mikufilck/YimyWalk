using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class Program
{
[STAThread]
private static void Main(string[] args)
{
ApplicationConfiguration.Initialize();
if (args.Length == 3 && args[0] == "--passive-probe")
{
    using var clicked = EventWaitHandle.OpenExisting(args[2]);
    using var passiveProbe = new ProbeForm { TopMost = true, Bounds = Screen.PrimaryScreen!.WorkingArea };
    passiveProbe.MouseDown += (_, _) => clicked.Set();
    using var stop = new System.Windows.Forms.Timer { Interval = 100 };
    stop.Tick += (_, _) => { if (File.Exists(args[1] + ".stop")) passiveProbe.Close(); };
    passiveProbe.Shown += (_, _) => { File.WriteAllText(args[1], "ready"); stop.Start(); };
    Application.Run(passiveProbe);
    return;
}
if (args.Length == 2 && args[0] == "--fullscreen-probe")
{
    var ready = args[1];
    using var window = new Form { Text = "YimyWalk fullscreen test", WindowState = FormWindowState.Maximized };
    using var mode = new System.Windows.Forms.Timer { Interval = 50 };
    mode.Tick += (_, _) =>
    {
        if (File.Exists(ready + ".stop")) { window.Close(); return; }
        var fullscreen = File.Exists(ready + ".fullscreen");
        if (fullscreen == (window.FormBorderStyle == FormBorderStyle.None)) return;
        window.WindowState = FormWindowState.Normal;
        window.FormBorderStyle = fullscreen ? FormBorderStyle.None : FormBorderStyle.Sizable;
        if (fullscreen) window.Bounds = Screen.FromControl(window).Bounds;
        else window.WindowState = FormWindowState.Maximized;
    };
    window.Shown += (_, _) => { File.WriteAllText(ready, window.Handle.ToInt64().ToString()); mode.Start(); };
    Application.Run(window);
    return;
}
var savedCursor = Cursor.Position;
using var probe = new ProbeForm();
probe.TopMost = true;
probe.Bounds = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
probe.Show();
Native.SetCursorPos(probe.Left + 20, probe.Top + 20);
Native.MouseClick();
Pump(100);
probe.TopMost = false;
probe.Activate();
Pump(100);

var app = Assembly.Load("YimyWalk.App");
var hostType = app.GetType("YimyWalk.App.Host.AppHost", throwOnError: true)!;
var hostSettingsRoot = Path.Combine(Path.GetTempPath(), "YimyWalkSmokeSettings-" + Guid.NewGuid().ToString("N"));
var host = Activator.CreateInstance(hostType, new object[] { hostSettingsRoot })!;
var characterTemp = Path.Combine(Path.GetTempPath(), "YimyWalkDesktopInputSmoke-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(characterTemp);
CopyCharacterFixture("slime", characterTemp);
CopyCharacterFixture("cat", characterTemp);
CopyCharacterFixture("咿米_Yimy", characterTemp);
SetProperty(host, "CharacterRootOverride", characterTemp);
var hostDisposed = false;
var originalDialogueEnabled = true;
var originalDefaultDialogueEnabled = true;

try
{
    Invoke(hostType, host, "Start");
    var shellManager = (Form)PrivateField(host, "_manager");
    Require(!shellManager.Visible, "manager starts hidden; tray is primary entry");
    Require(shellManager.ShowInTaskbar, "manager is a taskbar window");
    Require(shellManager.ClientSize.Width >= 1120 && shellManager.ClientSize.Height >= 720, "manager default size is reviewable");
    var navigationLabels = ButtonControls(shellManager).Select(button => button.Text).ToHashSet(StringComparer.Ordinal);
    foreach (var label in new[] { "桌面", "桌宠", "角色", "互动设置", "设置" })
        Require(navigationLabels.Contains(label), $"manager contains {label}");
    Require(Property(shellManager, "SelectedPage").ToString() == "Overview", "manager starts on overview");
    Invoke(hostType, host, "ShowManager");
    VerifyManagerFrameInput(shellManager);
    VerifyJournalRendering(shellManager);
    var rolesBookmark = Descendants(shellManager).Single(control => control.Name == "CharactersBookmark");
    ClickSceneControl(rolesBookmark);
    Require(Property(shellManager, "SelectedPage").ToString() == "Characters"
        && rolesBookmark.AccessibleDescription == "当前页", "actual bookmark click turns to the role album");
    Pump(250);
    SendKeys.SendWait("^{PGUP}");
    WaitUntil(() => Property(shellManager, "SelectedPage").ToString() == "Pets", 800, "Ctrl+PageUp turns back one sheet");
    Pump(250);
    ClickSceneControl(Descendants(shellManager).Single(control => control.Name == "OverviewBookmark"));
    Pump(260);
    Require(Property(shellManager, "SelectedPage").ToString() == "Overview", "overview bookmark returns to the creation ticket");
    Console.WriteLine("MANAGER JOURNAL_BOOKMARKS_AND_KEYBOARD=PASS");
    var captionClose = Descendants(shellManager).OfType<Button>().Single(button => button.Name == "收起到托盘");
    var captionClosePoint = captionClose.PointToScreen(new Point(captionClose.Width / 2, captionClose.Height / 2));
    Native.SetCursorPos(captionClosePoint.X, captionClosePoint.Y);
    Native.MouseClick();
    Pump(50);
    Require(!shellManager.Visible && !shellManager.IsDisposed, "manager close hides to tray and keeps host alive");
    Invoke(hostType, host, "ShowManager");
    Pump(50);
    Require(shellManager.WindowState == FormWindowState.Normal, "manager restore keeps the window alive");
    var pageType = shellManager.GetType().Assembly.GetType("YimyWalk.App.UI.ManagerPageId", throwOnError: true)!;
    Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, "Pets"));
    Require(Property(shellManager, "SelectedPage").ToString() == "Pets", "manager navigation changes page");
    foreach (var pageName in new[] { "Characters", "Interactions", "Settings", "Overview" })
        Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, pageName));
    Require(Property(shellManager, "SelectedPage").ToString() == "Overview", "all manager pages create and return to overview");
    var originalRoleId = (string)Property(host, "SelectedRoleId");
    Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, "Characters"));
    var roleList = Descendants(shellManager).OfType<ListView>().Single(list => list.Visible);
    var alternateRole = roleList.Items.Cast<ListViewItem>()
        .First(row => !string.Equals(row.SubItems[1].Text, originalRoleId, StringComparison.OrdinalIgnoreCase));
    alternateRole.Selected = true;
    Pump(50);
    Require(string.Equals((string)Property(host, "SelectedRoleId"), originalRoleId, StringComparison.OrdinalIgnoreCase), "browsing a role does not change the creation default");
    var setRole = ButtonControls(shellManager).Single(button => button.Text == "设为默认角色");
    ((IButtonControl)setRole).PerformClick();
    Pump(50);
    var selectedRoleAfterSet = (string)Property(host, "SelectedRoleId");
    Require(!string.Equals(selectedRoleAfterSet, originalRoleId, StringComparison.OrdinalIgnoreCase), "explicit role action changes the creation default");
    roleList.Items.Cast<ListViewItem>()
        .Single(row => string.Equals(row.SubItems[1].Text, originalRoleId, StringComparison.OrdinalIgnoreCase)).Selected = true;
    ((IButtonControl)setRole).PerformClick();
    Pump(50);
    Require(string.Equals((string)Property(host, "SelectedRoleId"), originalRoleId, StringComparison.OrdinalIgnoreCase), "creation default can be restored explicitly");
    Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, "Overview"));
    Console.WriteLine("ROLE BROWSE_EXPLICIT_DEFAULT=PASS");
    Console.WriteLine("MANAGER SHELL=PASS TRAY_NAV_CLOSE_HIDE");
    Require(Property(host, "DefaultWalkEnabled") is bool, "global default walk setting exists");
    Require(Property(host, "DefaultDialogueEnabled") is bool, "global default dialogue setting exists");
    Require(Property(host, "DialogueEnabled") is bool, "global dialogue gate exists");
    Require(Property(host, "SettingsSaveState") is not null, "global save status exists");
    Console.WriteLine("SETTINGS CONTRACT=PASS");
    originalDialogueEnabled = (bool)Property(host, "DialogueEnabled");
    originalDefaultDialogueEnabled = (bool)Property(host, "DefaultDialogueEnabled");
    if (!originalDialogueEnabled)
    {
        hostType.GetProperty("DialogueEnabled")!.SetValue(host, true);
        Pump(50);
    }
    if (!originalDefaultDialogueEnabled)
    {
        hostType.GetProperty("DefaultDialogueEnabled")!.SetValue(host, true);
        Pump(50);
    }
    LogDisplays(host);
    Invoke(hostType, host, "CreateMany", "cat", 1);
    Pump(100);
    Require((int)Property(host, "DialogueBubbleCount") > 0, "created pet shows a dialogue bubble");
    Console.WriteLine("DIALOGUE CREATED_BUBBLE=PASS");
    Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, "Pets"));
    var petList = Descendants(shellManager).OfType<ListView>().Single(list => list.Visible);
    Require(petList.Items.Count == 1, "pets page lists the running instance");
    petList.Items[0].Selected = true;
    Pump(50);
    var preview = Descendants(shellManager).Single(control => control.Visible && control.GetType().Name == "CharacterFramePreview");
    Require(Convert.ToInt32(Property(preview, "CurrentFrameIndex")) == 0, "pet preview uses idle1 frame index 0");
    var overrideCombos = Descendants(shellManager).Where(control => control.Visible && control.GetType().Name == "Select" && ItemsOf(control).Count == 3).ToArray();
    Require(overrideCombos.Length == 2, "pets page exposes two boolean override controls");
    SetProperty(overrideCombos[0], "SelectedIndex", 2);
    Pump(50);
    var selectedInstance = First(Property(Property(host, "Session"), "Instances"));
    var behaviorOverrides = Property(selectedInstance, "BehaviorOverrides");
    Require(Property(behaviorOverrides, "WalkOverride").ToString() == "Disabled", "pet walk override applies to the selected instance");
    Invoke(hostType, host, "ResetPetBehaviorOverrides", (Guid)Property(selectedInstance, "InstanceId"));
    Invoke(shellManager.GetType(), shellManager, "SelectPage", Enum.Parse(pageType, "Overview"));
    Console.WriteLine("PETS SELECTION_OVERRIDE_PREVIEW=PASS");
    probe.Activate();
    Pump(50);
    Console.WriteLine($"FOCUS SETUP={Native.GetForegroundWindow()} PROBE={probe.Handle}");

    var session = Property(host, "Session");
    var windowsRegistry = Property(host, "Windows");
    var pet = First(Property(windowsRegistry, "Windows"));
    var petForm = (Form)pet;
    petForm.Activated += (_, _) => Console.WriteLine("EVENT PET_ACTIVATED");
    petForm.Deactivate += (_, _) => Console.WriteLine("EVENT PET_DEACTIVATED");
    petForm.MouseDown += (_, _) => Console.WriteLine($"EVENT MOUSE_DOWN state={State(Property(pet, "Instance"))} capture={petForm.Capture}");
    petForm.MouseCaptureChanged += (_, _) => Console.WriteLine($"EVENT CAPTURE={petForm.Capture}");
    var instance = Property(pet, "Instance");
    var initialY = Foot(instance).Y;
    WaitUntil(() => string.Equals(State(instance), "Idle", StringComparison.Ordinal), 5000, "fall-to-floor");
    var floorY = Foot(instance).Y;
    Console.WriteLine($"MOTION FALL_START_Y={initialY:0.0} FLOOR_Y={floorY:0.0} STATE={State(instance)}");

    Invoke(instance.GetType(), instance, "StartWalking", Enum.Parse(Property(instance, "Facing").GetType(), "Right"), 0f);
    var walkStartX = Foot(instance).X;
    WaitUntil(() => Math.Abs(Foot(instance).X - walkStartX) > 2, 1500, "walk-motion");
    Console.WriteLine($"MOTION WALK_DELTA_X={Foot(instance).X - walkStartX:0.0} STATE={State(instance)}");

    Invoke(instance.GetType(), instance, "StartJump");
    var jumpStates = new HashSet<string>(StringComparer.Ordinal);
    var jumpDeadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 3;
    while (Stopwatch.GetTimestamp() < jumpDeadline)
    {
        jumpStates.Add(State(instance));
        Pump(16);
        if (string.Equals(State(instance), "Idle", StringComparison.Ordinal) && jumpStates.Contains("Jump")) break;
    }
    jumpStates.Add(State(instance));
    Require(jumpStates.Contains("Jump"), "jump state observed");
    Require(jumpStates.Contains("Fall"), "fall state observed after jump");
    Console.WriteLine($"MOTION JUMP_STATES={string.Join(',', jumpStates.OrderBy(x => x))}");

    Invoke(session.GetType(), session, "Pause");
    Pump(50);
    var surface = PrivateField(pet, "_surface");
    var alpha = (byte[])Property(surface, "Alpha");
    var bounds = petForm.Bounds;
    var opaque = FindPixel(alpha, bounds.Size, a => a >= 12);
    var transparent = FindPixel(alpha, bounds.Size, a => a < 12);
    Invoke(session.GetType(), session, "Resume");
    Require(opaque is not null, "an opaque entity pixel exists");
    Require(transparent is not null, "a transparent pixel inside the window exists");

    var opaqueScreen = new Point(bounds.Left + opaque!.Value.X, bounds.Top + opaque.Value.Y);
    var transparentScreen = new Point(bounds.Left + transparent!.Value.X, bounds.Top + transparent.Value.Y);
    // WindowFromPoint represents a real pointer query, so place the real cursor
    // at each probe point before asking Windows to route it.
    Native.SetCursorPos(transparentScreen.X, transparentScreen.Y);
    var transparentTarget = Native.WindowFromPoint(transparentScreen);
    Native.SetCursorPos(opaqueScreen.X, opaqueScreen.Y);
    var entityTarget = Native.WindowFromPoint(opaqueScreen);
    Console.WriteLine($"DIAG BOUNDS={bounds} OPAQUE={opaqueScreen} TRANSPARENT={transparentScreen} ALPHA={alpha[transparent!.Value.Y * bounds.Width + transparent.Value.X]} TARGETS={transparentTarget}/{entityTarget} ROOTS={Native.GetAncestor(transparentTarget, Native.GA_ROOT)}/{Native.GetAncestor(entityTarget, Native.GA_ROOT)} PET={petForm.Handle} PROBE={probe.Handle}");
    Console.WriteLine($"DIAG TARGET_INFO={Native.Describe(transparentTarget)} ROOT_INFO={Native.Describe(Native.GetAncestor(transparentTarget, Native.GA_ROOT))}");
    Native.SetCursorPos(0, 0);
    var directTransparentHit = Native.SendHitTest(petForm.Handle, transparentScreen);
    var directEntityHit = Native.SendHitTest(petForm.Handle, opaqueScreen);
    Console.WriteLine($"DIAG HITTEST_TRANSPARENT={directTransparentHit}");
    Console.WriteLine($"DIAG HITTEST_ENTITY={directEntityHit}");
    Require(directTransparentHit == (IntPtr)(-1), "message coordinates identify transparent pixel");
    Require(directEntityHit == (IntPtr)1, "message coordinates identify entity pixel");

    var transparentRoot = Native.GetAncestor(transparentTarget, Native.GA_ROOT);
    var entityRoot = Native.GetAncestor(entityTarget, Native.GA_ROOT);
    var transparentRoutingVerified = transparentRoot == probe.Handle && entityRoot == petForm.Handle;
    if (!transparentRoutingVerified)
    {
        Console.WriteLine($"RESULT UNVERIFIED INPUT_ROUTING_BLOCKED transparentRoot={Native.Describe(transparentRoot)} entityRoot={Native.Describe(entityRoot)}");
        Environment.ExitCode = 2;
    }
    else
    {
        Console.WriteLine($"HIT TRANSPARENT={transparentTarget} ENTITY={entityTarget} PET={petForm.Handle} PROBE={probe.Handle}");
    }

    Console.WriteLine($"FOCUS BEFORE_PROBE_CLICK={Native.GetForegroundWindow()} PROBE={probe.Handle}");
    Native.SetCursorPos(transparentScreen.X, transparentScreen.Y);
    Native.MouseClick();
    Pump(100);
    if (transparentRoutingVerified)
        Require(probe.Clicks > 0, "transparent click reached underlying probe");
    Console.WriteLine($"FOCUS AFTER_PROBE_CLICK={Native.GetForegroundWindow()} PROBE={probe.Handle}");
    if (transparentRoutingVerified)
        Require(Native.GetForegroundWindow() == probe.Handle, "transparent click activates underlying probe");
    var foregroundAtHit = Native.GetForegroundWindow();

    var startFoot = Foot(instance);
    Native.SetCursorPos(opaqueScreen.X, opaqueScreen.Y);
    Native.MouseDown();
    Pump(80);
    Console.WriteLine($"DRAG DIAG state={State(instance)} capture={petForm.Capture} foreground={Native.GetForegroundWindow()} point={Cursor.Position} target={Native.WindowFromPoint(Cursor.Position)}");
    if (transparentRoutingVerified)
        Require(petForm.Capture && State(instance) != "Dragged", "press captures without starting a drag");
    if (transparentRoutingVerified)
        Require(Native.GetForegroundWindow() == foregroundAtHit, "entity drag does not activate pet window");
    var dragPoint = new Point(opaqueScreen.X + 120, opaqueScreen.Y - 80);
    Native.SetCursorPos(dragPoint.X, dragPoint.Y);
    Native.MouseMove();
    Pump(80);
    var draggedFoot = Foot(instance);
    if (transparentRoutingVerified)
        Require(State(instance) == "Dragged", "crossing the drag threshold starts dragging");
    if (transparentRoutingVerified)
        Require(Math.Abs(draggedFoot.X - startFoot.X) > 20 || Math.Abs(draggedFoot.Y - startFoot.Y) > 20, "drag moves the entity");
    Native.MouseUp();
    Pump(80);
    Require(!string.Equals(State(instance), "Dragged", StringComparison.Ordinal), "mouse release ends drag");
    Console.WriteLine($"INPUT DRAG_START={startFoot.X:0.0},{startFoot.Y:0.0} DRAG_END={draggedFoot.X:0.0},{draggedFoot.Y:0.0} RELEASE_STATE={State(instance)}");

    // Freeze the released pet while placing the cursor for the capture-loss test.
    // The real mouse gesture still goes through PetWindow and then releases capture.
    Invoke(hostType, host, "PausePets");
    var secondDragStart = OpaqueBodyPoint(petForm);
    Native.SetCursorPos(secondDragStart.X, secondDragStart.Y);
    Pump(35);
    if (transparentRoutingVerified)
        Require(Native.WindowFromPoint(secondDragStart) == petForm.Handle, "capture-loss press reaches the pet body");
    Native.MouseDown();
    try
    {
        Pump(50);
        Native.SetCursorPos(secondDragStart.X + 25, secondDragStart.Y - 10);
        Native.MouseMove();
        Pump(40);
        if (transparentRoutingVerified)
            Require(string.Equals(State(instance), "Dragged", StringComparison.Ordinal), "second drag starts");
    }
    finally
    {
        Native.ReleaseCapture();
        Native.MouseUp();
    }
    Pump(100);
    Require(!string.Equals(State(instance), "Dragged", StringComparison.Ordinal), "capture loss releases drag");
    Console.WriteLine($"INPUT CAPTURE_LOSS_STATE={State(instance)}");
    Invoke(hostType, host, "ResumePets");

    probe.Activate();
    Pump(50);
    var foregroundBeforeVisibility = Native.GetForegroundWindow();
    Invoke(hostType, host, "SetPetsVisible", false);
    Pump(50);
    Require(!petForm.Visible, "tray hide action hides pet windows");
    Require(Native.GetForegroundWindow() == foregroundBeforeVisibility, "tray hide keeps foreground window");
    Invoke(hostType, host, "SetPetsVisible", true);
    Pump(50);
    Require(petForm.Visible, "tray show action restores pet windows");
    Console.WriteLine($"FOCUS VISIBILITY_BEFORE={foregroundBeforeVisibility} AFTER={Native.GetForegroundWindow()} PET={petForm.Handle} PROBE={probe.Handle}");
    Require(Native.GetForegroundWindow() == foregroundBeforeVisibility, "tray show keeps foreground window");

    var tray = PrivateField(host, "_tray");
    var icon = PrivateField(tray, "_icon");
    Require((bool)Property(icon, "Visible"), "tray icon is visible while host runs");
    Invoke(hostType, host, "ClearPets");
    Pump(100);
    Require((int)Property(session, "ActiveCount") == 0, "clear removes active instances");
    Console.WriteLine("LIFECYCLE HIDE_SHOW=PASS CLEAR=PASS");

    var manager = (Form)PrivateField(host, "_manager");
    ClickTrayMenuItem((NotifyIcon)icon, "打开管理器");
    Require(manager.Visible, "tray menu opens manager");
    Invoke(manager.GetType(), manager, "SelectPage", Enum.Parse(pageType, "Characters"));
    var refreshButton = ButtonControls(manager).SingleOrDefault(button => button.Text == "刷新角色");
    Require(refreshButton is not null, "manager exposes refresh role button");
    ((IButtonControl)refreshButton!).PerformClick();
    Pump(100);
    Console.WriteLine("MANAGER REFRESH_BUTTON=PASS");
    Invoke(manager.GetType(), manager, "SelectPage", Enum.Parse(pageType, "Settings"));
    var landingToggle = Descendants(manager).SingleOrDefault(control => control.Visible && control.AccessibleName == "窗口顶部落脚");
    Require(landingToggle is not null, "manager exposes window landing toggle");
    SetProperty(landingToggle!, "Checked", true);
    Pump(50);
    Require((bool)Property(host, "WindowLandingEnabled"), "landing toggle enables window landing");
    SetProperty(landingToggle!, "Checked", false);
    Pump(50);
    Require(!(bool)Property(host, "WindowLandingEnabled"), "landing toggle disables window landing");
    Console.WriteLine("MANAGER LANDING_TOGGLE=PASS");
    var fullscreenToggle = Descendants(manager).Single(control => control.Visible && control.AccessibleName == "全屏时自动收起桌宠");
    Require(!(bool)Property(host, "HideInFullscreen"), "fullscreen hiding is opt-in");
    ClickSceneControl(fullscreenToggle);
    Require((bool)Property(host, "HideInFullscreen"), "settings switch enables fullscreen hiding");
    Invoke(manager.GetType(), manager, "SelectPage", Enum.Parse(pageType, "Interactions"));
    var interactionSwitches = Descendants(manager).Where(control => control.Visible && control.GetType().Name == "Switch").ToArray();
    Require(interactionSwitches.Length >= 5, "manager exposes all interaction switches");
    var hungerToggle = interactionSwitches.ElementAtOrDefault(2) ?? throw new InvalidOperationException("manager exposes hunger toggle");
    SetProperty(hungerToggle, "Checked", false);
    Pump(50);
    Require(!(bool)Property(host, "HungerEnabled"), "hunger toggle disables growth");
    SetProperty(hungerToggle, "Checked", true);
    Pump(50);
    Require((bool)Property(host, "HungerEnabled"), "hunger toggle enables growth");
    Console.WriteLine("MANAGER HUNGER_TOGGLE=PASS");
    var dialogueToggle = interactionSwitches.ElementAtOrDefault(4) ?? throw new InvalidOperationException("manager exposes dialogue toggle");
    SetProperty(dialogueToggle, "Checked", false);
    Pump(50);
    Require(!(bool)Property(host, "DialogueEnabled"), "dialogue toggle disables bubbles");
    SetProperty(dialogueToggle, "Checked", true);
    Pump(50);
    Require((bool)Property(host, "DialogueEnabled"), "dialogue toggle enables bubbles");
    Console.WriteLine("MANAGER DIALOGUE_TOGGLE=PASS");
    var walkToggle = interactionSwitches.ElementAtOrDefault(0) ?? throw new InvalidOperationException("manager exposes default walk toggle");
    SetProperty(walkToggle, "Checked", false);
    Pump(50);
    Require(!(bool)Property(host, "DefaultWalkEnabled"), "walk toggle disables default walking");
    SetProperty(walkToggle, "Checked", true);
    Pump(50);
    Require((bool)Property(host, "DefaultWalkEnabled"), "walk toggle enables default walking");
    var activityRate = Descendants(manager).SingleOrDefault(control => control.Visible && control.GetType().Name == "InputNumber" && Convert.ToDecimal(Property(control, "Minimum")) == 0.1m && Convert.ToDecimal(Property(control, "Maximum")) == 4m);
    Require(activityRate is not null, "manager exposes activity rate control");
    SetProperty(activityRate!, "Value", 1.4m);
    Pump(400);
    Require(Math.Abs((float)Property(host, "ActivityRate") - 1.4f) < 0.01f, "activity rate control updates global default");
    Console.WriteLine("MANAGER WALK_ACTIVITY_CONTROLS=PASS");
    var externalToggle = interactionSwitches.ElementAtOrDefault(3) ?? throw new InvalidOperationException("manager exposes external event toggle");
    SetProperty(externalToggle, "Checked", true);
    Pump(50);
    Require((bool)Property(host, "ExternalEventsEnabled"), "external event toggle enables opt-in feedback");
    SetProperty(externalToggle, "Checked", false);
    Pump(50);
    Require(!(bool)Property(host, "ExternalEventsEnabled"), "external event toggle disables feedback");
    Console.WriteLine("MANAGER EXTERNAL_EVENTS_TOGGLE=PASS");
    Invoke(manager.GetType(), manager, "SelectPage", Enum.Parse(pageType, "Overview"));
    var moreButton = ButtonControls(manager).Single(button => button.Visible && button.Text == "更多操作");
    ClickSceneControl(moreButton);
    var overviewPage = Descendants(manager).Single(control => control.Visible && control.GetType().Name == "OverviewPage");
    var desktopMenu = (ContextMenuStrip)PrivateField(overviewPage, "_desktopMenu");
    Require(desktopMenu.Visible, "more actions opens the desktop menu");
    ClickMenuEntry(desktopMenu, "投放食物");
    Pump(50);
    Require((int)Property(host, "VirtualFoodCount") == 1, "one click places exactly one serving");
    Console.WriteLine("MANAGER VIRTUAL_FOOD_CREATE=PASS");
    var foodWindow = ((System.Collections.IDictionary)PrivateField(host, "_foodWindows")).Values.Cast<Form>().Single();
    var foodPoint = new Point(foodWindow.Left + foodWindow.Width / 2, foodWindow.Top + foodWindow.Height / 2);
    Require(Native.SendHitTest(foodWindow.Handle, foodPoint) == new IntPtr(-1), "food hit test is transparent");
    Require(Native.SendMessage(foodWindow.Handle, 0x0021, IntPtr.Zero, IntPtr.Zero) == new IntPtr(3), "food does not activate");
    VerifyPassiveWindowsAcrossProcesses(app, hostSettingsRoot);
    var foodArea = Property(Property(session, "Surface"), "SpawnArea");
    var centerX = (float)Property(foodArea, "Left") + (float)Property(foodArea, "Width") * 0.5f;
    var groundY = (float)Property(foodArea, "Bottom");
    Console.WriteLine($"FOOD DESKTOP bounds={foodWindow.Bounds} dpi={foodWindow.DeviceDpi} expected=({centerX},{groundY}) native={Native.Describe(foodWindow.Handle)}");
    Require(Math.Abs(foodWindow.Left + foodWindow.Width / 2 - centerX) <= 1 && Math.Abs(foodWindow.Bottom - groundY) <= 1,
        "the food illustration rests at the center of the desktop floor");
    var foodStart = new System.Numerics.Vector2((float)Property(foodArea, "Left") + (float)Property(foodArea, "Width") * 0.5f - 60,
        (float)Property(foodArea, "Bottom"));
    var createFoodPet = session.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Single(method => method.Name == "Create" && method.GetParameters().Length == 2);
    createFoodPet.Invoke(session, new object[] { "cat", foodStart });
    Pump(100);
    var virtualFoodPet = First(Property(windowsRegistry, "Windows"));
    var virtualFoodInstance = Property(virtualFoodPet, "Instance");
    Invoke(hostType, host, "RefreshWindowSurfaces");
    var surfaceCandidates = ((System.Collections.IEnumerable)Property(host, "WindowSurfaceCandidates")).Cast<object>().ToArray();
    var auxiliaryWindows = ((System.Collections.IDictionary)PrivateField(host, "_bubbleWindows")).Values.Cast<Form>().Append(foodWindow);
    foreach (var auxiliary in auxiliaryWindows)
    {
        var id = auxiliary.Handle.ToInt64().ToString("X", System.Globalization.CultureInfo.InvariantCulture);
        var candidate = surfaceCandidates.Single(item => string.Equals((string)Property(item, "Id"), id, StringComparison.OrdinalIgnoreCase));
        Require((bool)Property(candidate, "IsExcluded"), "auxiliary window is excluded from landing");
        Require(!(bool)Property(candidate, "IsOcclusionBlocker"), "auxiliary window does not occlude landing surfaces");
    }
    Console.WriteLine("HOST_AUXILIARY_WINDOWS_EXCLUDED=PASS");
    WaitUntil(() => (int)Property(host, "VirtualFoodCount") == 0, 10000, "virtual food is consumed or times out");
    Require(string.Equals(State(virtualFoodInstance), "Eat", StringComparison.Ordinal), "virtual food reaches eating state");
    Console.WriteLine("MANAGER VIRTUAL_FOOD_LIFECYCLE=PASS");
    Invoke(hostType, host, "ClearPets");
    Pump(50);
    Require((int)Property(host, "VirtualFoodCount") == 0, "clear removes virtual food targets");
    manager.Hide();
    probe.Activate();
    var closePet = createFoodPet.Invoke(session, new object[] { "cat", new System.Numerics.Vector2(centerX - 45, groundY) })!;
    var farPet = createFoodPet.Invoke(session, new object[] { "cat", new System.Numerics.Vector2(centerX + 150, groundY) })!;
    WaitUntil(() => State(closePet) == "Idle" && State(farPet) == "Idle", 3000, "two pets land near the serving");
    var farWindow = ((System.Collections.IEnumerable)Property(windowsRegistry, "Windows")).Cast<Form>()
        .Single(window => ReferenceEquals(Property(window, "Instance"), farPet));
    var dropMenu = OpenPetMenu(farWindow, host);
    ClickMenuEntry(dropMenu, "投放食物");
    Require((int)Property(host, "VirtualFoodCount") == 1 && State(farPet) != "Eat",
        "pet toolbar puts down exactly one serving without directly feeding its owner");
    WaitUntil(() => (bool)Property(closePet, "IsSatiated"), 4500, "the closer pet eats first");
    Require(!(bool)Property(farPet, "IsSatiated"), "one serving can be eaten by one pet");
    WaitUntil(() => (int)Property(host, "VirtualFoodCount") == 0, 2000, "the first serving shrinks away");
    ClickMenuEntry(OpenPetMenu(farWindow, host), "投放食物");
    Require((int)Property(host, "VirtualFoodCount") == 1, "a second click places one more serving");
    WaitUntil(() => (bool)Property(farPet, "IsSatiated"), 6000, "the second pet eats while the first is full");
    Require((bool)Property(closePet, "IsSatiated"), "the first pet is still full");
    Invoke(hostType, host, "ShowManager");
    Invoke(manager.GetType(), manager, "SelectPet", (Guid)Property(closePet, "InstanceId"));
    Require(Descendants(manager).OfType<Label>().Any(label => label.Visible && label.Text.Contains("饱腹", StringComparison.Ordinal)),
        "pet details display satiety");
    Console.WriteLine("PET FOOD_SINGLE_SERVING_SHARED_SATIETY=PASS");
    Invoke(hostType, host, "ClearPets");
    manager.Hide();
    probe.Activate();
    var eater = createFoodPet.Invoke(session, new object[] { "咿米_Yimy", new System.Numerics.Vector2(centerX - 90, groundY) })!;
    WaitUntil(() => State(eater) == "Idle", 3000, "Yimy lands before the bite test");
    Invoke(hostType, host, "SpawnVirtualFood");
    var eaterWindow = (Form)First(Property(windowsRegistry, "Windows"));
    WaitUntil(() => State(eater) == "Eat", 4000, "Yimy starts eating the serving");
    var biteBubbles = ((System.Collections.IEnumerable)Property(PrivateField(host, "_dialogue"), "Active")).Cast<object>();
    Require(biteBubbles.Any(bubble => (Guid)Property(bubble, "PetId") == (Guid)Property(eater, "InstanceId")
        && (string)Property(bubble, "Text") == "汪！（摇尾巴）"), "eating a bone biscuit publishes Yimy's exact line even during speech cooldown");
    Console.WriteLine("YIMY BONE_BISCUIT_LINE=PASS");
    var frames = new HashSet<int>();
    var foodReachesMouth = false;
    var biteGround = (int)groundY;
    var biteDeadline = Environment.TickCount64 + 1600;
    while (State(eater) == "Eat" && Environment.TickCount64 < biteDeadline)
    {
        frames.Add((int)Property(eaterWindow, "PresentedFrameIndex"));
        var eatingFood = ((System.Collections.IDictionary)PrivateField(host, "_foodWindows")).Values.Cast<Form>().SingleOrDefault();
        if (eatingFood is not null && Property(eaterWindow, "FoodMouth") is Point mouth
            && Native.BoundsFor(eatingFood.Handle) is { } bite && bite.Bottom < biteGround - 20
            && Math.Abs(bite.Top + bite.Height / 2 - mouth.Y) <= 10)
            foodReachesMouth = true;
        Pump(12);
    }
    Require(frames.SetEquals(new[] { 0, 1, 2 }) && foodReachesMouth, "bite reaches the mouth and uses the original three Yimy frames");
    Console.WriteLine("YIMY BITE_ORIGINAL_FRAMES_AND_FOOD_ARC=PASS");
    Invoke(hostType, host, "ClearPets");
    var cakeEater = createFoodPet.Invoke(session, new object[] { "咿米_Yimy", new System.Numerics.Vector2(centerX, groundY) })!;
    WaitUntil(() => State(cakeEater) == "Idle", 3000, "Yimy lands before the cake test");
    Invoke(hostType, host, "SpawnVirtualFood");
    var cake = ((System.Collections.IDictionary)PrivateField(host, "_foodWindows")).Values.Cast<Form>().Single();
    Require(Property(cake, "Kind").ToString() == "StrawberryCake", "the next serving really is strawberry cake");
    WaitUntil(() => State(cakeEater) == "Eat", 3000, "Yimy eats the cake");
    Require(!biteBubbles.Any(bubble => (string)Property(bubble, "Text") == "汪！（摇尾巴）"), "cake does not trigger the bone biscuit line");
    Invoke(hostType, host, "ClearPets");
    SetProperty(host, "DefaultDialogueEnabled", false);
    SetProperty(host, "DialogueEnabled", true);
    var workArea = Screen.PrimaryScreen!.WorkingArea;
    createFoodPet.Invoke(session, new object[] { "咿米_Yimy", new System.Numerics.Vector2(workArea.Left + workArea.Width * .50f, workArea.Bottom) });
    createFoodPet.Invoke(session, new object[] { "cat", new System.Numerics.Vector2(workArea.Left + workArea.Width * .20f, workArea.Bottom) });
    Pump(120);
    var petsForMenu = ((System.Collections.IEnumerable)Property(windowsRegistry, "Windows")).Cast<Form>().ToArray();
    var yimy = petsForMenu.Single(form => (string)Property(Property(Property(form, "Instance"), "Definition"), "Id") == "咿米_Yimy");
    var yimyInstance = Property(yimy, "Instance");
    var otherInstance = Property(petsForMenu.Single(form => form != yimy), "Instance");
    var yimyId = (Guid)Property(yimyInstance, "InstanceId");
    var yimyLines = new[] { "汪呜", "汪？", "遇见你是非常幸运的事情！" };
    Native.SetCursorPos(probe.Left + 20, probe.Top + 20);
    Native.MouseClick();
    Pump(120);
    var proofForeground = Native.GetForegroundWindow();
    Require(proofForeground == probe.Handle, "the focus probe is active before clicking Yimy");
    var priorLine = "";
    for (var click = 0; click < 4; click++)
    {
        var clickPoint = OpaqueBodyPoint(yimy);
        Native.SetCursorPos(clickPoint.X, clickPoint.Y);
        Native.MouseClick();
        Pump(90);
        var bubbles = ((System.Collections.IEnumerable)Property(PrivateField(host, "_dialogue"), "Active")).Cast<object>().ToArray();
        Require(bubbles.Length == 1 && (Guid)Property(bubbles[0], "PetId") == yimyId, "left click leaves a single bubble for the clicked pet");
        var line = (string)Property(bubbles[0], "Text");
        Require(yimyLines.Contains(line) && line != priorLine, "left click uses the configured lines without repeating the current bubble");
        priorLine = line;
        var foreground = Native.GetForegroundWindow();
        var liveBubble = ((System.Collections.IDictionary)PrivateField(host, "_bubbleWindows")).Values.Cast<Form>().Single();
        Console.WriteLine($"PET CLICK {click + 1} STATE={State(yimyInstance)} FOREGROUND={Native.Describe(foreground)} PROBE={proofForeground} PET={yimy.Handle} BUBBLE={liveBubble.Handle}");
        Require(State(yimyInstance) != "Dragged" && Native.GetForegroundWindow() == proofForeground,
            "ordinary click preserves physics and foreground focus");
    }
    Console.WriteLine("PET LEFT_CLICK_YIMY_RANDOM_NO_DRAG_NO_ACTIVATE=PASS");

    Invoke(hostType, host, "ClearDialogues");
    var originalBackground = probe.BackColor;
    probe.BackColor = Color.FromArgb(242, 234, 248);
    var petContext = OpenPetMenu(yimy, host);
    Require(petContext.AccessibleName == "咿米的互动菜单", "right click opens the clicked pet's menu");
    Require(workArea.Contains(petContext.Bounds) && Math.Abs(petContext.Left + petContext.Width / 2 - Foot(yimyInstance).X) <= 1,
        "the toolbar remains centered on the feet and clear of the taskbar");
    Require(Native.GetForegroundWindow() == proofForeground, "opening the pet menu preserves foreground focus");
    Require(Native.WindowFromPoint(petContext.Location) != petContext.Handle, "rounded menu corners pass input through");
    SavePetMenuShot(args, "pet-menu-edge.png", yimy, petContext, workArea);
    RightClickPet(yimy);
    Require(!petContext.Visible && Native.GetForegroundWindow() == proofForeground, "right clicking the same pet again closes its menu");
    petContext = OpenPetMenu(yimy, host);
    ClickMenuEntry(petContext, "停止走动");
    Require(Property(Property(yimyInstance, "BehaviorOverrides"), "WalkOverride").ToString() == "Disabled"
        && Property(Property(otherInstance, "BehaviorOverrides"), "WalkOverride").ToString() == "Inherit"
        && !(bool)Property(host, "IsPaused"), "right-click command applies to the clicked pet only");
    petContext = OpenPetMenu(yimy, host);
    ClickMenuEntry(petContext, "允许走动");
    Require(Property(Property(yimyInstance, "BehaviorOverrides"), "WalkOverride").ToString() == "Inherit",
        "reenabling walking restores inheritance");

    Invoke(hostType, host, "PausePets");
    var menuPetFoot = (System.Numerics.Vector2)Property(yimyInstance, "FootPosition");
    var raisedFoot = menuPetFoot - new System.Numerics.Vector2(0, 210);
    SetProperty(yimyInstance, "FootPosition", raisedFoot);
    Invoke(yimy.GetType(), yimy, "RefreshFrame");
    petContext = OpenPetMenu(yimy, host);
    Require(petContext.Top >= raisedFoot.Y && workArea.Contains(petContext.Bounds), "menu appears below the feet when there is space");
    SavePetMenuShot(args, "pet-menu.png", yimy, petContext, workArea);

    var firstButton = petContext.Items[0].Bounds;
    var secondButton = petContext.Items[1].Bounds;
    var gapPoint = petContext.PointToScreen(new Point((firstButton.Right + secondButton.Left) / 2, firstButton.Height / 2));
    Require(Native.WindowFromPoint(gapPoint) == probe.Handle, "the gap between the buttons reveals the underlying window");
    var probeClicksBeforeGap = probe.Clicks;
    Native.SetCursorPos(gapPoint.X, gapPoint.Y);
    Native.MouseClick();
    Pump(100);
    Require(probe.Clicks > probeClicksBeforeGap && petContext.Visible, "transparent gap passes clicks through without toggling the toolbar");

    var menuPosition = petContext.Location;
    var menuDragStart = OpaqueBodyPoint(yimy);
    Native.SetCursorPos(menuDragStart.X, menuDragStart.Y);
    Native.MouseDown();
    try
    {
        Pump(60);
        Native.SetCursorPos(menuDragStart.X + 120, menuDragStart.Y - 65);
        Native.MouseMove();
        Pump(100);
        Require(State(yimyInstance) == "Dragged" && petContext.Visible
            && petContext.Left - menuPosition.X == 120 && petContext.Top - menuPosition.Y == -65,
            "the toolbar follows the dragged pet on both axes");
    }
    finally { Native.MouseUp(); }
    Pump(80);
    RightClickPet(yimy);
    Require(!petContext.Visible && Native.GetForegroundWindow() == proofForeground, "right click closes the menu at the pet's new location");
    Console.WriteLine("PET FOOT_MENU_TOGGLE_DRAG_TRANSPARENCY_FOCUS=PASS");
    SetProperty(yimyInstance, "FootPosition", menuPetFoot);
    Invoke(yimy.GetType(), yimy, "RefreshFrame");
    Invoke(hostType, host, "ResumePets");
    probe.BackColor = originalBackground;
    petContext = OpenPetMenu(yimy, host);
    var walkingStart = Foot(yimyInstance).X;
    Invoke(yimyInstance.GetType(), yimyInstance, "StartWalking", Enum.Parse(Property(yimyInstance, "Facing").GetType(), "Right"), 2f);
    WaitUntil(() => Foot(yimyInstance).X - walkingStart > 12, 1500, "Yimy walks with the toolbar open");
    Require(petContext.Visible && Math.Abs(petContext.Left + petContext.Width / 2 - Foot(yimyInstance).X) <= 1,
        "the toolbar stays centered below the walking pet");
    Console.WriteLine("PET FOOT_MENU_FOLLOWS_WALKING=PASS");
    ClickMenuEntry(petContext, "详情");
    Require(manager.Visible && Property(manager, "SelectedPage").ToString() == "Pets", "manage action opens pet details");
    var activeList = Descendants(manager).OfType<ListView>().Single(list => list.Visible);
    Require(activeList.SelectedItems[0].Tag is Guid selectedYimy && selectedYimy == yimyId, "manage action selects the clicked pet");
    Console.WriteLine("PET RIGHT_CLICK_MENU_TARGET_AND_NAVIGATION=PASS");
    SetProperty(host, "DefaultDialogueEnabled", true);
    Invoke(hostType, host, "ClearPets");
    Pump(50);
    manager.Close();
    Pump(50);
    Require(!manager.Visible && !manager.IsDisposed, "closing manager hides instead of disposing it");
    Invoke(hostType, host, "ShowManager");
    Require(manager.Visible && manager.WindowState == FormWindowState.Normal, "manager can reopen after close");
    Console.WriteLine("MANAGER CLOSE_REOPEN=PASS");
    manager.Hide();
    probe.Activate();
    Invoke(hostType, host, "CreateMany", "cat", 1);
    Pump(100);
    hostType.GetProperty("ExternalEventsEnabled")!.SetValue(host, true);
    using (var externalProcess = Process.Start(new ProcessStartInfo("notepad.exe") { UseShellExecute = true }))
    {
        Require(externalProcess is not null, "external event probe process starts");
        Pump(1200);
        Require((int)Property(host, "DialogueBubbleCount") > 0, "external process transition produces a dialogue bubble");
        externalProcess!.CloseMainWindow();
        externalProcess.WaitForExit(2000);
    }
    hostType.GetProperty("ExternalEventsEnabled")!.SetValue(host, false);
    Console.WriteLine("EXTERNAL_EVENT PROCESS_TRANSITION=PASS");
    Native.SetCursorPos(probe.Left + 20, probe.Top + 20);
    Native.MouseClick();
    Pump(100);
    Require(Native.GetForegroundWindow() == probe.Handle, "desktop probe regains focus after the external process closes");
    Invoke(hostType, host, "CreateMany", "cat", 1);
    Pump(100);
    var menuPet = First(Property(windowsRegistry, "Windows"));
    var menuPetForm = (Form)menuPet;
    ClickTrayMenuItem((NotifyIcon)icon, "隐藏桌宠");
    Require(!menuPetForm.Visible, "tray menu hides pets");
    ClickTrayMenuItem((NotifyIcon)icon, "显示桌宠");
    Require(menuPetForm.Visible, "tray menu shows pets");
    ClickTrayMenuItem((NotifyIcon)icon, "清空桌宠");
    Pump(250);
    Console.WriteLine($"TRAY CLEAR DIAG ACTIVE={Property(session, "ActiveCount")} PENDING={Property(Property(host, "Batch"), "PendingCount")} WINDOWS={Property(windowsRegistry, "Count")}");
    Require((int)Property(session, "ActiveCount") == 0, "tray menu clears pets");
    Console.WriteLine("TRAY MENU_OPEN_HIDE_SHOW_CLEAR=PASS");

    createFoodPet.Invoke(session, new object[] { "咿米_Yimy", new System.Numerics.Vector2(centerX - 180, groundY) });
    WaitUntil(() => (int)Property(host, "DialogueBubbleCount") > 0, 1500, "a bubble is visible before hiding");
    Invoke(hostType, host, "PausePets");
    Invoke(hostType, host, "SpawnVirtualFood");
    Pump(50);
    VerifyFullscreen(host, hostSettingsRoot);
    Invoke(hostType, host, "ClearPets");
    Invoke(hostType, host, "ResumePets");
    SetProperty(host, "HideInFullscreen", false);

    var characterRoot = (string)Property(host, "CharacterRoot");
    var catDirectory = Path.Combine(characterRoot, "cat");
    var spritePath = Path.Combine(catDirectory, "sprite.png");
    var configPath = Path.Combine(catDirectory, "character.json");
    var originalSprite = File.ReadAllBytes(spritePath);
    var hadConfig = File.Exists(configPath);
    var originalConfig = hadConfig ? File.ReadAllBytes(configPath) : Array.Empty<byte>();
    try
    {
        Invoke(hostType, host, "CreateMany", "cat", 1);
        Pump(100);
        var oldReloadPet = First(Property(windowsRegistry, "Windows"));
        var oldReloadDefinition = Property(Property(oldReloadPet, "Instance"), "Definition");
        File.WriteAllText(configPath, "{\"schemaVersion\":1,\"displayName\":\"Reloaded Cat\"}");
        var successfulReloadFailures = (System.Collections.IEnumerable)Invoke(hostType, host, "ReloadCharacters");
        Require(!successfulReloadFailures.Cast<object>().Any(), "valid role reload has no failures");
        Invoke(hostType, host, "CreateMany", "cat", 1);
        Pump(100);
        var reloadPets = ((System.Collections.IEnumerable)Property(windowsRegistry, "Windows")).Cast<object>().ToArray();
        var newReloadPet = reloadPets.Single(candidate => !ReferenceEquals(candidate, oldReloadPet));
        var newReloadDefinition = Property(Property(newReloadPet, "Instance"), "Definition");
        Require(!ReferenceEquals(oldReloadDefinition, newReloadDefinition), "new pet uses refreshed definition");
        Require(ReferenceEquals(oldReloadDefinition, Property(Property(oldReloadPet, "Instance"), "Definition")), "existing pet keeps old definition");
        File.WriteAllBytes(spritePath, new byte[] { 1, 2, 3 });
        var failedReloadFailures = (System.Collections.IEnumerable)Invoke(hostType, host, "ReloadCharacters");
        Require(failedReloadFailures.Cast<object>().Any(), "invalid role reload reports a failure");
        var catalogDefinitions = Property(Property(host, "Catalog"), "Definitions");
        var retainedDefinition = catalogDefinitions.GetType().GetProperty("Item")!.GetValue(catalogDefinitions, new object[] { "cat" })!;
        Require(ReferenceEquals(newReloadDefinition, retainedDefinition), "failed reload retains last good definition");
        Console.WriteLine("ROLE RELOAD SUCCESS_AND_FAILURE_RETENTION=PASS");
    }
    finally
    {
        File.WriteAllBytes(spritePath, originalSprite);
        if (hadConfig) File.WriteAllBytes(configPath, originalConfig);
        else if (File.Exists(configPath)) File.Delete(configPath);
        Invoke(hostType, host, "ReloadCharacters");
        Invoke(hostType, host, "ClearPets");
        Pump(100);
    }

    if (!originalDialogueEnabled)
    {
        hostType.GetProperty("DialogueEnabled")!.SetValue(host, false);
        Pump(50);
    }
    if (!originalDefaultDialogueEnabled)
    {
        hostType.GetProperty("DefaultDialogueEnabled")!.SetValue(host, false);
        Pump(50);
    }
    ClickTrayMenuItem((NotifyIcon)icon, "退出 YimyWalk");
    Pump(50);
    if (host is IDisposable exitedHost) exitedHost.Dispose();
    hostDisposed = true;
    Require(!(bool)Property(icon, "Visible"), "exit disposes tray icon");
    Console.WriteLine("LIFECYCLE EXIT_DISPOSE=PASS");
}
finally
{
    Native.MouseUp();
    if (!hostDisposed)
    {
        if (!originalDialogueEnabled)
            hostType.GetProperty("DialogueEnabled")?.SetValue(host, false);
        if (!originalDefaultDialogueEnabled)
            hostType.GetProperty("DefaultDialogueEnabled")?.SetValue(host, false);
        if (host is IDisposable disposable) disposable.Dispose();
        hostDisposed = true;
    }
    Pump(100);
    Cursor.Position = savedCursor;
    if (Directory.Exists(characterTemp)) Directory.Delete(characterTemp, true);
    if (Directory.Exists(hostSettingsRoot)) Directory.Delete(hostSettingsRoot, true);
}

Console.WriteLine(Environment.ExitCode == 0 ? "RESULT PASS" : "RESULT UNVERIFIED INPUT_ROUTING_BLOCKED");
}

static object Invoke(Type type, object target, string name, params object[] args)
    => type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args)!;

static object Property(object target, string name)
    => target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;

static void SetProperty(object target, string name, object value)
    => target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);

static void CopyCharacterFixture(string role, string destinationRoot)
{
    var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
    var source = role.Equals("cat", StringComparison.OrdinalIgnoreCase)
        ? Path.Combine(repoRoot, "tests", "Fixtures", "Characters", role)
        : Path.Combine(repoRoot, "Characters", role);
    var destination = Path.Combine(destinationRoot, role);
    Directory.CreateDirectory(destination);
    foreach (var file in Directory.EnumerateFiles(source))
        File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
}

static System.Collections.IList ItemsOf(Control control)
    => (System.Collections.IList)Property(control, "Items");

static object PrivateField(object target, string name)
    => target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;

static object First(object value)
    => ((System.Collections.IEnumerable)value).Cast<object>().First();

static string State(object instance) => Property(instance, "State").ToString()!;

static PointF Foot(object instance)
{
    var value = Property(instance, "FootPosition");
    return new PointF((float)value.GetType().GetField("X")!.GetValue(value)!, (float)value.GetType().GetField("Y")!.GetValue(value)!);
}

static Point? FindPixel(byte[] alpha, Size size, Func<byte, bool> predicate)
{
    for (var y = 0; y < size.Height; y++)
    for (var x = 0; x < size.Width; x++)
        if (predicate(alpha[y * size.Width + x])) return new Point(x, y);
    return null;
}

static void WaitUntil(Func<bool> condition, int timeoutMs, string name)
{
    var deadline = Environment.TickCount64 + timeoutMs;
    while (!condition() && Environment.TickCount64 < deadline) Pump(16);
    Require(condition(), name);
}

static void Pump(int milliseconds)
{
    var deadline = Environment.TickCount64 + milliseconds;
    do
    {
        Application.DoEvents();
        Thread.Sleep(2);
    } while (Environment.TickCount64 < deadline);
}

static void Require(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"FAIL: {description}");
}

static void VerifyPassiveWindowsAcrossProcesses(Assembly app, string sandbox)
{
    var ready = Path.Combine(sandbox, "passive-probe.ready");
    var eventName = "Local\\YimyWalkPassive-" + Guid.NewGuid().ToString("N");
    using var clicked = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
    var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
    if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
    start.ArgumentList.Add("--passive-probe"); start.ArgumentList.Add(ready); start.ArgumentList.Add(eventName);
    using var child = Process.Start(start)!;
    try
    {
        WaitUntil(() => File.Exists(ready), 5000, "separate-process input probe ready");
        var area = Screen.PrimaryScreen!.WorkingArea;
        var point = new Point(area.Left + 80, area.Top + 80);
        foreach (var typeName in new[] { "FoodWindow", "BubbleWindow" })
        {
            object[] constructor = typeName == "FoodWindow" ? new object[] { point } : new object[] { "click-through", point };
            using var window = (Form)Activator.CreateInstance(app.GetType("YimyWalk.App.Windows." + typeName)!, constructor)!;
            window.TopMost = true;
            if (typeName == "FoodWindow") Invoke(window.GetType(), window, "ShowPassive");
            else window.Show();
            Pump(60);
            clicked.Reset();
            // Click the visible body, not a newly transparent ornament margin.
            var hit = new Point(window.Left + window.Width / 2, window.Top + window.Height * 3 / 4);
            Native.SetCursorPos(hit.X, hit.Y);
            var before = Native.GetForegroundWindow();
            Native.MouseClick();
            Pump(120);
            Require(clicked.WaitOne(0), typeName + " click reaches a different process");
            Require(Native.GetForegroundWindow() == before, typeName + " preserves underlying focus");
            Console.WriteLine("PASSIVE_WINDOW " + typeName + " CROSS_PROCESS_CLICK_FOCUS=PASS");
        }
    }
    finally
    {
        File.WriteAllText(ready + ".stop", "stop");
        if (!child.WaitForExit(3000)) { child.Kill(); child.WaitForExit(); }
    }
}

static void VerifyFullscreen(object host, string sandbox)
{
    var ready = Path.Combine(sandbox, "fullscreen-probe.ready");
    var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
    if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
    start.ArgumentList.Add("--fullscreen-probe");
    start.ArgumentList.Add(ready);
    using var child = Process.Start(start)!;
    var hostType = host.GetType();
    var registry = Property(host, "Windows");
    var foodWindows = (System.Collections.IDictionary)PrivateField(host, "_foodWindows");
    var firstPet = (Form)First(Property(registry, "Windows"));
    var food = foodWindows.Values.Cast<Form>().Single();
    OpenPetMenu(firstPet, host);
    try
    {
        long hwnd = 0;
        WaitUntil(() => File.Exists(ready) && long.TryParse(File.ReadAllText(ready), out hwnd), 5000, "maximized foreground probe starts");
        var window = new IntPtr(hwnd);
        var area = Screen.PrimaryScreen!.WorkingArea;
        Native.SetCursorPos(area.Left + 24, area.Top + 80);
        Native.MouseClick();
        WaitUntil(() => Native.GetForegroundWindow() == window, 3000, "foreign maximized probe receives real desktop input");
        Pump(325);
        Require(Native.IsWindowVisible(firstPet.Handle) && Native.IsWindowVisible(food.Handle), "ordinary maximized window keeps the scene visible");
        File.WriteAllText(ready + ".fullscreen", "fullscreen");
        WaitUntil(() => !(bool)Property(host, "SceneVisible"), 2500, "full-monitor foreground window hides the scene");
        Require(Native.GetForegroundWindow() == window && !Native.IsWindowVisible(firstPet.Handle)
            && !Native.IsWindowVisible(food.Handle) && (int)Property(host, "DialogueBubbleCount") == 0
            && !((ToolStripDropDown)PrivateField(host, "_petMenu")).Visible, "fullscreen hides pet, food, bubble and menu without changing focus");
        Invoke(hostType, host, "CreateMany", "slime", 1);
        Invoke(hostType, host, "SpawnVirtualFood");
        Pump(100);
        var pets = ((System.Collections.IEnumerable)Property(registry, "Windows")).Cast<Form>().ToArray();
        Require(pets.Length == 2 && pets.All(pet => !pet.IsHandleCreated || !Native.IsWindowVisible(pet.Handle))
            && foodWindows.Count == 2 && foodWindows.Values.Cast<Form>().All(item => !item.IsHandleCreated || !Native.IsWindowVisible(item.Handle)),
            "new pets and food inherit the hidden scene");
        File.Delete(ready + ".fullscreen");
        WaitUntil(() => (bool)Property(host, "SceneVisible"), 2500, "leaving fullscreen restores visibility");
        Require(pets.All(pet => Native.IsWindowVisible(pet.Handle)) && Native.IsWindowVisible(food.Handle)
            && Native.GetForegroundWindow() == window, "leaving fullscreen restores the whole scene without taking focus");
        Invoke(hostType, host, "SetPetsVisible", false);
        File.WriteAllText(ready + ".fullscreen", "fullscreen");
        Pump(450);
        File.Delete(ready + ".fullscreen");
        Pump(450);
        Require(!Native.IsWindowVisible(firstPet.Handle) && !Native.IsWindowVisible(food.Handle), "manual hiding survives fullscreen exit");
        Invoke(hostType, host, "SetPetsVisible", true);
        Require(Native.IsWindowVisible(firstPet.Handle) && Native.IsWindowVisible(food.Handle), "manual show restores the scene");
        Console.WriteLine("SETTINGS FULLSCREEN_HIDE_RESTORE_AND_MANUAL_PRIORITY=PASS");
    }
    finally
    {
        File.WriteAllText(ready + ".stop", "stop");
        if (!child.WaitForExit(3000)) { child.Kill(); child.WaitForExit(); }
    }
}

static void VerifyManagerFrameInput(Form manager)
{
    var savedBounds = manager.Bounds;
    try
    {
        void Drag(Point start, Point end)
        {
            // Native caption/resize handling enters a modal move loop on the
            // UI thread. Send real pointer input from a helper so release is
            // guaranteed even while Application.DoEvents is inside that loop.
            var input = Task.Run(() =>
            {
                Native.SetCursorPos(start.X, start.Y);
                Native.MouseDown();
                try
                {
                    Thread.Sleep(100);
                    Native.SetCursorPos(end.X, end.Y);
                    Native.MouseMove();
                    Thread.Sleep(100);
                }
                finally { Native.MouseUp(); }
            });
            while (!input.IsCompleted) Pump(15);
            input.GetAwaiter().GetResult(); Pump(60);
        }
        var caption = Descendants(manager).Single(c => c.GetType().Name == "ManagerChrome");
        var captionPoint = caption.PointToScreen(new Point(120, caption.Height / 2));
        Drag(captionPoint, new Point(captionPoint.X + 60, captionPoint.Y + 25));
        Require(manager.Location != savedBounds.Location, "real title-bar drag moves manager");
        manager.Bounds = savedBounds; Pump(40);
        var edge = new Point(manager.Right - 2, manager.Bottom - 2);
        Drag(edge, new Point(edge.X - 60, edge.Y - 40));
        Require(manager.Width < savedBounds.Width && manager.Height < savedBounds.Height, "real corner drag resizes manager");
        Console.WriteLine("MANAGER FRAME_REAL_DRAG_RESIZE=PASS");
    }
    finally { Native.MouseUp(); manager.Bounds = savedBounds; }
}

static void ClickTrayMenuItem(NotifyIcon icon, string text)
{
    var menu = icon.ContextMenuStrip ?? throw new InvalidOperationException("tray menu is missing");
    var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
    menu.Show(new Point(area.Left + 30, area.Top + 30));
    Pump(50);
    ClickMenuEntry(menu, text);
    Console.WriteLine($"TRAY MENU_CLICK={text}");
}

static void ClickMenuEntry(ToolStripDropDown menu, string text)
{
    var item = menu.Items.Cast<ToolStripItem>().Single(candidate => candidate.Text == text);
    var point = menu.PointToScreen(new Point(item.Bounds.Left + item.Bounds.Width / 2, item.Bounds.Top + item.Bounds.Height / 2));
    var clicked = false;
    EventHandler observe = (_, _) => clicked = true;
    item.Click += observe;
    try
    {
        Native.SetCursorPos(point.X, point.Y);
        Pump(40);
        var target = Native.Describe(Native.WindowFromPoint(point));
        var menuWindow = Native.Describe(menu.Handle);
        Native.MouseClick();
        Pump(100);
        Require(clicked, $"menu item receives real click: {text}, point={point}, hit={target}, menu={menuWindow}");
    }
    finally { item.Click -= observe; }
}

static void ClickSceneControl(Control control)
{
    var point = control.PointToScreen(new Point(control.Width / 2, control.Height / 2));
    Native.SetCursorPos(point.X, point.Y);
    Native.MouseClick();
    Pump(100);
}

static void VerifyJournalRendering(Form manager)
{
    var book = (Control)PrivateField(manager, "_book");
    var pages = (Control)PrivateField(manager, "_pageHost");
    var overlay = Descendants(book).Single(control => control.GetType().Name == "JournalTurn");
    var bookmarks = Descendants(book).Where(control => control.GetType().Name == "JournalBookmark").ToArray();
    var cutouts = bookmarks.All(bookmark =>
    {
        var notch = bookmark.PointToScreen(new Point(bookmark.Width - 4, bookmark.Height / 2));
        var ribbon = bookmark.PointToScreen(new Point(bookmark.Width / 2, bookmark.Height / 2));
        return Native.WindowFromPoint(notch) == book.Handle && Native.WindowFromPoint(ribbon) == bookmark.Handle;
    });
    Console.WriteLine($"JOURNAL BOOKMARK_NATIVE_CUTOUTS={(cutouts ? "PASS" : "FAIL")}");

    var held = true;
    foreach (var name in new[] { "Characters", "Interactions", "Characters", "Settings", "Pets", "Overview" })
    {
        var prior = pages.Controls.Cast<Control>().Single(control => control.Visible);
        var keptFrame = false;
        EventHandler observe = (_, _) =>
        {
            if (prior.Visible || !overlay.Visible) return;
            var point = overlay.PointToScreen(new Point(overlay.Width / 2, overlay.Height / 2));
            keptFrame = Native.WindowFromPoint(point) == overlay.Handle && pages.Right <= 0
                && JournalHeldFrameReachesDesktop(overlay);
        };
        prior.VisibleChanged += observe;
        try
        {
            var target = bookmarks.Single(control => control.Name == name + "Bookmark");
            var center = target.PointToScreen(new Point(target.Width / 2, target.Height / 2));
            Require(Native.WindowFromPoint(center) == target.Handle, "bookmark is ready for a real click");
            Native.SetCursorPos(center.X, center.Y);
            Native.MouseClick();
            Pump(36);
            Require(Property(manager, "SelectedPage").ToString() == name, "rapid input selects requested page: " + name);
            held &= keptFrame;
        }
        finally { prior.VisibleChanged -= observe; }
    }
    Pump(260);
    Require(!overlay.Visible && pages.Left > 0, "flip overlay releases to the live page");
    if (SystemInformation.IsMenuAnimationEnabled)
    {
        Console.WriteLine($"JOURNAL PAGE_HELD_DURING_RAPID_TURNS={(held ? "PASS" : "FAIL")}");
        Require(held, "an opaque page stays over the live controls for each rapid page change");
    }
    Require(cutouts, "bookmark cutouts pass input to the cover on all five tabs");
}

static bool JournalHeldFrameReachesDesktop(Control overlay)
{
    using var frame = new Bitmap(overlay.Width, overlay.Height);
    overlay.DrawToBitmap(frame, overlay.ClientRectangle);
    using var pixel = new Bitmap(1, 1);
    using var screen = Graphics.FromImage(pixel);
    _ = Native.DwmFlush();
    foreach (var local in new[]
    {
        new Point(12, 12), new Point(overlay.Width / 4, overlay.Height / 3),
        new Point(overlay.Width * 3 / 4, overlay.Height / 2), new Point(overlay.Width - 12, overlay.Height - 12)
    })
    {
        var point = overlay.PointToScreen(local);
        if (Native.WindowFromPoint(point) != overlay.Handle) return false;
        screen.CopyFromScreen(point, Point.Empty, pixel.Size);
        if (Native.WindowFromPoint(point) != overlay.Handle) return false;
        var actual = pixel.GetPixel(0, 0);
        var expected = frame.GetPixel(local.X, local.Y);
        if (Math.Abs(actual.R - expected.R) + Math.Abs(actual.G - expected.G) + Math.Abs(actual.B - expected.B) > 24)
            return false;
    }
    return true;
}

static Point OpaqueBodyPoint(Form pet)
{
    var alpha = (byte[])Property(PrivateField(pet, "_surface"), "Alpha");
    var center = new Point(pet.Width / 2, pet.Height / 2);
    if (alpha[center.Y * pet.Width + center.X] >= 12) return pet.PointToScreen(center);
    return pet.PointToScreen(FindPixel(alpha, pet.Size, a => a >= 12)!.Value);
}

static ToolStripDropDown OpenPetMenu(Form pet, object host)
{
    RightClickPet(pet);
    var menu = PrivateField(host, "_petMenu") as ToolStripDropDown;
    Require(menu is { Visible: true }, "right click on opaque sprite opens its context menu");
    return menu!;
}

static void RightClickPet(Form pet)
{
    var point = OpaqueBodyPoint(pet);
    Native.SetCursorPos(point.X, point.Y);
    Native.MouseRightClick();
    Pump(110);
}

static void SavePetMenuShot(string[] args, string name, Form pet, ToolStripDropDown menu, Rectangle workArea)
{
    if (args.Length != 2 || args[0] != "--output") return;
    Directory.CreateDirectory(args[1]);
    var region = Rectangle.Intersect(Rectangle.Inflate(Rectangle.Union(pet.Bounds, menu.Bounds), 18, 18), workArea);
    using var shot = new Bitmap(region.Width, region.Height);
    using var graphics = Graphics.FromImage(shot);
    graphics.CopyFromScreen(region.Location, Point.Empty, shot.Size);
    shot.Save(Path.Combine(args[1], name));
}

static IEnumerable<Control> Descendants(Control root)
{
    foreach (Control child in root.Controls)
    {
        yield return child;
        foreach (var nested in Descendants(child)) yield return nested;
    }
}

static IEnumerable<Control> ButtonControls(Control root)
    => Descendants(root).Where(control => control is IButtonControl);

static void LogDisplays(object host)
{
    var provider = Property(host, "DisplayProvider");
    var displays = ((System.Collections.IEnumerable)Property(provider, "Displays")).Cast<object>().ToArray();
    Console.WriteLine($"DISPLAY COUNT={displays.Length}");
    foreach (var display in displays)
    {
        var id = Property(Property(display, "Id"), "Value");
        var bounds = Property(display, "Bounds");
        var workingArea = Property(display, "WorkingArea");
        var scale = Property(display, "Scale");
        var primary = Property(display, "IsPrimary");
        Console.WriteLine($"DISPLAY ID={id} BOUNDS={bounds} WORKING={workingArea} SCALE={scale} PRIMARY={primary}");
    }
}
}

sealed class ProbeForm : Form
{
    public int Clicks { get; private set; }

    public ProbeForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.CornflowerBlue;
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) Clicks++; };
    }
}

static class Native
{
    public const uint MOUSEEVENTF_MOVE = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    public const uint GA_ROOT = 2;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int capacity);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();

    public static IntPtr WindowFromPoint(Point point) => WindowFromPoint(new POINT { X = point.X, Y = point.Y });
    public static Rectangle? BoundsFor(IntPtr hwnd) => GetWindowRect(hwnd, out var rect)
        ? Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom) : null;
    public static IntPtr SendHitTest(IntPtr hwnd, Point point)
    {
        var lParam = (IntPtr)((point.Y << 16) | (point.X & 0xffff));
        return SendMessage(hwnd, 0x0084, IntPtr.Zero, lParam);
    }
    public static void MouseDown() => mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
    public static void MouseUp() => mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
    public static void MouseMove() => mouse_event(MOUSEEVENTF_MOVE, 0, 0, 0, UIntPtr.Zero);
    public static void MouseClick() { MouseDown(); MouseUp(); }
    public static void MouseRightClick()
    {
        mouse_event(0x0008, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0010, 0, 0, 0, UIntPtr.Zero);
    }
    public static string Describe(IntPtr hwnd)
    {
        var klass = new StringBuilder(256);
        GetClassName(hwnd, klass, klass.Capacity);
        return $"{hwnd} class={klass} rect={(GetWindowRect(hwnd, out var rect) ? rect.ToString() : "<none>")}";
    }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; public override string ToString() => $"({Left},{Top})-({Right},{Bottom})"; }
}
