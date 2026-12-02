namespace OpenCiv2.Contracts;

/// <summary>S04 §12 selectable sound roles. Unavailable roles have no effect identity.</summary>
public enum UnitSoundSlot { Attack, Orders, Explosion, Bomb, Crash, Sputter }

/// <summary>Semantic S04 sound identities; P10's classic filenames belong to Formats.</summary>
public enum UnitSoundEffect
{
    AirCombat, BigGun, Catapult, Cavalry, DiveCrash, DiveBomb, Elephant, EngineSputter,
    Fire, HelicopterShot, Infantry, LargeExplosion, MachineGuns, MediumGun, Missile,
    NavalBattle, NuclearExplosion, SwordFight, SwordHorse, Torpedoes, JetSputter,
    JetCrash, JetBomb, JetCombat, CustomLand, CustomShip, CustomAir,
    Extra1, Extra2, Extra3, Extra4, Extra5, Extra6, Extra7, Extra8
}

public sealed record UnitSoundChoices(UnitSoundEffect? Attack = null, UnitSoundEffect? Orders = null,
    UnitSoundEffect? Explosion = null, UnitSoundEffect? Bomb = null, UnitSoundEffect? Crash = null, UnitSoundEffect? Sputter = null)
{
    public UnitSoundEffect? this[UnitSoundSlot slot] => slot switch
    {
        UnitSoundSlot.Attack => Attack,
        UnitSoundSlot.Orders => Orders,
        UnitSoundSlot.Explosion => Explosion,
        UnitSoundSlot.Bomb => Bomb,
        UnitSoundSlot.Crash => Crash,
        UnitSoundSlot.Sputter => Sputter,
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };
}

/// <summary>Trusted child of an open unit-rule draft. Selected bytes never identify an input path.</summary>
public sealed record UnitSoundEdit(ulong Revision, ulong Session, int Row, UnitSoundSlot Slot, OpenCiv2.Base.OwnedList<byte>? Wave);
public sealed record UnitSoundInspection(ulong Revision, ulong Session, int Row, string Name,
    UnitSoundChoices Choices, string ScenarioDirectory);
public sealed record UnitSoundResult(InputReceipt Receipt, bool? Exported);
public sealed record UnitSoundDirectory(string Path, bool Succeeded, bool Exists);
public sealed record UnitSoundPublication(string Destination, OpenCiv2.Base.OwnedList<byte> Wave);
public interface IUnitSoundEditor
{
    UnitSoundInspection? Inspect(int row);
    UnitSoundResult Apply(UnitSoundEdit edit);
}
