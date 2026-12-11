using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
namespace OpenCiv2.App;

public sealed record PixelAssetPreview(InputReceipt Receipt, string? SourceSha256 = null,
    ClassicPixelEditor? Draft = null, OwnedList<uint>? Palette = null, ClassicIndexedSprite? AcceptedSprite = null);
public interface IPixelAssetPreviewSource
{
    PixelAssetPreview OpenPixels(RuleAssetInspection selection);
}
