using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum RuleAssetParent { Advance, Unit, Improvement, Terrain, City }
public enum RuleAssetAction { Icon, Miscellaneous, River, Coast }
public sealed record RuleAssetRequest(RuleAssetParent Parent, ulong Revision, ulong Session,
    int Row, RuleAssetAction Action = RuleAssetAction.Icon, int Choice = 0);
public sealed record RuleAssetInspection(RuleAssetRequest Request, string Name, RuleFileContext Files,
    ClassicAssetTarget Target, int MarkerRow);

/// <summary>Trusted, read-only S04 child selection. Requires a current open rule-editor parent,
/// or enabled, idle world editing for the standalone city browser (session zero, row 0–47).
/// this is neither a player/script capability nor authority to publish assets or write files.</summary>
public interface IRuleAssetSource
{
    RuleAssetInspection? Inspect(RuleAssetRequest request);
}
