using YimyWalk.Core.Characters;

namespace YimyWalk.Core.Simulation;

public sealed record DialogueBubble(Guid Id, Guid PetId, string Text, double CreatedAt, double ExpiresAt);

public readonly record struct DialoguePublishResult(bool Accepted, DialogueBubble? Bubble)
{
    public static DialoguePublishResult Rejected => new(false, null);
}

/// <summary>
/// Platform-neutral dialogue admission and expiry. Rendering is owned by App;
/// this type only holds bounded text and pet identifiers.
/// </summary>
public sealed class DialogueScheduler
{
    public const int DefaultMaxVisible = 3;
    public const double DefaultLifetimeSeconds = 4;
    private readonly List<DialogueBubble> _active = new();
    private readonly Dictionary<Guid, double> _lastPublished = new();
    private readonly Dictionary<Guid, int> _nextLine = new();
    private readonly int _maxVisible;
    private readonly double _lifetimeSeconds;

    public DialogueScheduler(int maxVisible = DefaultMaxVisible, double lifetimeSeconds = DefaultLifetimeSeconds)
    {
        _maxVisible = Math.Clamp(maxVisible, 0, 100);
        _lifetimeSeconds = Math.Clamp(lifetimeSeconds, 0.1, 60);
    }

    public IReadOnlyList<DialogueBubble> Active => _active;

    public DialoguePublishResult TryPublish(PetInstance pet, string group, double nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(pet);
        if (!float.IsFinite((float)nowSeconds) || nowSeconds < 0 || _active.Count >= _maxVisible)
            return DialoguePublishResult.Rejected;
        if (string.IsNullOrWhiteSpace(group)) group = "idle";
        if (_lastPublished.TryGetValue(pet.InstanceId, out var last)
            && nowSeconds - last < Math.Max(0, pet.Definition.Defaults.SpeechCooldownSeconds))
            return DialoguePublishResult.Rejected;

        var lines = pet.Definition.Dialogue.Get(group);
        if (lines.Count == 0) return DialoguePublishResult.Rejected;
        _nextLine.TryGetValue(pet.InstanceId, out var lineIndex);
        var text = lines[lineIndex % lines.Count];
        _nextLine[pet.InstanceId] = lineIndex + 1;
        return Publish(pet.InstanceId, text, nowSeconds);
    }

    /// <summary>Direct input can replace the same pet's speech without waiting for the automatic cooldown.</summary>
    public DialoguePublishResult TryPublishClick(PetInstance pet, double nowSeconds, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(pet);
        ArgumentNullException.ThrowIfNull(random);
        if (!double.IsFinite(nowSeconds) || nowSeconds < 0 || _maxVisible == 0)
            return DialoguePublishResult.Rejected;
        Advance(nowSeconds);

        var previous = _active.LastOrDefault(bubble => bubble.PetId == pet.InstanceId);
        var lines = pet.Definition.Dialogue.Get("clicked");
        if (lines.Count == 0) return DialoguePublishResult.Rejected;
        var choices = previous is null ? lines : lines.Where(line => line != previous.Text).ToArray();
        if (choices.Count == 0) choices = lines;
        var text = choices[random.Next(0, choices.Count)];
        return ReplaceSpeech(pet.InstanceId, text, nowSeconds);
    }

    public DialoguePublishResult TryPublishReaction(PetInstance pet, string group, double nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(pet);
        if (!double.IsFinite(nowSeconds) || nowSeconds < 0 || _maxVisible == 0)
            return DialoguePublishResult.Rejected;
        var lines = pet.Definition.Dialogue.GetDefined(group);
        if (lines.Count == 0) return DialoguePublishResult.Rejected;
        Advance(nowSeconds);
        return ReplaceSpeech(pet.InstanceId, lines[0], nowSeconds);
    }

    private DialoguePublishResult ReplaceSpeech(Guid petId, string text, double nowSeconds)
    {
        _active.RemoveAll(bubble => bubble.PetId == petId);
        if (_active.Count >= _maxVisible) _active.RemoveAt(0);
        return Publish(petId, text, nowSeconds);
    }

    private DialoguePublishResult Publish(Guid petId, string text, double nowSeconds)
    {
        var bubble = new DialogueBubble(Guid.NewGuid(), petId, text, nowSeconds, nowSeconds + _lifetimeSeconds);
        _active.Add(bubble);
        _lastPublished[petId] = nowSeconds;
        return new DialoguePublishResult(true, bubble);
    }

    public void Advance(double nowSeconds)
    {
        if (!double.IsFinite(nowSeconds)) return;
        _active.RemoveAll(bubble => bubble.ExpiresAt <= nowSeconds);
    }

    public void RemovePet(Guid petId)
    {
        _active.RemoveAll(bubble => bubble.PetId == petId);
        _lastPublished.Remove(petId);
        _nextLine.Remove(petId);
    }

    public void Dismiss(Guid id) => _active.RemoveAll(bubble => bubble.Id == id);

    public void Clear()
    {
        _active.Clear();
        _lastPublished.Clear();
        _nextLine.Clear();
    }
}
