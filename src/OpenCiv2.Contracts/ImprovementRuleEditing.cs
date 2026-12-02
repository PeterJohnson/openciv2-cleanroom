using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum ImprovementRuleEditKind { Begin, Fields, Rename, Cancel, Finish }
public sealed record ImprovementRuleValues(int Cost, int Upkeep, int Prerequisite, int Expiry);
public sealed record ImprovementRuleEdit(ImprovementRuleEditKind Kind, ulong Revision, ulong Session = 0, int Row = 0,
    ImprovementRuleValues? Fields = null, string? Name = null, string? Language = null);
public sealed record ImprovementRuleRow(string Id, string Name, bool Wonder, bool EditableExpiry, ImprovementRuleValues Fields);
public sealed record ImprovementRuleInspection(ulong Revision, ulong Session, bool Open, bool ClampOccurred,
    OwnedList<ImprovementRuleRow> Rows, OwnedList<string> Advances, RuleFileContext? Files);
public sealed record ImprovementRuleResult(InputReceipt Receipt, ulong Session, bool Open, bool ClampNotice,
    bool? Exported, bool HomeBackup);

/// <summary>Trusted S04 host port, separately issued from player and scenario capabilities.</summary>
public interface IImprovementRuleEditor
{
    ImprovementRuleInspection? Inspect();
    ImprovementRuleResult Apply(ImprovementRuleEdit edit);
}
