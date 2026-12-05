using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum TechnologyTheftNoticeKind { Unavailable, Stolen, Detected }
public sealed record TechnologyTheftNotice(TechnologyTheftNoticeKind Kind, CityTarget City, string CityName,
    int Actor, int Victim, string ActorAdjective, int? Advance = null, string? AdvanceName = null,
    AdvanceCategory? Category = null, AdvanceEpoch? Epoch = null, UnitType? Detector = null, string? DetectorName = null);
public interface ITechnologyTheftEffects
{
    void Sound();
    void Redraw(MapPoint point);
    void Notice(TechnologyTheftNotice notice);
}

/// <summary>V06 §5 ordinary/targeted theft. Real V03 grants/captured selection and V01/V06
/// capture/escape execute before completion. The owning controller executes a returned fallback.</summary>
public sealed partial class CityTechnologyTheft(GameState world, RuleState ruleState, GameplayRandom random, StackOperations stacks,
    ResearchGrants grants, CapturedTechnology captured, CivilizationElimination lifecycle,
    EspionageIncidents incidents, ITechnologyTheftEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    private GameState World => world;
    private RuleTables Rules => rules;
    private GameplayRandom Random => random;
    private StackOperations Stacks => stacks;
    private ResearchGrants Grants => grants;
    private CapturedTechnology Captured => captured;
    private CivilizationElimination Lifecycle => lifecycle;
    private EspionageIncidents Incidents => incidents;
    private ITechnologyTheftEffects Effects => effects;
    private bool Human(int c) => world.Globals.HumanPlayers.Contains(c);
    private bool HumanNotice(int c) => Human(c) && !world.Multiplayer.Saved.AutoplayActive;
    private CityTarget Target(CitySlot city) => new(city, world.Entities.Cities.At(city).Token);
    private void Notice(CityMissionContext m, TechnologyTheftNoticeKind kind, int? advance = null, UnitType? detector = null)
    {
        var rule = advance is { } a ? rules.Advances[a] : null;
        effects.Notice(new(kind, Target(m.City), world.Entities.Cities.At(m.City).Name, m.Actor, m.Victim,
            CivilizationText.Adjective(world, ruleState, m.Actor), advance, rule?.Identity.Name, rule?.Category, rule?.Epoch,
            detector, detector is { } type ? rules.Units[type.Value].Identity.Name : null));
    }
    public Operation Begin(CityMissionContext mission, string call) => new(this, mission, call);

}
