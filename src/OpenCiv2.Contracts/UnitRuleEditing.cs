using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum UnitRuleEditKind { Begin, Fields, Rename, Abilities, Cancel, Finish }
public sealed record UnitRuleValues(int Prerequisite, int ObsoleteBy, int Role, int Domain, int Cost, int Holds,
    int Movement, int Range, int Attack, int Defense, int HitPoints, int Firepower);
public sealed record UnitRuleAbilityReply(int Reply, uint Flags);
public sealed record UnitRuleEdit(UnitRuleEditKind Kind, ulong Revision, ulong Session = 0, int Row = 0,
    UnitRuleValues? Fields = null, string? Name = null, UnitRuleAbilityReply? Abilities = null, string? Language = null);
public sealed record UnitRuleRow(string Id, string Name, UnitRuleValues Fields, uint Flags);
public sealed record UnitRuleInspection(ulong Revision, ulong Session, bool Open, bool ClampOccurred,
    OwnedList<UnitRuleRow> Rows, OwnedList<string> Advances, int? MaximumMovement, RuleFileContext? Files, EventFileContext EventFiles);
public sealed record UnitRuleResult(InputReceipt Receipt, ulong Session, bool Open, bool ClampNotice,
    bool? Exported, bool? EventsExported, int RenamedReferences, bool HomeBackup);

/// <summary>Trusted S04 host port; not a player or scenario-script capability.</summary>
public interface IUnitRuleEditor
{
    UnitRuleInspection? Inspect();
    UnitRuleResult Apply(UnitRuleEdit edit);
    OwnedList<string>? PreviewClassicWaves(UnitRuleEdit edit);
}
