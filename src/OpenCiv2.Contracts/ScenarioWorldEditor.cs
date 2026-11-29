using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum ScenarioWorldEditKind
{
    // Stable replay-v14 identities. Refresh explicitly publishes the current calendar year.
    Refresh = 0, TechnologyParadigm = 1, YearIncrement = 2, StartYear = 3, MaximumTurns = 4,
    AssignUnowned = 5, ClearEmptyOwners = 6, Reveal = 7, Cover = 8, Name = 9,
    RevolutionRestriction = 10, ObjectiveVictory = 11, WonderObjectives = 12,
    ObjectiveCivilization = 13, DecisiveVictory = 14, MarginalVictory = 15, MarginalDefeat = 16, DecisiveDefeat = 17,
    GovernmentLock = 18, NoConquestTechnology = 19, NoPollution = 20, HistoricalAi = 21
}
public sealed record ScenarioWorldEdit(ScenarioWorldEditKind Kind, ulong Revision, int Value = 0, string? Text = null);
public sealed record EditorScenarioOptions(bool RevolutionRestriction, bool ObjectiveVictory, bool WonderObjectives,
    bool WholeMapReveal, bool GovernmentLock, bool NoConquestTechnology, bool NoPollution, bool HistoricalAi);
public sealed record EditorObjectiveCivilization(CivilizationSlot Slot, string Name);
public sealed record WorldEditorScenario(ulong Revision, bool Active, string Name, int Turn, int Year,
    int TechnologyParadigm, int YearIncrement, int StartYear, int MaximumTurns, int ObjectiveCivilization,
    OwnedList<short> VictoryThresholds, EditorScenarioOptions Options, int TotalObjectives, int OwnedObjectives,
    OwnedList<EditorObjectiveCivilization> Civilizations);
