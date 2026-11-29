using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum WorldEditKind
{
    // Stable replay-v7 identities; append future operations without renumbering.
    ToggleMode = 0, UnitVeteran = 1, UnitMovement = 2, UnitDamage = 3, UnitHome = 4, UnitFortification = 5, UnitCargo = 6,
    CitySize = 7, CityRemoveWonders = 8, CityClearUnrest = 9, CityCopyImprovements = 10, CityShields = 11, CityObjective = 12
}

/// <summary>S03 accepted host editor input. Owner is captured with the selected object;
/// Source is the chosen home/copy city, or null for no home. ToggleMode Value is confirmation.</summary>
public sealed record WorldEdit(WorldEditKind Kind, int Value = 0, UnitTarget? Unit = null,
    CityTarget? City = null, CityTarget? Source = null, CivilizationSlot? Owner = null);
public sealed record WorldEditorStatus(bool Available, bool Enabled, bool EverCheated, int PasswordCount, bool Scenario);
public sealed record EditorCityOption(CityTarget Target, CivilizationSlot Owner, string Name, string Civilization);
public sealed record EditorUnit(UnitTarget Target, CivilizationSlot Owner, string Name, bool Veteran,
    int MovesUsed, int Damage, int MaximumHitPoints, CitySlot? Home, bool CanFortify, bool Fortified, bool CanCarryTrade, int Cargo,
    string Civilization);
public sealed record EditorCity(CityTarget Target, CivilizationSlot Owner, string Name, int Size, int Shields, bool Objective,
    string Civilization);
public sealed record WorldEditorTile(OwnedList<EditorUnit> Units, OwnedList<EditorCity> Cities,
    OwnedList<EditorCityOption> CityOptions, OwnedList<string> Commodities);

/// <summary>Explicit trusted-host editor port. Never issued through a player or scenario binding.
/// Inspection returns owned values; Apply revalidates accepted drafts at settled human input.</summary>
public interface IWorldEditor
{
    WorldEditorStatus Status { get; }
    WorldEditorTile? Inspect(MapPoint position);
    InputReceipt Apply(WorldEdit edit);
}
