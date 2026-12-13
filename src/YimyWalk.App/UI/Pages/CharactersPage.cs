using System.Diagnostics;
using YimyWalk.App.Rendering;
using YimyWalk.App.UI.Controls;

namespace YimyWalk.App.UI.Pages;

internal sealed class CharactersPage : ManagerPage
{
    private readonly ThemedListView _characters = new();
    private readonly Label _roleName = UiTheme.CreateBodyLabel();
    private readonly Label _roleId = UiTheme.CreateMutedLabel();
    private readonly Label _reloadStatus = UiTheme.CreateMutedLabel();
    private readonly CharacterFramePreview _preview;
    private readonly AntdUI.Select _previewMode = UiTheme.CreateSelect(154);
    private readonly AntdUI.Button _refresh = UiTheme.CreateButton("刷新角色", icon: "refresh");
    private readonly AntdUI.Button _setDefault = UiTheme.CreateButton("设为默认角色", primary: true);
    private readonly AntdUI.Button _openFolder = UiTheme.CreateButton("打开角色目录");
    private readonly AntdUI.Button _importPng = UiTheme.CreateButton("导入 PNG");
    private readonly AntdUI.Button _importFolder = UiTheme.CreateButton("导入目录");
    private readonly AntdUI.Button _removeRolePets = UiTheme.CreateButton("移除此角色桌宠", danger: true);
    private bool _synchronizing;

    private readonly IPetCommands _pets;
    private readonly IAppQueries _queries;

    public CharactersPage(IPetCommands pets, IAppQueries queries, FrameSurfaceCache cache) : base(ManagerPageId.Characters)
    {
        _pets = pets;
        _queries = queries;
        _preview = new CharacterFramePreview(cache) { Dock = DockStyle.Fill, MinimumSize = new Size(220, 220), BackColor = Color.Transparent };
        _characters.SetColumns(("名称", .4f), ("角色 ID", .4f), ("默认", .2f));

        var layout = CreateRootLayout();
        var heading = AddHeading(layout, "角色");
        _refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        heading.Controls.Add(_refresh);
        heading.SizeChanged += (_, _) => _refresh.Location = new Point(Math.Max(0, heading.Width - _refresh.Width), Math.Max(0, (heading.Height - _refresh.Height) / 2));

        var listCard = UiTheme.CreateCard();
        listCard.SurfaceColor = Color.FromArgb(235, 220, 247);
        _characters.HeaderColor = Color.FromArgb(226, 209, 243);
        _characters.SelectionColor = Color.FromArgb(243, 234, 254);
        listCard.Controls.Add(_characters);

        var detailCard = UiTheme.CreateCard();
        detailCard.SurfaceColor = Color.FromArgb(255, 252, 248);
        detailCard.AutoScroll = true;
        var details = UiLayout.Stack();
        details.BackColor = detailCard.SurfaceColor;
        var actions = UiLayout.Flow();
        _refresh.Click += (_, _) => ReloadCharacters();
        _setDefault.Click += (_, _) =>
        {
            if (_characters.SelectedItems.Count == 0 || _characters.SelectedItems[0].Tag is not RoleChoice role) return;
            _pets.SetSelectedRole(role.Id);
            _reloadStatus.Text = $"默认角色已设为 {role.DisplayName}。";
            RefreshCharacters();
            ShowSelectedRole();
        };
        _previewMode.AccessibleName = "动作预览";
        _previewMode.Items.AddRange(new object[]
        {
            new PreviewChoice(PreviewActionMode.StaticIdle, "原帧静止"),
            new PreviewChoice(PreviewActionMode.IdleLoop, "发呆动画"),
            new PreviewChoice(PreviewActionMode.WalkLoop, "走路动画"),
            new PreviewChoice(PreviewActionMode.JumpLoop, "跳跃动画")
        });
        _previewMode.SelectedIndex = 0;
        _previewMode.SelectedIndexChanged += (_, _) =>
        {
            if (_previewMode.SelectedValue is PreviewChoice choice)
                _preview.SetActionMode(choice.Mode);
        };
        _openFolder.Click += (_, _) => OpenUserCharacterFolder();
        _importPng.Click += (_, _) => ImportSpritePng();
        _importFolder.Click += (_, _) => ImportCharacterFolder();
        _removeRolePets.Click += (_, _) =>
        {
            if (_characters.SelectedItems.Count == 0 || _characters.SelectedItems[0].Tag is not RoleChoice role) return;
            var removed = _pets.RemovePetsByRole(role.Id);
            _reloadStatus.Text = removed > 0 ? $"已移除 {removed} 只 {role.DisplayName}。" : $"桌面上没有 {role.DisplayName}。";
        };
        actions.Controls.AddRange(new Control[] { _setDefault, _previewMode, _openFolder, _importPng, _importFolder, _removeRolePets });
        var previewRow = new AlbumPhoto();
        previewRow.Controls.Add(_preview);
        _roleName.Font = UiTheme.TitleFont;
        UiLayout.AddRow(details, _roleName);
        UiLayout.AddRow(details, _roleId);
        UiLayout.AddRow(details, previewRow);
        UiLayout.AddRow(details, actions);
        UiLayout.AddRow(details, _reloadStatus);
        detailCard.Controls.Add(details);
        UiLayout.ListDetail(layout, listCard, detailCard);
        details.SizeChanged += (_, _) =>
        {
            foreach (var label in new[] { _roleName, _roleId, _reloadStatus })
                label.MaximumSize = new Size(Math.Max(1, details.Width - 8), 0);
        };

        _characters.SelectedIndexChanged += (_, _) =>
        {
            if (_synchronizing) return;
            ShowSelectedRole();
        };
    }

