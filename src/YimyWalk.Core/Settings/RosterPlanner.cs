using YimyWalk.Core.Simulation;

namespace YimyWalk.Core.Settings;

public sealed record StartupRosterPlan(
    IReadOnlyList<PetRosterEntry> ToRestore,
    IReadOnlyList<PetRosterEntry> PreservedUnavailable,
    bool CreateDefaultPet,
    bool IsTemporaryDefaultPet,
    bool EnteredSafeRecovery,
    string? Diagnostic);

/// <summary>
/// Pure startup roster planning and save composition, including missing-role
/// preservation and unclean-shutdown safe recovery.
/// </summary>
public static class RosterPlanner
{
    public const int DefaultSafeRecoveryThreshold = 5;

    public static StartupRosterPlan PlanStartup(
        IReadOnlyList<PetRosterEntry>? savedRoster,
        Func<string, bool> roleExists,
        bool uncleanShutdown = false,
        int safeRecoveryThreshold = DefaultSafeRecoveryThreshold)
    {
        ArgumentNullException.ThrowIfNull(roleExists);
        var threshold = Math.Max(1, safeRecoveryThreshold);

        if (savedRoster is null)
        {
            return new StartupRosterPlan(
                Array.Empty<PetRosterEntry>(),
                Array.Empty<PetRosterEntry>(),
                CreateDefaultPet: true,
                IsTemporaryDefaultPet: false,
                EnteredSafeRecovery: false,
                Diagnostic: null);
        }

        if (savedRoster.Count == 0)
        {
            return new StartupRosterPlan(
                Array.Empty<PetRosterEntry>(),
                Array.Empty<PetRosterEntry>(),
                CreateDefaultPet: false,
                IsTemporaryDefaultPet: false,
                EnteredSafeRecovery: false,
                Diagnostic: null);
        }

        var available = new List<PetRosterEntry>();
        var unavailable = new List<PetRosterEntry>();
        foreach (var entry in savedRoster)
        {
            if (entry is not null && roleExists(entry.RoleId))
                available.Add(entry);
            else if (entry is not null)
                unavailable.Add(entry);
        }

        if (uncleanShutdown && available.Count > threshold)
        {
            var preserved = new List<PetRosterEntry>(available.Count - 1 + unavailable.Count);
            for (var i = 1; i < available.Count; i++) preserved.Add(available[i]);
            preserved.AddRange(unavailable);
            return new StartupRosterPlan(
                new[] { available[0] },
                preserved,
                CreateDefaultPet: false,
                IsTemporaryDefaultPet: false,
                EnteredSafeRecovery: true,
                Diagnostic: "上次异常退出，已以安全模式恢复 1 只桌宠，原阵容已保留。");
        }

        if (available.Count > 0)
        {
            return new StartupRosterPlan(
                available,
                unavailable,
                CreateDefaultPet: false,
                IsTemporaryDefaultPet: false,
                EnteredSafeRecovery: false,
                Diagnostic: unavailable.Count > 0 ? "部分角色找不到，已保留在阵容记录中。" : null);
        }

        return new StartupRosterPlan(
            Array.Empty<PetRosterEntry>(),
            unavailable,
            CreateDefaultPet: true,
            IsTemporaryDefaultPet: true,
            EnteredSafeRecovery: false,
            Diagnostic: "部分角色找不到，已保留在阵容记录中。");
    }

    public static PetRosterEntry[] BuildSavedRoster(
        IEnumerable<PetInstance> activePets,
        Guid? temporaryStartupPetId,
        IReadOnlyList<PetRosterEntry> preservedUnavailable)
    {
        ArgumentNullException.ThrowIfNull(activePets);
        ArgumentNullException.ThrowIfNull(preservedUnavailable);
        return activePets
            .Where(pet => pet.InstanceId != temporaryStartupPetId)
            .Select(PetRosterEntry.Capture)
            .Concat(preservedUnavailable)
            .ToArray();
    }
}
