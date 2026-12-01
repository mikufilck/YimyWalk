using System.Drawing.Drawing2D;
using YimyWalk.App.Host;
using YimyWalk.App.Windows;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.UI.Controls;

internal sealed class PetContextMenu : ToolStripDropDown
{
    private readonly AppHost _host;
    private readonly ToolStripButton _feed;
    private readonly ToolStripButton _walk;
    private PetWindow? _target;
    private int _layoutDpi;

    internal PetContextMenu(AppHost host)
    {
        _host = host;
        AutoSize = false;
        AutoClose = false;
        DropShadowEnabled = false;
        LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
        GripStyle = ToolStripGripStyle.Hidden;
        Padding = Padding.Empty;
        Font = UiTheme.BodyFont;
        Renderer = new ButtonRenderer();
        _feed = AddAction(UiText.DropFood, _ => _host.SpawnVirtualFood());
        _feed.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
        _feed.ImageScaling = ToolStripItemImageScaling.None;
        _walk = AddAction("停止走动", ToggleWalk);
        AddAction("详情", _host.ShowPetDetails, "管理这只桌宠");
        AddAction("移除", id => _host.RemovePet(id), "移除这只桌宠").ForeColor = UiTheme.Danger;
        Closed += (_, _) => _target = null;
    }

    internal void ToggleFor(PetWindow window)
    {
        var wasOpen = Visible && _target == window;
        if (Visible) Close();
        if (wasOpen) return;
        _target = window;
        AccessibleName = UiText.CharacterName(window.Instance.Definition.DisplayName) + "的互动菜单";
        RefreshActions(window.Instance);
        Arrange(window.DeviceDpi);
        Show(PositionFor(window));
    }

    internal void CloseFor(Guid id)
    {
        if (Visible && _target?.Instance.InstanceId == id) Close();
    }

    internal void FollowTarget()
    {
        if (!Visible || _target is not { } window) return;
        RefreshActions(window.Instance);
        Arrange(window.DeviceDpi);
        var position = PositionFor(window);
        if (Location != position)
            NativeMethods.SetWindowPos(Handle, IntPtr.Zero, position.X, position.Y, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private void RefreshActions(PetInstance pet)
    {
        var walkLabel = pet.BehaviorOverrides.ResolveWalkEnabled(_host.DefaultWalkEnabled) ? "停止走动" : "允许走动";
        if (_walk.Text != walkLabel) _walk.AccessibleName = _walk.Text = walkLabel;
    }

    private Point PositionFor(PetWindow window)
    {
        var foot = window.Instance.FootPosition;
        var area = Screen.FromRectangle(window.Bounds).WorkingArea;
        var gap = (int)MathF.Round(4 * window.DeviceDpi / 96f);
        return new Point(
            Math.Clamp((int)MathF.Round(foot.X) - Width / 2, area.Left, Math.Max(area.Left, area.Right - Width)),
            Math.Clamp((int)MathF.Round(foot.Y) + gap, area.Top, Math.Max(area.Top, area.Bottom - Height - gap)));
    }

    private void Arrange(int dpi)
    {
        if (dpi == _layoutDpi) return;
        _layoutDpi = dpi;
        int Scale(int value) => (int)MathF.Round(value * dpi / 96f);
        var height = Scale(32);
        var gap = Scale(6);
        var icon = Scale(15);
        var oldIcon = _feed.Image;
        _feed.Image = AntdUI.SvgExtend.SvgToBmp(UiMotifs.Icon("bone"), icon, icon, UiTheme.NavInk);
        oldIcon?.Dispose();
        var x = 0;
        var region = new Region();
        region.MakeEmpty();
        foreach (ToolStripItem item in Items)
        {
            item.Margin = new Padding(item == _feed ? 0 : gap, 0, 0, 0);
            var width = item == _feed ? 106 : item == _walk ? 92 : 64;
            item.Size = new Size(Scale(width), height);
            x += item.Margin.Left;
            using var pill = ButtonShape(new Rectangle(x, 0, item.Width, height));
            region.Union(pill);
            x += item.Width;
        }
        Size = new Size(x, height);
        Region = region;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _feed.Image?.Dispose();
        base.Dispose(disposing);
    }

    private ToolStripButton AddAction(string text, Action<Guid> command, string? accessibleName = null)
    {
        var item = new ToolStripButton(text)
        {
            AutoSize = false, Overflow = ToolStripItemOverflow.Never, ForeColor = UiTheme.Ink,
            AccessibleName = accessibleName ?? text, DisplayStyle = ToolStripItemDisplayStyle.Text
        };
        item.Click += (_, _) =>
        {
            if (_target?.Instance.InstanceId is not { } id) return;
            Close();
            if (_host.FindPet(id) is not null) command(id);
        };
        Items.Add(item);
        return item;
    }

    private void ToggleWalk(Guid id)
    {
        if (_host.FindPet(id) is not { } pet) return;
        var overrides = pet.BehaviorOverrides;
        var mode = overrides.ResolveWalkEnabled(_host.DefaultWalkEnabled)
            ? BooleanOverride.Disabled
            : _host.DefaultWalkEnabled ? BooleanOverride.Inherit : BooleanOverride.Enabled;
        _host.SetPetBehaviorOverrides(id, overrides with { WalkOverride = mode });
    }

    private static GraphicsPath ButtonShape(Rectangle bounds)
        => UiMotifs.Round(Rectangle.Inflate(bounds, -1, -1), bounds.Height / 2f);

    private sealed class ButtonRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pill = ButtonShape(new Rectangle(Point.Empty, e.Item.Size));
            using var fill = new SolidBrush(e.Item.Selected ? UiTheme.Sidebar : Color.White);
            using var outline = new Pen(e.Item.Selected ? UiTheme.Coral : UiTheme.Border);
            g.FillPath(fill, pill);
            g.DrawPath(outline, pill);
        }
    }
}
