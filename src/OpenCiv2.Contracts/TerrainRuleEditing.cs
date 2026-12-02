using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum TerrainRuleEditKind { Begin, Fields, Rename, Cancel, Finish }
public sealed record TerrainRuleValues(int Movement, int Defense, int Food, int Shields, int Trade,
    int IrrigationResult, int IrrigationBonus, int IrrigationTime, int IrrigationGovernment,
    int MiningResult, int MiningBonus, int MiningTime, int MiningGovernment, int Transformation);
public sealed record TerrainRuleEdit(TerrainRuleEditKind Kind, ulong Revision, ulong Session = 0, int Row = 0,
    TerrainRuleValues? Fields = null, string? Name = null, string? Language = null);
public sealed record TerrainRuleRow(string Id, string Name, bool BaseTerrain, bool Selectable, TerrainRuleValues Fields);
public sealed record TerrainRuleInspection(ulong Revision, ulong Session, bool Open, bool ClampOccurred,
    OwnedList<TerrainRuleRow> Rows, OwnedList<string> Governments, RuleFileContext? Files);
public sealed record TerrainRuleResult(InputReceipt Receipt, ulong Session, bool Open, bool ClampNotice,
    bool? Exported, bool HomeBackup);

/// <summary>Trusted S04 host port, separately issued from player and scenario capabilities.</summary>
public interface ITerrainRuleEditor
{
    TerrainRuleInspection? Inspect();
    TerrainRuleResult Apply(TerrainRuleEdit edit);
}
