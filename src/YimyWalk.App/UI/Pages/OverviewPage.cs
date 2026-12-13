using YimyWalk.App.Rendering;
using YimyWalk.App.UI.Controls;

namespace YimyWalk.App.UI.Pages;

internal sealed class OverviewPage : ManagerPage
{
    private readonly Label _roleName = UiTheme.CreateBodyLabel();
    private readonly Label _active = UiTheme.CreateBodyLabel();
    private readonly Label _pending = UiTheme.CreateMutedLabel();
    private readonly Label _operation = UiTheme.CreateMutedLabel();
    private readonly AntdUI.Select _rolePicker = UiTheme.CreateSelect(260);
    private readonly AntdUI.Select _createCount = UiTheme.CreateSelect(88);
    private readonly AntdUI.Button _create = UiTheme.CreateButton("送到桌面", primary: true, icon: "paw");
    private readonly ContextMenuStrip _desktopMenu = new() { Renderer = new CompanionMenuRenderer(), Font = UiTheme.BodyFont };
    private readonly ToolStripMenuItem _pauseAll = new("暂停全部");
    private readonly CharacterFramePreview _preview;
    private RoleChoice[] _roles = Array.Empty<RoleChoice>();
    private string? _chosenRole;
    private bool _bindingRoles;

    private readonly IPetCommands _pets;
    private readonly ISceneCommands _scene;
    private readonly IAppQueries _queries;

