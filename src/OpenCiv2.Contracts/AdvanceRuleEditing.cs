using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum AdvanceRuleEditKind { Begin, Fields, Rename, Cancel, Finish }
public sealed record AdvanceRuleValues(int First, int Second, int Epoch, int Category, int AiValue, int CivilizedAiModifier);
public sealed record AdvanceRuleEdit(AdvanceRuleEditKind Kind, ulong Revision, ulong Session = 0, int Row = 0,
    AdvanceRuleValues? Fields = null, string? Name = null, string? Language = null);
public sealed record AdvanceRuleRow(string Id, string Name, bool Enabled, AdvanceRuleValues Fields);
public sealed record AdvanceRuleDependency(bool Unit, int Index, string Name, string? OtherPrerequisite);
public sealed record AdvanceRuleFileContext(string Scenario, string Home, string Language);
public sealed record AdvanceRuleInspection(ulong Revision, ulong Session, bool Open, bool ClampOccurred,
    OwnedList<AdvanceRuleRow> Rows, AdvanceRuleFileContext? Files);
public sealed record AdvanceRuleResult(InputReceipt Receipt, ulong Session, bool Open, bool ClampNotice,
    bool? Exported, bool HomeBackup);

/// <summary>Trusted S04 host port; no player, developer-command or scenario authority is implied.</summary>
public interface IAdvanceRuleEditor
{
    AdvanceRuleInspection? Inspect();
    OwnedList<AdvanceRuleDependency>? Usage(int row);
    AdvanceRuleResult Apply(AdvanceRuleEdit edit);
}

/// <summary>Observed bounded file inputs/outcomes; recorded paths do not confer storage authority.</summary>
public sealed record AdvanceRuleRead(string Path, bool Succeeded, OwnedList<byte>? Bytes);
public sealed record AdvanceRuleOutput(OwnedList<AdvanceRuleRead> Reads, bool? WriteSucceeded,
    string? Destination, string? Backup, string? AttemptedSha256);
