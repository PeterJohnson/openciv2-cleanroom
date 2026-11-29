using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public enum ObjectEditResult { Applied, StaleTarget, Unavailable, InvalidChoice }

/// <summary>S03 §5 accepted unit edits. UI drafts are not mutations.</summary>
public abstract record UnitEdit
{
    public sealed record Veteran : UnitEdit;
    public sealed record Movement : UnitEdit;
    public sealed record Damage(int Value) : UnitEdit;
    public sealed record Home(CityTarget? City) : UnitEdit;
    public sealed record Fortification : UnitEdit;
    public sealed record Cargo(int Choice) : UnitEdit;
}

/// <summary>S03 §5 accepted city edits, separate from growth, capture and production.</summary>
public abstract record CityEdit
{
    public sealed record Size(int Value) : CityEdit;
    public sealed record RemoveWonders : CityEdit;
    public sealed record ClearUnrest : CityEdit;
    public sealed record CopyImprovements(CityTarget Source) : CityEdit;
    public sealed record Shields(int Value) : CityEdit;
    public sealed record Objective : CityEdit;
}

/// <summary>S03 §5 direct object mutations. The caller owns editor authorization, Apply/Cancel,
/// cursor/stack selection and presentation refresh. No normal gameplay child runs implicitly.</summary>
public sealed class WorldObjectEditor(GameState world, RuleTables rules)
{
    public sealed class UnitSelection
    {
        internal UnitSelection(WorldLifetime lifetime, UnitTarget target, CivilizationSlot owner)
        {
            Lifetime = lifetime;
            Target = target;
            Owner = owner;
        }
        internal WorldLifetime Lifetime { get; }
        public UnitTarget Target { get; }
        public CivilizationSlot Owner { get; }
    }

    public sealed class CitySelection
    {
        internal CitySelection(WorldLifetime lifetime, CityTarget target, CivilizationSlot owner)
        {
            Lifetime = lifetime;
            Target = target;
            Owner = owner;
        }
        internal WorldLifetime Lifetime { get; }
        public CityTarget Target { get; }
        public CivilizationSlot Owner { get; }
    }

    public UnitSelection? Select(UnitTarget target) => Live(target) && world.Map.Geometry.InBounds(world.Entities.Units.At(target.Slot).Position)
        ? new(world.Lifetime, target, world.Entities.Units.At(target.Slot).Owner) : null;

    public CitySelection? Select(CityTarget target) => Live(target) && world.Map.Geometry.InBounds(world.Entities.Cities.At(target.Slot).Position)
        ? new(world.Lifetime, target, world.Entities.Cities.At(target.Slot).Owner) : null;

    private bool Live(UnitTarget target) => world.Entities.Units.Live(target.Slot) && world.Entities.Units.At(target.Slot).Token == target.Token;
    private bool Live(CityTarget target) => world.Entities.Cities.Live(target.Slot) && world.Entities.Cities.At(target.Slot).Token == target.Token;
    private bool Current(UnitSelection selected) => ReferenceEquals(world.Lifetime, selected.Lifetime) && Live(selected.Target)
        && world.Entities.Units.At(selected.Target.Slot).Owner == selected.Owner;
    private bool Current(CitySelection selected) => ReferenceEquals(world.Lifetime, selected.Lifetime) && Live(selected.Target)
        && world.Entities.Cities.At(selected.Target.Slot).Owner == selected.Owner;

    /// <summary>Live representable home-city options (F02 slots 0–254), scoped to the captured unit owner.</summary>
    public OwnedList<CityTarget> Homes(UnitSelection selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (!Current(selected))
        {
            return OwnedList<CityTarget>.Empty;
        }
        List<CityTarget> choices = [];
        for (int i = 0; i < Math.Min(world.Entities.Cities.End, EntityLimits.CreatableCities); ++i)
        {
            var slot = new CitySlot((ushort)i);
            ref readonly var city = ref world.Entities.Cities.At(slot);
            if (city.Token.Occupied && city.Owner == selected.Owner)
            {
                choices.Add(new(slot, city.Token));
            }
        }
        return new(choices);
    }

