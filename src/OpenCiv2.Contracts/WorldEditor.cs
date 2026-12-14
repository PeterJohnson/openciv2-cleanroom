using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum WorldEditKind
{
    // Stable replay-v7 identities; append future operations without renumbering.
    ToggleMode = 0, UnitVeteran = 1, UnitMovement = 2, UnitDamage = 3, UnitHome = 4, UnitFortification = 5, UnitCargo = 6,
    CitySize = 7, CityRemoveWonders = 8, CityClearUnrest = 9, CityCopyImprovements = 10, CityShields = 11, CityObjective = 12, ThroneUpgrade = 13
}

/// <summary>S03 accepted host editor input. Owner is captured with the selected object;
/// Source is the chosen home/copy city, or null for no home. ToggleMode Value is confirmation.
/// ThroneUpgrade uses the P09 offer id and the current local owner.</summary>
public sealed record WorldEdit(WorldEditKind Kind, int Value = 0, UnitTarget? Unit = null,
    CityTarget? City = null, CityTarget? Source = null, CivilizationSlot? Owner = null);
public sealed record WorldEditorStatus(bool Available, bool Enabled, bool EverCheated, int PasswordCount, bool Scenario)
{
    /// <summary>Control/view choices and the editing-mode toggle also admit a completed
    /// round boundary. Object and gameplay edits still require Available.</summary>
    public bool ControlAvailable { get; init; } = Available;
}
public sealed record EditorCityOption(CityTarget Target, CivilizationSlot Owner, string Name, string Civilization);
public sealed record EditorUnit(UnitTarget Target, CivilizationSlot Owner, string Name, bool Veteran,
    int MovesUsed, int Damage, int MaximumHitPoints, CitySlot? Home, bool CanFortify, bool Fortified, bool CanCarryTrade, int Cargo,
    string Civilization);
public sealed record EditorCity(CityTarget Target, CivilizationSlot Owner, string Name, int Size, int Shields, bool Objective,
    string Civilization)
{
    public OwnedList<string> Improvements { get; init; } = new([]);
}
public sealed record WorldEditorTile(OwnedList<EditorUnit> Units, OwnedList<EditorCity> Cities,
    OwnedList<EditorCityOption> CityOptions, OwnedList<string> Commodities);

public enum CivilizationWorldEditKind
{
    // Stable replay-v8 identities.
    Treasury = 0, Treaties = 1, LastContact = 2, Attitude = 3, Reputation = 4,
    ClearAudienceRequests = 5, ResetContactClocks = 6, ResearchProgress = 7,
    ClearResearch = 8, CopyKnowledge = 9, Gender = 10, Turn = 11, PrepareNames = 12, Names = 13
}
public sealed record EditorTreatyChoices(bool Contact, bool Ceasefire, bool Peace, bool Alliance,
    bool War, bool Vendetta, bool Embassy);
/// <summary>An accepted civilization/turn draft from an owned inspection. Any intervening
/// published change invalidates its revision; civilization slots alone have no incarnation token.</summary>
public sealed record CivilizationWorldEdit(CivilizationWorldEditKind Kind, ulong Revision,
    CivilizationSlot? Civilization = null, int Value = 0, CivilizationSlot? Other = null,
    EditorTreatyChoices? Treaties = null, CivilizationNameValues? Names = null);
public sealed record CivilizationNameValues(string Leader, string Plural, string Adjective);
public sealed record EditorRelation(CivilizationSlot Other, EditorTreatyChoices Treaties, int LastContact, int Attitude);
public sealed record EditorCivilization(CivilizationSlot Slot, string Adjective, string Leader, int Treasury,
    int Reputation, int AudienceRequests, int ResearchProgress, int ResearchCost, string Research,
    int KnownAdvances, bool Female, OwnedList<EditorRelation> Relations, CivilizationNameValues Names)
{
    public string Government { get; init; } = "";
    public bool Human { get; init; }
}
public sealed record WorldEditorCivilizations(ulong Revision, int Turn, int Year, OwnedList<EditorCivilization> Civilizations);
// Stable replay-v20 identities; append without renumbering.
public enum ControlWorldEditKind { SetHuman = 0, NoHuman = 1, CivilizationView = 2, RevealAll = 3, NormalView = 4, ToggleReveal = 5 }
/// <summary>S03 §§2–3 accepted control/view choice. Only SetHuman and CivilizationView take a slot.</summary>
public sealed record ControlWorldEdit(ControlWorldEditKind Kind, ulong Revision, CivilizationSlot? Civilization = null);
public sealed record EditorControlCivilization(CivilizationSlot Slot, string Name, bool Alive, bool Human);
public sealed record WorldEditorControl(ulong Revision, int LocalHuman, bool PlayerActive, bool Revealed,
    int? ViewCivilization, bool DefaultRevealAll, OwnedList<EditorControlCivilization> Civilizations);
