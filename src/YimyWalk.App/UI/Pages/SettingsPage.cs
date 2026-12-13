using YimyWalk.App.Settings;
using YimyWalk.App.UI.Controls;

namespace YimyWalk.App.UI.Pages;

internal sealed class SettingsPage : ManagerPage
{
    private readonly AntdUI.InputNumber _scale = UiTheme.CreateInputNumber(0.1m, 8m, 0.1m, 1, 120);
    private readonly AntdUI.Select _display = UiTheme.CreateSelect(218);
    private readonly AntdUI.Switch _landing = UiTheme.CreateSwitch();
    private readonly AntdUI.Switch _fullscreen = UiTheme.CreateSwitch();
    private readonly AntdUI.Switch _clickThrough = UiTheme.CreateSwitch();
    private readonly TextBox _commandInput = new()
    {
        AccessibleName = "内部指令",
        Font = UiTheme.BodyFont,
        PlaceholderText = "输入指令，如 /help、/toy、/create slime 5",
        BorderStyle = BorderStyle.FixedSingle,
        Width = 260
    };
    private readonly AntdUI.Button _runCommand = UiTheme.CreateButton("执行");
    private readonly Label _commandFeedback = UiTheme.CreateMutedLabel();
    private readonly Label _status = UiTheme.CreateMutedLabel();
    private readonly Label _diagnostic = UiTheme.CreateMutedLabel();
    private readonly AntdUI.Button _retry = UiTheme.CreateButton("重试保存");
    private bool _syncing;

    private readonly ISettingsCommands _settings;
    private readonly ISceneCommands _scene;
    private readonly IAppQueries _queries;

