using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CombatEntry CheckpointEntryService(RevelationFixture data, GameplayRandom random, CombatWorkspace state,
        List<AttackNotice> attacks, List<CombatTreatyNotice> treaties, Action? onNotice = null)
    {
        var changes = new GovernmentChanges(data.World, data.Process.Rules, data.Stacks,
            _ => throw new InvalidOperationException("Unexpected player government choice"),
            _ => throw new InvalidOperationException("Unexpected player rate choice"), _ => { });
        return new(data.World, data.Process.Rules, state, random, new(data.World, data.Process.Rules, attacks.Add),
            War(data, new(), random), new(data.World, data.Process.Rules, changes, random),
            notice => { treaties.Add(notice); onNotice?.Invoke(); });
    }
    // U06 execution entry: restore the charge and accepted V04 warning, then use live alliance/difficulty.
    private static void CombatEntryCheckpointWarning()
    {
        foreach (int variant in Enumerable.Range(0, 4))
            foreach (bool execute in new[] { false, true })
            {
                var f = new CombatEntryFixture(); f.World.Civilizations[1].Treaties[2].Peace = true;
                f.State.TreatyNotices[0] = true; f.State.AllyWarnings[0] = 7; f.State.ActiveUnitLost = true;
                using var op = f.Begin(execute, attack: 9); var question = op.Resume(); Equal(true, question is not null);
                Equal(execute ? (byte)3 : (byte)0, f.Data.Unit(3).MovesUsed);
                f.World.Civilizations[1].Treaties[2].Alliance = variant == 2;
                f.World.Globals.Difficulty = Difficulty.Chieftain;
                f.World.Names[2] = new() { Tribe = "Changed", Adjective = "Changed" }; CustomCivilizationNames(f.World, f.Data.Process.Rules, 2);
                var saved = op.Capture(); var clone = CloneRecreation(f.Data, f.Random); var state = CombatWorkspace.Restore(saved.Workspace);
                List<AttackNotice> attacks = []; List<CombatTreatyNotice> treaties = [];
                var service = CheckpointEntryService(clone.Data, clone.Random, state, attacks, treaties);
                using var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(question, restored.Resume());
                Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
                Equal(0, attacks.Count); Equal(0, treaties.Count); Equal(f.Random.Capture(), clone.Random.Capture());
                int answer = variant == 0 ? 0 : variant == 3 ? 2 : 1;
                op.Resume(answer); restored.Resume(answer); Equal(op.Capture(), restored.Capture());
                Equal(variant != 1, restored.Result!.Cancelled); Equal(variant == 1 ? 18 : 9, restored.Result.Combat.Attack);
                Equal(execute ? (byte)3 : (byte)0, clone.Data.Unit(3).MovesUsed);
                Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
                Sequence(f.AttackNotices, attacks); Sequence(f.TreatyNotices, treaties); Equal(f.Random.Capture(), clone.Random.Capture());
                using var terminal = service.Restore(restored.Capture()); terminal.Resume(1); Equal(restored.Capture(), terminal.Capture());
            }
    }
    private static void CombatEntryCheckpointAdmission()
    {
        foreach (bool sneak in new[] { false, true })
        {
            var f = new CombatEntryFixture(sneak ? [SneakChoice(99), CombatGovernmentChoice(2)] : []);
            if (sneak)
            {
                f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.World.Civilizations[1].Government = Government.Republic;
                f.World.Civilizations[2].Treaties[1].Peace = true;
            }
            using var op = f.Begin(); var saved = op.Capture(); var clone = CloneRecreation(f.Data, f.Random); var state = CombatWorkspace.Restore(saved.Workspace);
            List<AttackNotice> attacks = []; List<CombatTreatyNotice> treaties = [];
            var service = CheckpointEntryService(clone.Data, clone.Random, state, attacks, treaties);
            using var restored = service.Restore(saved); Equal(saved, restored.Capture()); op.Resume(); restored.Resume();
            Equal(op.Capture(), restored.Capture()); Sequence(f.TreatyNotices, treaties);
            Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
            Equal(f.Random.Capture(), clone.Random.Capture()); clone.Random.RequireChoicesConsumed();
        }
        var pending = new CombatEntryFixture(); pending.World.Civilizations[1].Treaties[2].Peace = true;
        using var active = pending.Begin(); var initial = active.Capture(); active.Resume(); var held = active.Capture();
        foreach (var bad in new[] { initial with { Started = true }, initial with { Call = "" }, initial with { Combat = initial.Combat with { AttackerOwner = 8 } },
            held with { Started = false }, held with { Attack = null }, held with { Attack = held.Attack! with { Actor = 2 } },
            held with { Attack = held.Attack! with { ProtectedFlags = default } }, held with { Result = new(held.Combat, false, false) } })
        { Throws<ArgumentException>(() => pending.Entry.Restore(bad)); }
        pending.State.ExplosionKind++;
        Throws<ArgumentException>(() => pending.Entry.Restore(held)); pending.State.ExplosionKind--;
        active.Resume(0); var completed = active.Capture();
        Throws<ArgumentException>(() => pending.Entry.Restore(completed with { Result = completed.Result! with { ForceWar = true } }));
        Throws<ArgumentException>(() => pending.Entry.Restore(completed with { Result = completed.Result! with { Combat = completed.Combat with { Defense = 0 } } }));
        Throws<ArgumentNullException>(() => CombatEntry.ValidateState(null!)); active.Dispose(); Equal(false, active.CanCapture);
        Throws<InvalidOperationException>(() => active.Capture());
        var broken = new CombatEntryFixture() { FailNotice = true }; broken.World.Globals.HumanPlayers = CivilizationSet.Only(2);
        broken.World.Civilizations[2].Treaties[1].Peace = true; using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume());
        Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new CombatEntryFixture(); guard.World.Globals.HumanPlayers = CivilizationSet.Only(2); guard.World.Civilizations[2].Treaties[1].Peace = true;
        CombatEntry.Operation? current = null;
        var guarded = CheckpointEntryService(guard.Data, guard.Random, guard.State, [], [], () =>
        { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); });
        using (current = guarded.Begin(guard.Prepare(), new(false, true), "entry")) { current.Resume(); Equal(true, current.CanCapture); }
    }
    // U06 finite batches: preserve next primary/reroll ordinal, completed hits and shared animation state.
    private static void CombatRoundsCheckpointBatches()
    {
        foreach (bool reroll in new[] { false, true })
        {
            var f = new CombatFixture(); var prepared = f.Prepare() with { Attack = 8, Defense = 4, AttackFirepower = 5, DefenderReroll = reroll };
            List<Choice> choices = [];
            for (int i = 0; i < 2; ++i)
            {
                choices.Add(CombatChoice("U06.round.attack", 8, 7, i)); choices.Add(CombatChoice("U06.round.defense", 4, 0, i));
                if (reroll) { choices.Add(CombatChoice("U06.reroll.attack", 8, 2, i)); choices.Add(CombatChoice("U06.reroll.defense", 4, 2, i)); }
            }
            var random = CombatRandom(choices.ToArray()); var effects = new RoundEffects(); f.State.AnyViewer = f.State.Seen[1] = true;
            using var op = RoundService(f, random, effects).Begin(prepared, "fight", 1); Equal(null, op.Advance());
            Equal(1, op.Rounds); Equal((byte)5, f.Data.Unit(2).Damage); Equal(true, f.State.ExplosionShown);
            // Captured strengths/firepower persist. The interval must not be recomputed from the changed maximum HP.
            f.Data.Rules.Units[10] = f.Data.Rules.Units[10] with { HitPoints = 30, Attack = 0, Firepower = 0 };
            f.Attacker.Damage = 3; f.State.Seen[0] = true; f.State.TreatyNotices[0] = true; f.State.AllyWarnings[0] = -7;
            var saved = op.Capture(); var clone = CloneRecreation(f.Data, random); var state = CombatWorkspace.Restore(saved.Workspace); var cloneEffects = new RoundEffects();
            var service = new CombatRounds(clone.Data.World, clone.Data.Rules, clone.Random, state, cloneEffects);
            using var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(random.Capture(), clone.Random.Capture()); Equal(0, cloneEffects.Calls.Count);
            effects.Calls.Clear(); Equal(null, op.Advance()); Equal(null, restored.Advance()); Equal(2, restored.Rounds); Equal(5, state.AnimationInterval);
            Equal(27, op.Advance()); Equal(27, restored.Advance()); Equal(op.Capture(), restored.Capture()); Sequence(effects.Calls, cloneEffects.Calls);
            Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
            Equal(random.Capture(), clone.Random.Capture()); random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
            using var terminal = service.Restore(restored.Capture()); Equal(27, terminal.Advance()); Equal(restored.Capture(), terminal.Capture());
        }
    }
    private static void CombatRoundsCheckpointLiveAndEntry()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var f = new CombatFixture(); var prepared = f.Prepare() with { Attack = 0, Defense = 1, DefenseFirepower = variant == 3 ? -1 : 0 };
            if (variant == 0) f.Data.Rules.Units[10] = f.Data.Rules.Units[10] with { Abilities = new() { DestroyedAfterAttack = true }, HitPoints = 0 };
            f.State.Seen[1] = true; f.State.ExplosionShown = true;
            var random = CombatRandom(); var effects = new RoundEffects(); using var op = RoundService(f, random, effects).Begin(prepared, "fight", 1);
            if (variant != 0) Equal(null, op.Advance());
            if (variant == 2) f.World.Globals.Rules.NormalCombat = false;
            var saved = op.Capture(); var clone = CloneRecreation(f.Data, random); var state = CombatWorkspace.Restore(saved.Workspace); var cloneEffects = new RoundEffects();
            var service = new CombatRounds(clone.Data.World, clone.Data.Rules, clone.Random, state, cloneEffects);
            using var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(0, cloneEffects.Calls.Count); effects.Calls.Clear();
            Equal(op.Advance(), restored.Advance()); Equal(variant == 1 ? null : (int?)0, restored.Result); Equal(op.Capture(), restored.Capture());
            Sequence(effects.Calls, cloneEffects.Calls); Equal(random.Capture(), clone.Random.Capture());
            Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
            if (variant == 1) { Equal(2, restored.Rounds); Equal(null, restored.Advance()); Equal(3, restored.Rounds); }
        }
    }
    private static void CombatRoundsCheckpointAdmission()
    {
        var f = new CombatFixture(); var random = CombatRandom(); var prepared = f.Prepare() with { Attack = 0, Defense = 1, DefenseFirepower = 0 };
        var effects = new RoundEffects(); var service = RoundService(f, random, effects); using var op = service.Begin(prepared, "fight", 1);
        var initial = op.Capture(); op.Advance(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Rounds = 1 }, initial with { Result = 0 }, initial with { Started = true }, saved with { RoundBudget = 0 }, saved with { Call = "" },
            saved with { Rounds = -1 }, saved with { Result = -1 }, saved with { Combat = saved.Combat with { Defender = new(ushort.MaxValue) } } })
        { Throws<ArgumentException>(() => service.Restore(bad)); }
        f.State.AnimationInterval++;
        Throws<ArgumentException>(() => service.Restore(saved)); f.State.AnimationInterval--;
        Throws<ArgumentNullException>(() => CombatRounds.ValidateState(null!));
        foreach (var bad in new[] { saved.Workspace with { Seen = new([]) }, saved.Workspace with { City = new(ushort.MaxValue) },
            saved.Workspace with { LastSound = (CombatSound)999 }, saved.Workspace with { AnimationDefender = new(ushort.MaxValue) } })
        { Throws<ArgumentException>(() => CombatWorkspace.Restore(bad)); }
        var detached = saved.Workspace; f.State.Seen[0] = !f.State.Seen[0]; Equal(false, detached.Seen[0]); f.State.Seen[0] = false;
        using var overflow = service.Restore(saved with { Rounds = int.MaxValue }); Throws<OverflowException>(() => overflow.Advance());
        Equal(false, overflow.CanCapture); Throws<InvalidOperationException>(() => overflow.Capture());
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var failedFixture = new CombatFixture(); failedFixture.State.AnyViewer = failedFixture.State.Seen[1] = true; failedFixture.Attacker.Damage = 4;
        using var failed = RoundService(failedFixture, CombatRandom(), new() { Fail = "publish" }).Begin(prepared with { DefenseFirepower = 1 }, "fight");
        Throws<InvalidOperationException>(() => failed.Advance()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        f.State.AnyViewer = f.State.Seen[1] = true; f.Attacker.Damage = 4; CombatRounds.Operation? current = null;
        effects.OnEffect = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Advance()); };
        using (current = service.Begin(prepared with { DefenseFirepower = 1 }, "fight", 1)) { current.Advance(); Equal(true, current.CanCapture); }
    }
}
