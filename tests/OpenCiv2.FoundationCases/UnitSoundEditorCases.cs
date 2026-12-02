using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S04 §12: explicit authored branch/priority vectors, independent of combat presentation.
    private static void UnitSoundPriority()
    {
        var both = new UnitAbilities { DestroyedAfterAttack = true, Submarine = true };
        for (int type = 0; type < 62; ++type)
        { Equal(new UnitSoundChoices(), UnitRuleSounds.Select(type, 0, RuleDomain.Air, 0, both)); }
        UnitSoundEffect[] fixedEffects = [UnitSoundEffect.CustomLand, UnitSoundEffect.CustomShip, UnitSoundEffect.CustomAir,
            UnitSoundEffect.Extra1, UnitSoundEffect.Extra2, UnitSoundEffect.Extra3, UnitSoundEffect.Extra4,
            UnitSoundEffect.Extra5, UnitSoundEffect.Extra6, UnitSoundEffect.Extra7, UnitSoundEffect.Extra8];
        foreach (var domain in new[] { RuleDomain.Land, RuleDomain.Sea, RuleDomain.Air })
            for (int i = 0; i < fixedEffects.Length; ++i)
            { Equal(new UnitSoundChoices(Attack: fixedEffects[i]), UnitRuleSounds.Select(51 + i, 100, domain, 0, both)); }
        foreach (int attack in new[] { -128, -1, 1, 98 })
        { Equal(new UnitSoundChoices(Attack: UnitSoundEffect.Missile), UnitRuleSounds.Select(29, attack, RuleDomain.Air, 0, both)); }
        foreach (int attack in new[] { 99, 100, 127 })
        { Equal(new UnitSoundChoices(Attack: UnitSoundEffect.NuclearExplosion), UnitRuleSounds.Select(41, attack, RuleDomain.Sea, 1, both)); }
        Throws<ArgumentOutOfRangeException>(() => UnitRuleSounds.Select(-1, 0, RuleDomain.Land, 0, default));
        Throws<ArgumentOutOfRangeException>(() => UnitRuleSounds.Select(62, 0, RuleDomain.Land, 0, default));
        Throws<ArgumentOutOfRangeException>(() => _ = new UnitSoundChoices()[(UnitSoundSlot)6]);
    }
    private static void UnitSoundAirAndSea()
    {
        foreach (int type in new[] { 0, 29, 30, 50 })
        {
            bool old = type < 30;
            Equal(new UnitSoundChoices(Attack: UnitSoundEffect.HelicopterShot, Crash: old ? UnitSoundEffect.DiveCrash : UnitSoundEffect.JetCrash),
                UnitRuleSounds.Select(type, 1, RuleDomain.Air, 0, new() { Submarine = true }));
            foreach (int range in new[] { -128, -1, 1, 127 })
            {
                var expected = old ? new UnitSoundChoices(Attack: UnitSoundEffect.AirCombat, Bomb: UnitSoundEffect.DiveBomb, Crash: UnitSoundEffect.DiveCrash, Sputter: UnitSoundEffect.EngineSputter)
                    : new UnitSoundChoices(Attack: UnitSoundEffect.JetCombat, Bomb: UnitSoundEffect.JetBomb, Crash: UnitSoundEffect.JetCrash, Sputter: UnitSoundEffect.JetSputter);
                var actual = UnitRuleSounds.Select(type, 1, RuleDomain.Air, range, default); Equal(expected, actual);
                Equal(expected.Bomb, actual[UnitSoundSlot.Bomb]); Equal(expected.Crash, actual[UnitSoundSlot.Crash]); Equal(expected.Sputter, actual[UnitSoundSlot.Sputter]);
            }
        }
        for (int type = 0; type < 51; ++type)
        {
            Equal(new UnitSoundChoices(Attack: UnitSoundEffect.Torpedoes), UnitRuleSounds.Select(type, 1, RuleDomain.Sea, 0, new() { Submarine = true }));
            Equal(new UnitSoundChoices(Orders: type is >= 37 and <= 40 ? UnitSoundEffect.NavalBattle : UnitSoundEffect.BigGun, Explosion: UnitSoundEffect.LargeExplosion),
                UnitRuleSounds.Select(type, 1, RuleDomain.Sea, 0, default));
        }
    }
    private static void UnitSoundLand()
    {
        var expected = Enumerable.Repeat(new UnitSoundChoices(Attack: UnitSoundEffect.SwordFight), 51).ToArray();
        void Attack(UnitSoundEffect sound, params int[] types) { foreach (int type in types) { expected[type] = new(Attack: sound); } }
        Attack(UnitSoundEffect.Elephant, 17); Attack(UnitSoundEffect.SwordHorse, 15, 16, 18, 19);
        Attack(UnitSoundEffect.Cavalry, 20, 21); Attack(UnitSoundEffect.Infantry, 7, 9, 10, 11);
        Attack(UnitSoundEffect.MachineGuns, 8, 12, 13, 14); Attack(UnitSoundEffect.Catapult, 23);
        expected[22] = new(Orders: UnitSoundEffect.MediumGun, Explosion: UnitSoundEffect.LargeExplosion);
        foreach (int type in new[] { 24, 25, 26 }) { expected[type] = expected[22] with { Attack = UnitSoundEffect.Fire }; }
        foreach (var domain in new[] { RuleDomain.Land, (RuleDomain)255 })
            for (int type = 0; type < expected.Length; ++type)
            {
                var actual = UnitRuleSounds.Select(type, -1, domain, 5, new() { Submarine = true }); Equal(expected[type], actual);
                Equal(expected[type].Attack, actual[UnitSoundSlot.Attack]); Equal(expected[type].Orders, actual[UnitSoundSlot.Orders]);
                Equal(expected[type].Explosion, actual[UnitSoundSlot.Explosion]); Equal(null, actual[UnitSoundSlot.Bomb]);
                Equal(null, actual[UnitSoundSlot.Crash]); Equal(null, actual[UnitSoundSlot.Sputter]);
            }
    }
    private static void UnitSoundStagedDraft()
    {
        var rules = EditableUnits(); rules.Units[29] = rules.Units[29] with { Attack = 255, Domain = RuleDomain.Air, Range = 128, Abilities = new() { DestroyedAfterAttack = true } };
        var original = rules.Snapshot(); var editor = new ClassicUnitRuleEditor(rules, new());
        Equal(new UnitSoundChoices(Attack: UnitSoundEffect.Missile), editor.SoundChoices(29));
        editor.Rename(29, "Battleship"); editor.Abilities(29, 0, default);
        Equal(new UnitSoundChoices(Attack: UnitSoundEffect.AirCombat, Bomb: UnitSoundEffect.DiveBomb, Crash: UnitSoundEffect.DiveCrash, Sputter: UnitSoundEffect.EngineSputter), editor.SoundChoices(29));
        editor.SetFields(29, editor.Rows[29].Fields with { Attack = 2, Range = 0 });
        Equal(new UnitSoundChoices(Attack: UnitSoundEffect.HelicopterShot, Crash: UnitSoundEffect.DiveCrash), editor.SoundChoices(29));
        editor.Abilities(29, 0, new() { DestroyedAfterAttack = true }); editor.SetFields(29, editor.Rows[29].Fields with { Attack = 99 });
        Equal(new UnitSoundChoices(Attack: UnitSoundEffect.NuclearExplosion), editor.SoundChoices(29));
        var storage = new RuleExportStorage(); var sound = ClassicUnitSoundFile.Prepare("scenario", editor.SoundChoices(29).Attack!.Value, new byte[] { 1, 2, 3 }, _ => true);
        ClassicUnitSoundFile.Publish(storage, sound); editor.Cancel(); Equal(original, rules.Snapshot());
        BytesEqual(new byte[] { 1, 2, 3 }, storage.Files["scenario\\SOUND\\NUKEXPLO.WAV"]);
        Throws<InvalidOperationException>(() => editor.SoundChoices(29));
        var applied = new ClassicUnitRuleEditor(rules, new()); applied.Apply(() => { }); Throws<InvalidOperationException>(() => applied.SoundChoices(0));
    }
    private static void UnitSoundCatalogAndFiles()
    {
        // P10 §18's exact stems, including the three hyphens in FIRE---.
        (UnitSoundEffect Effect, string Stem)[] catalog =
        [
            (UnitSoundEffect.AirCombat, "AIRCOMBT"), (UnitSoundEffect.BigGun, "BIGGUN"), (UnitSoundEffect.Catapult, "CATAPULT"),
            (UnitSoundEffect.Cavalry, "CAVALRY"), (UnitSoundEffect.DiveCrash, "DIVCRASH"), (UnitSoundEffect.DiveBomb, "DIVEBOMB"),
            (UnitSoundEffect.Elephant, "ELEPHANT"), (UnitSoundEffect.EngineSputter, "ENGNSPUT"), (UnitSoundEffect.Fire, "FIRE---"),
            (UnitSoundEffect.HelicopterShot, "HELISHOT"), (UnitSoundEffect.Infantry, "INFANTRY"), (UnitSoundEffect.LargeExplosion, "LARGEXPL"),
            (UnitSoundEffect.MachineGuns, "MCHNGUNS"), (UnitSoundEffect.MediumGun, "MEDGUN"), (UnitSoundEffect.Missile, "MISSILE"),
            (UnitSoundEffect.NavalBattle, "NAVBTTLE"), (UnitSoundEffect.NuclearExplosion, "NUKEXPLO"), (UnitSoundEffect.SwordFight, "SWORDFGT"),
            (UnitSoundEffect.SwordHorse, "SWRDHORS"), (UnitSoundEffect.Torpedoes, "TORPEDOS"), (UnitSoundEffect.JetSputter, "JETSPUTR"),
            (UnitSoundEffect.JetCrash, "JETCRASH"), (UnitSoundEffect.JetBomb, "JETBOMB"), (UnitSoundEffect.JetCombat, "JETCOMBT"),
            (UnitSoundEffect.CustomLand, "CUSTOM1"), (UnitSoundEffect.CustomShip, "CUSTOM2"), (UnitSoundEffect.CustomAir, "CUSTOM3"),
            (UnitSoundEffect.Extra1, "EXTRA1"), (UnitSoundEffect.Extra2, "EXTRA2"), (UnitSoundEffect.Extra3, "EXTRA3"), (UnitSoundEffect.Extra4, "EXTRA4"),
            (UnitSoundEffect.Extra5, "EXTRA5"), (UnitSoundEffect.Extra6, "EXTRA6"), (UnitSoundEffect.Extra7, "EXTRA7"), (UnitSoundEffect.Extra8, "EXTRA8")
        ];
        Equal(Enum.GetValues<UnitSoundEffect>().Length, catalog.Select(row => row.Effect).Distinct().Count());
        foreach (var row in catalog) { Equal(row.Stem + ".WAV", ClassicUnitSoundFile.FileName(row.Effect)); }
        foreach (string directory in new[] { "", "scenario", "scenario\\", "/scenario/" })
        {
            string parent = directory.Length == 0 || directory.EndsWith('/') || directory.EndsWith('\\') ? directory + "SOUND" : directory + "\\SOUND";
            var calls = new List<string>(); byte[] source = [0, 128, 255];
            var prepared = ClassicUnitSoundFile.Prepare(directory, UnitSoundEffect.Fire, source, path => { calls.Add(path); return true; });
            Sequence(new[] { parent }, calls); Equal(parent + "\\FIRE---.WAV", prepared.Destination); Equal(UnitSoundEffect.Fire, prepared.Effect);
            Array.Fill(source, (byte)17); BytesEqual(new byte[] { 0, 128, 255 }, prepared.Bytes.ToArray());
            var storage = new RuleExportStorage(); storage.Files[prepared.Destination] = [9]; storage.FailWrite = true;
            Throws<IOException>(() => ClassicUnitSoundFile.Publish(storage, prepared)); BytesEqual(new byte[] { 9 }, storage.Files[prepared.Destination]);
            storage.FailWrite = false; ClassicUnitSoundFile.Publish(storage, prepared);
            BytesEqual(new byte[] { 0, 128, 255 }, storage.Files[prepared.Destination]); Equal(1, storage.Files.Count);
            Sequence(new[] { "replace:" + prepared.Destination, "replace:" + prepared.Destination }, storage.Calls);
        }
        Throws<DirectoryNotFoundException>(() => ClassicUnitSoundFile.Prepare("scenario", UnitSoundEffect.Extra1, [], _ => false));
        Throws<IOException>(() => ClassicUnitSoundFile.Prepare("scenario", UnitSoundEffect.Extra1, [], _ => throw new IOException()));
        bool queried = false;
        Throws<ArgumentOutOfRangeException>(() => ClassicUnitSoundFile.Prepare("scenario", (UnitSoundEffect)999, [], _ => queried = true));
        Throws<ArgumentException>(() => ClassicUnitSoundFile.Prepare("bad\0path", UnitSoundEffect.Extra1, [], _ => queried = true)); Equal(false, queried);
    }
}
