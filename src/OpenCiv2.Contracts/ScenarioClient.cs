using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

[Flags]
public enum ScenarioReadScope { None = 0, Units = 1, Cities = 2, Civilizations = 4, Map = 8, Variables = 16, All = 31 }
public sealed record ScenarioIdentity(RuntimeId Runtime, SessionId Session, ControllerId Controller,
    string ScenarioId, string ScriptSha256, uint ApiVersion);
public sealed record ScenarioRecipient(ParticipantId Participant, CivilizationSlot Civilization);
/// <summary>Host-issued independent observation, mutation and prompt grants. Recipients do not
/// authorize replies. This value alone cannot acquire or widen a runtime lease.</summary>
public sealed record ScenarioGrant(ScenarioReadScope Read, OwnedList<string> Operations, OwnedList<ScenarioRecipient> Recipients);
public sealed record ScenarioPage<T>(ScenarioIdentity Identity, ulong Revision, bool Stale, int Offset, int Total, OwnedList<T> Items);
public sealed record ScenarioUnit(UnitTarget Target, CivilizationSlot Owner, MapPoint Position, UnitType Type,
    byte MovesUsed, byte Damage, UnitOrder Orders, CitySlot? Home);
public sealed record ScenarioCity(CityTarget Target, CivilizationSlot Owner, MapPoint Position, string Name,
    sbyte Size, sbyte Production, short FoodBox, short ShieldBox);
public sealed record ScenarioCivilization(CivilizationSlot Slot, bool Alive, bool Human, int Gold, int Government,
    int Researching, int ResearchProgress, OwnedList<int> Advances);
public sealed record ScenarioMap(int Width, int Height, bool Flat, ScenarioPage<ScenarioTile> Tiles);
public sealed record ScenarioVariable(string Id, CommandValue Value);
public sealed record ScenarioTile(MapPoint Position, byte Terrain, bool River, MapFeatures Features);

/// <summary>Session/scenario authority, never a player binding. All methods validate a private
/// revocable lease. No method grants capabilities, impersonates a seat or answers its prompts.</summary>
public interface IScenarioClient
{
    ScenarioIdentity Identity { get; }
    ScenarioGrant Grant { get; }
    /// <summary>Latest submission on this lease, including rejected attempts; zero before any submission.</summary>
    ulong SubmissionCursor { get; }
    /// <summary>Global turn cursor. Requires the civilizations observation grant.</summary>
    short GlobalTurn { get; }
    ScenarioPage<ScenarioUnit> Units(int offset = 0, int limit = 32, ulong? revision = null);
    ScenarioPage<ScenarioCity> Cities(int offset = 0, int limit = 32, ulong? revision = null);
    ScenarioPage<ScenarioCivilization> Civilizations(int offset = 0, int limit = 32, ulong? revision = null);
    ScenarioPage<ScenarioVariable> Variables(int offset = 0, int limit = 32, ulong? revision = null);
    ScenarioMap Map(int offset = 0, int limit = 32, ulong? revision = null);
    OwnedList<CommandDescriptor> Commands();
    CommandUpdate Submit(CommandRequest request);
    CommandUpdate? Result(CommandId command);
    InputReceipt Cancel(CommandId command);
}
