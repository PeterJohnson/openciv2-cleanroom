using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

/// <summary>S04 accepted source-pixel draft. Pixels use logical palette slots, not file indices.
/// No path or file authority comes from the caller. The host owns conversion and publication.</summary>
public sealed record PixelAssetEdit(RuleAssetRequest Request, string SourceSha256,
    int Width, int Height, byte Key, OwnedList<byte>? Pixels, OwnedList<uint>? Palette, PixelAssetMarker Marker, bool Confirmed);
public readonly record struct PixelAssetMarker(int X, int Y);
public sealed record PixelAssetResult(InputReceipt Receipt, bool? Exported = null);
/// <summary>Trusted host editor capability; never issued to a player or scenario script.</summary>
public interface IPixelAssetEditor
{
    RuleAssetInspection? Inspect(RuleAssetRequest request);
    PixelAssetResult Apply(PixelAssetEdit edit);
}