public sealed record GovernmentSelectionWorldEdit(ulong Revision, CivilizationSlot Civilization);
public sealed record ResearchCompletionWorldEdit(ulong Revision, CivilizationSlot Civilization);
public sealed record ResearchChoiceWorldEdit(ulong Revision, CivilizationSlot Civilization);
/// <summary>S03 §3 destruction: select exactly one cursor position or civilization.</summary>
public sealed record DestructionWorldEdit(ulong Revision, MapPoint? Position = null, CivilizationSlot? Civilization = null, bool Refocus = false);
public sealed record UnitCreationWorldEdit(ulong Revision, CivilizationSlot Owner, int Type, MapPoint Position,
    bool Veteran, bool ShowObsolete = false, bool IgnorePrerequisites = false);
public sealed record EditorUnitOwner(CivilizationSlot Slot, string Name);
public sealed record EditorUnitCreationType(int Type, string Name);
public sealed record WorldEditorUnitCreation(ulong Revision, int LocalHuman, CivilizationSlot Owner,
    OwnedList<EditorUnitOwner> Owners, OwnedList<EditorUnitCreationType> Types);
public sealed record TechnologyWorldEdit(ulong Revision, CivilizationSlot Civilization, int Advance, bool All = false);
public sealed record EditorTechnology(int Advance, string Name, bool Known, bool MissingPrerequisites);
public sealed record WorldEditorTechnologies(ulong Revision, CivilizationSlot Civilization, int FutureTechs, OwnedList<EditorTechnology> Advances);

/// <summary>Explicit trusted-host editor port. Never issued through a player or scenario binding.
/// Inspection returns owned values; Apply revalidates accepted drafts at settled human input.
/// Control/view choices additionally admit completed round boundaries.</summary>
public interface IWorldEditor
{
    WorldEditorStatus Status { get; }
    WorldEditorTerrain? InspectTerrain(MapPoint position);
    InputReceipt ApplyTerrain(TerrainWorldEdit edit);
    WorldEditorScenario? InspectScenario();
    InputReceipt ApplyScenario(ScenarioWorldEdit edit);
    WorldEditorTile? Inspect(MapPoint position);
    InputReceipt Apply(WorldEdit edit);
    WorldEditorCivilizations? InspectCivilizations();
    WorldEditorControl? InspectControl();
    InputReceipt ApplyControl(ControlWorldEdit edit);
    /// <summary>Trusted host map view. RevealMap permits actual terrain and entities here;
    /// ordinary player clients retain their own observer-filtered observations.</summary>
    MapObservation? ObserveMap();
    InputReceipt ApplyCivilization(CivilizationWorldEdit edit);
    WorldEditorTechnologies? InspectTechnologies(CivilizationSlot civilization);
    CommandUpdate SubmitTechnology(TechnologyWorldEdit edit);
    WorldEditorUnitCreation? InspectUnitCreation(CivilizationSlot owner, bool showObsolete = false, bool ignorePrerequisites = false);
    CommandUpdate SubmitUnitCreation(UnitCreationWorldEdit edit);
    CommandUpdate SubmitDestruction(DestructionWorldEdit edit);
    CommandUpdate SubmitGovernmentSelection(GovernmentSelectionWorldEdit edit);
    CommandUpdate SubmitResearchCompletion(ResearchCompletionWorldEdit edit);
    CommandUpdate SubmitResearchChoice(ResearchChoiceWorldEdit edit);
}
