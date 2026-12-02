using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>S04 §12. Pure selection from staged rule values, distinct from U06 combat cues.
/// Fixed unit identities precede capability/domain branches; names and live units are irrelevant.</summary>
public static class UnitRuleSounds
{
    public static UnitSoundChoices Select(int type, int attack, RuleDomain domain, int range, UnitAbilities abilities)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(type);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(type, RuleLimits.UnitTypes);
        if (attack == 0)
        { return new(); }
        UnitSoundEffect? special = type switch
        {
            54 => UnitSoundEffect.Extra1,
            55 => UnitSoundEffect.Extra2,
            56 => UnitSoundEffect.Extra3,
            57 => UnitSoundEffect.Extra4,
            58 => UnitSoundEffect.Extra5,
            59 => UnitSoundEffect.Extra6,
            60 => UnitSoundEffect.Extra7,
            61 => UnitSoundEffect.Extra8,
            51 => UnitSoundEffect.CustomLand,
            52 => UnitSoundEffect.CustomShip,
            53 => UnitSoundEffect.CustomAir,
            _ => null
        };
        if (special is { } effect)
        { return new(Attack: effect); }
        if (abilities.DestroyedAfterAttack)
        { return new(Attack: attack < 99 ? UnitSoundEffect.Missile : UnitSoundEffect.NuclearExplosion); }
        if (domain == RuleDomain.Air)
        {
            if (range == 0)
            { return new(Attack: UnitSoundEffect.HelicopterShot, Crash: type < 30 ? UnitSoundEffect.DiveCrash : UnitSoundEffect.JetCrash); }
            return type < 30
                ? new(Attack: UnitSoundEffect.AirCombat, Bomb: UnitSoundEffect.DiveBomb, Crash: UnitSoundEffect.DiveCrash, Sputter: UnitSoundEffect.EngineSputter)
                : new(Attack: UnitSoundEffect.JetCombat, Bomb: UnitSoundEffect.JetBomb, Crash: UnitSoundEffect.JetCrash, Sputter: UnitSoundEffect.JetSputter);
        }
        if (domain == RuleDomain.Sea)
        {
            if (abilities.Submarine)
            { return new(Attack: UnitSoundEffect.Torpedoes); }
            return Orders(type is UnitTypeIds.Battleship or UnitTypeIds.Cruiser or UnitTypeIds.AegisCruiser or UnitTypeIds.Destroyer
                ? UnitSoundEffect.NavalBattle : UnitSoundEffect.BigGun);
        }
        return type switch
        {
            UnitTypeIds.Elephant => new(Attack: UnitSoundEffect.Elephant),
            UnitTypeIds.Horsemen or UnitTypeIds.Chariot or UnitTypeIds.Knights or UnitTypeIds.Crusaders => new(Attack: UnitSoundEffect.SwordHorse),
            UnitTypeIds.Dragoons or UnitTypeIds.Cavalry => new(Attack: UnitSoundEffect.Cavalry),
            UnitTypeIds.Musketeers or UnitTypeIds.Riflemen or UnitTypeIds.AlpineTroops or UnitTypeIds.Partisans => new(Attack: UnitSoundEffect.Infantry),
            UnitTypeIds.Fanatics or UnitTypeIds.Paratroopers or UnitTypeIds.Marines or 14 => new(Attack: UnitSoundEffect.MachineGuns),
            23 => new(Attack: UnitSoundEffect.Catapult),
            UnitTypeIds.Armor => Orders(UnitSoundEffect.MediumGun),
            UnitTypeIds.Cannon or UnitTypeIds.Artillery or UnitTypeIds.Howitzer => Orders(UnitSoundEffect.MediumGun) with { Attack = UnitSoundEffect.Fire },
            _ => new(Attack: UnitSoundEffect.SwordFight)
        };
    }
    private static UnitSoundChoices Orders(UnitSoundEffect effect) => new(Orders: effect, Explosion: UnitSoundEffect.LargeExplosion);
}
