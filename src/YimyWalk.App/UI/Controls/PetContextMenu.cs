using YimyWalk.App.Host;
using YimyWalk.Core.Simulation;

namespace YimyWalk.App.UI.Controls;

internal sealed class PetContextMenu : ContextMenuStrip
{
    private readonly AppHost _host;
    private readonly ToolStripLabel _caption;
    private readonly ToolStripMenuItem _feed;
    private readonly ToolStripMenuItem _walk;
    private Guid? _target;

    internal PetContextMenu(AppHost host)
    {
        _host = host;
        Renderer = new CompanionMenuRenderer();
        Font = UiTheme.BodyFont;
        ForeColor = UiTheme.Ink;
        ShowImageMargin = false;
        Padding = new Padding(6);
        _caption = new ToolStripLabel { Font = UiTheme.SectionFont, ForeColor = UiTheme.NavInk, Margin = new Padding(10, 4, 10, 5) };
        Items.Add(_caption);
        Items.Add(new ToolStripSeparator());
        _feed = AddAction("喂食", id => _host.FeedPet(id));
        _walk = AddAction("停止走动", ToggleWalk);
        AddAction("管理这只桌宠", _host.ShowPetDetails);
        Items.Add(new ToolStripSeparator());
        AddAction("移除这只桌宠", id => _host.RemovePet(id)).ForeColor = UiTheme.Danger;
    }

    internal void OpenFor(PetInstance pet, Point mouse)
    {
        if (Visible) Close();
        _target = pet.InstanceId;
        _caption.Text = UiText.CharacterName(pet.Definition.DisplayName);
        _feed.Enabled = pet.State is PetState.Idle or PetState.Walk;
        _walk.Text = pet.BehaviorOverrides.ResolveWalkEnabled(_host.DefaultWalkEnabled) ? "停止走动" : "允许走动";
        Show(mouse);
    }

    internal void CloseFor(Guid id)
    {
        if (Visible && _target == id) Close();
    }

    private ToolStripMenuItem AddAction(string text, Action<Guid> command)
    {
        var item = new ToolStripMenuItem(text) { Padding = new Padding(10, 4, 10, 4) };
        item.Click += (_, _) =>
        {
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
}
