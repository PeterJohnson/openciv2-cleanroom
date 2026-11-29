using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S02 §§7–9, U01 §5 and W03 §§3–5: real event/permission/creation/contact joins.
    private static Event CreationDispatchEvent(EventFixture f)
    {
        f.Data.AddUnit(10, 2, 10, new(22, 12));
        f.World.Civilizations[1].Treaties[2].Contact = false;
        var e = CreateUnitEvent(f.Data, type: 10);
        e.Values.Actions.CreateUnit = e.Values.Actions.JustOnce = e.Values.Actions.ChangeMoney = e.Values.Actions.Text = true;
        e.Values.MoneyReceiverCiv = 1; e.Values.MoneyAmount = 7;
        e.SetString(Event.TextBegin, new("after creation"));
        return e;
    }
    private static ScenarioDispatcher.Operation ReplaceCreationDispatch(EventFixture f, ScenarioDispatcher.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Contact.F.T.T.Random.Capture();
        var restored = f.Dispatcher.Restore(saved);
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Contact.F.T.T.Random.Capture());
        return restored;
    }
    private static void ScenarioCreationDispatchCheckpoint()
    {
        foreach (bool diagnostics in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new EventFixture(); var e = CreationDispatchEvent(f); ulong identity = e.Identity;
                e.Values.Actions.PlayWaveFile = e.Values.Actions.PlayCdTrack = true; e.Values.CdTrack = 2;
                e.SetString(34, new("creation.wav")); f.World.Globals.GameOptions.Sound = true;
                f.Media.Waves.Add("scenario\\SOUND\\creation.wav"); f.Media.Counts.Enqueue(12);
                int gold = f.World.Civilizations[1].Gold; uint token = f.Data.Process.Tokens.NextUnit;
                var op = f.Dispatcher.Begin(e, "creation");
                if (restore) op = ReplaceCreationDispatch(f, op);
                Equal(true, op.Resume() is LifecycleContact); var saved = op.Capture();
                Equal(ScenarioDispatchPhase.Creation, saved.Phase); Equal(false, e.Values.Actions.Consumed);
                Equal(gold, f.World.Civilizations[1].Gold); Equal(0, f.Texts.Count); Equal(4, f.Media.Calls.Count);
                var created = saved.Creation!.Creation!.Created!.Value;
                if (restore) op = ReplaceCreationDispatch(f, op);
                e = f.World.Events.Collection.Find(identity)!;
                // Entry's consumed check and completed media must not run again. Later fields stay live.
                e.Values.Actions.Consumed = true; e.Values.MoneyAmount = 19; e.Values.CreateOwnerCiv = 2;
                e.Values.CreateVeteran = true; e.SetString(Event.TextBegin, new("live tail"));
                f.Contact.F.C.FailClose = diagnostics;
                Equal("live tail", ((ScenarioText)op.Resume(new(1))!).Lines[0]);
                Equal(gold + 19, f.World.Civilizations[1].Gold); Equal(token + 1, f.Data.Process.Tokens.NextUnit);
                Equal(new CivilizationSlot(1), f.Data.Unit(created.Slot.Value).Owner); Equal(true, f.Data.Unit(created.Slot.Value).Flags.Veteran);
                Equal(diagnostics ? 1 : 0, op.PresentationFailures.Count);
                if (restore) op = ReplaceCreationDispatch(f, op);
                e = f.World.Events.Collection.Find(identity)!;
                e.Values.Actions.Consumed = false; e.Values.Actions.SuppressWonderMovies = true;
                using (op)
                {
                    Equal(null, op.Resume(new(0))); Equal(1, op.Result); Equal(true, e.Values.Actions.Consumed);
                    Equal(4, f.Media.Calls.Count); Equal(1, f.Suppressed); Equal(1, f.Contact.F.C.Closed);
                    using var done = f.Dispatcher.Restore(op.Capture()); Equal(null, done.Resume()); Equal(1, done.Result);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
    }
    private static void ScenarioCreationTriggerCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new EventFixture(); var e = CreationDispatchEvent(f); ulong identity = e.Identity;
            e.Values.Trigger = EventTrigger.ReceivedTechnology; e.Values.WhomCiv = -2; e.Values.Technology = 5;
            f.World.Globals.CivsAlive = CivilizationSet.Only(1); f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(5);
            int gold = f.World.Civilizations[1].Gold;
            var op = f.Triggers.BeginTechnology("poll"); Equal(true, op.Resume() is LifecycleContact);
            Equal(1, e.Values.WhomCiv); var saved = op.Capture(); Equal(true, saved.Wildcard); Equal(1, saved.Civilization);
            if (restore)
            {
                op.Dispose(); f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Contact.F.T.T.Random.Capture();
                op = f.Triggers.Restore(saved); Equal(saved, op.Capture()); Equal(true, op.Resume() is LifecycleContact);
                Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Contact.F.T.T.Random.Capture());
            }
            e = f.World.Events.Collection.Find(identity)!;
            // The retained wildcard branch advances to later live eligible civilizations, even after JustOnce.
            f.World.Globals.CivsAlive = f.World.Globals.CivsAlive.With(3);
            f.World.Civilizations[3].Advances = f.World.Civilizations[3].Advances.With(5);
            var next = f.Text("live successor"); next.Values.Trigger = EventTrigger.ReceivedTechnology;
            next.Values.WhomCiv = 3; next.Values.Technology = 5; next.Values.Actions.JustOnce = true;
            using (op)
            {
                Equal("after creation", ((ScenarioText)op.Resume(new(1))!).Lines[0]);
                Equal("live successor", ((ScenarioText)op.Resume(new(0))!).Lines[0]);
                Equal(3, e.Values.WhomCiv); Equal(true, e.Values.Actions.Consumed);
                Equal(null, op.Resume(new(0))); Equal(1, op.Result); Equal(gold + 7, f.World.Civilizations[1].Gold);
                using var done = f.Triggers.Restore(op.Capture()); Equal(null, done.Resume()); Equal(1, done.Result);
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
            f.Consumed();
        }
    }
    private static void ScenarioCreationPermissionCheckpoint()
    {
        foreach (bool schism in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new EventFixture(); var e = CreationDispatchEvent(f); ulong identity = e.Identity;
                e.Values.Trigger = schism ? EventTrigger.NoSchism : EventTrigger.Negotiation;
                e.Values.WhoCiv = 4; e.Values.WhomCiv = 5; e.Values.TalkerType = e.Values.ListenerType = 4;
                e.Values.DenyNegotiation = true; f.World.Events.Loaded = true;
                var op = schism ? f.Permissions.BeginSchism(5, "permission") : f.Permissions.BeginNegotiation(4, 5, "permission");
                Equal(true, op.Resume() is LifecycleContact); var saved = op.Capture(); Equal(false, saved.SelectedPermission);
                if (restore)
                {
                    op.Dispose(); f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                    var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    op = f.Permissions.Restore(saved); Equal(saved, op.Capture());
                    Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
                }
                e = f.World.Events.Collection.Find(identity)!; e.Values.DenyNegotiation = false; e.Values.Trigger = EventTrigger.None;
                using (op)
                {
                    Equal(true, op.Resume() is LifecycleContact); Equal(true, op.Resume(new(1)) is ScenarioText);
                    Equal(null, op.Resume(new(0))); Equal(false, op.Allowed); Equal(true, e.Values.Actions.Consumed);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
    }
    private static void ScenarioCreationNestedContactCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new EventFixture(); var e = CreationDispatchEvent(f); ulong identity = e.Identity;
            e.Values.Trigger = EventTrigger.Negotiation; e.Values.WhoCiv = 4; e.Values.WhomCiv = 5;
            e.Values.TalkerType = e.Values.ListenerType = 4; e.Values.DenyNegotiation = true;
            f.World.Events.Loaded = true; var op = f.Contact.Service.Begin(4, 5, new(10, 8), "outer");
            Equal(true, op.Resume() is DiplomaticContactDecision.Scenario { Value: LifecycleContact });
            var saved = NativeContactRoundTrip(op.Capture()); Equal(ScenarioDispatchPhase.Creation, saved.Permission!.Dispatch!.Phase);
            if (restore)
            {
                op.Dispose(); f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Contact.F.T.T.Random.Capture();
                op = f.Contact.Service.Restore(saved); Equal(saved, op.Capture());
                Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Contact.F.T.T.Random.Capture());
            }
            e = f.World.Events.Collection.Find(identity)!; e.Values.DenyNegotiation = false;
            using (op)
            {
                Equal(true, op.Resume(new(1)) is DiplomaticContactDecision.Scenario { Value: ScenarioText });
                Equal(null, op.Resume(new(0))); Equal(true, op.Completed); Equal(true, e.Values.Actions.Consumed);
                Equal(false, f.World.Civilizations[4].Treaties[5].RecentContact); Equal(1, f.Contact.F.C.Closed);
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
            f.Consumed();
        }
    }
    private static void ScenarioCreationDispatchFaults()
    {
        foreach (bool restore in new[] { false, true })
        {
            bool fail = false;
            var f = new EventFixture(prepareText: text => fail ? throw new IOException("Required event text failed") : text);
            var e = CreationDispatchEvent(f); ulong identity = e.Identity; int gold = f.World.Civilizations[1].Gold;
            uint token = f.Data.Process.Tokens.NextUnit; var op = f.Dispatcher.Begin(e, "fault"); op.Resume();
            if (restore) op = ReplaceCreationDispatch(f, op);
            fail = true;
            using (op)
            {
                Throws<IOException>(() => op.Resume(new(1))); Equal(false, op.CanCapture);
                Throws<InvalidOperationException>(() => op.Capture()); Throws<InvalidOperationException>(() => op.Resume());
            }
            Equal(token + 1, f.Data.Process.Tokens.NextUnit); Equal(gold + 7, f.World.Civilizations[1].Gold);
            Equal(false, f.World.Events.Collection.Find(identity)!.Values.Actions.Consumed); Equal(1, f.Contact.F.C.Closed);
            f.Consumed();
        }
    }
    private static void ScenarioCreationDispatchValidation()
    {
        var f = new EventFixture(); var e = CreationDispatchEvent(f);
        using var op = f.Dispatcher.Begin(e, "validate"); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { saved with { Creation = null }, saved with { Phase = ScenarioDispatchPhase.Text },
            saved with { Creation = saved.Creation! with { EventIdentity = e.Identity + 1 } },
            saved with { Creation = saved.Creation! with { Call = "wrong" } }, saved with { Text = new(1, new(["invalid"])) } })
            Throws<ArgumentException>(() => f.Dispatcher.Restore(bad));
        // Session/native adapters must not silently drop the new core child before their codecs join it.
        using var adapter = new ScenarioEventOperation(op, c => new((ulong)c)); Equal(false, adapter.CanCapture);
        Throws<InvalidOperationException>(() => adapter.Capture());
        Throws<ArgumentException>(() => ScenarioEventOperation.ValidateState(new(saved, false)));
        var g = new EventFixture(); var load = CreationDispatchEvent(g); load.Values.Trigger = EventTrigger.ScenarioLoaded;
        using var trigger = g.Triggers.BeginLoaded("loaded"); trigger.Resume(); var triggerState = trigger.Capture();
        using var triggerAdapter = new ScenarioTriggerOperation(trigger, c => new((ulong)c)); Equal(false, triggerAdapter.CanCapture);
        Throws<InvalidOperationException>(() => triggerAdapter.Capture());
        Throws<ArgumentException>(() => ScenarioTriggerOperation.ValidateState(new(triggerState, false)));
        f.World.Events.Collection.Reset(); Equal(false, op.CanCapture); Throws<ArgumentException>(() => f.Dispatcher.Restore(saved));
        f.Consumed(); g.Consumed();
    }
}
