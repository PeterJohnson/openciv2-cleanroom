using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

/// <summary>S04 §11 independent bulk import under a current rule-editor parent.
/// The path is an admission token only; image bytes are owned and no path is opened.</summary>
public sealed record RuleAssetImportEdit(RuleAssetRequest Request, string Path, OwnedList<byte>? Image, bool Confirmed);
public sealed record RuleAssetImportResult(InputReceipt Receipt, int Imported = 0);
public sealed record AssetArchiveRead(bool Succeeded, OwnedList<byte>? Archive);
public sealed record AssetArchivePublication(OwnedList<byte> Archive);
public interface IRuleAssetImporter
{
    RuleAssetInspection? Inspect(RuleAssetRequest request);
    RuleAssetImportResult Apply(RuleAssetImportEdit edit);
}
