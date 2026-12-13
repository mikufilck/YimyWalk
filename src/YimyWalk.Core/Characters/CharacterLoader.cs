using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using YimyWalk.Core.Imaging;

namespace YimyWalk.Core.Characters;

public static class CharacterLoader
{
    public const int MaxDimension = 2048;
    public const long MaxPixels = 16_777_216;
    public const long MaxSpriteFileBytes = 32 * 1024 * 1024;
    public const float MinScale = 0.1f;
    public const float MaxScale = 8f;
    public const int MaxRenderedFrameDimension = 1024;
    public const float MaxWalkSpeed = YimyWalk.Core.Simulation.PetLimits.MaxWalkSpeed;
    public const float MaxJumpSpeed = 5_000f;
    public const float MaxGravity = 20_000f;
    public const float MaxFallSpeed = 5_000f;
    public const float MaxAnimationFps = 60f;
    public const float MaxBehaviorSeconds = 86_400f;
    public const long MaxDialogueFileBytes = 256 * 1024;
    public const int MaxDialogueLines = 1_000;
    public const int MaxDialogueLineLength = 500;

    internal static bool IsValidRoleId(string? id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= 255
            && id is not ("." or "..") && id.AsSpan().IndexOfAny('/', '\\', '\0') < 0;

    public static CharacterDefinition LoadDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new CharacterLoadException(directory ?? string.Empty, "directory is empty");

        var fullDirectory = Path.GetFullPath(directory);
        if (!Directory.Exists(fullDirectory))
            throw new CharacterLoadException(fullDirectory, "directory does not exist");

        var id = new DirectoryInfo(fullDirectory).Name;
        if (!IsValidRoleId(id))
            throw new CharacterLoadException(fullDirectory, "directory name must be a valid role id");
        var spritePath = Path.Combine(fullDirectory, "sprite.png");
        if (!File.Exists(spritePath))
            throw new CharacterLoadException(fullDirectory, "sprite.png is missing");

        try
        {
            var header = ReadPngHeader(spritePath, fullDirectory);
            ValidateDimensions(header.Width, header.Height, fullDirectory);

            using var image = PngImage.Load(spritePath);
            if (image.Width != header.Width || image.Height != header.Height)
                throw new CharacterLoadException(fullDirectory, "sprite dimensions changed while loading");
            ValidatePixels(image, fullDirectory);

            var cellWidth = image.Width / 3;
            var cellHeight = image.Height / 3;
            var frames = ExtractFrames(image, cellWidth, cellHeight);
            var config = ReadConfig(fullDirectory, id, cellWidth, cellHeight);
            var dialogue = ReadDialogue(fullDirectory);

            return new CharacterDefinition
            {
                Id = id,
                DisplayName = config.DisplayName,
                CellWidth = cellWidth,
                CellHeight = cellHeight,
                Scale = config.Scale,
                Anchor = config.Anchor,
                Frames = frames,
                Actions = config.Actions,
                Movement = config.Movement,
                Defaults = config.Defaults,
                Dialogue = dialogue,
                Animation = config.Animation,
                Sampling = config.Sampling
            };
        }
        catch (CharacterLoadException)
        {
            throw;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or InvalidDataException or JsonException or ArgumentException
            or NotSupportedException or EndOfStreamException or OverflowException
            or UnauthorizedAccessException or System.Security.SecurityException)
        {
            throw new CharacterLoadException(fullDirectory, ex.Message, ex);
        }
    }

