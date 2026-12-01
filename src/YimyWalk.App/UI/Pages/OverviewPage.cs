using YimyWalk.App.Host;
using YimyWalk.App.UI.Controls;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.UI.Pages;

internal sealed class OverviewPage : ManagerPage
{
    private readonly TabletopScene _scene = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Label _greeting = UiTheme.CreateBodyLabel("欢迎回来！");
    private readonly Label _roleName = UiTheme.CreateBodyLabel();
    private readonly Label _petState = UiTheme.CreateMutedLabel();
    private readonly Label _active = UiTheme.CreateBodyLabel();
    private readonly Label _pending = UiTheme.CreateMutedLabel();
    private readonly Label _operation = UiTheme.CreateMutedLabel();
    private readonly Label _defaultRole = UiTheme.CreateBodyLabel();
    private readonly AntdUI.Select _createCount = UiTheme.CreateSelect(88);
    private readonly AntdUI.Button _create = UiTheme.CreateButton("创建", primary: true, icon: "paw");
    private readonly AntdUI.Button _createToggle = UiTheme.CreateButton("创建桌宠", primary: true, icon: "paw");
    private readonly AntdUI.Button _petToggle = UiTheme.CreateButton("互动", icon: "paw");
    private readonly AntdUI.Button _feed = UiTheme.CreateButton("喂食", icon: "bone");
    private readonly AntdUI.Button _walk = UiTheme.CreateButton("停止走动");
    private readonly AntdUI.Button _more = UiTheme.CreateButton("更多操作");
    private readonly ContextMenuStrip _desktopMenu = new() { Renderer = new CompanionMenuRenderer(), Font = UiTheme.BodyFont };
    private readonly ToolStripMenuItem _pauseAll = new("暂停全部");
    private readonly FlowLayoutPanel _petActions = UiLayout.Flow();
    private readonly FlowLayoutPanel _createDrawer = UiLayout.Flow();
    private readonly CharacterFramePreview _preview;
    private Guid? _scenePetId;
    private bool _petActionsOpen;
    private bool _createDrawerOpen;
    private string? _feedFeedback;
    private long _feedbackUntil;

    public OverviewPage(AppHost host) : base(host)
    {
        Padding = Padding.Empty;
        var layout = CreateRootLayout();
        layout.AutoSize = false;
        layout.Dock = DockStyle.Fill;
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.Controls.Add(_scene, 0, layout.RowCount++);

        _greeting.Font = UiTheme.SectionFont;
        _greeting.ForeColor = UiTheme.NavInk;
        _roleName.Font = UiTheme.StageFont;
        _roleName.AutoSize = false;
        _roleName.AutoEllipsis = true;
        _petState.Font = UiTheme.BodyFont;
        _preview = new CharacterFramePreview(host.SurfaceCache)
        {
            Name = "SceneRolePreview", BackColor = Color.Transparent, TabStop = false, Cursor = Cursors.Hand
        };
        _preview.Click += (_, _) => TogglePetActions();
        _petToggle.Click += (_, _) => TogglePetActions();
        _feed.Click += (_, _) => FeedScenePet();
        _walk.Click += (_, _) => ToggleSceneWalk();
        _petActions.Dock = DockStyle.None;
        _petActions.WrapContents = false;
        _petActions.BackColor = Color.Transparent;
        _petActions.Controls.Add(_feed);
        _petActions.Controls.Add(_walk);
        _petActions.Visible = false;
        _scene.Controls.AddRange(new Control[] { _greeting, _roleName, _petState, _preview, _petToggle, _petActions });
        _petActions.BringToFront();
        _petToggle.BringToFront();
        _scene.SizeChanged += (_, _) => ArrangeScene();
        _scene.DpiChangedAfterParent += (_, _) => ArrangeScene();

        _createCount.Items.AddRange(new object[] { "1", "10", "50", "100" });
        _createCount.SelectedIndex = 0;
        _createCount.AccessibleName = "创建数量";
        _createCount.Margin = new Padding(4, 4, 12, 0);
        _create.Click += (_, _) =>
        {
            var count = int.TryParse(_createCount.SelectedValue?.ToString(), out var selected) ? selected : 1;
            Host.QueueCreate(Host.SelectedRoleId, count);
            SetCreateDrawer(false);
            _createToggle.Focus();
            RefreshFromHost();
        };
        _createDrawer.BackColor = UiTheme.DeskPaper;
        _createDrawer.Padding = new Padding(20, 8, 20, 0);
        _defaultRole.Margin = new Padding(0, 12, 16, 0);
        var quantity = UiTheme.CreateMutedLabel("数量");
        quantity.Margin = new Padding(0, 14, 6, 0);
        _createDrawer.Controls.AddRange(new Control[] { _defaultRole, quantity, _createCount, _create });
        _createDrawer.Visible = false;
        AddRow(layout, _createDrawer);

        var edge = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, BackColor = UiTheme.DeskEdge,
            Padding = new Padding(20, 6, 12, 0), Margin = Padding.Empty
        };
        edge.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        edge.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var counts = UiLayout.Flow();
        counts.Padding = new Padding(0, 9, 0, 0);
        counts.Controls.AddRange(new Control[] { _active, _pending, _operation });
        edge.Controls.Add(counts, 0, 0);
        var tools = UiLayout.Flow();
        tools.WrapContents = false;
        tools.Controls.AddRange(new Control[] { _more, _createToggle });
        edge.Controls.Add(tools, 1, 0);
        AddRow(layout, edge);

