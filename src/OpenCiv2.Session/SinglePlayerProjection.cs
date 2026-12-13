using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal void AttachLocalGameplay(LocalGameplaySession host)
    {
        state.RequireActive();
        if (state.LocalGameplay is not null)
        { throw new InvalidOperationException("A local gameplay host is already attached"); }
        state.LocalGameplay = host;
    }
    internal void DetachLocalGameplay(LocalGameplaySession host)
    {
        if (ReferenceEquals(state.LocalGameplay, host))
        { state.LocalGameplay = null; }
    }
    private sealed partial class PlayerClient
    {
        public TerrainWorkChoices? ObserveTerrainWorkChoices(UnitTarget target)
        {
            var (current, grant) = Checked();
            if (current.LocalGameplay is not { } host)
            { return null; }
            var units = current.World.Entities.Units;
            if (!units.Live(target.Slot) || units.At(target.Slot).Token != target.Token
                || units.At(target.Slot).Owner != grant.Identity.Observer)
            { return null; }
            var rules = current.Process.Rules.Definitions;
            return new(new(current.Identity, current.Session, current.Revision, grant.Identity.Observer), target,
                !current.Pending && host.CanAct(Actor(grant)) && UnitActivation.Selectable(current.World, rules, target.Slot.Value),
                new(LocalPlayCommands.WorkJobs.Select(job =>
                {
                    var rejected = TerrainWorkOrders.Check(current.World, rules, target.Slot, (UnitOrder)job.Id);
                    return new TerrainWorkOption(job.Id, UnitActionText.WorkLabel(host.UnitActionText, (UnitOrder)job.Id, job.Name), rejected, rejected is null ? null : RuleRejectionPresentation.Describe(rejected, rules, host.UnitActionText));
                })))
            { Menu = UnitOrderMenu.Observe(current.World, rules, target.Slot) };
        }

        public CityProductionChoices? ObserveProductionChoices(CityTarget target)
        {
            var (current, grant) = Checked();
            if (current.LocalGameplay is not { } host)
            {
                var play = ObserveLocalPlay();
                return play?.City is { } local && local.Target == target
                    ? new(play.Observation, target, play.PlayerPhase, local.Production) : null;
            }
            var cities = current.World.Entities.Cities;
            if (!cities.Live(target.Slot) || cities.At(target.Slot).Token != target.Token
                || cities.At(target.Slot).Owner != grant.Identity.Observer)
            { return null; }
            List<UnavailableProductionOption> unavailable = [];
            var options = host.Gameplay.Production.EligibleItems(target.Slot, unavailable);
            return new(new(current.Identity, current.Session, current.Revision, grant.Identity.Observer), target,
                !current.Pending && host.CanAct(Actor(grant)), new(options))
            {
                Unavailable = new(unavailable.Select(option => option with
                { Message = RuleRejectionPresentation.Describe(option.Rejection, current.Process.Rules.Definitions, host.UnitActionText) }))
            };
        }

        public SinglePlayerObservation? ObserveSinglePlayer()
        {
            var (current, grant) = Checked();
            if (current.LocalGameplay is not { } host)
            { return null; }
            var world = current.World;
            var rules = current.Process.Rules.Definitions;
            var observer = grant.Identity.Observer;
            var civ = world.Civilizations[observer.Value];
            bool local = observer.Value == world.Multiplayer.LocalHuman, pending = current.Pending;
            var actor = Actor(grant);
            List<PlayerUnitStatus> units = [];
            UnitTarget? active = null;
            var pool = world.Entities.Units.Scanned;
            for (ushort i = 0; i < pool.Length; ++i)
            {
                var unit = pool[i];
                if (!unit.Token.Occupied || unit.Owner != observer)
                { continue; }
                var slot = new UnitSlot(i);
                var rule = rules.Units[unit.Type.Value];
                int allowance = UnitMovement.Allowance(world, rules, unit), maximum = UnitMovement.MaximumHitPoints(rules, unit);
                units.Add(new(new(slot, unit.Token, unit.Position, unit.Type, unit.MovesUsed, unit.Damage, unit.Orders, unit.Home),
                    RuleText.Display(rule.Identity.Name), (int)rule.Domain, allowance, Math.Max(0, unchecked(allowance - unit.MovesUsed)),
                    maximum, Math.Max(0, maximum - (world.Globals.Rules.NormalCombat ? unit.Damage : 0)), unit.Flags.Veteran)
                { Automated = unit.Flags.Automated, Settler = rule.Role == RuleRole.Settle, Paradrop = rule.Abilities.Paradrop });
                if (world.Globals.ActiveUnit == slot)
                { active = new(slot, unit.Token); }
            }
            var advances = Enumerable.Range(0, RuleLimits.Advances)
                .Where(a => CivilizationKnowledge.KnowsAdvance(world.Civilizations, observer.Value, a))
                .Select(a => new PlayOption(a, RuleText.Display(rules.Advances[a].Identity.Name)));
            var research = new PlayerResearchStatus(civ.Researching < 0 ? null : civ.Researching,
                civ.Researching < 0 ? null : RuleText.Display(rules.Advances[civ.Researching].Identity.Name),
                civ.ResearchProgress, Research.Cost(world, rules, observer.Value), civ.FutureTechs, new(advances));
            return new(new(current.Identity, current.Session, current.Revision, observer), world.Globals.Turn, world.Globals.Year,
                world.TurnLoopActive, host.Stopped, local, local && world.PlayerPhaseActive, local && host.NeedsInput,
                pending, !pending && host.CanAct(actor), !pending && host.CanAdvance(actor), host.CompletedRounds,
                CivilizationText.Plural(world, current.Process.Rules, observer.Value),
                CivilizationText.Title(world, current.Process.Rules, observer.Value),
                CivilizationText.Leader(world, current.Process.Rules, observer.Value), civ.Gold,
                new((int)civ.Government, RuleText.Display(rules.Governments[(int)civ.Government].Identity.Name)),
                new(civ.TaxRate, civ.ScienceRate, 10 - civ.TaxRate - civ.ScienceRate, CivilizationRates.Maximum(world, observer.Value)),
                !(world.Globals.Status.HasScenario && world.Scenario.Flags.GovernmentLock)
                    && (civ.Flags.GovernmentChanged || civ.Government != Government.Anarchy), research, active, new(units));
        }
    }
}
