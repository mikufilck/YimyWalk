using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Settings;

public sealed record PetRosterEntry(string RoleId, float? ScaleOverride, PetBehaviorOverrides? BehaviorOverrides)
{
    public static PetRosterEntry Capture(PetInstance pet)
        => new(pet.Definition.Id, pet.ScaleOverride,
            pet.BehaviorOverrides == PetBehaviorOverrides.Inherit ? null : pet.BehaviorOverrides);

    internal bool IsValid()
        => !string.IsNullOrWhiteSpace(RoleId) && RoleId.Length <= 255
            && RoleId is not ("." or "..") && RoleId.IndexOfAny(['/', '\\', '\0']) < 0
            && (ScaleOverride is not { } scale || SettingsDocument.IsInRange(scale, SettingsDocument.MinScale, SettingsDocument.MaxScale))
            && (BehaviorOverrides is not { } behavior || IsValid(behavior));

    private static bool IsValid(PetBehaviorOverrides behavior)
        => Enum.IsDefined(behavior.WalkOverride) && Enum.IsDefined(behavior.DialogueOverride)
            && (behavior.ActivityRateOverride is not { } activity
                || SettingsDocument.IsInRange(activity, SettingsDocument.MinActivityRate, SettingsDocument.MaxActivityRate));
}
