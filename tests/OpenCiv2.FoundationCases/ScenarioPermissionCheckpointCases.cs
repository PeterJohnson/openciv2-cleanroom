using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static Event PermissionEvent(EventFixture f, bool schism, string text, int amount = 7)
    {
        var e = f.Text(text);
        e.Values.Trigger = schism ? EventTrigger.NoSchism : EventTrigger.Negotiation;
        e.Values.WhoCiv = 1; e.Values.WhomCiv = 2;
        e.Values.TalkerType = e.Values.ListenerType = 4;
        e.Values.Actions.ChangeMoney = e.Values.Actions.JustOnce = true;
        e.Values.MoneyReceiverCiv = 1; e.Values.MoneyAmount = amount;
        return e;
    }

    // S02 §7: retain the selected permission and prepared child, never rematch the event.
    private static void ScenarioNegotiationCheckpoint()
    {
        foreach (bool deny in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new EventFixture(prepareText: lines => new(lines.Select(line => "Prepared " + line)));
                var e = PermissionEvent(f, false, "permission"); e.Values.DenyNegotiation = deny;
                PermissionEvent(f, false, "unreachable", 100);
                int gold = f.World.Civilizations[1].Gold;
                var op = f.Permissions.BeginNegotiation(1, 2, "negotiation");
                var pending = op.Resume(); Equal(true, pending is ScenarioText);
                var saved = op.Capture(); Equal(!deny, saved.SelectedPermission);
                e.Values.DenyNegotiation = !deny; e.Values.Trigger = EventTrigger.None;
                e.Strings[4].Value = "changed"; e.Values.MoneyAmount = 999;
                if (restore)
                {
                    op.Dispose(); f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                    byte[] before = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    op = f.Permissions.Restore(saved);
                    Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
                }
                using (op)
                {
                    Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(pending, op.Resume());
                    Equal(gold + 7, f.World.Civilizations[1].Gold); Equal(1, f.Texts.Count);
                    Equal(null, op.Resume(new(0))); Equal(!deny, op.Allowed);
                    Equal(true, f.World.Events.Collection.At(0).Values.Actions.Consumed);
                    Equal(false, f.World.Events.Collection.At(1).Values.Actions.Consumed);
                    using var done = f.Permissions.Restore(op.Capture()); Equal(!deny, done.Allowed);
                    Equal(null, done.Resume(new(0))); Equal(1, f.Texts.Count);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
    }

    private static void ScenarioSchismCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new EventFixture(); PermissionEvent(f, true, "first");
            var second = PermissionEvent(f, true, "second", 9); second.Values.WhomCiv = 3;
            int gold = f.World.Civilizations[1].Gold;
            var op = f.Permissions.BeginSchism(2, "schism");
            Equal("first", ((ScenarioText)op.Resume()!).Lines[0]);
            // The next match is live, while the current selected veto remains retained.
            second.Values.WhomCiv = 2; f.World.Events.Collection.At(0).Values.Trigger = EventTrigger.None;
            PermissionEvent(f, true, "third", 11);
            for (int index = 0; index < 3; ++index)
            {
                if (restore)
                {
                    var saved = op.Capture(); op.Dispose();
                    f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                    op = f.Permissions.Restore(saved); Equal(saved, op.Capture());
                }
                Equal(false, op.Capture().SelectedPermission);
                Equal(index + 1, f.Texts.Count); Equal(null, op.Allowed);
                var pending = op.Resume(new(0));
                if (index < 2) Equal(index == 0 ? "second" : "third", ((ScenarioText)pending!).Lines[0]);
                else Equal(null, pending);
            }
            using (op)
            {
                Equal(false, op.Allowed); Equal(gold + 27, f.World.Civilizations[1].Gold);
                Equal(true, f.World.Events.Collection.Capture().Events.All(e => e.Values.Actions.Consumed));
                using var done = f.Permissions.Restore(op.Capture()); Equal(null, done.Resume()); Equal(false, done.Allowed);
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
            f.Consumed();
        }
    }

    private static void ScenarioPermissionCheckpointDiagnostics()
    {
        var f = new EventFixture(); var grants = new RestartGrantFixture(f.Data);
        f.Recreate = _ => grants.Create(); f.FailMap = true;
        var e = PermissionEvent(f, true, "first");
        e.Values.Actions.DestroyCivilization = true; e.Values.DestroyCiv = 2;
        PermissionEvent(f, true, "second");
        using var original = f.Permissions.BeginSchism(2, "diagnostics");
        Equal(true, original.Resume() is ResearchGrantDecision.Government);
        Equal(false, original.CanCapture); Throws<InvalidOperationException>(() => original.Capture());
        Equal(true, original.Resume(new(0)) is ScenarioText);
        var saved = original.Capture(); Equal(1, saved.Dispatch!.PresentationFailures.Count); original.Dispose();
        using var first = f.Permissions.Restore(saved);
        Equal("second", ((ScenarioText)first.Resume(new(0))!).Lines[0]);
        saved = first.Capture(); Equal(1, saved.PresentationFailures.Count); first.Dispose();
        using var second = f.Permissions.Restore(saved);
        Equal(null, second.Resume(new(0))); Equal(false, second.Allowed);
        Sequence(saved.PresentationFailures, second.PresentationFailures.Select(error => error.Message));
        Equal(1, f.Created); Equal(1, f.MapRedraws); Equal(2, f.Texts.Count);
        grants.Random.RequireChoicesConsumed(); f.Consumed();
    }

    private static void ScenarioPermissionCheckpointValidation()
    {
        var f = new EventFixture(); PermissionEvent(f, false, "validation");
        using var original = f.Permissions.BeginNegotiation(1, 2, "validation"); var start = original.Capture();
        using var restored = f.Permissions.Restore(start); Equal(0, f.Texts.Count);
        Equal(true, restored.Resume() is ScenarioText); var saved = restored.Capture();
        foreach (var bad in new[]
        {
            saved with { First = -1 }, saved with { Second = 8 }, saved with { Call = "wrong" },
            saved with { PresentationFailures = new(["no completed prior negotiation"]) },
            saved with { Allowed = true }, saved with { Schism = true }, saved with { Dispatch = null, SelectedPermission = false },
            saved with { Dispatch = saved.Dispatch! with { Phase = ScenarioDispatchPhase.Initial, Text = null } },
            start with { SelectedPermission = false }, start with { Allowed = false },
            start with { PresentationFailures = new(["impossible before entry"]) }, start with { PresentationFailures = null! }
        }) Throws<ArgumentException>(() => f.Permissions.Restore(bad));
        Equal(1, f.Texts.Count);
        f.World.Events.Collection.Reset(); Equal(false, restored.CanCapture);
        Throws<InvalidOperationException>(() => restored.Capture()); Throws<ArgumentException>(() => f.Permissions.Restore(saved));
        restored.Dispose(); Throws<ObjectDisposedException>(() => restored.Capture());
        using var miss = f.Permissions.BeginSchism(2, "empty"); Equal(null, miss.Resume()); Equal(true, miss.Allowed);
        using var terminal = f.Permissions.Restore(miss.Capture()); Equal(null, terminal.Resume()); Equal(true, terminal.Allowed);
        f.Consumed();
    }

    // V04 §10 -> S02 §7 -> V03: the parent keeps its pending permission and does not
    // publish common contact or begin an audience before the selected veto returns.
    private static void ContactPermissionCheckpoint()
    {
        foreach (int answer in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new EventFixture(); var e = f.Library(); e.Values.Trigger = EventTrigger.Negotiation;
                e.Values.WhoCiv = 1; e.Values.WhomCiv = 2; e.Values.TalkerType = e.Values.ListenerType = 4;
                e.Values.DenyNegotiation = e.Values.Actions.JustOnce = true; f.World.Events.Loaded = true;
                var op = f.Contact.Service.Begin(1, 2, new(10, 8), "checkpoint");
                var pending = op.Resume(); Equal(true, pending is DiplomaticContactDecision.Scenario { Value: ResearchGrantDecision.Government });
                var saved = op.Capture(); e.Values.DenyNegotiation = false;
                if (restore)
                {
                    op.Dispose(); f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
                    var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
                    op = f.Contact.Service.Restore(saved);
                    Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
                }
                using (op)
                {
                    Equal(saved, op.Capture()); Equal(pending, op.Resume());
                    Equal(null, op.Resume(new(answer))); Equal(true, op.Completed);
                    Equal(false, f.World.Civilizations[1].Treaties[2].RecentContact); Equal(0, f.Contact.F.C.Closed);
                    Equal(true, f.World.Events.Collection.At(0).Values.Actions.Consumed);
                    using var done = f.Contact.Service.Restore(op.Capture()); Equal(null, done.Resume(new(answer)));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
        var ordinary = new ContactFixture(); using var initial = ordinary.Begin(1, 2);
        using var resumed = ordinary.Service.Restore(initial.Capture()); Equal(true, resumed.Resume() is DiplomaticContactDecision.Audience);
        Equal(true, resumed.CanCapture); var audience = resumed.Capture(); resumed.Dispose();
        foreach (var bad in new[]
        {
            audience with { SecondAudience = true }, audience with { Audience = null },
            audience with { Audience = audience.Audience! with { PlayerInitiated = true } },
            audience with { Phase = DiplomaticContactPhase.Completed }
        }) Throws<ArgumentException>(() => ordinary.Service.Restore(bad));
        using var pendingAudience = ordinary.Service.Restore(audience);
        Equal(audience, pendingAudience.Capture());
        Equal(null, pendingAudience.Resume(new(1))); Equal(true, pendingAudience.CanCapture);
        using var completed = ordinary.Service.Restore(pendingAudience.Capture()); Equal(null, completed.Resume());
        ordinary.F.T.T.Random.RequireChoicesConsumed();
    }

    private static void ContactCheckpointValidation()
    {
        var f = new EventFixture(); var e = PermissionEvent(f, false, "permission");
        e.Values.DenyNegotiation = true; f.World.Events.Loaded = true;
        using var op = f.Contact.Service.Begin(1, 2, new(10, 8), "validation"); var initial = op.Capture();
        Equal(true, op.Resume() is DiplomaticContactDecision.Scenario); var saved = op.Capture();
        foreach (var bad in new[]
        {
            saved with { First = 3 }, saved with { Second = -1 }, saved with { Phase = (DiplomaticContactPhase)99 },
            saved with { Call = "wrong" }, saved with { Permission = null }, saved with { Phase = DiplomaticContactPhase.Completed },
            saved with { First = 0, Permission = saved.Permission! with { First = 0 } },
            saved with { PresentationFailures = new(["permission has not completed"]) },
            saved with { Permission = saved.Permission! with { Second = 0, Schism = true, SelectedPermission = false } },
            saved with { Permission = saved.Permission! with { Dispatch = null, Allowed = false } },
            initial with { PresentationFailures = new(["impossible before entry"]) }, initial with { PresentationFailures = null! }
        }) Throws<ArgumentException>(() => f.Contact.Service.Restore(bad));
        var unretained = new ContactFixture(); Throws<ArgumentException>(() => unretained.Service.Restore(saved));
        Equal(1, f.Texts.Count); f.World.Events.Collection.Reset(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ArgumentException>(() => f.Contact.Service.Restore(saved));
        op.Dispose(); Throws<ObjectDisposedException>(() => op.Capture()); f.Consumed();
    }
}