    private static PngHeader ReadPngHeader(string path, string directory)
    {
        var file = new FileInfo(path);
        if (file.Length <= 0 || file.Length > MaxSpriteFileBytes)
            throw new CharacterLoadException(directory, $"sprite file exceeds {MaxSpriteFileBytes} bytes");

        using var stream = File.OpenRead(path);
        Span<byte> fixedHeader = stackalloc byte[33];
        ReadExactly(stream, fixedHeader);
        ReadOnlySpan<byte> signature = stackalloc byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        if (!fixedHeader[..8].SequenceEqual(signature)
            || BinaryPrimitives.ReadUInt32BigEndian(fixedHeader[8..12]) != 13
            || !fixedHeader[12..16].SequenceEqual("IHDR"u8))
            throw new CharacterLoadException(directory, "sprite.png is not a valid PNG");

        var width = BinaryPrimitives.ReadUInt32BigEndian(fixedHeader[16..20]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(fixedHeader[20..24]);
        if (width == 0 || height == 0 || width > int.MaxValue || height > int.MaxValue)
            throw new CharacterLoadException(directory, "sprite dimensions are invalid");

        var colorType = fixedHeader[25];
        var hasAlpha = colorType is 4 or 6;
        var hasPaletteTransparency = false;
        var chunkHeader = new byte[8];
        while (stream.Position + 12 <= stream.Length)
        {
            ReadExactly(stream, chunkHeader);
            var length = BinaryPrimitives.ReadUInt32BigEndian(chunkHeader[..4]);
            var type = chunkHeader.AsSpan(4, 4);
            if (length > stream.Length - stream.Position - 4)
                break;
            if (type.SequenceEqual("tRNS"u8))
                hasPaletteTransparency = true;
            stream.Seek(length + 4, SeekOrigin.Current);
            if (type.SequenceEqual("IDAT"u8))
                break;
        }

        if (colorType == 3)
            hasAlpha = hasPaletteTransparency;
        if (!hasAlpha)
            throw new CharacterLoadException(directory, "sprite.png must include an alpha channel");

        return new PngHeader((int)width, (int)height);
    }

    private static void ReadExactly(Stream stream, Span<byte> destination)
    {
        var offset = 0;
        while (offset < destination.Length)
        {
            var read = stream.Read(destination[offset..]);
            if (read == 0)
                throw new EndOfStreamException("PNG header is truncated");
            offset += read;
        }
    }

    private static void ValidateDimensions(int width, int height, string directory)
    {
        if (width <= 0 || height <= 0 || width % 3 != 0 || height % 3 != 0)
            throw new CharacterLoadException(directory, $"sprite dimensions {width}x{height} must be positive and divisible by 3");
        if (width > MaxDimension || height > MaxDimension || (long)width * height > MaxPixels)
            throw new CharacterLoadException(directory, $"sprite dimensions exceed {MaxDimension}px or {MaxPixels} pixels");
    }

    private static void ValidatePixels(PngImage image, string directory)
    {
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
            if (image[x, y].A != 0)
                return;
        throw new CharacterLoadException(directory, "sprite is fully transparent");
    }

    private static IReadOnlyList<CharacterFrame> ExtractFrames(PngImage image, int cellWidth, int cellHeight)
    {
        var frames = new List<CharacterFrame>(9);
        for (var index = 0; index < 9; index++)
        {
            var cellX = (index % 3) * cellWidth;
            var cellY = (index / 3) * cellHeight;
            var rgba = new byte[cellWidth * cellHeight * 4];
            var offset = 0;
            for (var y = 0; y < cellHeight; y++)
            for (var x = 0; x < cellWidth; x++)
            {
                var pixel = image[cellX + x, cellY + y];
                rgba[offset++] = pixel.R;
                rgba[offset++] = pixel.G;
                rgba[offset++] = pixel.B;
                rgba[offset++] = pixel.A;
            }

            var kind = index switch
            {
                <= 2 => FrameKind.Idle,
                <= 5 => FrameKind.WalkRight,
                6 => FrameKind.Jump,
                7 => FrameKind.Apex,
                _ => FrameKind.Fall
            };
            frames.Add(new CharacterFrame(index, cellWidth, cellHeight, rgba, kind));
        }
        return frames.AsReadOnly();
    }

    private static CharacterConfig ReadConfig(string directory, string id, int cellWidth, int cellHeight)
    {
        var defaults = new CharacterConfig(
            id,
            1f,
            new Anchor(cellWidth * 0.5f, cellHeight * 0.9f),
            new CharacterMovement(60f, 450f, 1500f, 1500f),
            new CharacterDefaults(5f, 35f, 45f, 0.01f, 3f, 20f),
            new CharacterAnimation(3f, 8f), SpriteSampling.Nearest,
            new Dictionary<string, CharacterActionClip>(StringComparer.OrdinalIgnoreCase));

        var path = Path.Combine(directory, "character.json");
        if (!File.Exists(path))
            return defaults;
        if (new FileInfo(path).Length > 64 * 1024)
            throw new CharacterLoadException(directory, "character.json exceeds 65536 bytes");

        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new CharacterLoadException(directory, "character.json root must be an object");

        if (root.TryGetProperty("schemaVersion", out var schema))
        {
            if (schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out var version) || version != 1)
                throw new CharacterLoadException(directory, "character.json schemaVersion must be 1");
        }

        var displayName = ReadString(root, "displayName", directory) ?? defaults.DisplayName;
        if (displayName.Length > 100 || string.IsNullOrWhiteSpace(displayName))
            throw new CharacterLoadException(directory, "displayName must be 1 to 100 characters");

        var scale = ReadFinite(root, "scale", directory) ?? defaults.Scale;
        EnsureRange(scale, MinScale, MaxScale, "scale", directory);
        if (cellWidth * scale > MaxRenderedFrameDimension || cellHeight * scale > MaxRenderedFrameDimension)
            throw new CharacterLoadException(directory, $"scale renders a frame larger than {MaxRenderedFrameDimension}px");

        var anchor = defaults.Anchor;
        if (root.TryGetProperty("anchor", out var anchorElement))
        {
            EnsureObject(anchorElement, "anchor", directory);
            var x = ReadFinite(anchorElement, "x", directory) ?? 0.5f;
            var y = ReadFinite(anchorElement, "y", directory) ?? 0.9f;
            EnsureRange(x, 0f, 1f, "anchor.x", directory);
            EnsureRange(y, 0f, 1f, "anchor.y", directory);
            anchor = new Anchor(cellWidth * x, cellHeight * y);
        }

        var movement = defaults.Movement;
        if (root.TryGetProperty("movement", out var movementElement))
        {
            EnsureObject(movementElement, "movement", directory);
            movement = new CharacterMovement(
                ReadBoundedPositive(movementElement, "walkSpeed", 0f, MaxWalkSpeed, directory) ?? movement.WalkSpeed,
                ReadBoundedPositive(movementElement, "jumpSpeed", 0f, MaxJumpSpeed, directory) ?? movement.JumpSpeed,
                ReadBoundedPositive(movementElement, "gravity", 0f, MaxGravity, directory) ?? movement.Gravity,
                ReadBoundedPositive(movementElement, "maxFallSpeed", 0f, MaxFallSpeed, directory) ?? movement.MaxFallSpeed);
        }

        var animation = defaults.Animation;
        if (root.TryGetProperty("animation", out var animationElement))
        {
            EnsureObject(animationElement, "animation", directory);
            animation = new CharacterAnimation(
                ReadBoundedPositive(animationElement, "idleFps", 0f, MaxAnimationFps, directory) ?? animation.IdleFps,
                ReadBoundedPositive(animationElement, "walkFps", 0f, MaxAnimationFps, directory) ?? animation.WalkFps);
            if (ReadFrameSequence(animationElement, "idleFrames", 0, 2, directory) is { } idleFrames)
                animation = animation with { IdleFrames = idleFrames };
            if (ReadFrameSequence(animationElement, "walkFrames", 3, 5, directory) is { } walkFrames)
                animation = animation with { WalkFrames = walkFrames };
            if (ReadFrameSequence(animationElement, "eatFrames", 0, 8, directory) is { } eatFrames)
                animation = animation with { EatFrames = eatFrames };
            if (ReadBoundedPositive(animationElement, "eatFps", 0f, MaxAnimationFps, directory) is { } eatFps)
                animation = animation with { EatFps = eatFps };
            animation = animation with { WalkStridePixels = ReadBoundedPositive(animationElement,
                "walkStridePixels", 0, MaxDimension * 4, directory) };
        }

        var sampling = defaults.Sampling;
        if (root.TryGetProperty("rendering", out var rendering))
        {
            EnsureObject(rendering, "rendering", directory);
            sampling = ReadString(rendering, "sampling", directory) switch
            {
                null or "nearest" => SpriteSampling.Nearest,
                "smooth" => SpriteSampling.Smooth,
                _ => throw new CharacterLoadException(directory, "rendering.sampling must be nearest or smooth")
            };
        }

        var characterDefaults = defaults.Defaults;
        if (root.TryGetProperty("behavior", out var behaviorElement))
        {
            EnsureObject(behaviorElement, "behavior", directory);
            var idleMin = ReadBoundedPositive(behaviorElement, "idleSecondsMin", 0f, MaxBehaviorSeconds, directory) ?? characterDefaults.IdleSecondsMin;
            var idleMax = ReadBoundedPositive(behaviorElement, "idleSecondsMax", 0f, MaxBehaviorSeconds, directory) ?? characterDefaults.IdleSecondsMax;
            var cooldown = ReadBoundedPositive(behaviorElement, "speechCooldownSeconds", 0f, MaxBehaviorSeconds, directory) ?? characterDefaults.SpeechCooldownSeconds;
            var hunger = ReadFinite(behaviorElement, "hungerIncreasePerMinute", directory) ?? characterDefaults.HungerIncreasePerMinute;
            var walkMin = ReadBoundedPositive(behaviorElement, "walkSecondsMin", 0f, MaxBehaviorSeconds, directory) ?? characterDefaults.WalkSecondsMin;
            var walkMax = ReadBoundedPositive(behaviorElement, "walkSecondsMax", 0f, MaxBehaviorSeconds, directory) ?? characterDefaults.WalkSecondsMax;
            if (hunger is < 0 or > 1)
                throw new CharacterLoadException(directory, "hungerIncreasePerMinute must be between 0 and 1");
            if (idleMax < idleMin)
                throw new CharacterLoadException(directory, "idleSecondsMax must be at least idleSecondsMin");
            if (walkMax < walkMin)
                throw new CharacterLoadException(directory, "walkSecondsMax must be at least walkSecondsMin");
            characterDefaults = new CharacterDefaults(idleMin, idleMax, cooldown, hunger, walkMin, walkMax);
        }

        var actions = defaults.Actions;
        if (root.TryGetProperty("actions", out var actionsElement))
            actions = ReadActions(actionsElement, directory, scale);

        return new CharacterConfig(displayName, scale, anchor, movement, characterDefaults, animation, sampling, actions);
    }

