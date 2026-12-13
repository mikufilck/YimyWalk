using YimyWalk.Core.Characters;

namespace YimyWalk.Core.Simulation;

public sealed record CommandResult(bool Succeeded, string Message);

public interface ICommandTarget
{
    bool HasRole(string roleId);
    void QueueCreate(string roleId, int count);
    int RemoveByRole(string roleId);
    void ClearPets();
    void PausePets();
    void ResumePets();
    void SpawnVirtualFood();
    void SpawnVirtualToy();
    void SetClickThrough(bool enabled);
    void SetSocialEnabled(bool enabled);
}

/// <summary>
/// Safe, in-process parser and dispatcher for internal slash commands
/// (e.g. /create, /delete-all, /clear, /pause, /resume). Never invokes a shell.
/// </summary>
public static class CommandDispatcher
{
    public const int MaxCreateCount = 500;

    public static CommandResult Execute(string? input, ICommandTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (string.IsNullOrWhiteSpace(input))
            return new CommandResult(false, "请输入指令，例如 /help。");

        var tokens = Tokenize(input.Trim());
        if (tokens.Count == 0)
            return new CommandResult(false, "请输入指令，例如 /help。");

        var verb = tokens[0].ToLowerInvariant();
        if (!verb.StartsWith('/')) verb = "/" + verb;

        switch (verb)
        {
            case "/help":
                return new CommandResult(true, "支持指令：/create <角色ID> [数量]、/delete-all <角色ID>、/clear、/pause、/resume、/feed、/toy、/clickthrough on|off、/social on|off");

            case "/create":
            {
                if (tokens.Count is < 2 or > 3)
                    return new CommandResult(false, "用法：/create <角色ID> [数量]");
                var roleId = tokens[1];
                if (!CharacterLoader.IsValidRoleId(roleId) || !target.HasRole(roleId))
                    return new CommandResult(false, $"未找到角色：{roleId}");
                var count = 1;
                if (tokens.Count == 3 && (!int.TryParse(tokens[2], out count) || count < 1 || count > MaxCreateCount))
                    return new CommandResult(false, $"数量需为 1 到 {MaxCreateCount} 的整数。");
                target.QueueCreate(roleId, count);
                return new CommandResult(true, $"已排队创建 {count} 只 {roleId}。");
            }

            case "/delete-all":
            {
                if (tokens.Count != 2)
                    return new CommandResult(false, "用法：/delete-all <角色ID>");
                var roleId = tokens[1];
                if (!CharacterLoader.IsValidRoleId(roleId))
                    return new CommandResult(false, $"角色 ID 无效：{roleId}");
                var removed = target.RemoveByRole(roleId);
                return new CommandResult(true, $"已移除 {removed} 只 {roleId}。");
            }

            case "/clear":
                if (tokens.Count != 1) return new CommandResult(false, "用法：/clear");
                target.ClearPets();
                return new CommandResult(true, "已清空全部桌宠。");

            case "/pause":
                if (tokens.Count != 1) return new CommandResult(false, "用法：/pause");
                target.PausePets();
                return new CommandResult(true, "已暂停全部桌宠。");

            case "/resume":
                if (tokens.Count != 1) return new CommandResult(false, "用法：/resume");
                target.ResumePets();
                return new CommandResult(true, "已继续全部桌宠。");

            case "/feed":
                if (tokens.Count != 1) return new CommandResult(false, "用法：/feed");
                target.SpawnVirtualFood();
                return new CommandResult(true, "已投放一份食物。");

            case "/toy":
                if (tokens.Count != 1) return new CommandResult(false, "用法：/toy");
                target.SpawnVirtualToy();
                return new CommandResult(true, "已投放一只玩具球。");

            case "/clickthrough":
            {
                if (tokens.Count != 2 || !TryParseToggle(tokens[1], out var enabled))
                    return new CommandResult(false, "用法：/clickthrough on|off");
                target.SetClickThrough(enabled);
                return new CommandResult(true, enabled ? "已开启桌宠完全点击穿透。" : "已关闭桌宠点击穿透。");
            }

            case "/social":
            {
                if (tokens.Count != 2 || !TryParseToggle(tokens[1], out var enabled))
                    return new CommandResult(false, "用法：/social on|off");
                target.SetSocialEnabled(enabled);
                return new CommandResult(true, enabled ? "已开启角色间互动。" : "已关闭角色间互动。");
            }

            default:
                return new CommandResult(false, $"未知指令：{verb}。输入 /help 查看可用指令。");
        }
    }

    private static bool TryParseToggle(string value, out bool enabled)
    {
        switch (value.ToLowerInvariant())
        {
            case "on" or "true" or "1":
                enabled = true;
                return true;
            case "off" or "false" or "0":
                enabled = false;
                return true;
            default:
                enabled = false;
                return false;
        }
    }

    private static List<string> Tokenize(string input)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        foreach (var ch in input)
        {
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (!inQuotes && char.IsWhiteSpace(ch))
            {
                if (current.Length > 0) { tokens.Add(current.ToString()); current.Clear(); }
                continue;
            }
            current.Append(ch);
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        return tokens;
    }
}
