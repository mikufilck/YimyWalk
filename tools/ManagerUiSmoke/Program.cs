using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;

internal static class Program
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object host = null!;
    static Form manager = null!;
    [STAThread]
    static int Main(string[] args)
    {
        global::ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var app = Assembly.Load("YimyWalk.App");
        if (args.Contains("--animation-audit"))
        {
            YimyAnimationAudit.Run();
            return 0;
        }
        if (args.Contains("--bubble-skin"))
        {
            RunBubbleSkinRegression();
            return 0;
        }
        if (args.Contains("--preview-pixels"))
        {
            RunPreviewPixelRegression(app);
            return 0;
        }
        var temp = Path.Combine(Path.GetTempPath(), "YimyWalk-manager-smoke-" + Guid.NewGuid().ToString("N"));
        host = Activator.CreateInstance(app.GetType("YimyWalk.App.Host.AppHost")!, new object[] { temp })!;
        var characterTemp = Path.Combine(Path.GetTempPath(), "YimyWalk-manager-characters-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(characterTemp);
        var live = args.Contains("--live-preview");
        var visualReview = args.Contains("--visual-review");
        CopyCharacterFixture("slime", characterTemp);
        if (visualReview || live)
        {
            CopyCharacterFixture("咿米_Yimy", characterTemp);
            CopyCharacterFixture("咿米_Line", characterTemp);
        }
        else CopyCharacterFixture("cat", characterTemp);
        SetProp(host, "CharacterRootOverride", characterTemp);
        // Isolate all saves from the user's settings, including failure cases.
        try
        {
            Call(host, "Start");
            manager = (Form)Field(host, "_manager");
            Require(!manager.Visible, "manager starts hidden from tray");
            Call(host, "ShowManager");
            Pump(100);
            if (live)
            {
                Call(host, "CreateMany", "咿米_Yimy", 1);
                Console.WriteLine($"LIVE_PREVIEW PETS={Prop(host, "ActivePetCount")} MANAGER_VISIBLE={manager.Visible}");
                Application.Run((ApplicationContext)host);
                return 0;
            }
            if (visualReview)
            {
                Call(host, "CreateMany", "咿米_Yimy", 1);
                Pump(1800);
                Console.WriteLine($"VISUAL_REVIEW DPI={manager.DeviceDpi} CLIENT={manager.ClientSize} SCREEN={Screen.PrimaryScreen!.WorkingArea}");
                var outputFlag = Array.IndexOf(args, "--output");
                if (outputFlag >= 0 && outputFlag + 1 >= args.Length) throw new ArgumentException("--output requires a directory");
                var output = outputFlag >= 0 ? Path.GetFullPath(args[outputFlag + 1])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/ui-review"));
                Directory.CreateDirectory(output);
                void Capture(string name, Control? overlay = null, Bitmap? fold = null)
                {
                    using var shot = new Bitmap(manager.ClientSize.Width, manager.ClientSize.Height);
                    if (overlay is not null)
                    {
                        using var layer = fold is null ? new Bitmap(overlay.Width, overlay.Height) : null;
                        if (layer is not null) overlay.DrawToBitmap(layer, overlay.ClientRectangle);
                        manager.DrawToBitmap(shot, manager.ClientRectangle);
                        using var graphics = Graphics.FromImage(shot);
                        graphics.DrawImageUnscaled(fold ?? layer!, manager.PointToClient(overlay.PointToScreen(Point.Empty)));
                    }
                    else manager.DrawToBitmap(shot, manager.ClientRectangle);
                    shot.Save(Path.Combine(output, name + ".png"));
                }
                foreach (var pageName in new[] { "Overview", "Pets", "Characters", "Interactions", "Settings" })
                {
                    Page(pageName);
                    if (pageName == "Pets")
                    {
                        var reviewList = Descendants(manager).OfType<ListView>().Single(c => c.Visible);
                        if (reviewList.Items.Count > 0) reviewList.Items[0].Selected = true;
                        Pump(50);
                    }
                    Capture(pageName.ToLowerInvariant());
                    AssertPageLayout(pageName);
                    if (pageName == "Overview")
                    {
                        var picker = Field(VisiblePage(), "_rolePicker");
                        SetProp(picker, "SelectedIndex", 1);
                        Pump(80);
                        Capture("overview-alt-role");
                        SetProp(picker, "SelectedIndex", 0);
                    }
                }
                var initialSize = manager.ClientSize;
                Page("Overview");
                var albumTab = Descendants(manager).OfType<Button>().Single(button => button.Name == "CharactersBookmark");
                albumTab.PerformClick();
                Pump(90);
                var turn = Descendants(manager).Single(control => control.GetType().Name == "JournalTurn");
                if (SystemInformation.IsMenuAnimationEnabled)
                {
                    Require(turn.Visible, "journal plays an animated paper turn when animations are enabled");
                    Capture("page-turn", turn);
                    Console.WriteLine("JOURNAL TURN_MOTION=PASS");
                }
                else Console.WriteLine("JOURNAL TURN_MOTION=DISABLED_BY_WINDOWS");
                Pump(260);
                Require(!turn.Visible && Prop(manager, "SelectedPage").ToString() == "Characters"
                    && albumTab.AccessibleDescription == "当前页", "bookmark turn settles on the active page");
                if (SystemInformation.IsMenuAnimationEnabled)
                {
                    var pageHost = (Control)Field(manager, "_pageHost");
                    using var forward = new Bitmap(pageHost.Width, pageHost.Height);
                    using var backward = new Bitmap(pageHost.Width, pageHost.Height);
                    foreach (var destination in new[] { "Interactions", "Characters" })
                    {
                        Descendants(manager).OfType<Button>().Single(button => button.Name == destination + "Bookmark").PerformClick();
                        Require(turn.Visible && pageHost.Right <= 0, "live controls stay outside the fold during capture");
                        using var frame = (Bitmap)Call(turn, "CopyCompletePage")!;
                        var goingBack = destination == "Characters";
                        var midpoint = goingBack ? backward : forward;
                        using (var graphics = Graphics.FromImage(midpoint))
                            Call(turn, "DrawFrame", graphics, .5f);
                        Capture(goingBack ? "interactions-to-characters" : "characters-to-interactions", turn, midpoint);
                        Pump(260);
                        Require(!turn.Visible && pageHost.Left > 0, "live controls return after the fold");
                        using var livePage = new Bitmap(pageHost.Width, pageHost.Height);
                        pageHost.DrawToBitmap(livePage, pageHost.ClientRectangle);
                        AssertTurnFrameMatchesPage(frame, livePage, destination);
                    }
                    AssertTurnFrameMatchesPage(forward, backward, "left hinge in both directions");
                }
                manager.Size = manager.MinimumSize;
                foreach (var pageName in new[] { "Overview", "Pets", "Characters", "Interactions", "Settings" })
                {
                    Page(pageName);
                    Capture(pageName.ToLowerInvariant() + "-minimum");
                    AssertPageLayout(pageName);
                    Console.WriteLine($"RESPONSIVE {pageName} CLIENT={manager.ClientSize} PASS");
                }
                manager.ClientSize = initialSize;
                Page("Overview");
                SaveFoodArtwork(output);
                RunChromeRegression();
                return 0;
            }
            if (args.Contains("--baseline"))
            {
                AssertBrandLogo();
                foreach (var baselinePage in new[] { "Overview", "Pets", "Characters", "Interactions", "Settings" })
                {
                    Page(baselinePage);
                    SaveShot("antd-" + baselinePage.ToLowerInvariant());
                    AssertPageLayout(baselinePage);
                }
                Page("Characters");
                foreach (var c in Descendants(manager).Where(c => c.Visible && (c is Label || c is Button)))
                    Console.WriteLine($"BASELINE {c.GetType().Name} {c.Text} bounds={c.Bounds} preferred={c.GetPreferredSize(new Size(c.Width, 0))} parent={c.Parent?.ClientSize}");
                Require(Descendants(manager).OfType<Label>().Count(c => c.Visible && c.Text == "角色") == 1, "one main heading per page");
                return 0;
            }
            foreach (var page in new[] { "Overview", "Pets", "Characters", "Interactions", "Settings" })
            {
                Page(page);
                var ph = (Control)Field(manager, "_pageHost");
                Console.WriteLine($"GEOMETRY {page} dpi={manager.DeviceDpi} pageHost={manager.RectangleToClient(ph.RectangleToScreen(ph.ClientRectangle))}");
            }
            Page("Overview");
            SaveShot("overview");
            var overview = VisiblePage();
            var defaultRole = (string)Prop(host, "SelectedRoleId");
            var rolePicker = Field(overview, "_rolePicker");
            SetProp(rolePicker, "SelectedIndex", 1);
            var chosenRole = (string)Prop(Prop(rolePicker, "SelectedValue"), "Id");
            Require(chosenRole != defaultRole && Equals(Prop(host, "SelectedRoleId"), defaultRole),
                "postcard choice is local to creation");
            SetProp(Field(overview, "_createCount"), "SelectedIndex", 1);
            ((IButtonControl)Field(overview, "_create")).PerformClick();
            Pump(200);
            Require((int)Prop(host, "ActivePetCount") == 10 && (int)Prop(host, "PendingCreationCount") == 0,
                "overview creates the selected quantity through the host queue");
            Require(((IEnumerable)Prop(host, "ActivePets")).Cast<object>().All(pet =>
                Equals(Prop(Prop(pet, "Definition"), "Id"), chosenRole)),
                "overview creates the role on the postcard");
            Call(host, "ClearPets");
            Console.WriteLine("OVERVIEW_CREATE quantity=10 chosen_role=PASS");
            foreach (var label in Descendants(manager).OfType<Label>().Where(label => label.Text.Contains("YimyWalk", StringComparison.Ordinal)))
                Console.WriteLine($"LABEL text={label.Text} bounds={label.Bounds} parent={label.Parent?.GetType().Name} parentBounds={label.Parent?.Bounds} visible={label.Visible}");
            AssertBrandLogo();
            var bookmarks = Descendants(manager).Where(control => control.GetType().Name == "JournalBookmark").ToArray();
            Require(bookmarks.Length == 5 && bookmarks.All(IsFullyVisible), "all five bookmarks remain inside the journal");
            manager.Close();
            Pump(40);
            Require(!manager.Visible && !manager.IsDisposed, "close hides manager to tray");
            for (var round = 0; round < 20; round++)
            {
                Call(host, "ShowManager");
                Pump(10);
                Call(host, "HideManagerToTray");
                Pump(10);
            }
            Call(host, "ShowManager");
            Page("Pets");
            Call(host, "QueueCreate", "cat", 100);
            Call(host, "ClearPets");
            Pump(120);
            Require((int)Prop(host, "ActivePetCount") == 0 && (int)Prop(host, "PendingCreationCount") == 0, "clear cancels queued creation");
            Console.WriteLine("CLEAR pending_queue=PASS");
            // Keep the mixed-role regression small enough that the global 1.8x
            // preview scale does not create dozens of multi-hundred-pixel
            // layered windows during this UI-only smoke.
            Call(host, "CreateMany", "cat", 2);
            Call(host, "CreateMany", "slime", 2);
            Pump(200);
            var activeInstances = ((IEnumerable)Prop(host, "ActivePets")).Cast<object>().ToArray();
            Require(activeInstances.Length >= 2, "mixed instances created");
            var customId = (Guid)Prop(activeInstances[0], "InstanceId");
            var inheritedId = (Guid)Prop(activeInstances[1], "InstanceId");
            Require((bool)Call(host, "SetPetScaleOverride", customId, 0.6f)!, "set instance scale override");
            SetProp(host, "GlobalScale", 1.8f);
            Require(Math.Abs((float)Prop(activeInstances[0], "ScaleOverride") - 0.6f) < 0.001f,
                "custom instance keeps its size when global scale changes");
            Require(Prop(activeInstances[1], "ScaleOverride") is null, "other instance still follows global size");
            Require(Math.Abs((float)Call(activeInstances[1], "ResolveScale", 1.8f)! - 1.8f) < 0.001f,
                "inherited instance resolves current global size");
            Require((bool)Call(host, "ResetPetScaleOverride", customId)!, "reset instance scale override");
            Require(Prop(activeInstances[0], "ScaleOverride") is null, "reset restores global size inheritance");
            Console.WriteLine("INSTANCE_SCALE custom=0.6 global=1.8 reset=PASS");
            var list = Descendants(manager).OfType<ListView>().Single(listView => listView.Visible);
            list.Items[0].Selected = true;
            Pump(40);
            var petsPage = VisiblePage();
            var scaleLabel = FindText(petsPage, "桌宠缩放");
            Require(scaleLabel is { Visible: true } && IsFullyVisible(scaleLabel),
                "pets instance scale setting is visible after selecting an instance");
            var scaleEditor = Field(petsPage, "_scale");
            var scaleMode = Field(scaleEditor, "_inherit");
            var scaleInput = Field(scaleEditor, "_number");
            Require(IsFullyVisible((Control)scaleMode) && IsFullyVisible((Control)scaleInput),
                "pets instance scale controls are fully visible after selecting an instance");
            var selectedId = (Guid)list.Items[0].Tag!;
            SetProp(scaleMode, "Checked", false);
            SetProp(scaleInput, "Value", 0.7m);
            Require(Math.Abs((float)Prop(Call(host, "FindPet", selectedId)!, "ScaleOverride") - 0.7f) < 0.001f,
                "pets page applies custom instance size through the host");
            var otherRow = list.Items.Cast<ListViewItem>().First(row => (Guid)row.Tag! != selectedId);
            ((Control)scaleInput).Focus();
            otherRow.Selected = true;
            Pump(30);
            Require(Prop(Call(host, "FindPet", (Guid)otherRow.Tag!)!, "ScaleOverride") is null,
                "binding another pet does not turn its inherited value into an override");
            Require(Convert.ToDecimal(Prop(scaleInput, "Value")) == 1.8m, "inherited editor shows the latest global scale");
            list.Items.Cast<ListViewItem>().Single(row => (Guid)row.Tag! == selectedId).Selected = true;
            Pump(30);
            Require(Convert.ToDecimal(Prop(scaleInput, "Value")) == 0.7m, "switching back restores the selected pet's custom value");
            SetProp(scaleMode, "Checked", true);
            Require(Prop(Call(host, "FindPet", selectedId)!, "ScaleOverride") is null,
                "pets page reset returns instance size to global inheritance");
            Console.WriteLine("INSTANCE_SCALE_UI selected=0.7 reset=PASS");
            Page("Interactions");
            var interactions = VisiblePage();
            SetProp(Field(interactions, "_jumpDesire"), "Value", 35m);
            SetProp(Field(interactions, "_climbDesire"), "Value", 65m);
            SetProp(Field(interactions, "_windowJumpDesire"), "Value", 55m);
            Require(Math.Abs((float)Prop(host, "JumpDesire") - 0.35f) < 0.001f, "global jump desire maps UI percent to 0-1");
            Require(Math.Abs((float)Prop(host, "ClimbDesire") - 0.65f) < 0.001f, "global climb desire maps UI percent to 0-1");
            Require(Math.Abs((float)Prop(host, "WindowJumpDesire") - 0.55f) < 0.001f, "global window jump desire maps UI percent to 0-1");
            Console.WriteLine("GLOBAL_DESIRE_UI jump=35% climb=65% window=55% mapping=PASS");
            Page("Pets");
            list = Descendants(manager).OfType<ListView>().Single(listView => listView.Visible);
            if (list.Items.Count > 0) list.Items[0].Selected = true;
            Pump(30);
            var pets = VisiblePage();
            EditNumberOverride(pets, "_jumpDesire", 70m);
            EditNumberOverride(pets, "_climbDesire", 80m);
            EditNumberOverride(pets, "_windowJumpDesire", 90m);
            EditNumberOverride(pets, "_activity", 2.3m);
            EditNumberOverride(pets, "_scale", 0.7m);
            SetProp(Field(pets, "_walkOverride"), "SelectedIndex", 1);
            SetProp(Field(pets, "_dialogueOverride"), "SelectedIndex", 2);
            var behavior = Prop(Call(host, "FindPet", selectedId)!, "BehaviorOverrides");
            Require(Math.Abs((float)Prop(behavior, "JumpDesireOverride")! - 0.7f) < 0.001f, "pets page stores jump desire override");
            Require(Math.Abs((float)Prop(behavior, "ClimbDesireOverride")! - 0.8f) < 0.001f, "pets page stores climb desire override");
            Require(Math.Abs((float)Prop(behavior, "WindowJumpDesireOverride")! - 0.9f) < 0.001f, "pets page stores window jump desire override");
            Pump(220);
            ((IButtonControl)Field(pets, "_reset")).PerformClick();
            behavior = Prop(Call(host, "FindPet", selectedId)!, "BehaviorOverrides");
            Require(Prop(behavior, "JumpDesireOverride") is null && Prop(behavior, "ClimbDesireOverride") is null
                && Prop(behavior, "WindowJumpDesireOverride") is null && Prop(behavior, "ActivityRateOverride") is null
                && Prop(Call(host, "FindPet", selectedId)!, "ScaleOverride") is null
                && Convert.ToInt32(Prop(behavior, "WalkOverride")) == 0 && Convert.ToInt32(Prop(behavior, "DialogueOverride")) == 0,
                "reset button restores behavior and scale together");
            foreach (var field in new[] { "_scale", "_activity", "_jumpDesire", "_climbDesire", "_windowJumpDesire" })
                Require((bool)Prop(Field(Field(pets, field), "_inherit"), "Checked"), "reset immediately updates the inheritance UI: " + field);
            Require(Convert.ToDecimal(Prop(Field(Field(pets, "_scale"), "_number"), "Value")) == 1.8m,
                "reset immediately displays the global scale");
            Console.WriteLine("INSTANCE_OVERRIDE_UI inheritance_target_switch_all_reset=PASS");
            var runtime = Descendants(manager).OfType<Label>().First(label => label.Visible && label.Text.StartsWith("状态：", StringComparison.Ordinal));
            var runtimeBefore = runtime.Text;
            Pump(500);
            Require(runtime.Text != runtimeBefore, "visible manager samples changing runtime state without input");
            Console.WriteLine("AUTO_REFRESH interval=200ms DETAIL_STATE=PASS");
            SaveShot("pets");
            for (var step = 0; list.Items.Count > 0; step++)
            {
                var index = step < 4 ? 0 : step % 2 == 0 ? list.Items.Count - 1 : list.Items.Count / 2;
                foreach (ListViewItem row in list.Items) row.Selected = false;
                var target = list.Items[index];
                target.Selected = true;
                target.EnsureVisible();
                var id = (Guid)target.Tag!;
                Console.WriteLine($"DELETE step={step} count={list.Items.Count} index={index} id={id}");
                ((IButtonControl)ButtonControls(manager).Single(b => b.Text == "移除桌宠")).PerformClick();
                Pump(30);
                Require(Call(host, "FindPet", id) is null, "deleted target id");
                Require(list.Items.Count == (int)Prop(host, "ActivePetCount"), "list/core counts");
            }
            Console.WriteLine("PASS mixed head/middle/tail deletion");
            Require(!((Control)Field(VisiblePage(), "_detailBody")).Visible
                && !((Control)Field(VisiblePage(), "_footer")).Visible, "empty selection hides stale settings and actions");

            Page("Characters");
            var rolePage = VisiblePage();
            var roleList = Descendants(rolePage).OfType<ListView>().Single();
            var originalDefault = (string)Prop(host, "SelectedRoleId");
            var previewRow = roleList.Items.Cast<ListViewItem>().First(row => row.SubItems[1].Text != originalDefault);
            var previewRole = previewRow.SubItems[1].Text;
            previewRow.Selected = true;
            Pump(30);
            ((IButtonControl)Field(rolePage, "_refresh")).PerformClick();
            Pump(40);
            Require(roleList.SelectedItems.Count == 1 && roleList.SelectedItems[0].SubItems[1].Text == previewRole
                && (string)Prop(host, "SelectedRoleId") == originalDefault, "refresh preserves a non-default preview without changing the default");
            ((IButtonControl)Field(rolePage, "_setDefault")).PerformClick();
            Pump(40);
            Require((string)Prop(host, "SelectedRoleId") == previewRole && roleList.SelectedItems[0].SubItems[1].Text == previewRole,
                "set default applies the previewed role and preserves selection");
            Console.WriteLine("ROLE_ACTIONS refresh_preview_selection_set_default=PASS");
            // Make only this smoke's temporary settings target unwritable,
            // then verify that a save failure is discoverable on another page.
            Page("Interactions");
            var settingsFile = Path.Combine(temp, "settings.json");
            if (File.Exists(settingsFile)) File.Delete(settingsFile);
            Directory.CreateDirectory(settingsFile);
            SetProp(host, "GlobalScale", 1.1f);
            Pump(500);
            Require(Prop(host, "SettingsSaveState").ToString() == "Failed", "isolated settings write fails");
            var saveError = (LinkLabel)Field(manager, "_saveError");
            Require(saveError.Visible && IsFullyVisible(saveError), "save failure remains visible outside the settings page");
            Call(saveError, "OnLinkClicked", new LinkLabelLinkClickedEventArgs(saveError.Links[0]));
            Pump(30);
            Require(Prop(manager, "SelectedPage").ToString() == "Settings"
                && ((Control)Field(VisiblePage(), "_retry")).Visible, "save failure link opens settings and exposes retry");
            Directory.Delete(settingsFile);
            ((IButtonControl)Field(VisiblePage(), "_retry")).PerformClick();
            Pump(500);
            Require(Prop(host, "SettingsSaveState").ToString() == "Saved" && !saveError.Visible,
                "successful retry removes the failure notice");
            Console.WriteLine("SAVE_FAILURE notice_navigation_retry=PASS");
            return 0;
        }
        catch (Exception error) { Console.WriteLine(error); return 1; }
        finally
        {
            ((IDisposable)host).Dispose();
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            if (Directory.Exists(characterTemp)) Directory.Delete(characterTemp, true);
        }
    }

    static void RunPreviewPixelRegression(Assembly app)
    {
        var cacheType = app.GetType("YimyWalk.App.Rendering.FrameSurfaceCache")!;
        var previewType = app.GetType("YimyWalk.App.UI.Controls.CharacterFramePreview")!;
        using var cache = (IDisposable)Activator.CreateInstance(cacheType, true)!;
        foreach (var source in new[]
        {
            new Size(16, 16), new Size(192, 192),
            new Size(64, 32), new Size(192, 96),
            new Size(32, 64), new Size(96, 192)
        })
        foreach (var dpiSize in new[] { 96, 120, 144, 192 })
        {
            using var definition = CreatePreviewDefinition(source);
            using var preview = (Control)Activator.CreateInstance(previewType, new[] { cache })!;
            preview.Size = new Size(dpiSize, dpiSize);
            preview.CreateControl();
            previewType.GetMethod("ShowIdleFrame", Flags)!.Invoke(preview, new object?[] { definition });
            using var rendered = new Bitmap(preview.ClientSize.Width, preview.ClientSize.Height);
            preview.DrawToBitmap(rendered, preview.ClientRectangle);
            foreach (var marker in new[] { Color.Red, Color.Lime, Color.Blue, Color.Magenta })
                Require(ContainsMarker(rendered, marker), $"preview preserves {source.Width}x{source.Height} {dpiSize}px marker {marker.Name}");
            var nonBackground = FindMarkerBounds(rendered);
            Require(nonBackground.Width > 0 && nonBackground.Height > 0, $"preview draws {source.Width}x{source.Height} at {dpiSize}px");
            Require(nonBackground.Left > 0 && nonBackground.Top > 0
                && nonBackground.Right < rendered.Width - 1 && nonBackground.Bottom < rendered.Height - 1,
                $"preview leaves visible margins for {source.Width}x{source.Height} at {dpiSize}px bounds={nonBackground}");
            var sourceRatio = source.Width / (double)source.Height;
            var renderedRatio = nonBackground.Width / (double)nonBackground.Height;
            Require(Math.Abs(sourceRatio - renderedRatio) < 0.08, $"preview preserves aspect ratio {source.Width}x{source.Height} at {dpiSize}px");
        }
        Console.WriteLine("PREVIEW_PIXELS square/wide/tall 96/120/144/192 DPI UI-render PASS (OS DPI matrix not exercised)");
    }

    static YimyWalk.Core.Characters.CharacterDefinition CreatePreviewDefinition(Size size)
    {
        var frames = Enumerable.Range(0, 9)
            .Select(index => new YimyWalk.Core.Characters.CharacterFrame(index, size.Width, size.Height,
                BuildPreviewPixels(size), index < 3 ? YimyWalk.Core.Characters.FrameKind.Idle : YimyWalk.Core.Characters.FrameKind.WalkRight))
            .ToArray();
        return new YimyWalk.Core.Characters.CharacterDefinition
        {
            Id = "preview",
            DisplayName = "Preview",
            CellWidth = size.Width,
            CellHeight = size.Height,
            Scale = 1,
            Anchor = new YimyWalk.Core.Characters.Anchor(0.5f, 0.9f),
            Frames = frames,
            Movement = new YimyWalk.Core.Characters.CharacterMovement(1, 1, 1, 1),
            Defaults = new YimyWalk.Core.Characters.CharacterDefaults(1, 2, 1),
            Dialogue = YimyWalk.Core.Characters.DialogueSet.Default,
        };
    }

    static ReadOnlyMemory<byte> BuildPreviewPixels(Size size)
    {
        var pixels = new byte[size.Width * size.Height * 4];
        for (var y = 0; y < size.Height; y++)
        for (var x = 0; x < size.Width; x++)
        {
            var color = x < size.Width / 2
                ? (y < size.Height / 2 ? Color.Red : Color.Blue)
                : (y < size.Height / 2 ? Color.Lime : Color.Magenta);
            var offset = (y * size.Width + x) * 4;
            pixels[offset] = color.R; pixels[offset + 1] = color.G; pixels[offset + 2] = color.B; pixels[offset + 3] = 255;
        }
        return pixels;
    }

    static bool ContainsMarker(Bitmap bitmap, Color expected)
    {
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var actual = bitmap.GetPixel(x, y);
            if (actual.A > 200 && Math.Abs(actual.R - expected.R) < 8 && Math.Abs(actual.G - expected.G) < 8 && Math.Abs(actual.B - expected.B) < 8)
                return true;
        }
        return false;
    }

    static Rectangle FindMarkerBounds(Bitmap bitmap)
    {
        var bounds = Rectangle.Empty;
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var pixel = bitmap.GetPixel(x, y);
            var marker = (pixel.R > 220 && pixel.G < 40 && pixel.B < 40) ||
                         (pixel.R < 40 && pixel.G > 220 && pixel.B < 40) ||
                         (pixel.R < 40 && pixel.G < 40 && pixel.B > 220) ||
                         (pixel.R > 180 && pixel.B > 180 && pixel.G < 80);
            if (marker) bounds = bounds.IsEmpty ? new Rectangle(x, y, 1, 1) : Rectangle.Union(bounds, new Rectangle(x, y, 1, 1));
        }
        return bounds;
    }
    static void Page(string name)
    {
        var type = manager.GetType().Assembly.GetType("YimyWalk.App.UI.ManagerPageId")!;
        Call(manager, "SelectPage", Enum.Parse(type, name));
        Pump(30);
    }
    static object Prop(object obj, string name) => obj.GetType().GetProperty(name, Flags)!.GetValue(obj)!;
    static object? Property(object obj, string name) => obj.GetType().GetProperty(name, Flags)!.GetValue(obj);
    static void SetProp(object obj, string name, object value) => obj.GetType().GetProperty(name, Flags)!.SetValue(obj, value);
    static object Field(object obj, string name) => obj.GetType().GetField(name, Flags)!.GetValue(obj)!;
    static void EditNumberOverride(object page, string field, decimal value)
    {
        var editor = Field(page, field);
        SetProp(Field(editor, "_inherit"), "Checked", false);
        SetProp(Field(editor, "_number"), "Value", value);
    }
    static object? Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Flags)!.Invoke(obj, args);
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
    static IEnumerable<Control> Descendants(Control root) => root.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Descendants(c)));
    static IEnumerable<Control> ButtonControls(Control root) => Descendants(root).Where(control => control is IButtonControl);
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    static void SaveShot(string name)
    {
        var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/ui-smoke"));
        Directory.CreateDirectory(dir);
        using var bitmap = new Bitmap(manager.ClientSize.Width, manager.ClientSize.Height);
        manager.DrawToBitmap(bitmap, manager.ClientRectangle);
        bitmap.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        Console.WriteLine($"SCREENSHOT {Path.Combine(dir, name + ".png")}");
    }
    static void AssertPageLayout(string name)
    {
        var page = VisiblePage();
        Console.WriteLine($"PAGE_LAYOUT {name} viewport={page.ClientSize} extent={((ScrollableControl)page).DisplayRectangle} root={page.Controls[0].Bounds} preferred={page.Controls[0].GetPreferredSize(new Size(page.ClientSize.Width, 0))}");
        if (name is "Overview" or "Interactions" or "Settings")
        {
            var scroll = (ScrollableControl)page;
            if (page.Controls[0].Bottom <= page.ClientSize.Height - page.Padding.Bottom)
                Require(!scroll.VerticalScroll.Visible, $"{name} does not show a scrollbar when its content fits");
        }
        var required = name switch
        {
            "Overview" => new[] { "欢迎回来！", "桌宠：", "本次角色", "数量" },
            "Pets" => new[] { "桌宠" },
            "Characters" => new[] { "角色", "角色 ID：" },
            "Interactions" => new[] { "互动", "主动走动", "自动气泡总开关", "跳跃倾向 (%)" },
            "Settings" => new[] { "设置", "桌宠缩放", "默认显示器", "窗口顶部落脚" },
            _ => Array.Empty<string>()
        };
        foreach (var text in required)
            Require(FindText(page, text) is { Visible: true, Height: > 0 }, $"{name} visible text: {text}");

        if (name == "Overview")
        {
            var preview = Descendants(page).Single(control => control.Name == "PostcardRolePreview");
            var current = Prop(Field(page, "_rolePicker"), "SelectedValue");
            Require(Equals(Prop(Prop(preview, "Definition"), "Id"), Prop(current, "Id"))
                && Equals(Prop(preview, "CurrentFrameIndex"), 0), "overview previews the selected role's original idle frame");
            Require(IsFullyVisible(preview) && IsFullyVisible((Control)Field(page, "_create")),
                "the postcard and its creation entry stay inside the manager");
        }

        foreach (var label in Descendants(page).OfType<Label>().Where(label => label.Visible && label.Text.Length > 0))
        {
            if (label.Parent is ScrollableControl scroll && scroll.AutoScroll && !scroll.ClientRectangle.Contains(label.Bounds))
            {
                scroll.ScrollControlIntoView(label);
                Application.DoEvents();
            }
            Require(label.Parent is not null && label.Parent.ClientRectangle.Contains(label.Bounds),
                $"{name} label is inside parent: {label.Text}");
            var preferred = label.GetPreferredSize(new Size(Math.Max(1, label.Width), 0));
            Require(preferred.Height <= label.Height + 2, $"{name} label is not vertically clipped: {label.Text}");
        }
        foreach (var siblings in Descendants(page).Where(control => control.Visible && control is Label).GroupBy(control => control.Parent))
        {
            var labels = siblings.Cast<Label>().ToArray();
            for (var i = 0; i < labels.Length; i++)
            for (var j = i + 1; j < labels.Length; j++)
                Require(!labels[i].Bounds.IntersectsWith(labels[j].Bounds), $"{name} sibling labels do not overlap: {labels[i].Text} / {labels[j].Text}");
        }

        if (name == "Interactions")
        {
            var switchControls = Descendants(page).Where(control => control.GetType().FullName?.Contains("AntdUI", StringComparison.Ordinal) == true).ToArray();
            Require(switchControls.Count(control => control.GetType().Name == "Switch") >= 5, "interactions uses AntdUI switches");
            Require(Descendants(page).Any(control => control.GetType().Name == "InputNumber"), "interactions uses AntdUI numeric input");
            var desireInputs = Descendants(page).Where(control => control.GetType().Name == "InputNumber"
                && Convert.ToDecimal(Property(control, "Minimum")) == 0m
                && Convert.ToDecimal(Property(control, "Maximum")) == 100m).ToArray();
            Require(desireInputs.Length >= 3, "interactions exposes 0-100 jump/climb/window jump desire inputs");
            Require(page is ScrollableControl { AutoScroll: true }, "interactions can scroll when the available height is insufficient");
        }
        if (name == "Settings")
        {
            Require(Descendants(page).Any(control => control.GetType().Name == "Switch"), "settings uses AntdUI switch");
            Require(Descendants(page).Any(control => control.GetType().Name == "Select"), "settings uses AntdUI select");
            Require(Descendants(page).Any(control => control.GetType().Name == "InputNumber"), "settings uses AntdUI numeric input");
        }
        if (name == "Pets")
        {
            var footer = (Control)Field(page, "_footer");
            if (footer.Visible)
                foreach (var action in Descendants(footer).Where(control => control is IButtonControl))
                    Require(IsFullyVisible(action), "pet actions remain visible without scrolling: " + action.Text);
            Require(FindText(page, "桌宠缩放") is { Visible: true }, "pets exposes per-instance size setting");
            Require(Descendants(page).Any(control => control.GetType().Name == "Select"), "pets uses AntdUI scale source select");
            Require(Descendants(page).Any(control => control.GetType().Name == "InputNumber" &&
                Convert.ToDecimal(Property(control, "Minimum")) == 0.1m &&
                Convert.ToDecimal(Property(control, "Maximum")) == 8m), "pets uses AntdUI scale input");
            var desireInputs = Descendants(page).Where(control => control.GetType().Name == "InputNumber"
                && Convert.ToDecimal(Property(control, "Minimum")) == 0m
                && Convert.ToDecimal(Property(control, "Maximum")) == 100m).ToArray();
            Require(desireInputs.Length >= 3, "pets exposes per-instance jump/climb/window jump desire inputs");
        }
        if (name == "Characters")
        {
            var roleList = Descendants(page).OfType<ListView>().SingleOrDefault(list => list.Visible);
            Require(roleList is not null && roleList.Columns.Count == 3 && roleList.Items.Count > 0, "characters lists name, ID and default status");
            Require(Descendants(page).Any(control => control.GetType().Name == "Button" && control.Text?.Contains("默认", StringComparison.Ordinal) == true), "characters has default-role action");
            var preview = Descendants(page).FirstOrDefault(control => control.GetType().Name == "CharacterFramePreview");
            Require(preview is not null && preview.Width >= 220 && preview.Height >= 220, "character preview has usable size");
        }
    }

    static void AssertTurnFrameMatchesPage(Bitmap frame, Bitmap page, string name)
    {
        Require(frame.Size == page.Size, "the fold uses the full page size: " + name);
        var samples = 0;
        var differences = 0;
        for (var y = 4; y < frame.Height; y += 8)
        for (var x = 4; x < frame.Width; x += 8)
        {
            var held = frame.GetPixel(x, y);
            var live = page.GetPixel(x, y);
            if (Math.Abs(held.R - live.R) + Math.Abs(held.G - live.G) + Math.Abs(held.B - live.B) > 20)
                differences++;
            samples++;
        }
        Console.WriteLine($"JOURNAL COMPLETE_FRAME {name} DIFFERENCES={differences}/{samples}");
        Require(differences * 100 < samples, "the fold frame matches the settled page: " + name);
    }

    static void SaveFoodArtwork(string output)
    {
        var preview = Descendants(VisiblePage()).Single(control => control.Name == "PostcardRolePreview");
        var definition = (YimyWalk.Core.Characters.CharacterDefinition)Prop(preview, "Definition");
        var cache = (YimyWalk.App.Rendering.FrameSurfaceCache)Prop(host, "SurfaceCache");
        using var original = cache.Acquire(definition, definition.SelectFrame(YimyWalk.Core.Characters.FrameKind.Idle, 0), mirrored: false);
        using var sheet = new Bitmap(750, 450);
        using var graphics = Graphics.FromImage(sheet);
        graphics.Clear(Color.FromArgb(252, 244, 242));
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(original.Surface.Bitmap, new Rectangle(12, 22, 400, 400));
        var kinds = Enum.GetValues<YimyWalk.App.Rendering.FoodKind>();
        for (var index = 0; index < kinds.Length; index++)
        {
            using var full = YimyWalk.App.Rendering.FoodRenderer.Render(kinds[index], 104);
            using var desktop = YimyWalk.App.Rendering.FoodRenderer.Render(kinds[index],
                YimyWalk.App.Rendering.FoodRenderer.LogicalSize * manager.DeviceDpi / 96);
            Require(full.GetPixel(0, 0).A == 0 && full.GetPixel(full.Width / 2, full.Height * 3 / 5).A > 0,
                "food silhouette has painted pixels and a transparent corner");
            graphics.DrawImageUnscaled(full, 410 + index * 110, 167);
            graphics.DrawImageUnscaled(desktop, 433 + index * 110, 422 - desktop.Height);
        }
        sheet.Save(Path.Combine(output, "food-art.png"));
        Console.WriteLine($"FOOD_ART count={kinds.Length} TRANSPARENT_SILHOUETTES=PASS");
    }

    static void AssertBrandLogo()
    {
        Require(FindText(manager, "点击托盘图标打开主菜单") is null,
            "sidebar footer no longer shows the tray instruction");
        var logo = Descendants(manager).SingleOrDefault(control => control.Name == "BrandLogo");
        Require(logo is PictureBox picture && picture.Image is not null,
            "journal cover has an embedded logo");
        Require(logo!.Visible && logo.Parent is not null && logo.Parent.ClientRectangle.Contains(logo.Bounds),
            "brand logo is fully inside the visible journal");
        Console.WriteLine($"BRAND_LOGO image=PASS bounds={logo.Bounds} parent={logo.Parent!.ClientSize}");
    }
    static void RunBubbleSkinRegression()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
        var output = Path.Combine(root, "artifacts", "yimy-bubble-20261101");
        Directory.CreateDirectory(output);
        using var sheet = new Bitmap(1000, 650);
        using var graphics = Graphics.FromImage(sheet);
        graphics.Clear(Color.FromArgb(246, 243, 246));
        using var heading = new Font("Microsoft YaHei UI", 19, FontStyle.Bold, GraphicsUnit.Pixel);
        using var caption = new Font("Microsoft YaHei UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Color.FromArgb(104, 77, 94));
        graphics.DrawString("咿米 · 语言气泡", heading, ink, 36, 24);
        graphics.DrawString("运行时皮肤与实时文字 · 粉白 / 犬耳 / 蝴蝶结 / 铃铛", caption, ink, 36, 58);
        var texts = new[] { "我去", "今天也陪着你，汪！", "想吃薯条……\n也想和你一起听歌。" };
        using var sprite = new Bitmap(Path.Combine(root, "Characters", "咿米_Yimy", "sprite.png"));
        for (var i = 0; i < texts.Length; i++)
        {
            using var artwork = YimyWalk.App.Rendering.BubbleRenderer.Render(texts[i], 144, new Size(650, 400));
            artwork.Pixels.Save(Path.Combine(output, $"bubble-{i + 1}-144dpi.png"));
            var y = 102 + i * 166;
            graphics.DrawImage(sprite, new Rectangle(40, y, 144, 144), new Rectangle(0, 0, 418, 418), GraphicsUnit.Pixel);
            graphics.DrawImageUnscaled(artwork.Pixels, 215, y + 4);
        }
        graphics.DrawString("预览台词仅用于展示样式；角色图片与正式台词未更改。", caption, ink, 36, 612);
        sheet.Save(Path.Combine(output, "bubble-preview.png"));
        foreach (var dpi in new[] { 96, 120, 144, 192 })
        {
            using var art = YimyWalk.App.Rendering.BubbleRenderer.Render(texts[1], dpi, new Size(1000, 800));
            art.Pixels.Save(Path.Combine(output, $"bubble-dpi-{dpi}.png"));
            Require(!art.TextTruncated, "ordinary speech fits at " + dpi + " DPI");
            Console.WriteLine($"BUBBLE_RENDER DPI={dpi} SIZE={art.Pixels.Size} TEXT_BOUNDS={art.TextBounds} PASS");
        }
        // Exercise the real layered window and a DPI rebuild without changing
        // the user's settings. Input routing is checked by DesktopInputSmoke.
        var area = Screen.PrimaryScreen!.WorkingArea;
        using var backdrop = new Form
        {
            FormBorderStyle = FormBorderStyle.None, AutoScaleMode = AutoScaleMode.None,
            StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true,
            Location = new Point(area.Left + 40, area.Top + 40), ClientSize = new Size(720, 240),
            BackColor = Color.FromArgb(220, 233, 244)
        };
        backdrop.Show();
        backdrop.Activate();
        Pump(60);
        var foregroundBefore = YimyWalk.App.Windows.NativeMethods.GetForegroundWindow();
        using var window = new YimyWalk.App.Windows.BubbleWindow(texts[1], new Point(backdrop.Left + 100, backdrop.Top + 50));
        window.ShowPassive();
        Pump(100);
        // Capture only our opaque test window, never the user's desktop or files.
        var captureBounds = Rectangle.Inflate(window.Bounds, 20, 12);
        Require(backdrop.Bounds.Contains(captureBounds), "capture stays inside the test backdrop");
        using (var capture = new Bitmap(captureBounds.Width, captureBounds.Height))
        {
            using (var captureGraphics = Graphics.FromImage(capture))
                captureGraphics.CopyFromScreen(captureBounds.Location, Point.Empty, capture.Size);
            var relative = new Point(window.Left - captureBounds.Left, window.Top - captureBounds.Top);
            var outside = capture.GetPixel(relative.X, relative.Y);
            var body = capture.GetPixel(relative.X + window.Width / 2, relative.Y + window.Height * 3 / 4);
            Require(outside.ToArgb() == backdrop.BackColor.ToArgb(), "real layered corner reveals underlying test window");
            Require(body.R > 240 && body.G > 230, "real layered body displays the white Yimy skin");
            Require(YimyWalk.App.Windows.NativeMethods.GetForegroundWindow() == foregroundBefore,
                "showing the actual skin does not take focus");
            capture.Save(Path.Combine(output, "bubble-desktop.png"));
            Console.WriteLine("BUBBLE_DESKTOP ALPHA_CORNER=PASS WHITE_BODY=PASS NO_ACTIVATE=PASS");
        }
        window.MoveAbove(new Rectangle(area.Right - 100, area.Top + 10, 80, 80), window.DeviceDpi);
        Pump(60);
        Require(area.Contains(window.Bounds), "actual bubble remains in working area at top right");
        Console.WriteLine($"BUBBLE_WINDOW DPI={window.DeviceDpi} BOUNDS={window.Bounds} WORKAREA_FIT=PASS");
        Console.WriteLine("BUBBLE_PREVIEW " + Path.Combine(output, "bubble-preview.png"));
    }

    static void RunChromeRegression()
    {
        var normal = manager.Bounds;
        var captionButtons = Descendants(manager).OfType<Button>().Where(b => b.Parent is FlowLayoutPanel && b.Name.Length > 0).ToArray();
        captionButtons.Single(b => b.Name == "最大化或还原").PerformClick();
        Pump(80);
        Require(manager.WindowState == FormWindowState.Maximized, "custom caption maximizes");
        Require(Screen.FromControl(manager).WorkingArea.Contains(manager.Bounds), "maximized manager respects taskbar");
        captionButtons.Single(b => b.Name == "最大化或还原").PerformClick();
        Pump(80);
        Require(manager.WindowState == FormWindowState.Normal && manager.Bounds == normal, "custom caption restores normal bounds");
        captionButtons.Single(b => b.Name == "最小化").PerformClick();
        Pump(60);
        Require(manager.WindowState == FormWindowState.Minimized, "custom caption minimizes");
        Call(host, "ShowManager"); Pump(60);
        Require(manager.WindowState == FormWindowState.Normal, "tray can restore minimized manager");
        var point = manager.PointToScreen(new Point(1, manager.ClientSize.Height / 2));
        var packed = (IntPtr)((uint)(ushort)point.X | ((uint)(ushort)point.Y << 16));
        Require(YimyWalk.App.Windows.NativeMethods.SendMessage(manager.Handle, 0x0084, IntPtr.Zero, packed) == (IntPtr)10,
            "custom manager retains native left-edge resize hit test");
        captionButtons.Single(b => b.Name == "收起到托盘").PerformClick(); Pump(40);
        Require(!manager.Visible && !manager.IsDisposed, "custom caption close hides to tray");
        Call(host, "ShowManager"); Pump(40);
        Console.WriteLine("CHROME MINIMIZE_MAXIMIZE_RESTORE_TRAY_RESIZE=PASS");
    }

    static Control VisiblePage()
    {
        var pageHost = (Control)Field(manager, "_pageHost");
        return pageHost.Controls.Cast<Control>().Single(page => page.Visible);
    }
    static Control? FindText(Control root, string text)
        => Descendants(root).FirstOrDefault(control => control.Text.Equals(text, StringComparison.Ordinal) || control.Text.StartsWith(text, StringComparison.Ordinal));
    static bool IsFullyVisible(Control control)
    {
        if (!control.Visible) return false;
        var bounds = control.RectangleToScreen(control.ClientRectangle);
        for (var parent = control.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is not ScrollableControl scrollable) continue;
            var clip = scrollable.RectangleToScreen(scrollable.ClientRectangle);
            if (!clip.Contains(bounds)) return false;
        }
        return true;
    }
    static void Pump(int milliseconds)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(5); }
    }
}