        _createToggle.Click += (_, _) =>
        {
            SetCreateDrawer(!_createDrawerOpen);
            if (_createDrawerOpen) _createCount.Focus();
        };
        _more.Click += (_, _) => _desktopMenu.Show(_more, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        _desktopMenu.Items.Add("喂食全部", null, (_, _) => Host.FeedAll());
        _desktopMenu.Items.Add("投放食物", null, (_, _) => Host.SpawnVirtualFood());
        _pauseAll.Click += (_, _) =>
        {
            if (Host.IsPaused) Host.ResumePets();
            else Host.PausePets();
            RefreshFromHost();
        };
        _desktopMenu.Items.Add(_pauseAll);
        _desktopMenu.Items.Add("隐藏桌宠", null, (_, _) => Host.SetPetsVisible(false));
        _desktopMenu.Items.Add("显示桌宠", null, (_, _) => Host.SetPetsVisible(true));
        _desktopMenu.Items.Add(new ToolStripSeparator());
        _desktopMenu.Items.Add("清空桌宠", null, (_, _) => Host.ClearPets());
    }

    public override string PageTitle => "桌面";

    public override void RefreshFromHost()
    {
        Host.Catalog.TryGet(Host.SelectedRoleId, out var defaultRole);
        var pet = _scenePetId is { } id ? Host.FindPet(id) : null;
        pet ??= Host.ActivePets.FirstOrDefault(item => item.Definition.Id == Host.SelectedRoleId)
            ?? Host.ActivePets.FirstOrDefault();
        if (_scenePetId != pet?.InstanceId)
        {
            _scenePetId = pet?.InstanceId;
            _feedFeedback = null;
            SetPetActions(false);
        }

        var role = pet?.Definition ?? defaultRole;
        _roleName.Text = role is null ? "桌面" : UiText.CharacterName(role.DisplayName);
        _preview.ShowIdleFrame(role);
        _petToggle.Enabled = pet is not null;
        _preview.Cursor = pet is null ? Cursors.Default : Cursors.Hand;
        var walking = pet?.BehaviorOverrides.ResolveWalkEnabled(Host.DefaultWalkEnabled) ?? false;
        _walk.Text = walking ? "停止走动" : "允许走动";
        if (_feedFeedback is not null && Environment.TickCount64 >= _feedbackUntil)
            _feedFeedback = null;
        _feed.DefaultBack = _feedFeedback == "吃到零食了！" ? UiTheme.Sidebar : Color.White;
        _petState.Text = _feedFeedback ?? (pet is null ? "桌面还没有桌宠" : Host.IsPaused ? "已暂停" : UiText.PetStateLabel(pet.State));

        _active.Text = $"桌宠：{Host.ActivePetCount} 只";
        _pending.Text = $"待创建：{Host.PendingCreationCount} 只";
        _pending.Visible = Host.PendingCreationCount > 0;
        _defaultRole.Text = defaultRole is null ? "没有可用角色" : $"默认角色：{UiText.CharacterName(defaultRole.DisplayName)}";
        _create.Enabled = _createToggle.Enabled = defaultRole is not null;
        _pauseAll.Text = Host.IsPaused ? "继续全部" : "暂停全部";
        _operation.Text = Host.RuntimeDiagnostic ?? string.Empty;
        _operation.Visible = _operation.Text.Length > 0;
        ArrangeScene();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            if (_createDrawerOpen) { SetCreateDrawer(false); _createToggle.Focus(); return true; }
            if (_petActionsOpen) { SetPetActions(false); _petToggle.Focus(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void TogglePetActions()
    {
        if (_scenePetId is not { } id || Host.FindPet(id) is null) return;
        SetPetActions(!_petActionsOpen);
        if (_petActionsOpen) _feed.Focus();
    }

    private void SetPetActions(bool open)
    {
        _petActionsOpen = open;
        _petActions.Visible = open;
        _petToggle.Text = open ? "收起互动" : "互动";
        _petToggle.AccessibleName = _petToggle.Text;
        ArrangeScene();
    }

    private void SetCreateDrawer(bool open)
    {
        _createDrawerOpen = open;
        _createDrawer.Visible = open;
        _createToggle.Text = open ? "收起创建" : "创建桌宠";
        _createToggle.AccessibleName = _createToggle.Text;
    }

    private void FeedScenePet()
    {
        if (_scenePetId is not { } id) return;
        _feedFeedback = Host.FeedPet(id) ? "吃到零食了！" : "现在不能喂食";
        _feedbackUntil = Environment.TickCount64 + 1700;
        RefreshFromHost();
    }

    private void ToggleSceneWalk()
    {
        if (_scenePetId is not { } id || Host.FindPet(id) is not { } pet) return;
        var overrides = pet.BehaviorOverrides;
        var mode = overrides.ResolveWalkEnabled(Host.DefaultWalkEnabled)
            ? BooleanOverride.Disabled
            : Host.DefaultWalkEnabled ? BooleanOverride.Inherit : BooleanOverride.Enabled;
        Host.SetPetBehaviorOverrides(id, overrides with { WalkOverride = mode });
        RefreshFromHost();
    }

    private void ArrangeScene()
    {
        if (_scene.Width <= 0 || _scene.Height <= 0) return;
        var edge = _scene.DeskTop;
        var size = Math.Max(LogicalToDeviceUnits(120), Math.Min(LogicalToDeviceUnits(420),
            Math.Min((int)(_scene.Width * .43), edge - LogicalToDeviceUnits(45))));
        var center = (int)(_scene.Width * .59);
        _preview.Bounds = new Rectangle(center - size / 2, Math.Max(0, edge - size + LogicalToDeviceUnits(4)), size, size);
        _scene.SetPortraitBounds(_preview.Bounds);

        var left = Math.Max(LogicalToDeviceUnits(24), (int)(_scene.Width * .09));
        var top = Math.Max(LogicalToDeviceUnits(15), (int)(_scene.Height * .15));
        _greeting.Location = new Point(left, top);
        var titleTop = _greeting.Bottom + LogicalToDeviceUnits(4);
        var titleHeight = TextRenderer.MeasureText("咿米", _roleName.Font).Height;
        _roleName.SetBounds(left, titleTop, Math.Max(1, _preview.Left - left - LogicalToDeviceUnits(9)), titleHeight);
        _petState.Location = new Point(left, _roleName.Bottom + LogicalToDeviceUnits(9));

        var actionSize = _petActions.GetPreferredSize(Size.Empty);
        _petToggle.Location = new Point(center - _petToggle.Width / 2, edge + LogicalToDeviceUnits(8));
        var actionsLeft = _petToggle.Right + LogicalToDeviceUnits(8);
        if (actionsLeft + actionSize.Width > _scene.Width)
            actionsLeft = Math.Max(0, _petToggle.Left - actionSize.Width - LogicalToDeviceUnits(8));
        _petActions.Location = new Point(actionsLeft, _petToggle.Top);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _desktopMenu.Dispose();
        base.Dispose(disposing);
    }
}