    private sealed class AlbumPhoto : Panel
    {
        internal AlbumPhoto()
        {
            Height = LogicalToDeviceUnits(274);
            Padding = new Padding(12, 9, 12, 12);
            Margin = new Padding(0, 10, 0, 10);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            var s = DeviceDpi / 96f;
            var bounds = RectangleF.Inflate(ClientRectangle, -3 * s, -3 * s);
            if (bounds.Width < 24 * s || bounds.Height < 24 * s) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var wash = new System.Drawing.Drawing2D.LinearGradientBrush(bounds, Color.FromArgb(238, 226, 250), Color.FromArgb(252, 229, 235), 45f);
            using var frame = new Pen(Color.FromArgb(153, 112, 179), 1.2f * s);
            g.FillRectangle(wash, bounds);
            g.DrawRectangle(frame, bounds.X, bounds.Y, bounds.Width, bounds.Height);
            using var corners = new SolidBrush(Color.FromArgb(172, 132, 191));
            var tip = 18 * s;
            foreach (var (x, y, dx, dy) in new[]
            {
                (bounds.Left, bounds.Top, tip, tip), (bounds.Right, bounds.Top, -tip, tip),
                (bounds.Left, bounds.Bottom, tip, -tip), (bounds.Right, bounds.Bottom, -tip, -tip)
            })
                g.FillPolygon(corners, new[] { new PointF(x, y), new PointF(x + dx, y), new PointF(x, y + dy) });
            JournalDecor.Accent(g, JournalAccent.Film, new RectangleF(bounds.Left + 26 * s, bounds.Bottom - 68 * s, 47 * s, 47 * s),
                Color.FromArgb(214, 182, 235), -14);
            JournalDecor.Accent(g, JournalAccent.Sparkle, new RectangleF(bounds.Right - 65 * s, bounds.Top + 17 * s, 37 * s, 37 * s),
                Color.FromArgb(248, 210, 180), 10);
        }
    }

    public override string PageTitle => "角色";

    public override void RefreshFromHost()
    {
        if (NeedsCharacterRefresh()) RefreshCharacters();
        ShowSelectedRole();
    }

