using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>Presentation-only preview of a current staged sound role. No gameplay input or option mutation.</summary>
public sealed record UnitSoundPreview(InputReceipt Receipt, MediaRequest? Media = null);
public interface IUnitSoundPreviewSource
{
    UnitSoundPreview Preview(UnitSoundInspection selection, UnitSoundSlot slot);
}
