using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // U01 §5, W03 §§3–5 and S02 §9: restore actual contact children without repeating allocation or scans.
    private static UnitCreation.Operation ReplaceCreation(ContactFixture f, UnitCreation service, UnitCreation.Operation op)
    {
        var saved = NativeCreationRoundTrip(op.Capture()); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
        var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
        return restored;
    }
    private static UnitRevelation.Operation ReplaceRevelation(ContactFixture f, UnitRevelation service, UnitRevelation.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
        var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
        return restored;
    }
    private static void CreationSequentialCheckpoint()
    {
        foreach (bool city in new[] { false, true }) foreach (bool cosmeticFailure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = CreationContact(); var d = f.Data; var w = f.World;
                d.Rules.Units[10] = d.Rules.Units[10] with { Abilities = new() { SeeTwo = true } };
                if (city) { d.Stacks.Relocate(10, new(30, 12), false); d.AddCity(5, 2, new(22, 12)); }
                d.AddUnit(11, 3, 10, new(20, 14)); d.AddUnit(12, 3, 10, new(24, 12));
                w.Civilizations[1].Treaties[3].Contact = false; w.Globals.GameOptions.Tutorial = true;
                uint token = d.Process.Tokens.NextUnit; var service = RetainedCreation(f);
                var op = service.Begin(new(10), new(1), new(20, 12), "successive"); if (restore) op = ReplaceCreation(f, service, op);
                op.Resume(); Equal(city ? UnitRevelationPhase.CityContact : UnitRevelationPhase.UnitContact, op.Capture().Revelation!.Phase);
                var created = op.Created!.Value; Equal(token, created.Token.Value); Equal(token + 1, d.Process.Tokens.NextUnit);
                int remembered = w.Entities.Cities.Storage[5].RememberedSize[1]; if (city) w.Entities.Cities.Storage[5].Size++;
                d.Unit(10).Orders = UnitOrder.Sleeping; f.F.C.FailClose = cosmeticFailure;
                if (restore) op = ReplaceCreation(f, service, op);
                op.Resume(new(1)); Equal(3, op.Capture().Revelation!.Contact!.Second); Equal(1, f.F.C.Closed);
                Equal(UnitOrder.Sleeping, d.Unit(10).Orders); if (city) Equal(remembered, (int)w.Entities.Cities.Storage[5].RememberedSize[1]);
                Equal(false, d.Unit(12).Visibility.Contains(1)); Equal(1, d.PublishedOrigins.Count); Equal(0, d.Notices.Count);
                if (restore) op = ReplaceCreation(f, service, op);
                // The entry's SeeTwo/domain and the original creation type survive this live rule change.
                d.Rules.Units[10] = d.Rules.Units[10] with { Domain = RuleDomain.Sea, Abilities = default };
                using (op)
                {
                    op.Resume(new(1)); Equal(true, op.Completed); Equal(created.Slot, op.Result); Equal(created, op.Created);
                    Equal(cosmeticFailure ? 2 : 0, op.PresentationFailures.Count);
                    using var done = service.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume(new(1)));
                }
                Equal(true, d.Unit(12).Visibility.Contains(1)); Equal(token + 1, d.Process.Tokens.NextUnit);
                Equal(2, f.F.C.Closed); Equal(1, d.PublishedOrigins.Count); Sequence(new[] { UnitCreationNotice.Ships }, d.Notices);
                var after = NativeWorldCodec.Encode(w, d.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void RevelationLiveCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ContactFixture(); ContactNeighbors(f); var d = f.Data; var service = ContactRevelation(f);
            var op = service.Begin(10, true, "reveal"); if (restore) op = ReplaceRevelation(f, service, op); op.Resume();
            d.Rules.Units[13] = d.Rules.Units[10] with { Role = RuleRole.Diplomacy };
            d.Unit(10).Type = new(13); d.Unit(10).Owner = new(4); d.Unit(11).Type = new(13); d.Unit(11).Owner = new(5);
            d.Unit(11).Orders = UnitOrder.Sleeping; f.World.Civilizations[1].Treaties[2].Peace = false;
            if (restore) op = ReplaceRevelation(f, service, op);
            using (op)
            {
                op.Resume(new(1)); Equal(true, op.Completed);
                using var done = service.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume());
            }
            Equal(0, d.Priority(2, new(22, 12), RuleRole.Defend)); Equal(3, d.Priority(1, new(22, 12), RuleRole.Attack));
            Equal(0, d.Priority(4, new(22, 12), RuleRole.Attack)); Equal(UnitOrder.Sleeping, d.Unit(11).Orders);
            Equal(true, d.Unit(12).Visibility.Contains(1)); Equal(false, d.Unit(12).Visibility.Contains(4)); Equal(1, d.PublishedOrigins.Count);
            var after = NativeWorldCodec.Encode(f.World, d.Process); if (expected is null) expected = after; else Sequence(expected, after);
            f.F.T.T.Random.RequireChoicesConsumed();
        }
    }
    private static void RevelationLibraryCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ContactFixture([ExchangeDraw(AdvanceIds.Monarchy, call: "reveal/adjacent-1/exchange"), ExchangeDraw(94, true, call: "reveal/adjacent-1/exchange")]);
            ContactNeighbors(f); var w = f.World; var d = f.Data;
            d.Unit(10).Owner = new(2); d.Unit(11).Owner = new(3); d.Unit(12).Owner = new(3);
            w.Map.TileAt(new(20, 12)).Owner = 2; w.Map.TileAt(new(22, 12)).Owner = w.Map.TileAt(new(24, 12)).Owner = 3;
            f.F.T.Know(3, AdvanceIds.Monarchy); f.F.T.Know(2, 94);
            d.AddCity(5, 1, new(30, 12)); w.Civilizations[1].CityCount = 1; w.Globals.WonderCity[WonderIds.GreatLibrary] = 5;
            var service = ContactRevelation(f); var op = service.Begin(10, true, "reveal");
            Equal(true, op.Resume() is DiplomaticContactDecision.Grant { Value: ResearchGrantDecision.Government });
            Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal(false, w.Civilizations[3].Advances.Contains(94));
            if (restore) op = ReplaceRevelation(f, service, op);
            using (op) { op.Resume(new(0)); Equal(true, op.Completed); }
            Equal(true, w.Civilizations[3].Advances.Contains(94)); Equal(true, w.Civilizations[2].Treaties[3].Peace);
            Equal(true, d.Unit(12).Visibility.Contains(2)); Equal(0, d.Priority(2, new(22, 12), RuleRole.Attack));
            var after = NativeWorldCodec.Encode(w, d.Process); if (expected is null) expected = after; else Sequence(expected, after);
            f.F.T.T.Random.RequireChoicesConsumed();
        }
    }
    private static void CreationIdentityCheckpoint()
    {
        foreach (bool zero in new[] { false, true }) foreach (bool fail in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = CreationContact(); var d = f.Data; var w = f.World;
                if (zero) d.Process.Tokens.NextUnit = 0;
                w.Globals.GameOptions.Tutorial = true; var service = RetainedCreation(f);
                var op = service.Begin(new(10), new(1), new(20, 12), "identity"); op.Resume(); var created = op.Created!.Value;
                d.Unit(created.Slot.Value).Token = new(created.Token.Value + 100); d.Unit(created.Slot.Value).Type = new(0);
                d.Rules.Units[10] = d.Rules.Units[10] with { Domain = RuleDomain.Sea };
                if (restore) op = ReplaceCreation(f, service, op);
                if (fail) d.OnNotice = _ => throw new InvalidOperationException("Required creation tutorial failed");
                using (op)
                {
                    if (fail) { Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); }
                    else { op.Resume(new(1)); Equal(created.Slot, op.Result); Equal(true, op.Completed); }
                    Equal(created, op.Created); Equal(!fail, w.Globals.ShownEventFlags.Ships);
                }
                Equal(created.Token.Value + 1, d.Process.Tokens.NextUnit); Equal(created.Token.Value + 100, d.Unit(created.Slot.Value).Token.Value);
                Equal(1, d.Notices.Count); Equal(1, f.F.C.Closed);
                var after = NativeWorldCodec.Encode(w, d.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void ScenarioCreationCheckpoint()
    {
        foreach (bool classic in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = CreationContact(); var d = f.Data; var w = f.World; var e = CreateUnitEvent(d, type: 10);
                d.AddCity(5, 1, new(20, 10)); w.Entities.Cities.Storage[5].Name = "First";
                d.AddCity(6, 1, new(26, 12)); w.Entities.Cities.Storage[6].Name = "Later";
                e.SetString(ScenarioUnitActions.HomeNameField, new("First"));
                var service = new ScenarioUnitActions(w, d.Rules, RetainedCreation(f));
                var op = classic ? service.BeginCreate(e, "scenario") : service.BeginCreate(new ScenarioUnitCreation(1, 10, new([new(20, 12)]), true, "later"), "scenario");
                void Replace()
                {
                    if (!restore) return;
                    var saved = NativeScenarioCreationRoundTrip(op.Capture()); var pending = op.Pending; op.Dispose();
                    var before = NativeWorldCodec.Encode(w, d.Process); var random = f.F.T.T.Random.Capture();
                    // A cold world uses new Event objects; resolve the saved identity, never retain the old object.
                    if (classic) w.Events.Collection.Restore(w.Events.Collection.Capture());
                    op = service.Restore(saved); Equal(saved, op.Capture()); Equal(pending, op.Pending);
                    if (pending is not null) Equal(pending, op.Resume());
                    Sequence(before, NativeWorldCodec.Encode(w, d.Process)); Equal(random, f.F.T.T.Random.Capture());
                }
                ulong identity = e.Identity; Replace(); op.Resume(); var created = op.Capture().Creation!.Created!.Value;
                Equal(false, d.Unit(created.Slot.Value).Flags.Veteran); Equal(new CitySlot(5), d.Unit(created.Slot.Value).Home);
                Replace(); e = w.Events.Collection.Find(identity)!;
                e.Values.CreateVeteran = true; e.SetString(ScenarioUnitActions.HomeNameField, new("later")); e.Values.CreateOwnerCiv = 2;
                w.Globals.CivsAlive = CivilizationSet.Only(2); f.F.C.FailClose = true;
                using (op)
                {
                    op.Resume(new(1)); Equal(1, op.Result); Equal(true, op.Invoked); Equal(created, op.Created); Equal(1, op.PresentationFailures.Count);
                    using var done = service.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume()); Equal(created, done.Created);
                }
                Equal(new CivilizationSlot(1), d.Unit(created.Slot.Value).Owner); Equal(true, d.Unit(created.Slot.Value).Flags.Veteran);
                Equal(new CitySlot(6), d.Unit(created.Slot.Value).Home); Equal(1, f.F.C.Closed);
                var after = NativeWorldCodec.Encode(w, d.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void CreationCheckpointValidation()
    {
        var f = CreationContact(); var service = RetainedCreation(f); using var op = service.Begin(new(10), new(1), new(20, 12), "create"); op.Resume();
        var saved = op.Capture();
        foreach (var bad in new[] { saved with { Created = null }, saved with { Result = saved.Created!.Value.Slot }, saved with { Revelation = null },
            saved with { Revelation = saved.Revelation! with { Slot = 99 } }, saved with { RetainedRevelation = false }, saved with { Type = new(255) } })
            Throws<ArgumentException>(() => service.Restore(bad));
        var rs = saved.Revelation!; var revelation = ContactRevelation(f);
        foreach (var bad in new[] { rs with { Contact = null }, rs with { AllowContact = false }, rs with { Entry = null },
            rs with { Neighbor = rs.Neighbor! with { Direction = 8 } }, rs with { Neighbor = rs.Neighbor! with { Type = null } },
            rs with { Contact = rs.Contact! with { First = 3 } } })
            Throws<ArgumentException>(() => revelation.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        var s = new ScenarioUnitActions(f.World, f.Data.Rules, RetainedCreation(f)); var entry = CreateUnitEvent(f.Data, type: 10, point: new(20, 14));
        using var pending = s.BeginCreate(entry, "scenario"); var ss = pending.Capture();
        foreach (var bad in new[] { ss with { EventIdentity = 0 }, ss with { EventIdentity = ulong.MaxValue }, ss with { Phase = ScenarioUnitCreationPhase.Creation },
            ss with { Resolved = new(1, 10, new([new(20, 14)]), false, null) }, ss with { Result = 1 }, ss with { Owner = 1 } })
            Throws<ArgumentException>(() => s.Restore(bad));
        var detached = new EventCollection().Append(); using var unsupported = s.BeginCreate(detached, "detached"); Equal(false, unsupported.CanCapture);
        Throws<InvalidOperationException>(() => unsupported.Capture());
        var d = new RevelationFixture(); var native = UnitActions(d); d.World.Globals.CivsAlive = default;
        using var denied = native.BeginCreate(new ScenarioUnitCreation(1, 0, new([new(20, 12)]), false, null), "denied"); denied.Resume();
        using var deniedAgain = native.Restore(denied.Capture()); Equal(0, deniedAgain.Result); Equal(false, deniedAgain.Invoked);
        d.World.Globals.CivsAlive = CivilizationSet.Only(1); d.World.Entities.Units.SetEnd(EntityLimits.Units);
        for (int i = 0; i < EntityLimits.Units; ++i) d.Unit(i).Token = new((uint)i + 1);
        using var full = native.BeginCreate(new ScenarioUnitCreation(1, 0, new([new(20, 12)]), false, null), "full"); full.Resume();
        using var fullAgain = native.Restore(full.Capture()); Equal(0, fullAgain.Result); Equal(true, fullAgain.Invoked); Equal(null, fullAgain.Created);
    }
}