    public SettingsPage(ISettingsCommands settings, ISceneCommands scene, IAppQueries queries) : base(ManagerPageId.Settings)
    {
        _settings = settings;
        _scene = scene;
        _queries = queries;
        var layout = CreateRootLayout();
        AddHeading(layout, "设置");
        var display = new SettingRows(228);
        display.Add("桌宠缩放", "范围 0.1–8.0，修改后立即生效。", _scale);
        display.Add("默认显示器", "用于放置新创建的桌宠。", _display);
        display.Add("窗口顶部落脚", "允许桌宠停在可见窗口的上边缘。", _landing);
        display.Add("全屏时自动收起桌宠", "退出全屏后恢复显示。", _fullscreen);
        display.Add("桌宠点击穿透", "开启后鼠标直接穿透桌宠，可在托盘恢复。", _clickThrough);
        var commandBar = UiLayout.Flow();
        commandBar.Margin = new Padding(0, 10, 0, 0);
        var commandLabel = UiTheme.CreateBodyLabel("快捷指令");
        commandLabel.Margin = new Padding(0, 8, 10, 0);
        _commandInput.Margin = new Padding(0, 5, 8, 0);
        _runCommand.Margin = new Padding(0, 0, 0, 0);
        commandBar.Controls.AddRange(new Control[] { commandLabel, _commandInput, _runCommand });
        var note = UiLayout.Stack();
        AddRow(note, display);
        AddRow(note, commandBar);
        _commandFeedback.Visible = false;
        _commandFeedback.Margin = new Padding(0, 8, 0, 0);
        AddRow(note, _commandFeedback);
        _status.Margin = new Padding(0, 14, 0, 6);
        AddRow(note, _status); AddRow(note, _diagnostic); AddRow(note, _retry);
        note.SizeChanged += (_, _) =>
        {
            var width = Math.Max(1, note.ClientSize.Width - 8);
            _status.MaximumSize = new Size(width, 0);
            _diagnostic.MaximumSize = new Size(width, 0);
            _commandFeedback.MaximumSize = new Size(width, 0);
        };
        var spread = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Margin = Padding.Empty
        };
        spread.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 73));
        spread.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
        spread.Controls.Add(new JournalNote(note, Color.FromArgb(254, 255, 253), Color.FromArgb(145, 203, 210), -6), 0, 0);
        spread.Controls.Add(new SettingsSketch(), 1, 0);
        AddRow(layout, spread);
        _retry.Click += (_, _) => _settings.RetrySettingsSave();
        _scale.ValueChanged += (_, _) => { if (!_syncing) _settings.GlobalScale = (float)_scale.Value; };
        _display.SelectedIndexChanged += (_, _) =>
        {
            if (!_syncing && _display.SelectedValue is DisplayChoice choice) _settings.SetPreferredDisplay(choice.Id);
        };
        _landing.CheckedChanged += (_, _) => { if (!_syncing) _settings.WindowLandingEnabled = _landing.Checked; };
        _fullscreen.CheckedChanged += (_, _) => { if (!_syncing) _settings.HideInFullscreen = _fullscreen.Checked; };
        _clickThrough.CheckedChanged += (_, _) => { if (!_syncing) _settings.ClickThroughEnabled = _clickThrough.Checked; };
        _runCommand.Click += (_, _) => RunCommand();
        _commandInput.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            RunCommand();
        };
    }

    private void RunCommand()
    {
        var result = _scene.ExecuteCommand(_commandInput.Text);
        _commandFeedback.Text = result.Message;
        _commandFeedback.Visible = _commandFeedback.Text.Length > 0;
        if (result.Succeeded) _commandInput.Clear();
    }

    private sealed class SettingsSketch : Panel
    {
        internal SettingsSketch()
        {
            Dock = DockStyle.Top;
            Height = LogicalToDeviceUnits(235);
            Margin = new Padding(19, 37, 0, 0);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (Width < 40 || Height < 50) return;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var s = DeviceDpi / 96f;
            using var graph = new Pen(Color.FromArgb(159, 204, 210), s);
            using var ink = new Pen(Color.FromArgb(96, 151, 162), 2 * s)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round
            };
            for (var x = 8 * s; x < Width; x += 12 * s)
                g.DrawLine(graph, x, 0, x, Height - 6 * s);
            for (var y = 5 * s; y < Height; y += 12 * s)
                g.DrawLine(graph, 0, y, Width - 4 * s, y);
            var monitor = new RectangleF(Width * .15f, Height * .22f, Width * .7f, Height * .42f);
            using var face = UiMotifs.Round(monitor, 8 * s);
            using var wash = new SolidBrush(Color.FromArgb(241, 250, 251));
            g.FillPath(wash, face);
            g.DrawPath(ink, face);
            g.DrawLine(ink, Width * .5f, monitor.Bottom, Width * .5f, monitor.Bottom + 16 * s);
            g.DrawLine(ink, Width * .32f, monitor.Bottom + 17 * s, Width * .68f, monitor.Bottom + 17 * s);
            var paw = Math.Min(monitor.Width * .40f, monitor.Height * .72f);
            UiMotifs.Paw(g, new RectangleF((Width - paw) / 2, monitor.Y + (monitor.Height - paw) / 2, paw, paw), graph.Color);
            JournalDecor.Accent(g, JournalAccent.Paperclip, new RectangleF(18 * s, 6 * s, 34 * s, 34 * s),
                Color.FromArgb(186, 156, 202), -23);
            JournalDecor.Accent(g, JournalAccent.Gear, new RectangleF(Width - 57 * s, Height - 58 * s, 45 * s, 45 * s),
                Color.FromArgb(164, 212, 216), 8);
        }
    }
    public override string PageTitle => "设置";
    public override void RefreshFromHost()
    {
        _syncing = true;
        try
        {
            _scale.Value = (decimal)_settings.GlobalScale; _landing.Checked = _settings.WindowLandingEnabled;
            _fullscreen.Checked = _settings.HideInFullscreen;
            _clickThrough.Checked = _settings.ClickThroughEnabled;
            RefreshDisplaysIfNeeded();
            RefreshStatus($"设置：{UiText.SaveStateLabel(_queries.SettingsSaveState)}");
            var load = _queries.SettingsLoad.Diagnostic;
            var firstRun = load == "主设置文件：文件不存在；备份设置文件：文件不存在" || load == "设置文件不存在，已使用默认值";
            _diagnostic.Text = _queries.SettingsSaveError is { Length: > 0 } error ? $"保存失败：{error}"
                : firstRun || string.IsNullOrWhiteSpace(load) ? ""
                : _queries.SettingsLoad.UsedBackup ? $"已从备份恢复设置。{load}" : load;
            _diagnostic.Visible = _diagnostic.Text.Length > 0;
        }
        finally { _syncing = false; }
    }
    public void RefreshStatus(string status)
    {
        _status.Text = status;
        _retry.Enabled = _retry.Visible = _queries.SettingsSaveState == SettingsSaveState.Failed;
    }
    private void RefreshDisplaysIfNeeded()
    {
        var expected = new[] { (string?)null }.Concat(_queries.Displays.Select(d => (string?)d.Id.Value)).ToArray();
        if (!expected.SequenceEqual(_display.Items.Cast<DisplayChoice>().Select(c => c.Id), StringComparer.OrdinalIgnoreCase))
        {
            _display.Items.Clear(); _display.Items.Add(new DisplayChoice(null, "跟随系统"));
            foreach (var display in _queries.Displays)
                _display.Items.Add(new DisplayChoice(display.Id.Value, $"{display.Id.Value} {(display.IsPrimary ? "（主显示器）" : "")}"));
        }
        for (var i = 0; i < _display.Items.Count; i++)
            if (_display.Items[i] is DisplayChoice c && string.Equals(c.Id, _queries.PreferredDisplayId, StringComparison.OrdinalIgnoreCase))
            { _display.SelectedIndex = i; return; }
        if (_display.Items.Count > 0) _display.SelectedIndex = 0;
    }
    private sealed record DisplayChoice(string? Id, string Label) { public override string ToString() => Label; }
}
