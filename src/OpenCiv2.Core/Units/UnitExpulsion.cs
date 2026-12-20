using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record ExpulsionOffer(int Actor, int Victim, UnitTarget Mover, UnitTarget Target,
    string VictimAdjective, string TargetName, string ActorPlural);
public enum ExpulsionNoticeKind { CannotExpel, VictimReturned, AlliedReturn, Expelled }
public sealed record ExpulsionNotice(ExpulsionNoticeKind Kind, int Recipient, ExpulsionOffer Offer, string CityName);
public sealed record ExpulsionEntry(UnitTarget Mover, int Actor, MapPoint Origin, MapPoint Destination, int Direction);
public interface IUnitExpulsionEffects
{
    void Notice(ExpulsionNotice notice);
    void Enter(ExpulsionEntry entry);
    void Redraw(MapPoint destination);
}

/// <summary>U02 foreign-unit expulsion, using actual nearest-city/Palace, U01 cargo/placement and
/// V07 race queries. Each admitted decision defaults to Expel; the dispatcher owns stop cleanup.</summary>
public sealed partial class UnitExpulsion(GameState world, RuleState ruleState, StackOperations stacks, UnitCargo cargo,
    GameplayRandom random, IUnitExpulsionEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private UnitRule Rule(UnitSlot slot) => rules.Units[Unit(slot).Type.Value];
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    private ExpulsionOffer Offer(UnitSlot mover, UnitSlot target, int owner, int victim, string? targetName = null) =>
        new(owner, victim, new(mover, Unit(mover).Token), new(target, Unit(target).Token), CivilizationText.Adjective(world, ruleState, victim),
            targetName ?? Rule(target).Identity.Name, CivilizationText.Plural(world, ruleState, owner));
    public Operation Begin(UnitSlot original, UnitSlot target, MovementContinuation movement, MovementStep step, int victim,
        string incomingCityName, string genericDiplomatName, string call) =>
        new(this, original, target, movement, step, victim, incomingCityName, genericDiplomatName, call);

    private bool Admit(UnitSlot original, UnitSlot target, MovementStep step, int victim, string cityName, string genericDiplomatName)
    {
        int owner = step.Owner;
        var treaty = world.Civilizations[owner].Treaties[victim];
        if (Rule(target).Role != RuleRole.Diplomacy || stacks.Count(target.Value) != 1 || !(treaty.Ceasefire || treaty.Peace))
        { return false; }
        var nearest = CityQueries.Nearest(world, step.To).Slot;
        if (nearest is not { } nearby || world.Entities.Cities.At(nearby).Owner.Value != owner)
        {
            if (!world.Multiplayer.Saved.AutoplayActive && Human(owner))
            {
                string name = Rule(target).Identity.Name;
                if (Rule(target).Role != RuleRole.Diplomacy)
                { name = genericDiplomatName; }
                effects.Notice(new(ExpulsionNoticeKind.CannotExpel, world.Multiplayer.LocalHuman, Offer(original, target, owner, victim, name), cityName));
            }
            return false;
        }
        return true;
    }
    private bool Ask(int owner, int victim) => !world.Civilizations[owner].Treaties[victim].Alliance && Human(owner)
        && !world.Multiplayer.Saved.AutoplayActive;
    private IEnumerator<bool> Apply(Operation operation, UnitSlot original, UnitSlot target, MovementContinuation movement,
        MovementStep step, int victim, string cityName, string call, ExpulsionOffer offer, int choice)
    {
        int owner = step.Owner;
        movement.Unit = original;
        movement.Answer = choice;
        if (choice == 2)
        { operation.Stopped = true; yield break; }
        if (choice != 0)
        { yield break; }
        var client = world.RemoteEntities;
        if (Human(owner) || Human(victim))
        {
            if (client == null)
            { cargo.Lift(original.Value, true); }
            else
            {
                world.NetworkMovement?.SynchronizeMovement();
                while (!client.Lift(original))
                { yield return false; }
            }
            operation.Present(() => effects.Enter(new(new(original, Unit(original).Token), owner, step.From, step.To, step.Direction)));
            if (client == null)
            { stacks.RelocateStack(original.Value, step.From, true); }
            else
            {
                for (int member = stacks.First(original.Value); member >= 0;)
                {
                    int next = stacks.Next(member);
                    while (!client.Relocate(new(checked((ushort)member)), step.From))
                    { yield return false; }
                    member = next;
                }
            }
            world.NetworkMovement?.DrawArea(step.From, owner);
            if (world.NetworkMovement != null)
            { operation.Present(() => effects.Redraw(step.To)); }
        }
        int best = Rule(target).Role == RuleRole.Diplomacy ? -1 : 9999;
        CitySlot? selected = null;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref readonly var candidate = ref world.Entities.Cities.Storage[i];
            if (!candidate.Token.Occupied || candidate.Owner.Value != victim)
            { continue; }
            var slot = new CitySlot((ushort)i);
            if (Rule(target).Role == RuleRole.Diplomacy)
            {
                int score = candidate.Size + (BuildingQueries.HasBuilding(world, slot, BuildingIds.Palace) ? 50 : 0);
                if (score > best)
                { best = score; selected = slot; }
            }
            else
            {
                var destinationCity = step.City ?? throw new InvalidOperationException("Changed-role expulsion requires a captured destination city");
                int score = world.Map.Geometry.WeightedDistance(step.From, world.Entities.Cities.At(destinationCity).Position, world.Globals.Rules.FlatWorld);
                if (score < best)
                { best = score; selected = slot; }
            }
        }
        if (selected is { } destination)
        {
            var position = world.Entities.Cities.At(destination).Position;
            if (client == null)
            { stacks.Relocate(target.Value, position, true); }
            else
            {
                while (!client.Relocate(target, position))
                { yield return false; }
            }
            Unit(target).Visibility = default;
            cityName = world.Entities.Cities.At(destination).Name;
        }
        operation.Present(() => effects.Redraw(step.To));
        world.NetworkMovement?.DrawSquare(step.To);
        void Notify(ExpulsionNoticeKind kind, int viewer)
        {
            var notice = new ExpulsionNotice(kind, viewer, offer, cityName);
            world.NetworkMovement?.Expulsion(notice);
            if (viewer == world.Multiplayer.LocalHuman)
            { effects.Notice(notice); }
        }
        void MoverNotice(ExpulsionNoticeKind kind)
        {
            int local = world.Multiplayer.LocalHuman;
            Notify(kind, world.NetworkMovement == null ? local : owner);
            if (world.NetworkMovement != null && (owner == local || victim == local) && Human(victim))
            { Notify(kind, victim); }
        }
        if (!world.Multiplayer.Saved.AutoplayActive && Human(victim))
        {
            int local = world.Multiplayer.LocalHuman;
            Notify(ExpulsionNoticeKind.VictimReturned, world.NetworkMovement == null ? local : victim);
            if (world.NetworkMovement != null && (victim == local ? Human(owner) : owner == local))
            { Notify(ExpulsionNoticeKind.Expelled, owner); }
        }
        else if (!world.Multiplayer.Saved.AutoplayActive && Human(owner) && world.Civilizations[owner].Treaties[victim].Alliance)
        { MoverNotice(ExpulsionNoticeKind.AlliedReturn); }
        else if (Human(owner))
        {
            if (!world.Multiplayer.Saved.AutoplayActive)
            { MoverNotice(ExpulsionNoticeKind.Expelled); }
            if (!SpaceshipQueries.RaceBehind(world, rules, victim))
            { DiplomaticAttitudes.Adjust(world, victim, owner, random.PrimaryModulo(new ChoiceKey("U02.expulsion-attitude", call), 4)); }
            else
            {
                ref var reverse = ref world.Civilizations[victim].Treaties[owner];
                if (!reverse.HostileIntent)
                { reverse.HostileIntent = true; }
                else
                { reverse.Ceasefire = reverse.Peace = reverse.HostileIntent = false; reverse.BrokenTreaty = true; }
            }
        }
        operation.Expelled = operation.Stopped = true;
    }
}
