using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Owned chooser input. Path retains classic whole-path format admission;
/// it conveys no subsequent read or write authority.</summary>
public sealed record ClassicAssetSelection(string Path, OwnedList<byte> Bytes);
public interface IClassicAssetPicker
{
    Task<ClassicAssetSelection?> PickAsync(ClassicAssetKind kind, CancellationToken cancellation);
}
public sealed record UnitAssetPreview(InputReceipt Receipt, ClassicAssetImport? Import = null);
public interface IUnitAssetPreviewSource
{
    UnitAssetPreview Preview(RuleAssetInspection selection, ClassicAssetSelection image);
}

public sealed record RuleAssetPreview(InputReceipt Receipt, ClassicAssetImport? Import = null);
public interface IRuleAssetPreviewSource
{
    RuleAssetPreview Preview(RuleAssetInspection selection, ClassicAssetSelection image);
}