    public OverviewPage(IPetCommands pets, ISceneCommands scene, IAppQueries queries, FrameSurfaceCache cache) : base(ManagerPageId.Overview)
    {
        _pets = pets;
        _scene = scene;
        _queries = queries;
        Padding = Padding.Empty;
        var layout = CreateRootLayout();
        layout.AutoSize = false;
        layout.Dock = DockStyle.Fill;
        var stage = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(stage, 0, layout.RowCount++);

        var ticket = new Panel { Dock = DockStyle.Fill, Margin = new Padding(30, 12, 20, 16), BackColor = Color.Transparent };
        BuildTicket(ticket);
        var postcard = new CharacterPostcard(ticket, _create) { Name = "CharacterPostcard" };
        _preview = new CharacterFramePreview(cache)
        {
            Name = "PostcardRolePreview", BackColor = Color.Transparent,
            TabStop = false, AccessibleName = "角色预览"
        };
        postcard.Artwork.Controls.Add(_preview);
        postcard.Artwork.SizeChanged += (_, _) =>
        {
            var area = postcard.Artwork.ClientSize;
            var size = (int)(Math.Min(area.Width, area.Height) * .92);
            _preview.SetBounds((area.Width - size) / 2, (area.Height - size) / 2, size, size);
        };
        stage.Controls.Add(postcard);
        stage.SizeChanged += (_, _) =>
        {
            var margin = LogicalToDeviceUnits(15);
            var width = Math.Max(1, Math.Min(LogicalToDeviceUnits(940), stage.ClientSize.Width - margin * 2));
            var height = Math.Max(1, Math.Min(LogicalToDeviceUnits(450), stage.ClientSize.Height - margin * 2));
            postcard.SetBounds((stage.Width - width) / 2, (stage.Height - height) / 2, width, height);
        };

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Padding = new Padding(22, 2, 12, 6), Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var counts = UiLayout.Flow();
        counts.Padding = new Padding(0, 9, 0, 0);
        counts.Controls.AddRange(new Control[] { _active, _pending, _operation });
        footer.Controls.Add(counts, 0, 0);
        var more = UiTheme.CreateButton("更多操作");
        footer.Controls.Add(more, 1, 0);
        AddRow(layout, footer);

        more.Click += (_, _) => _desktopMenu.Show(more, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        _desktopMenu.Items.Add(UiText.DropFood, null, (_, _) => _scene.SpawnVirtualFood());
        _desktopMenu.Items.Add(UiText.DropToy, null, (_, _) => _scene.SpawnVirtualToy());
        _pauseAll.Click += (_, _) =>
        {
            if (_scene.IsPaused) _scene.ResumePets();
            else _scene.PausePets();
            RefreshFromHost();
        };
        _desktopMenu.Items.Add(_pauseAll);
        _desktopMenu.Items.Add("隐藏桌宠", null, (_, _) => _scene.SetPetsVisible(false));
        _desktopMenu.Items.Add("显示桌宠", null, (_, _) => _scene.SetPetsVisible(true));
        _desktopMenu.Items.Add(new ToolStripSeparator());
        _desktopMenu.Items.Add("清空桌宠", null, (_, _) => _scene.ClearPets());
    }

    public override string PageTitle => "桌面";

    public override void RefreshFromHost()
    {
        RefreshRoleChoices();
        _active.Text = $"桌宠：{_queries.ActivePetCount} 只{(_scene.IsPaused ? " · 已暂停" : "")}";
        _pending.Text = $"待创建：{_queries.PendingCreationCount} 只";
        _pending.Visible = _queries.PendingCreationCount > 0;
        _pauseAll.Text = _scene.IsPaused ? "继续全部" : "暂停全部";
        _operation.Text = _queries.RuntimeDiagnostic ?? string.Empty;
        _operation.Visible = _operation.Text.Length > 0;
    }

    private void BuildTicket(Panel ticket)
    {
        var content = UiLayout.Stack();
        content.Dock = DockStyle.None;
        content.BackColor = Color.Transparent;
        var greeting = UiTheme.CreateBodyLabel("欢迎回来！");
        greeting.ForeColor = UiTheme.NavInk;
        greeting.Margin = new Padding(0, 0, 0, 3);
        _roleName.Font = UiTheme.StageFont;
        _roleName.AutoEllipsis = true;
        _roleName.AutoSize = false;
        _roleName.Height = TextRenderer.MeasureText("咿米", _roleName.Font, Size.Empty, TextFormatFlags.SingleLine).Height;
        _roleName.Margin = new Padding(0, 0, 0, 12);
        var roleLabel = UiTheme.CreateMutedLabel("本次角色");
        _rolePicker.AccessibleName = roleLabel.Text;
        _rolePicker.Dock = DockStyle.Top;
        _rolePicker.Margin = new Padding(0, 2, 0, 14);
        _rolePicker.SelectedIndexChanged += (_, _) =>
        {
            if (_bindingRoles || _rolePicker.SelectedValue is not RoleChoice choice) return;
            _chosenRole = choice.Id;
            ShowRole(choice.Id);
        };
        var quantity = UiTheme.CreateMutedLabel("数量");
        quantity.Margin = new Padding(0, 13, 8, 0);
        _createCount.AccessibleName = "创建数量";
        _createCount.Items.AddRange(new object[] { "1", "10", "50", "100" });
        _createCount.SelectedIndex = 0;
        _createCount.Margin = new Padding(0, 4, 0, 0);
        var counts = UiLayout.Flow();
        counts.Margin = new Padding(0, 0, 0, 10);
        counts.Controls.AddRange(new Control[] { quantity, _createCount });
        _create.Margin = Padding.Empty;
        _create.Click += (_, _) =>
        {
            if (_rolePicker.SelectedValue is not RoleChoice selected) return;
            var count = int.TryParse(_createCount.SelectedValue?.ToString(), out var amount) ? amount : 1;
            _pets.QueueCreate(selected.Id, count);
            RefreshFromHost();
        };
        UiLayout.AddRow(content, greeting);
        UiLayout.AddRow(content, _roleName);
        UiLayout.AddRow(content, roleLabel);
        UiLayout.AddRow(content, _rolePicker);
        UiLayout.AddRow(content, counts);
        ticket.Controls.AddRange(new Control[] { content, _create });
        ticket.SizeChanged += (_, _) =>
        {
            var side = LogicalToDeviceUnits(13);
            var width = Math.Max(1, Math.Min(LogicalToDeviceUnits(260), ticket.Width - 2 * side));
            var left = Math.Max(side, (ticket.Width - width) / 2);
            var stub = Math.Min(LogicalToDeviceUnits(75), ticket.Height / 4);
            content.MinimumSize = new Size(width, 0);
            content.Width = width;
            content.Location = new Point(left, Math.Max(0, (ticket.Height - stub - content.GetPreferredSize(new Size(width, 0)).Height) / 2));
            _create.SetBounds(left, Math.Max(0, ticket.Height - (stub + _create.Height) / 2), width, _create.Height);
        };
    }

    private void RefreshRoleChoices()
    {
        var roles = _queries.CharacterDefinitions.Values
            .OrderByDescending(role => role.Id == _queries.SelectedRoleId)
            .ThenBy(role => role.Id, StringComparer.OrdinalIgnoreCase)
            .Select(role => new RoleChoice(role.Id, UiText.CharacterName(role.DisplayName))).ToArray();
        _bindingRoles = true;
        try
        {
            if (!roles.SequenceEqual(_roles))
            {
                _roles = roles;
                _rolePicker.Items.Clear();
                _rolePicker.Items.AddRange(roles);
            }
            if (_chosenRole is not null && !roles.Any(role => role.Id == _chosenRole)) _chosenRole = null;
            var index = Array.FindIndex(roles, role => role.Id == (_chosenRole ?? _queries.SelectedRoleId));
            if (_rolePicker.SelectedIndex != index) _rolePicker.SelectedIndex = index;
            _rolePicker.Enabled = roles.Length > 0;
            ShowRole(index >= 0 ? roles[index].Id : "");
        }
        finally { _bindingRoles = false; }
    }

    private void ShowRole(string id)
    {
        _queries.CharacterDefinitions.TryGetValue(id, out var role);
        _preview.ShowIdleFrame(role);
        _roleName.Text = role is null ? "没有可用角色" : UiText.CharacterName(role.DisplayName);
        _create.Enabled = role is not null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _desktopMenu.Dispose();
        base.Dispose(disposing);
    }

    private sealed record RoleChoice(string Id, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }
}
