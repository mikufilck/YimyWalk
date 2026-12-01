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
    private Guid? _target;
    private Rectangle _body;
    private Point[] _tail = Array.Empty<Point>();
    private int _radius;

    internal PetContextMenu(AppHost host)
    {
        _host = host;
        AutoSize = false;
        DropShadowEnabled = false;
        LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
        GripStyle = ToolStripGripStyle.Hidden;
        BackColor = UiTheme.Cream;
        Font = UiTheme.BodyFont;
        Renderer = new BubbleMenuRenderer();
        _feed = AddAction("喂食", id => _host.FeedPet(id));
        _feed.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
        _feed.ImageScaling = ToolStripItemImageScaling.None;
        _walk = AddAction("停止走动", ToggleWalk);
        AddAction("详情", _host.ShowPetDetails, "管理这只桌宠");
        AddAction("移除", id => _host.RemovePet(id), "移除这只桌宠").ForeColor = UiTheme.Danger;
    }

    internal void OpenFor(PetWindow window)
    {
        if (Visible) Close();
        var pet = window.Instance;
        _target = pet.InstanceId;
        AccessibleName = UiText.CharacterName(pet.Definition.DisplayName) + "的互动菜单";
        _feed.Enabled = pet.State is PetState.Idle or PetState.Walk;
        _walk.AccessibleName = _walk.Text = pet.BehaviorOverrides.ResolveWalkEnabled(_host.DefaultWalkEnabled)
            ? "停止走动" : "允许走动";

        var foot = new Point((int)MathF.Round(pet.FootPosition.X), (int)MathF.Round(pet.FootPosition.Y));
        var workArea = Screen.FromRectangle(window.Bounds).WorkingArea;
        var position = Arrange(window, foot, workArea);
        Show(position);
    }

    internal void CloseFor(Guid id)
    {
        if (Visible && _target == id) Close();
    }

    private Point Arrange(PetWindow window, Point foot, Rectangle workArea)
    {
        var dpi = window.DeviceDpi;
        int Scale(int value) => (int)MathF.Round(value * dpi / 96f);
        var gap = Scale(5);
        var padding = Scale(8);
        var tail = Scale(8);
        var inset = Scale(2);
        _radius = Scale(18);
        var iconSize = Scale(15);
        if (_feed.Image?.Width != iconSize)
        {
            var oldIcon = _feed.Image;
            _feed.Image = AntdUI.SvgExtend.SvgToBmp(UiMotifs.Icon("bone"), iconSize, iconSize, UiTheme.NavInk);
            oldIcon?.Dispose();
        }
        var width = padding * 2;
        var height = Scale(34) + padding * 2;
        foreach (ToolStripItem item in Items)
        {
            item.Size = new Size(Scale(item == _walk ? 92 : 64), Scale(34));
            item.Margin = new Padding(item == _feed ? 0 : gap, 0, 0, 0);
            width += item.Width + item.Margin.Left;
        }

        _body = new Rectangle(inset, inset, width, height);
        var x = Math.Clamp(foot.X - width / 2, workArea.Left, Math.Max(workArea.Left, workArea.Right - width - inset * 2));
        var y = Math.Max(workArea.Top, foot.Y + gap);
        if (y + height + tail + inset * 2 <= workArea.Bottom)
        {
            _body.Offset(0, tail);
            var point = Math.Clamp(foot.X - x, _radius, width - _radius);
            _tail = new[] { new Point(point - tail, _body.Top + inset), new Point(point, inset), new Point(point + tail, _body.Top + inset) };
        }
        else
        {
            var sideWidth = width + tail + inset * 2;
            y = Math.Max(workArea.Top, Math.Min(foot.Y - height / 2, workArea.Bottom - height - inset * 2));
            var (spriteLeft, spriteRight) = window.OpaqueSpan(y, y + height + inset * 2);
            var toRight = spriteRight + gap + sideWidth <= workArea.Right;
            if (toRight || spriteLeft - gap - sideWidth >= workArea.Left)
            {
                x = toRight ? spriteRight + gap : spriteLeft - gap - sideWidth;
                if (toRight) _body.Offset(tail, 0);
                var edge = toRight ? _body.Left + inset : _body.Right - inset;
                var tipX = toRight ? inset : _body.Right + tail;
                var point = Math.Clamp(foot.Y - y, _radius, height - _radius);
                _tail = new[] { new Point(edge, point - tail), new Point(tipX, point), new Point(edge, point + tail) };
            }
            else
            {
                y = Math.Max(workArea.Top, window.Top - gap - height - tail - inset * 2);
                var point = Math.Clamp(foot.X - x, _radius, width - _radius);
                _tail = new[] { new Point(point - tail, _body.Bottom - inset), new Point(point, _body.Bottom + tail), new Point(point + tail, _body.Bottom - inset) };
            }
        }

        var right = Math.Max(_body.Right, _tail[1].X);
        var bottom = Math.Max(_body.Bottom, _tail[1].Y);
        Size = new Size(right + inset, bottom + inset);
        Padding = new Padding(_body.Left + padding, _body.Top + padding,
            right - _body.Right + inset + padding, bottom - _body.Bottom + inset + padding);
        using var silhouette = UiMotifs.Round(_body, _radius);
        using var pointer = new GraphicsPath();
        pointer.AddPolygon(_tail);
        var region = new Region(silhouette);
        region.Union(pointer);
        Region = region;
        Invalidate();
        return new Point(x, y);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_body.IsEmpty) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var rim = new SolidBrush(UiTheme.Coral);
        using var fill = new SolidBrush(UiTheme.Cream);
        using var inner = UiMotifs.Round(Rectangle.Inflate(_body, -2, -2), _radius - 2);
        g.FillRectangle(rim, e.ClipRectangle);
        var tailBase = new Point((_tail[0].X + _tail[2].X) / 2, (_tail[0].Y + _tail[2].Y) / 2);
        var innerTip = new Point((_tail[1].X * 3 + tailBase.X) / 4, (_tail[1].Y * 3 + tailBase.Y) / 4);
        g.FillPath(fill, inner);
        g.FillPolygon(fill, new[] { _tail[0], innerTip, _tail[2] });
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
            if (Visible) Close();
            if (_target is { } id && _host.FindPet(id) is not null) command(id);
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

    private sealed class BubbleMenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(1, 1, e.Item.Width - 2, e.Item.Height - 2);
            using var pill = UiMotifs.Round(bounds, bounds.Height / 2);
            using var fill = new SolidBrush(e.Item.Selected ? UiTheme.Sidebar : Color.White);
            using var outline = new Pen(e.Item.Selected ? UiTheme.Coral : UiTheme.Border);
            g.FillPath(fill, pill);
            g.DrawPath(outline, pill);
        }
    }
}
