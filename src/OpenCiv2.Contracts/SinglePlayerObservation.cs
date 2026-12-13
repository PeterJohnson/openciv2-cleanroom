using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public sealed record PlayerUnitStatus(OwnUnit Unit, string Name, int Domain, int MovementAllowance,
    int MovesLeft, int MaximumHitPoints, int HitPoints, bool Veteran)
{
    public bool Automated { get; init; }
    public bool Settler { get; init; }
    public bool Paradrop { get; init; }
}
public sealed record PlayerResearchStatus(int? Advance, string? Name, int Progress, int Cost, int FutureTechnologies,
    OwnedList<PlayOption> Discovered);

/// <summary>Local gameplay facts for this observer, shared by single-player and hotseat. Reads never calculate city/advisor
/// information, change damage, consume RNG or select a unit. Command availability is a live hint
/// for the current lane state; admission and execution still validate every submitted command.
/// GameActive is the game-loop flag; Stopped also covers a failed host. InputRequired describes
/// the retained human boundary, while CommandPending prevents a new command from entering it.</summary>
public sealed record SinglePlayerObservation(LiveObservation Observation, int Turn, int Year,
    bool GameActive, bool Stopped, bool LocalPlayer, bool PlayerPhase, bool InputRequired,
    bool CommandPending, bool CanAct, bool CanAdvance, long CompletedRounds,
    string Civilization, string RulerTitle, string Ruler, int Gold, PlayOption Government,
    PlayRates Rates, bool CanRevolt, PlayerResearchStatus Research, UnitTarget? ActiveUnit,
    OwnedList<PlayerUnitStatus> Units);

/// <summary>Owned gameplay/map facts captured at one published revision. The host serializes
/// access between session steps; this helper rejects mismatched observer/revision inputs.</summary>
public sealed record SinglePlayerSnapshot(SinglePlayerObservation Play, LiveRecords<OwnCity> Cities, MapObservation Map)
{
    public static SinglePlayerSnapshot Capture(IPlayerClient client)
    {
        var play = client.ObserveSinglePlayer() ?? throw new ArgumentException("A local gameplay binding is required");
        var cities = client.OwnCities();
        var map = client.ObserveMap() ?? throw new InvalidOperationException("Map is unavailable");
        var stamp = play.Observation;
        if (cities.Observation != stamp || map.Revision != stamp.Revision || map.Identity != client.Identity
            || map.Identity.Runtime != stamp.Runtime || map.Identity.Session != stamp.Session || map.Identity.Observer != stamp.Observer)
        { throw new InvalidOperationException("Observation changed during capture"); }
        return new(play, cities, map);
    }
}
