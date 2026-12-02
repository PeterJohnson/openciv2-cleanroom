using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Classic;

/// <summary>Owned source bytes prepared before replacing a selected S04 sound resource.</summary>
public sealed class ClassicUnitSoundWrite
{
    public UnitSoundEffect Effect { get; }
    public string Destination { get; }
    public OwnedList<byte> Bytes { get; }
    internal ClassicUnitSoundWrite(UnitSoundEffect effect, string destination, ReadOnlySpan<byte> bytes)
    { Effect = effect; Destination = destination; Bytes = new(bytes.ToArray()); }
}

/// <summary>S04 §12/P10 §18 resource mapping and X01 prepared replacement.
/// A separate accepted sound write survives cancellation of its parent rule draft.
/// No SOUND folder is created, no home fallback or backup is selected, and failures propagate.
/// Source bytes are opaque here; the preview/import host owns WAV decoding and size policy.</summary>
public static class ClassicUnitSoundFile
{
    public static string FileName(UnitSoundEffect effect) => (effect switch
    {
        UnitSoundEffect.AirCombat => "AIRCOMBT",
        UnitSoundEffect.BigGun => "BIGGUN",
        UnitSoundEffect.Catapult => "CATAPULT",
        UnitSoundEffect.Cavalry => "CAVALRY",
        UnitSoundEffect.DiveCrash => "DIVCRASH",
        UnitSoundEffect.DiveBomb => "DIVEBOMB",
        UnitSoundEffect.Elephant => "ELEPHANT",
        UnitSoundEffect.EngineSputter => "ENGNSPUT",
        UnitSoundEffect.Fire => "FIRE---",
        UnitSoundEffect.HelicopterShot => "HELISHOT",
        UnitSoundEffect.Infantry => "INFANTRY",
        UnitSoundEffect.LargeExplosion => "LARGEXPL",
        UnitSoundEffect.MachineGuns => "MCHNGUNS",
        UnitSoundEffect.MediumGun => "MEDGUN",
        UnitSoundEffect.Missile => "MISSILE",
        UnitSoundEffect.NavalBattle => "NAVBTTLE",
        UnitSoundEffect.NuclearExplosion => "NUKEXPLO",
        UnitSoundEffect.SwordFight => "SWORDFGT",
        UnitSoundEffect.SwordHorse => "SWRDHORS",
        UnitSoundEffect.Torpedoes => "TORPEDOS",
        UnitSoundEffect.JetSputter => "JETSPUTR",
        UnitSoundEffect.JetCrash => "JETCRASH",
        UnitSoundEffect.JetBomb => "JETBOMB",
        UnitSoundEffect.JetCombat => "JETCOMBT",
        UnitSoundEffect.CustomLand => "CUSTOM1",
        UnitSoundEffect.CustomShip => "CUSTOM2",
        UnitSoundEffect.CustomAir => "CUSTOM3",
        UnitSoundEffect.Extra1 => "EXTRA1",
        UnitSoundEffect.Extra2 => "EXTRA2",
        UnitSoundEffect.Extra3 => "EXTRA3",
        UnitSoundEffect.Extra4 => "EXTRA4",
        UnitSoundEffect.Extra5 => "EXTRA5",
        UnitSoundEffect.Extra6 => "EXTRA6",
        UnitSoundEffect.Extra7 => "EXTRA7",
        UnitSoundEffect.Extra8 => "EXTRA8",
        _ => throw new ArgumentOutOfRangeException(nameof(effect))
    }) + ".WAV";

    public static ClassicUnitSoundWrite Prepare(string scenarioDirectory, UnitSoundEffect effect,
        ReadOnlySpan<byte> source, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(scenarioDirectory);
        ArgumentNullException.ThrowIfNull(exists);
        if (scenarioDirectory.Contains('\0'))
        { throw new ArgumentException("Scenario directory cannot contain NUL", nameof(scenarioDirectory)); }
        string name = FileName(effect);
        string directory = Join(scenarioDirectory, "SOUND");
        if (!exists(directory))
        { throw new DirectoryNotFoundException("Scenario SOUND resource is unavailable"); }
        return new(effect, Join(directory, name), source);
    }
    public static void Publish(IExportFileStorage storage, ClassicUnitSoundWrite prepared)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(prepared);
        storage.ReplaceAll(prepared.Destination, prepared.Bytes.ToArray());
    }
    private static string Join(string directory, string name) => directory.Length == 0 ? name
        : directory.EndsWith('/') || directory.EndsWith('\\') ? directory + name : directory + "\\" + name;
}
