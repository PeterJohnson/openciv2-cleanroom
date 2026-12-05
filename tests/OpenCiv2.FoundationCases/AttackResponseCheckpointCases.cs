using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static Choice ResponseCaptureParity() => Choice.Create(new("C09.capture.building-parity", "response/paradrop/capture"), new SamplingLaw.PrimaryModulo(2), ChoiceCode.Primary(0));
    private static void ResponseParatrooper(ParadropFixture f)
    {
        f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Abilities = new() { Paradrop = true } };
        f.Data.AddCity(2, 3, f.Data.Unit(0).Position); f.Data.Unit(0).MovesUsed = 4; f.Data.Unit(0).Flags.Garrison = true;
    }
    // A04 §9: preserve one-time selection/retasking, while actual U05/C09/W03 children own later choices.
    private static void ResponseCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var f = new ParadropFixture(variant == 1 ? ResponseDropChoices() : []);
            var target = variant is 1 or 2 ? DropTarget : new MapPoint(10, 12);
            if (variant is 1 or 2)
            { ResponseParatrooper(f); if (variant == 2) f.World.Map.TileAt(target).Terrain = Terrain.Ocean; }
            else
            {
                f.Data.Stacks.Relocate(0, new(8, 12), false); f.World.Paths.UniformCost = true;
                f.Data.Rules.Terrain[(int)Terrain.Grassland] = new() { MovementCost = 1 };
                if (variant == 3) f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Attack = 0 };
            }
            using var op = Response(f).Begin(1, target, "response"); var saved = op.Capture(); var clone = CloneDrop(f);
            using var restored = Response(clone).Restore(saved); Equal(saved, restored.Capture()); EqualDropWorld(f, clone); Equal(0, clone.Effects.Count);
            Equal(op.Resume(new(99)), restored.Resume(new(99))); Equal(true, restored.Completed);
            Equal(op.Capture(), restored.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
            Equal(variant == 0 ? 1 : 0, restored.RetaskedUnits); Equal(variant is 1 or 2 ? new UnitSlot(0) : (UnitSlot?)null, restored.Paratrooper);
            var done = restored.Capture(); clone.Data.Unit(0).Orders = UnitOrder.None; clone.Data.Unit(0).Destination = new(2, 2);
            var before = NativeWorldCodec.Encode(clone.World, clone.Data.Process); int effects = clone.Effects.Count;
            using var terminal = Response(clone).Restore(done); terminal.Resume(new(1)); Equal(done, terminal.Capture());
            Sequence(before, NativeWorldCodec.Encode(clone.World, clone.Data.Process)); Equal(effects, clone.Effects.Count);
            f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ResponseCheckpointSelection()
    {
        foreach (bool accept in new[] { false, true })
        {
            var choices = accept ? ResponseDropChoices() : []; if (accept) choices.Add(ResponseCaptureParity());
            var f = new ParadropFixture(choices); ResponseParatrooper(f); f.World.Civilizations[1].Treaties[2].Peace = true;
            using var op = Response(f).Begin(1, new(12, 8), "response"); Equal(true, op.Resume() is ParadropDecision.Attack);
            // Slot zero loses eligibility and another candidate appears after the actual permission decision.
            f.Data.Rules.Units[20] = f.Data.Rules.Units[0]; f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Abilities = default };
            f.Data.Unit(0).Flags.Garrison = false; f.Data.Unit(0).Flags.Paradropped = true;
            f.Data.AddUnit(1, 1, 20, new(16, 8)); f.Data.AddCity(3, 1, new(16, 8));
            var saved = op.Capture(); var clone = CloneDrop(f); using var restored = Response(clone).Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualDropWorld(f, clone); ClearDropEffects(f);
            Equal(op.Resume(new(accept ? 1 : 0)), restored.Resume(new(accept ? 1 : 0)));
            if (accept)
            {
                Equal(true, restored.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Window });
                Equal(op.Resume(new(0)), restored.Resume(new(0)));
            }
            Equal(true, restored.Completed); Equal(new UnitSlot(0), restored.Paratrooper); Equal(0, restored.RetaskedUnits);
            Equal(accept ? new MapPoint(12, 8) : new MapPoint(10, 8), clone.Data.Unit(0).Position);
            Equal(new MapPoint(16, 8), clone.Data.Unit(1).Position); Equal(UnitOrder.None, clone.Data.Unit(1).Orders);
            Equal(op.Capture(), restored.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
            f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ResponseCheckpointCaptureAndContact()
    {
        var choices = ResponseDropChoices(); choices.Add(ResponseCaptureParity()); var f = new ParadropFixture(choices, retainGrants: true);
        ResponseParatrooper(f); f.Capture.Theft.Known(AdvanceIds.Monarchy);
        using var op = Response(f).Begin(1, new(12, 8), "response"); Equal(true, op.Resume() is ParadropDecision.Capture { Decision: CityCaptureDecision.Technology });
        var saved = op.Capture(); var clone = CloneDrop(f); var restored = Response(clone).Restore(saved);
        Equal(saved, restored.Capture()); EqualDropWorld(f, clone); ClearDropEffects(f);
        Equal(op.Resume(new(AdvanceIds.Monarchy)), restored.Resume(new(AdvanceIds.Monarchy)));
        Equal(true, restored.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Grant });
        var grant = restored.Capture(); restored.Dispose(); restored = Response(clone).Restore(grant); Equal(grant, restored.Capture());
        using (restored)
        {
            Equal(op.Resume(new(0)), restored.Resume(new(0))); Equal(true, restored.Pending is ParadropDecision.Capture { Decision: CityCaptureDecision.Window });
            foreach (var data in new[] { f.Data, clone.Data })
            { data.AddUnit(3, 1, 4, DropTarget); data.Unit(3).Flags.Garrison = true; data.World.Globals.MovingUnit = new(3); }
            var held = restored.Capture(); using var resumed = Response(clone).Restore(held); restored.Dispose();
            Equal(held, resumed.Capture()); Equal(op.Resume(new(0)), resumed.Resume(new(0))); Equal(true, resumed.Completed);
            Equal(new UnitSlot(0), resumed.Paratrooper); Equal(false, clone.Data.Unit(3).Flags.Garrison);
            Equal(op.Capture(), resumed.Capture()); EqualDropWorld(f, clone); EqualDropEffects(f, clone);
            f.Capture.Life.Random.RequireChoicesConsumed(); clone.Capture.Life.Random.RequireChoicesConsumed();
        }
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var contact = new ParadropContactFixture(); ResponseParatrooper(contact.F);
            // This caller's identity supplies the actual U05 approach draws.
            contact.F.Capture.Life.Random.Restore(new GameplayRandom(new ControlledChoices(new(ResponseDropChoices())), contact.F.Capture.Life.Random.Context).Capture(), 1_000_000);
            var response = Response(contact.F).Begin(1, DropTarget, "response");
            Equal(true, response.Resume() is ParadropDecision.Contact { Decision: DiplomaticContactDecision.Scenario { Value: ScenarioText } });
            if (restore)
            {
                var state = response.Capture(); var pending = response.Pending; var bytes = NativeWorldCodec.Encode(contact.World, contact.Data.Process);
                var random = contact.F.Capture.Life.Random.Capture(); int effects = contact.F.Effects.Count; response.Dispose();
                response = Response(contact.F).Restore(state); Equal(state, response.Capture()); Equal(pending, response.Pending);
                Sequence(bytes, NativeWorldCodec.Encode(contact.World, contact.Data.Process)); Equal(random, contact.F.Capture.Life.Random.Capture()); Equal(effects, contact.F.Effects.Count);
            }
            using (response)
            {
                contact.World.Globals.MovingUnit = new(10); Equal(null, response.Resume(new(0))); Equal(true, response.Completed);
                Equal(new UnitSlot(0), response.Paratrooper); Equal(false, contact.Data.Unit(0).Flags.Garrison); Equal(0, response.RetaskedUnits);
                var bytes = NativeWorldCodec.Encode(contact.World, contact.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes); contact.Consumed();
            }
        }
    }
    private static void ResponseCheckpointAdmission()
    {
        var f = new ParadropFixture(); ResponseParatrooper(f); f.World.Civilizations[1].Treaties[2].Peace = true;
        using var op = Response(f).Begin(1, new(12, 8), "response"); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Owner = -1 }, initial with { Call = "" }, initial with { Completed = true },
            initial with { Paratrooper = new(0) }, initial with { RetaskedUnits = -1 }, initial with { PresentationFailures = new(["unexpected"]) },
            saved with { Drop = null }, saved with { Paratrooper = new(1) }, saved with { Target = DropTarget }, saved with { Owner = 2 },
            saved with { Drop = saved.Drop! with { Player = true } }, saved with { Call = "wrong" }, saved with { Completed = true } })
        { Throws<ArgumentException>(() => Response(f).Restore(bad)); }
        Throws<ArgumentNullException>(() => Response(f).Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(new(0)));
        var broken = new ParadropFixture(); ResponseParatrooper(broken); using var failed = Response(broken).Begin(1, DropTarget, "response");
        Throws<ChoiceException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new ParadropFixture(ResponseDropChoices()); ResponseParatrooper(guard); AttackResponse.Operation? current = null;
        guard.Observe = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = Response(guard).Begin(1, DropTarget, "response")) { CompleteResponse(guard, current); Equal(true, current.CanCapture); }
    }
}
