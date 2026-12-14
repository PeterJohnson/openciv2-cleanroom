using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum ControllerKind { Frontend, Automation, Scripted, EnginePolicy }
public enum AccessFailure { SessionEnded, Revoked }
public sealed class AccessException(AccessFailure failure)
    : Exception(failure == AccessFailure.SessionEnded ? "Client session has ended" : "Client binding was revoked")
{
    public AccessFailure Failure { get; } = failure;
}
/// <summary>
/// The complete scope of a client grant, including runtime, session, participant and observer identity.
/// </summary>
public sealed record ClientIdentity(RuntimeId Runtime, SessionId Session, ParticipantId Participant,
    ControllerId Controller, CivilizationSlot Observer, ControllerKind Kind = ControllerKind.Frontend,
    AccessClass Access = AccessClass.Player);

/// <summary>Scoped player capabilities. Only the trusted runtime issues a binding; every call checks its
/// lease.</summary>
public interface IPlayerClient
{
    ClientIdentity Identity { get; }

    /// <summary>Last command ID submitted through this lease, including rejected admission;
    /// zero before its first submission. Used to reconcile exclusive task checkpoints.</summary>
    ulong SubmissionCursor { get; }

    /// <summary>
    /// Returns owned unit values visible to this observer at the current revision.
    /// </summary>
    LiveRecords<OwnUnit> OwnUnits();

    /// <summary>
    /// Returns owned city values visible to this observer at the current revision.
    /// </summary>
    LiveRecords<OwnCity> OwnCities();

    /// <summary>
    /// Returns an observer-filtered map snapshot, or null when no map is allocated.
    /// </summary>
    MapObservation? ObserveMap();

    /// <summary>Known partners and U03 estimates from this observer's map at the requested revision.</summary>
    OwnedList<MapPath> ObserveTradePaths(CityTarget city, ulong revision) => OwnedList<MapPath>.Empty;

    /// <summary>Returns the observer's status and city-window data in a supported local game.</summary>
    LocalPlayObservation? ObserveLocalPlay() => null;

    /// <summary>Reads local gameplay phase, civilization and owned-unit facts for this observer.
    /// Supports single-player and authenticated hotseat bindings; returns null without a gameplay host.</summary>
    SinglePlayerObservation? ObserveSinglePlayer() => null;

    /// <summary>Reads explicitly prepared owned-city information. Returns null after any published
    /// game change until city.prepare prepares the current revision again.</summary>
    PreparedCityReport? ObserveCity(CityTarget city) => null;

    /// <summary>Optional P06 detail for a current, locally prepared city. Reopening the
    /// window after restoration explicitly prepares this information again.</summary>
    CityDisplayDetails? ObserveCityDetails(CityTarget city) => null;

    /// <summary>Reads an explicitly prepared, private advisor report at the current published
    /// revision. Returns null until advisor.prepare runs, or after a published gameplay change.</summary>
    PreparedAdvisorReport? ObserveAdvisor(AdvisorKind kind) => null;

    /// <summary>Returns this observer's recent informational notices without consuming another controller's view.</summary>
    PlayerNotices? ObserveNotices() => null;

    /// <summary>Reads eligible production IDs/names for a current owned city without preparing
    /// economy or AI advice. Returns null for unavailable/stale/foreign targets.</summary>
    CityProductionChoices? ObserveProductionChoices(CityTarget city) => null;

    /// <summary>Reads terrain work eligibility and configured rejection reasons for an owned
    /// live unit. Returns null for unavailable/stale/foreign targets; consumes no RNG or work.</summary>
    TerrainWorkChoices? ObserveTerrainWorkChoices(UnitTarget unit) => null;

    /// <summary>Drains this automation binding's own-city production completions.</summary>
    CityProductionEvents TakeCityProductionEvents() => CityProductionEvents.Empty;

    /// <summary>
    /// Lists command descriptors permitted by this binding's access class.
    /// </summary>
    OwnedList<CommandDescriptor> Commands();

    /// <summary>
    /// Requests admission of a command; accepted execution proceeds on later runtime steps.
    /// </summary>
    CommandUpdate Submit(CommandRequest request);

    /// <summary>
    /// Takes this controller's queued updates, clearing only its delivery queue.
    /// </summary>
    OwnedList<CommandUpdate> Updates();

    /// <summary>
    /// Returns visible retained state for a command, or null when absent or outside this binding's scope.
    /// </summary>
    CommandUpdate? Result(CommandId command);

    /// <summary>
    /// Queues an allowed choice for a currently visible interaction.
    /// </summary>
    InputReceipt Reply(InteractionId interaction, int choice);
    /// <summary>Queues text with the interaction's submit choice, subject to the same private decision authority.</summary>
    InputReceipt Reply(InteractionId interaction, int choice, string text) => new(false, "text_reply_unsupported");

    /// <summary>
    /// Requests cancellation of an accessible command subject to its interaction and authority policy.
    /// </summary>
    InputReceipt Cancel(CommandId command);
}
