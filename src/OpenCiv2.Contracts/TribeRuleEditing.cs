using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum TribeRuleEditKind { Begin, Fields, RenameGovernment, RenameTitle, RenameCommodity, Cancel, Finish }
public enum CityNameOutput { NotAttempted, HomeSkipped, Absent, Written, Failed }
public sealed record TribeRuleValues(int CityStyle, int Attack, int Expansion, int Civilization);
public sealed record TribeRuleEdit(TribeRuleEditKind Kind, ulong Revision, ulong Session = 0, int Row = 0,
    TribeRuleValues? Fields = null, string? Name = null, string? Language = null);
public sealed record TribeRuleRow(string Id, string Plural, string Adjective, TribeRuleValues Fields)
{
    // Presentation only. S04 never publishes staged leader or people names to live rules.
    public TribeNameDetails? Names { get; init; }
}
public sealed record TribeNameDetails(string Male, string Female, string? CurrentLeader, string CityKey,
    OwnedList<string> Cities, int MatchingLists);
public sealed record TribeGovernmentRow(string Id, string Name, string MaleTitle, string FemaleTitle);
public sealed record TribeCommodityRow(string Id, string Name);
public sealed record TribeRuleInspection(ulong Revision, ulong Session, bool Open, OwnedList<TribeRuleRow> Rows,
    OwnedList<TribeGovernmentRow> Governments, OwnedList<TribeCommodityRow> Commodities, RuleFileContext? Files);
public sealed record TribeRuleResult(InputReceipt Receipt, ulong Session, bool Open, CityNameOutput CityOutput,
    bool? Exported, bool HomeBackup);

/// <summary>Trusted S04 host port, separately issued from player and scenario capabilities.</summary>
public interface ITribeRuleEditor
{
    TribeRuleInspection? Inspect();
    TribeRuleResult Apply(TribeRuleEdit edit);
}