    public void RefreshCharacters()
    {
        var previewed = (_characters.SelectedItems.Cast<ListViewItem>().FirstOrDefault()?.Tag as RoleChoice)?.Id;
        var topId = (_characters.TopItem?.Tag as RoleChoice)?.Id;
        _synchronizing = true;
        try
        {
            var current = _queries.SelectedRoleId;
            _characters.BeginUpdate();
            try
            {
                _characters.Items.Clear();
                foreach (var definition in _queries.CharacterDefinitions.Values
                    .OrderByDescending(definition => definition.Id.Equals(current, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(definition => definition.Id, StringComparer.OrdinalIgnoreCase))
                {
                    var choice = new RoleChoice(definition.Id, UiText.CharacterName(definition.DisplayName));
                    var row = new ListViewItem(choice.DisplayName) { Tag = choice };
                    row.SubItems.Add(choice.Id);
                    row.SubItems.Add(choice.Id.Equals(current, StringComparison.OrdinalIgnoreCase) ? "当前" : string.Empty);
                    _characters.Items.Add(row);
                }
                var selected = FindRow(previewed) ?? FindRow(current);
                if (selected is not null) selected.Selected = true;
                else if (_characters.Items.Count > 0) _characters.Items[0].Selected = true;
            }
            finally { _characters.EndUpdate(); }
            if (FindRow(topId) is { } topRow) _characters.TopItem = topRow;
        }
        finally { _synchronizing = false; }
        ShowSelectedRole();
    }

    private ListViewItem? FindRow(string? id) => id is null ? null : _characters.Items.Cast<ListViewItem>()
        .FirstOrDefault(item => item.Tag is RoleChoice role && role.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public void SetReloadStatus(int loadedCount, int failureCount)
        => _reloadStatus.Text = failureCount == 0
            ? $"已加载 {loadedCount} 个角色。"
            : $"已保留可用角色；{failureCount} 个刷新失败。";

    private void ReloadCharacters()
    {
        try
        {
            var failures = _pets.ReloadCharacters();
            SetReloadStatus(_queries.CharacterDefinitions.Count, failures.Count);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            _reloadStatus.Text = $"刷新失败：{exception.Message}";
        }
    }

    private void ShowSelectedRole()
    {
        var role = _characters.SelectedItems.Count > 0 ? _characters.SelectedItems[0].Tag as RoleChoice : null;
        if (role is null || !_queries.CharacterDefinitions.TryGetValue(role.Id, out var definition))
        {
            _roleName.Text = "没有可用角色";
            _roleId.Text = string.Empty;
            _setDefault.Enabled = false;
            _removeRolePets.Enabled = false;
            _preview.ShowIdleFrame(null);
            return;
        }

        _roleName.Text = UiText.CharacterName(definition.DisplayName);
        _roleId.Text = $"角色 ID：{definition.Id}";
        var isDefault = definition.Id.Equals(_queries.SelectedRoleId, StringComparison.OrdinalIgnoreCase);
        _setDefault.Text = isDefault ? "当前默认" : "设为默认角色";
        _setDefault.Enabled = !isDefault;
        _removeRolePets.Enabled = true;
        _preview.ShowIdleFrame(definition);
    }

    private void OpenUserCharacterFolder()
    {
        try
        {
            var dir = _queries.UserCharacterRoot;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            _reloadStatus.Text = "已打开用户角色目录。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _reloadStatus.Text = $"无法打开目录：{ex.Message}";
        }
    }

    private void ImportSpritePng()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择 3×3 透明 PNG 精灵图",
            Filter = "透明 PNG 图片 (*.png)|*.png",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        var result = _pets.ImportCharacterFile(dialog.FileName);
        _reloadStatus.Text = result.Succeeded ? $"已导入角色 {result.RoleId}。" : $"导入失败：{result.Error}";
        if (result.Succeeded) RefreshCharacters();
    }

    private void ImportCharacterFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择包含 sprite.png 的角色目录",
            UseDescriptionForTitle = true
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        var result = _pets.ImportCharacterDirectory(dialog.SelectedPath);
        _reloadStatus.Text = result.Succeeded ? $"已导入角色 {result.RoleId}。" : $"导入失败：{result.Error}";
        if (result.Succeeded) RefreshCharacters();
    }

    private bool NeedsCharacterRefresh()
    {
        if (_characters.Items.Count != _queries.CharacterDefinitions.Count) return true;
        return _characters.Items.Cast<ListViewItem>().Any(item => item.Tag is not RoleChoice role
            || !_queries.CharacterDefinitions.TryGetValue(role.Id, out var definition)
            || role.DisplayName != UiText.CharacterName(definition.DisplayName)
            || item.SubItems[2].Text != (role.Id.Equals(_queries.SelectedRoleId, StringComparison.OrdinalIgnoreCase) ? "当前" : string.Empty));
    }

    private sealed record RoleChoice(string Id, string DisplayName);
    private sealed record PreviewChoice(PreviewActionMode Mode, string Label) { public override string ToString() => Label; }
}