    private static IReadOnlyDictionary<string, CharacterActionClip> ReadActions(JsonElement actionsElement, string directory, float scale)
    {
        EnsureObject(actionsElement, "actions", directory);
        var fileName = ReadString(actionsElement, "file", directory) ?? "actions.png";
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains('/') || fileName.Contains('\\') || fileName.Contains("..")
            || !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new CharacterLoadException(directory, "actions.file must be a PNG filename inside the character directory");
        var actionCellWidth = ReadPositiveInt(actionsElement, "cellWidth", MaxDimension, directory);
        var actionCellHeight = ReadPositiveInt(actionsElement, "cellHeight", MaxDimension, directory);
        if (actionCellWidth * scale > MaxRenderedFrameDimension || actionCellHeight * scale > MaxRenderedFrameDimension)
            throw new CharacterLoadException(directory, $"actions cell size with scale exceeds {MaxRenderedFrameDimension}px");
        if (!actionsElement.TryGetProperty("clips", out var clipsElement) || clipsElement.ValueKind != JsonValueKind.Object)
            throw new CharacterLoadException(directory, "actions.clips must be an object");

        var sheetPath = Path.Combine(directory, fileName);
        if (!File.Exists(sheetPath))
            throw new CharacterLoadException(directory, $"actions sheet '{fileName}' is missing");
        var header = ReadPngHeader(sheetPath, directory);
        if (header.Width <= 0 || header.Height <= 0 || header.Width > MaxDimension || header.Height > MaxDimension || (long)header.Width * header.Height > MaxPixels)
            throw new CharacterLoadException(directory, $"actions sheet dimensions exceed {MaxDimension}px or {MaxPixels} pixels");
        if (header.Width % actionCellWidth != 0 || header.Height % actionCellHeight != 0)
            throw new CharacterLoadException(directory, $"actions sheet {header.Width}x{header.Height} is not divisible by cell {actionCellWidth}x{actionCellHeight}");

        using var image = PngImage.Load(sheetPath);
        if (image.Width != header.Width || image.Height != header.Height)
            throw new CharacterLoadException(directory, "actions sheet dimensions changed while loading");
        ValidatePixels(image, directory);

        var cols = image.Width / actionCellWidth;
        var rows = image.Height / actionCellHeight;
        var cellCount = cols * rows;
        var cellCache = new Dictionary<int, CharacterFrame>();
        var clips = new Dictionary<string, CharacterActionClip>(StringComparer.OrdinalIgnoreCase);

        foreach (var clipProperty in clipsElement.EnumerateObject())
        {
            var clipName = clipProperty.Name.Trim();
            if (clipName.Length is 0 or > 64)
                throw new CharacterLoadException(directory, "actions clip name is invalid");
            var clipElement = clipProperty.Value;
            EnsureObject(clipElement, $"actions.clips.{clipName}", directory);
            var indices = ReadFrameSequence(clipElement, "frames", 0, cellCount - 1, directory)
                ?? throw new CharacterLoadException(directory, $"actions.clips.{clipName}.frames is required");
            var fps = ReadBoundedPositive(clipElement, "fps", 0f, MaxAnimationFps, directory) ?? 6f;
            var loop = true;
            if (clipElement.TryGetProperty("loop", out var loopElement))
            {
                if (loopElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new CharacterLoadException(directory, $"actions.clips.{clipName}.loop must be a boolean");
                loop = loopElement.GetBoolean();
            }
            var clipAnchor = new Anchor(actionCellWidth * 0.5f, actionCellHeight * 0.9f);
            if (clipElement.TryGetProperty("anchor", out var anchorElement))
            {
                EnsureObject(anchorElement, $"actions.clips.{clipName}.anchor", directory);
                var ax = ReadFinite(anchorElement, "x", directory) ?? 0.5f;
                var ay = ReadFinite(anchorElement, "y", directory) ?? 0.9f;
                EnsureRange(ax, 0f, 1f, $"actions.clips.{clipName}.anchor.x", directory);
                EnsureRange(ay, 0f, 1f, $"actions.clips.{clipName}.anchor.y", directory);
                clipAnchor = new Anchor(actionCellWidth * ax, actionCellHeight * ay);
            }

            var clipFrames = new List<CharacterFrame>(indices.Count);
            foreach (var cellIndex in indices)
            {
                if (!cellCache.TryGetValue(cellIndex, out var frame))
                {
                    var cellX = (cellIndex % cols) * actionCellWidth;
                    var cellY = (cellIndex / cols) * actionCellHeight;
                    var rgba = new byte[actionCellWidth * actionCellHeight * 4];
                    var offset = 0;
                    for (var y = 0; y < actionCellHeight; y++)
                    for (var x = 0; x < actionCellWidth; x++)
                    {
                        var pixel = image[cellX + x, cellY + y];
                        rgba[offset++] = pixel.R;
                        rgba[offset++] = pixel.G;
                        rgba[offset++] = pixel.B;
                        rgba[offset++] = pixel.A;
                    }
                    // Offset index by +9 so FrameSurfaceCache keys never collide with 0..8 sprite.png frames.
                    frame = new CharacterFrame(9 + cellIndex, actionCellWidth, actionCellHeight, rgba, FrameKind.Idle);
                    cellCache[cellIndex] = frame;
                }
                clipFrames.Add(frame);
            }

            clips[clipName] = new CharacterActionClip(clipName, Array.AsReadOnly(clipFrames.ToArray()), fps, loop, clipAnchor);
        }

        return clips;
    }

    private static int ReadPositiveInt(JsonElement element, string name, int maximum, string directory)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var result) || result <= 0 || result > maximum)
            throw new CharacterLoadException(directory, $"{name} must be an integer between 1 and {maximum}");
        return result;
    }

    private static IReadOnlyList<int>? ReadFrameSequence(JsonElement element, string name, int first, int last, string directory)
    {
        if (!element.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() is < 1 or > 64)
            throw new CharacterLoadException(directory, $"animation.{name} must contain 1 to 64 frame indices");
        var result = new List<int>();
        foreach (var frame in value.EnumerateArray())
        {
            if (frame.ValueKind != JsonValueKind.Number || !frame.TryGetInt32(out var index) || index < first || index > last)
                throw new CharacterLoadException(directory, $"animation.{name} indices must be integers between {first} and {last}");
            result.Add(index);
        }
        return result;
    }

    private static DialogueSet ReadDialogue(string directory)
    {
        var path = Path.Combine(directory, "dialogue.txt");
        if (!File.Exists(path))
            return DialogueSet.Default;
        if (new FileInfo(path).Length > MaxDialogueFileBytes)
            throw new CharacterLoadException(directory, $"dialogue.txt exceeds {MaxDialogueFileBytes} bytes");

        string[] lines;
        try
        {
            lines = File.ReadAllLines(path, new UTF8Encoding(false, true));
        }
        catch (DecoderFallbackException ex)
        {
            throw new CharacterLoadException(directory, "dialogue.txt must be valid UTF-8", ex);
        }

        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var current = "idle";
        var accepted = 0;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
                continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var group = line[1..^1].Trim();
                if (group.Length is 0 or > 64)
                    throw new CharacterLoadException(directory, "dialogue group name is invalid");
                current = group;
                continue;
            }
            if (line.Length > MaxDialogueLineLength)
                throw new CharacterLoadException(directory, $"dialogue line exceeds {MaxDialogueLineLength} characters");
            if (++accepted > MaxDialogueLines)
                throw new CharacterLoadException(directory, $"dialogue exceeds {MaxDialogueLines} lines");
            if (!groups.TryGetValue(current, out var list))
                groups[current] = list = new List<string>();
            list.Add(line);
        }

        var immutable = groups.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)Array.AsReadOnly(pair.Value.ToArray()),
            StringComparer.OrdinalIgnoreCase);
        return immutable.Count == 0 ? DialogueSet.Default : new DialogueSet(immutable);
    }

    private static string? ReadString(JsonElement element, string name, string directory)
    {
        if (!element.TryGetProperty(name, out var value))
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new CharacterLoadException(directory, $"{name} must be a string");
        return value.GetString();
    }

    private static float? ReadBoundedPositive(JsonElement element, string name, float minimumExclusive, float maximum, string directory)
    {
        var value = ReadFinite(element, name, directory);
        if (value is null)
            return null;
        EnsureRange(value.Value, minimumExclusive, maximum, name, directory, minimumExclusive == 0f);
        return value;
    }

    private static float? ReadFinite(JsonElement element, string name, string directory)
    {
        if (!element.TryGetProperty(name, out var value))
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetSingle(out var result) || !float.IsFinite(result))
            throw new CharacterLoadException(directory, $"{name} must be a finite number");
        return result;
    }

    private static void EnsureObject(JsonElement value, string name, string directory)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new CharacterLoadException(directory, $"{name} must be an object");
    }

    private static void EnsureRange(float value, float minimum, float maximum, string name, string directory, bool minimumExclusive = false)
    {
        if (!float.IsFinite(value) || (minimumExclusive ? value <= minimum : value < minimum) || value > maximum)
            throw new CharacterLoadException(directory, $"{name} must be {(minimumExclusive ? "greater than" : "at least")} {minimum} and at most {maximum}");
    }

    private sealed record CharacterConfig(
        string DisplayName,
        float Scale,
        Anchor Anchor,
        CharacterMovement Movement,
        CharacterDefaults Defaults,
        CharacterAnimation Animation,
        SpriteSampling Sampling,
        IReadOnlyDictionary<string, CharacterActionClip> Actions);

    private readonly record struct PngHeader(int Width, int Height);
}
