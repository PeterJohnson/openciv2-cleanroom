using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

/// <summary>S04 §11 independent bulk import under an open unit-rule parent. The path
/// supplies classic filename admission only; the command never opens that path.</summary>
public sealed record UnitAssetImportEdit(ulong Revision, ulong Session, int Row,
    string Path, OwnedList<byte>? Image, bool Confirmed);
public sealed record UnitAssetImportResult(InputReceipt Receipt, int Imported = 0);
public sealed record UnitAssetRead(bool Succeeded, OwnedList<byte>? Archive);
public sealed record UnitAssetPublication(OwnedList<byte> Archive);

/// <summary>Trusted editor capability, never a player or scenario-script port.</summary>
public interface IUnitAssetImporter
{
    RuleAssetInspection? Inspect(int row);
    UnitAssetImportResult Apply(UnitAssetImportEdit edit);
}
