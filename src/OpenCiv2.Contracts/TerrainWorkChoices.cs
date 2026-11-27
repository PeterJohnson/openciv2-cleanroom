using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public sealed record TerrainWorkOption(int Id, string Name, RuleRejection? Rejection, string? Message);
/// <summary>Owned unit availability hints. Each command rechecks live requirements at execution.</summary>
public sealed record TerrainWorkChoices(LiveObservation Observation, UnitTarget Unit, bool Ready, OwnedList<TerrainWorkOption> Options);
