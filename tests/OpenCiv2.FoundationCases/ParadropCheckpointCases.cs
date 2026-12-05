using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // U05 §9: captured origin/target operands, original landing and post-capture continuing actor.
    private static ParadropFixture CloneDrop(ParadropFixture f)
    {
        var life = CloneElimination(f.Capture.Life); life.Recreate = owner => Creation(life.Data, owner, life.Random);
        return new(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(life), f.Capture.Theft.Retained is not null))) { Failure = f.Failure };
    }
    private static void EqualDropWorld(ParadropFixture f, ParadropFixture clone)
    {
        Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.World, clone.Data.Process));
        Equal(f.Capture.Life.Random.Capture(), clone.Capture.Life.Random.Capture());
    }
    private static void ClearDropEffects(ParadropFixture f)
    {
        f.Effects.Clear(); f.Rejections.Clear(); f.Announcements.Clear(); f.AttackNotices.Clear(); f.Animations.Clear();
        f.Capture.Notices.Clear(); f.Capture.Order.Clear(); f.Capture.Draws.Clear(); f.Capture.Partisans.Clear(); f.Capture.Ships.Clear(); f.Capture.Upgrades.Clear();
    }
    private static void EqualDropEffects(ParadropFixture f, ParadropFixture clone)
    {
        Sequence(f.Effects, clone.Effects); Sequence(f.Rejections, clone.Rejections); Sequence(f.Announcements, clone.Announcements);
        Sequence(f.AttackNotices, clone.AttackNotices); Sequence(f.Animations, clone.Animations);
        Sequence(f.Capture.Notices, clone.Capture.Notices); Sequence(f.Capture.Order, clone.Capture.Order); Sequence(f.Capture.Draws, clone.Capture.Draws);
        Sequence(f.Capture.Partisans, clone.Capture.Partisans); Sequence(f.Capture.Ships, clone.Capture.Ships); Sequence(f.Capture.Upgrades, clone.Capture.Upgrades);
    }
    private static void ParadropCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 5))
        {
            bool rejected = variant is 1 or 4;
            var f = new ParadropFixture(rejected ? [] : DropRolls());
            if (variant is 1 or 3) { f.Data.Unit(0).MovesUsed = 4; f.Data.Unit(0).Flags.Paradropped = true; }
            if (variant == 2) f.World.Map.TileAt(f.Data.Unit(0).Position).Features |= MapFeatures.CitySite;
            if (variant == 4) f.World.Map.TileAt(DropTarget).Terrain = Terrain.Ocean;
            using var op = variant is 1 or 2 ? f.Drop.BeginPlayer(new(0), DropTarget, "drop") : f.Begin();
            var saved = op.Capture(); var clone = CloneDrop(f); EqualDropWorld(f, clone);
            using var restored = clone.Drop.Restore(saved); Equal(saved, restored.Capture()); EqualDropWorld(f, clone); Equal(0, clone.Effects.Count);
            Equal(null, op.Resume(new(99))); Equal(null, restored.Resume(new(99))); Equal(true, restored.Completed); Equal(!rejected, restored.Landed);
            Equal(op.Capture(), restored.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
            int effects = clone.Effects.Count; using var terminal = clone.Drop.Restore(restored.Capture()); terminal.Resume(new(1));
            Equal(restored.Capture(), terminal.Capture()); Equal(effects, clone.Effects.Count); EqualDropWorld(f, clone);
            f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ParadropCheckpointAttack()
    {
        foreach (int variant in Enumerable.Range(0, 3))
        {
            var rolls = variant == 2 ? DropRolls() : []; if (variant == 2) rolls.Add(DropCaptureParity());
            var f = new ParadropFixture(rolls); f.World.Civilizations[1].Treaties[2].Peace = true;
            using var op = f.Begin(new(12, 8)); var pending = op.Resume(); Equal(true, pending is ParadropDecision.Attack);
            if (variant == 1) f.World.Civilizations[1].Government = Government.Democracy;
            f.Data.Rules.Cosmic = f.Data.Rules.Cosmic with { ParadropRange = 1 };
            f.Data.Stacks.Relocate(0, new(10, 10), false); f.World.Map.TileAt(new(12, 8)).Owner = 3;
            f.World.Names[2].Tribe = "Changed target";
            var saved = op.Capture(); Equal(new MapPoint(10, 8), saved.Entry!.Origin); Equal(6, saved.Entry.Range); Equal(2, saved.Entry.TargetOwner);
            var clone = CloneDrop(f); using var restored = clone.Drop.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Resume()); EqualDropWorld(f, clone);
            ClearDropEffects(f); Equal(op.Resume(new(variant == 0 ? 0 : 1)), restored.Resume(new(variant == 0 ? 0 : 1)));
            if (variant == 2)
            {
                Equal(true, restored.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Window });
                Equal(ParadropPhase.Capture, restored.Capture().Phase); Equal(true, restored.Landed);
                Equal(op.Resume(new(0)), restored.Resume(new(0)));
            }
            Equal(true, restored.Completed); Equal(variant == 2, restored.Landed);
            Equal(op.Capture(), restored.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
            f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ParadropCheckpointCapture()
    {
        foreach (bool grant in new[] { false, true })
        {
            var choices = DropRolls(); choices.Add(DropCaptureParity()); var f = new ParadropFixture(choices, retainGrants: grant);
            f.Data.Unit(0).Flags.Garrison = true;
            if (grant) f.Capture.Theft.Known(AdvanceIds.Monarchy);
            var op = f.Begin(new(12, 8));
            if (grant)
            {
                Equal(true, op.Resume() is ParadropDecision.Capture { Decision: CityCaptureDecision.Technology });
                var saved = op.Capture(); var clone = CloneDrop(f); using var restored = clone.Drop.Restore(saved);
                Equal(saved, restored.Capture()); EqualDropWorld(f, clone); ClearDropEffects(f);
                Equal(op.Resume(new(AdvanceIds.Monarchy)), restored.Resume(new(AdvanceIds.Monarchy)));
                Equal(true, restored.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Grant });
                var held = restored.Capture(); restored.Dispose(); using var resumed = clone.Drop.Restore(held);
                Equal(held, resumed.Capture()); Equal(op.Resume(new(0)), resumed.Resume(new(0)));
                Equal(true, resumed.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Window });
                Equal(op.Resume(new(0)), resumed.Resume(new(0))); Equal(true, resumed.Completed);
                Equal(op.Capture(), resumed.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
                f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed(); op.Dispose();
            }
            else
            {
                using (op)
                {
                    Equal(true, op.Resume() is ParadropDecision.Capture { Decision: CityCaptureDecision.Window });
                    f.Data.AddUnit(3, 1, 4, DropTarget); f.Data.Unit(3).Flags.Garrison = true; f.Data.Unit(3).Damage = 7;
                    f.World.Globals.MovingUnit = new(3); var saved = op.Capture(); Equal(new UnitSlot(0), saved.Actor);
                    var clone = CloneDrop(f); using var restored = clone.Drop.Restore(saved);
                    Equal(saved, restored.Capture()); EqualDropWorld(f, clone); Equal(0, clone.Effects.Count); ClearDropEffects(f);
                    Equal(op.Resume(new(0)), restored.Resume(new(0))); Equal(true, restored.Completed); Equal(new UnitSlot(3), restored.Capture().Actor);
                    Equal(true, clone.Data.Unit(0).Flags.Paradropped); Equal(true, clone.Data.Unit(0).Flags.Garrison);
                    Equal(false, clone.Data.Unit(3).Flags.Garrison); Equal(false, clone.Data.Unit(3).Flags.Paradropped); Equal((byte)7, clone.Data.Unit(3).Damage);
                    Equal(op.Capture(), restored.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone); Equal("city:3,status", string.Join(',', clone.Effects));
                    f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
                }
            }
        }
    }
    private static void ParadropCheckpointContact()
    {
        foreach (bool grant in new[] { false, true })
        {
            byte[]? expected = null; string[]? expectedEffects = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ParadropContactFixture();
                if (grant)
                {
                    f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.World.Multiplayer.LocalHuman = 1;
                    ScenarioLibrary(f.Life.Diplomacy.Grant); f.Permission.Values.Actions.GiveTechnology = true;
                    f.Permission.Values.GiveTechCiv = 2; f.Permission.Values.GiveTech = AdvanceIds.Monarchy;
                }
                var op = f.F.Begin(); op.Resume();
                void Replace()
                {
                    if (!restore) return;
                    var saved = op.Capture(); var pending = op.Pending; var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    var random = f.F.Capture.Life.Random.Capture(); var eventRandom = f.Life.Random.Capture(); int effects = f.F.Effects.Count;
                    op.Dispose(); op = f.F.Drop.Restore(saved); Equal(saved, op.Capture()); Equal(pending, op.Pending);
                    Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.Capture.Life.Random.Capture()); Equal(eventRandom, f.Life.Random.Capture()); Equal(effects, f.F.Effects.Count);
                }
                Replace();
                if (grant) { Equal(true, op.Resume(new(0)) is ParadropDecision.Contact { Decision: DiplomaticContactDecision.Scenario { Value: ScenarioText } }); Replace(); }
                f.World.Globals.MovingUnit = new(10); f.Data.Unit(0).Damage = 3;
                using (op)
                {
                    Equal(new UnitSlot(0), op.Capture().Actor); Equal(null, op.Resume(new(0))); Equal(true, op.Completed);
                    Equal(false, f.Data.Unit(0).Flags.Garrison); Equal((byte)3, f.Data.Unit(0).Damage); Equal(1, f.F.Effects.Count(e => e == "status"));
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    if (expected is null) { expected = bytes; expectedEffects = f.F.Effects.ToArray(); }
                    else { Sequence(expected, bytes); Sequence(expectedEffects!, f.F.Effects); }
                    f.Consumed();
                }
            }
        }
    }
    private static void ParadropCheckpointAdmission()
    {
        var f = new ParadropFixture(); f.World.Civilizations[1].Treaties[2].Peace = true;
        using var op = f.Begin(new(12, 8)); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Original = new(ushort.MaxValue) }, initial with { Actor = new(1) }, initial with { Landed = true },
            initial with { Phase = (ParadropPhase)99 }, initial with { Call = "" }, initial with { Phase = ParadropPhase.Revelation },
            saved with { Entry = null }, saved with { Entry = saved.Entry! with { Range = -1 } }, saved with { Entry = saved.Entry! with { TargetOwner = null } }, saved with { Attack = null },
            saved with { Entry = saved.Entry! with { Owner = 3 } }, saved with { Attack = saved.Attack! with { ProtectedFlags = default } },
            saved with { PresentationFailures = new([null!]) }, saved with { Phase = ParadropPhase.Completed } })
        { Throws<ArgumentException>(() => f.Drop.Restore(bad)); }
        Throws<ArgumentNullException>(() => f.Drop.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(new(1)));
        var broken = new ParadropFixture(DropRolls()) { Failure = "animate" }; using var failed = broken.Begin();
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new ParadropFixture(DropRolls()); Paradrop.Operation? current = null;
        guard.Observe = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guard.Begin()) { guard.Complete(current); Equal(true, current.CanCapture); }
        var captureChoices = DropRolls(); captureChoices.Add(DropCaptureParity()); var city = new ParadropFixture(captureChoices);
        using var captured = city.Begin(new(12, 8)); captured.Resume(); var held = captured.Capture();
        foreach (var bad in new[] { held with { Capture = null }, held with { Call = "wrong" }, held with { Actor = new(1) },
            held with { Landed = false }, held with { Capture = held.Capture! with { NewOwner = 3 } } })
        { Throws<ArgumentException>(() => city.Drop.Restore(bad)); }
        var contact = new ParadropContactFixture(); using var meeting = contact.F.Begin(); meeting.Resume(); var live = meeting.Capture();
        foreach (var bad in new[] { live with { Revelation = null }, live with { Actor = new(1) }, live with { Original = new(1) }, live with { Call = "wrong" },
            live with { Revelation = live.Revelation! with { AllowContact = false } } })
        { Throws<ArgumentException>(() => contact.F.Drop.Restore(bad)); }
    }
}
