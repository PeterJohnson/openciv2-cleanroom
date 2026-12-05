using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>U06 shared cache, publication and presentation operands, including retained array entry zero.</summary>
public sealed record CombatWorkspaceState(Terrain Terrain, CitySlot? City, int DefenseFactor,
    OwnedList<bool> TreatyNotices, OwnedList<int> AllyWarnings, OwnedList<bool> Seen,
    bool AnyViewer, bool ExplosionShown, int AnimationInterval, int ExplosionKind, int KillCount,
    UnitSlot? AnimationDefender, bool ActiveUnitLost, bool AggregateTreatyNotice, int AggregateAllyWarning,
    CombatSound? LastSound, int? SoundArgument, MapPoint? AnimationTarget);

public sealed partial class CombatWorkspace
{
    public CombatWorkspaceState Capture() => new(Terrain, City, DefenseFactor,
        new(Enumerable.Range(0, EntityLimits.Civilizations).Select(i => TreatyNotices[i])),
        new(Enumerable.Range(0, EntityLimits.Civilizations).Select(i => AllyWarnings[i])),
        new(Enumerable.Range(0, EntityLimits.Civilizations).Select(i => Seen[i])),
        AnyViewer, ExplosionShown, AnimationInterval, ExplosionKind, KillCount, AnimationDefender,
        ActiveUnitLost, AggregateTreatyNotice, AggregateAllyWarning, LastSound, SoundArgument, AnimationTarget);
    public static void ValidateState(CombatWorkspaceState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (!Enum.IsDefined(saved.Terrain) || saved.City is { Value: >= EntityLimits.Cities }
            || saved.AnimationDefender is { Value: >= EntityLimits.Units }
            || saved.TreatyNotices is null || saved.TreatyNotices.Count != EntityLimits.Civilizations
            || saved.AllyWarnings is null || saved.AllyWarnings.Count != EntityLimits.Civilizations
            || saved.Seen is null || saved.Seen.Count != EntityLimits.Civilizations
            || saved.LastSound is { } sound && !Enum.IsDefined(sound))
        { throw new ArgumentException("Invalid combat workspace checkpoint"); }
    }
    public static CombatWorkspace Restore(CombatWorkspaceState saved)
    {
        ValidateState(saved);
        var result = new CombatWorkspace
        {
            Terrain = saved.Terrain,
            City = saved.City,
            DefenseFactor = saved.DefenseFactor,
            AnyViewer = saved.AnyViewer,
            ExplosionShown = saved.ExplosionShown,
            AnimationInterval = saved.AnimationInterval,
            ExplosionKind = saved.ExplosionKind,
            KillCount = saved.KillCount,
            AnimationDefender = saved.AnimationDefender,
            ActiveUnitLost = saved.ActiveUnitLost,
            AggregateTreatyNotice = saved.AggregateTreatyNotice,
            AggregateAllyWarning = saved.AggregateAllyWarning,
            LastSound = saved.LastSound,
            SoundArgument = saved.SoundArgument,
            AnimationTarget = saved.AnimationTarget
        };
        for (int i = 0; i < EntityLimits.Civilizations; ++i)
        {
            result.TreatyNotices[i] = saved.TreatyNotices[i];
            result.AllyWarnings[i] = saved.AllyWarnings[i];
            result.Seen[i] = saved.Seen[i];
        }
        return result;
    }
}

public sealed partial record PreparedCombat
{
    /// <summary>Only captured identities are bounded here; signed strength/firepower and coordinates remain raw.</summary>
    public static void ValidateState(PreparedCombat saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Attacker.Value >= EntityLimits.Units || saved.Defender.Value >= EntityLimits.Units
            || saved.AttackerOwner is < 0 or >= EntityLimits.Civilizations || saved.DefenderOwner is < 0 or >= EntityLimits.Civilizations)
        { throw new ArgumentException("Invalid prepared combat identities"); }
    }
}
