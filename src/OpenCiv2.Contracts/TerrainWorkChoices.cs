using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public sealed record TerrainWorkOption(int Id, string Name, RuleRejection? Rejection, string? Message);
/// <summary>Owned unit availability hints. Each command rechecks live requirements at execution.</summary>
public sealed record TerrainWorkChoices(LiveObservation Observation, UnitTarget Unit, bool Ready, OwnedList<TerrainWorkOption> Options)
{
    public OrderMenuFacts? Menu { get; init; }
}

/// <summary>Transient P05 hints scoped to the unit and observer of the work choices.</summary>
public sealed record OrderMenuFacts(bool Settler, bool InCity, bool CanFound, bool Radio, bool Construction,
    bool Holds, bool CanPillage, bool CanProduceEngineers, bool Engineer, bool Railroad, bool Irrigated,
    string? IrrigationTarget, string? MiningTarget, string? TransformationTarget)
{
    public string? FoundingHint { get; init; }
}
