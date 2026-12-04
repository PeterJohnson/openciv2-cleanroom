namespace OpenCiv2.Contracts;

/// <summary>S04 §11: export accepted images under current trusted editor authority.
/// Destination comes from the admitted file context, never an arbitrary client path.</summary>
public sealed record RuleAssetExportEdit(RuleAssetRequest Request, bool Confirmed);
public sealed record RuleAssetExportResult(InputReceipt Receipt, bool? Exported = null);
public interface IRuleAssetExporter
{
    RuleAssetInspection? Inspect(RuleAssetRequest request);
    RuleAssetExportResult Export(RuleAssetExportEdit edit);
}