    /// <summary>Revalidates lifetime, token, owner and live rule-dependent availability before applying.</summary>
    public ObjectEditResult Apply(UnitSelection selected, UnitEdit edit)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(edit);
        if (!Current(selected))
        {
            return ObjectEditResult.StaleTarget;
        }
        ref var unit = ref world.Entities.Units.At(selected.Target.Slot);
        switch (edit)
        {
            case UnitEdit.Veteran:
                unit.Flags.Veteran = !unit.Flags.Veteran;
                break;
            case UnitEdit.Movement:
                unit.MovesUsed = 0;
                break;
            case UnitEdit.Damage damage:
                unit.Damage = unchecked((byte)damage.Value);
                break;
            case UnitEdit.Home home:
                if (Homes(selected).Count == 0)
                {
                    return ObjectEditResult.Unavailable;
                }
                if (home.City is { } city && (city.Slot.Value >= EntityLimits.CreatableCities || !Live(city)
                    || world.Entities.Cities.At(city.Slot).Owner != selected.Owner))
                {
                    return ObjectEditResult.InvalidChoice;
                }
                unit.Home = home.City?.Slot;
                break;
            case UnitEdit.Fortification:
                if (unit.Type.Value >= rules.Units.Length || rules.Units[unit.Type.Value].Domain != RuleDomain.Land)
                {
                    return ObjectEditResult.Unavailable;
                }
                unit.Orders = unit.Orders == UnitOrder.Fortified ? UnitOrder.None : UnitOrder.Fortified;
                break;
            case UnitEdit.Cargo cargo:
                if (unit.Type.Value >= rules.Units.Length || rules.Units[unit.Type.Value].Role != RuleRole.Trade)
                {
                    return ObjectEditResult.Unavailable;
                }
                if (cargo.Choice is < 0 or > 16)
                {
                    return ObjectEditResult.InvalidChoice;
                }
                unit.Counter = cargo.Choice == 16 ? byte.MaxValue : (byte)cargo.Choice;
                break;
            default:
                return ObjectEditResult.InvalidChoice;
        }
        return ObjectEditResult.Applied;
    }

    /// <summary>Applies direct S03 values without worker, economic, growth or wonder-effect recalculation.</summary>
    public ObjectEditResult Apply(CitySelection selected, CityEdit edit)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(edit);
        if (!Current(selected))
        {
            return ObjectEditResult.StaleTarget;
        }
        ref var city = ref world.Entities.Cities.At(selected.Target.Slot);
        switch (edit)
        {
            case CityEdit.Size size:
                city.Size = unchecked((sbyte)size.Value);
                break;
            case CityEdit.RemoveWonders:
                for (int i = 0; i < RuleLimits.Wonders; ++i)
                {
                    if (world.Globals.WonderCity[i] == selected.Target.Slot.Value)
                    {
                        world.Globals.WonderCity[i] = BuildingQueries.Unbuilt;
                    }
                }
                break;
            case CityEdit.ClearUnrest:
                city.Flags.Disorder = false;
                city.Flags.Celebrating = false;
                break;
            case CityEdit.CopyImprovements copy:
                if (copy.Source.Slot == selected.Target.Slot || !Live(copy.Source))
                {
                    return ObjectEditResult.InvalidChoice;
                }
                bool palace = BuildingQueries.HasBuilding(world, selected.Target.Slot, BuildingIds.Palace);
                city.Improvements = world.Entities.Cities.At(copy.Source.Slot).Improvements;
                BuildingQueries.SetBuilding(world, selected.Target.Slot, BuildingIds.Palace, palace);
                break;
            case CityEdit.Shields shields:
                city.ShieldBox = unchecked((short)shields.Value);
                break;
            case CityEdit.Objective:
                city.Flags.Objective = !city.Flags.Objective;
                break;
            default:
                return ObjectEditResult.InvalidChoice;
        }
        return ObjectEditResult.Applied;
    }
}
