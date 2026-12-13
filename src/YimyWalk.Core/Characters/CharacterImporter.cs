using System.Text.Json;

namespace YimyWalk.Core.Characters;

public sealed record CharacterImportResult(bool Succeeded, string? RoleId, string? DestinationDirectory, string? Error);

/// <summary>
/// Validates and copies user-provided 3x3 PNG files or character directories
/// into the writable user character directory. Never modifies source files and
/// never copies scripts, binaries, or unknown file types.
/// </summary>
public static class CharacterImporter
{
    public static CharacterImportResult ImportSpriteFile(string pngPath, string destinationRoot, string? preferredRoleId = null)
    {
        if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath))
            return new CharacterImportResult(false, null, null, "找不到指定的 PNG 文件。");
        if (!pngPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            return new CharacterImportResult(false, null, null, "仅支持透明 PNG 文件。");
        if (string.IsNullOrWhiteSpace(destinationRoot))
            return new CharacterImportResult(false, null, null, "目标角色目录无效。");

        var rawId = string.IsNullOrWhiteSpace(preferredRoleId)
            ? Path.GetFileNameWithoutExtension(pngPath)
            : preferredRoleId;
        var roleId = SanitizeRoleId(rawId);
        if (roleId is null)
            return new CharacterImportResult(false, null, null, "无法从文件名生成合法的角色 ID。");

        var stagingRoot = Path.Combine(Path.GetTempPath(), "YimyWalkImport-" + Guid.NewGuid().ToString("N"));
        try
        {
            var stagingRole = Path.Combine(stagingRoot, roleId);
            Directory.CreateDirectory(stagingRole);
            File.Copy(pngPath, Path.Combine(stagingRole, "sprite.png"), overwrite: true);
            using (CharacterLoader.LoadDirectory(stagingRole)) { }

            Directory.CreateDirectory(destinationRoot);
            var targetDir = ResolveUniqueDirectory(destinationRoot, roleId);
            var finalId = new DirectoryInfo(targetDir).Name;
            Directory.CreateDirectory(targetDir);
            File.Copy(Path.Combine(stagingRole, "sprite.png"), Path.Combine(targetDir, "sprite.png"), overwrite: true);
            return new CharacterImportResult(true, finalId, targetDir, null);
        }
        catch (CharacterLoadException ex)
        {
            return new CharacterImportResult(false, null, null, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new CharacterImportResult(false, null, null, ex.Message);
        }
        finally
        {
            try { if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true); } catch { }
        }
    }

    public static CharacterImportResult ImportDirectory(string sourceDirectory, string destinationRoot, string? preferredRoleId = null)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
            return new CharacterImportResult(false, null, null, "找不到指定的角色目录。");
        if (string.IsNullOrWhiteSpace(destinationRoot))
            return new CharacterImportResult(false, null, null, "目标角色目录无效。");

        try
        {
            var fullSource = Path.GetFullPath(sourceDirectory);
            using (CharacterLoader.LoadDirectory(fullSource)) { }

            var rawId = string.IsNullOrWhiteSpace(preferredRoleId)
                ? new DirectoryInfo(fullSource).Name
                : preferredRoleId;
            var roleId = SanitizeRoleId(rawId);
            if (roleId is null)
                return new CharacterImportResult(false, null, null, "角色目录名称无效。");

            Directory.CreateDirectory(destinationRoot);
            var targetDir = ResolveUniqueDirectory(destinationRoot, roleId);
            var finalId = new DirectoryInfo(targetDir).Name;
            Directory.CreateDirectory(targetDir);

            CopyIfExists(fullSource, targetDir, "sprite.png");
            CopyIfExists(fullSource, targetDir, "character.json");
            CopyIfExists(fullSource, targetDir, "dialogue.txt");
            if (ResolveDeclaredActionsFile(fullSource) is { } actionsFile)
                CopyIfExists(fullSource, targetDir, actionsFile);

            return new CharacterImportResult(true, finalId, targetDir, null);
        }
        catch (CharacterLoadException ex)
        {
            return new CharacterImportResult(false, null, null, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new CharacterImportResult(false, null, null, ex.Message);
        }
    }

    internal static string? SanitizeRoleId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim('.');
        if (cleaned.Length > 200) cleaned = cleaned[..200];
        return CharacterLoader.IsValidRoleId(cleaned) ? cleaned : null;
    }

    private static string ResolveUniqueDirectory(string root, string baseRoleId)
    {
        var candidate = Path.Combine(root, baseRoleId);
        if (!Directory.Exists(candidate)) return candidate;
        for (var i = 2; i < 10_000; i++)
        {
            var next = Path.Combine(root, $"{baseRoleId}_{i}");
            if (!Directory.Exists(next)) return next;
        }
        throw new IOException("角色目录重名次数过多。");
    }

    private static void CopyIfExists(string sourceDir, string targetDir, string fileName)
    {
        var source = Path.Combine(sourceDir, fileName);
        if (File.Exists(source))
            File.Copy(source, Path.Combine(targetDir, fileName), overwrite: true);
    }

    private static string? ResolveDeclaredActionsFile(string sourceDirectory)
    {
        var configPath = Path.Combine(sourceDirectory, "character.json");
        if (!File.Exists(configPath)) return null;
        using var stream = File.OpenRead(configPath);
        using var doc = JsonDocument.Parse(stream);
        if (!doc.RootElement.TryGetProperty("actions", out var actions) || actions.ValueKind != JsonValueKind.Object)
            return null;
        var file = actions.TryGetProperty("file", out var fileProp) && fileProp.ValueKind == JsonValueKind.String
            ? fileProp.GetString()
            : "actions.png";
        if (string.IsNullOrWhiteSpace(file) || file.Contains('/') || file.Contains('\\') || file.Contains("..")
            || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            return null;
        return file;
    }
}
