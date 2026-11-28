using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V03 §§10–11 and V05 §2. These are continuation regressions, not original-game captures.
    // Restore a separately decoded world/process and RNG, without rerunning fixture setup.
    private static RetainedGrantFixture RestoreGrantFixture(RetainedGrantFixture original)
    {
        var restored = NativeWorldCodec.Decode(NativeWorldCodec.Encode(original.World, original.G.Data.Process));
        var random = new GameplayRandom(1, original.G.Random.Context);
        random.Restore(original.G.Random.Capture(), 1_000_000);
        return new(new GrantFixture(new(restored.Process, restored.World, initialize: false), random), initialize: false);
    }
    private static void EqualGrantWorld(RetainedGrantFixture expected, RetainedGrantFixture actual)
    {
        Sequence(NativeWorldCodec.Encode(expected.World, expected.G.Data.Process), NativeWorldCodec.Encode(actual.World, actual.G.Data.Process));
        Equal(expected.G.Random.Capture(), actual.G.Random.Capture());
    }
    private static void ResearchGovernmentCheckpoint()
    {
        foreach (int advance in new[] { AdvanceIds.Monarchy, AdvanceIds.Republic, AdvanceIds.Democracy, AdvanceIds.Communism, AdvanceIds.Fundamentalism })
            foreach (int reply in new[] { 0, 1, 2 })
            {
                var f = new RetainedGrantFixture(); using var op = f.Governments.Begin(1, advance);
                var initial = op.Capture(); using var unopened = f.Governments.Restore(initial); Equal(initial, unopened.Capture());
                var question = op.Resume(); Equal(true, question is not null);
                var saved = op.Capture(); Equal(saved, op.Capture());
                // The prompt remembers its old government even if live state changes before saving.
                f.World.Civilizations[1].Government = Government.Monarchy;
                var g = RestoreGrantFixture(f); using var resumed = g.Governments.Restore(saved);
                Equal(question, resumed.Resume()); Equal(Government.Despotism, resumed.Pending!.Current);
                Equal(null, op.Resume(reply)); Equal(null, resumed.Resume(reply));
                Equal(reply == 1 ? Government.Anarchy : Government.Monarchy, g.World.Civilizations[1].Government);
                EqualGrantWorld(f, g); Equal(op.Capture(), resumed.Capture());
                using var complete = g.Governments.Restore(resumed.Capture());
                Equal(null, complete.Resume(1)); EqualGrantWorld(f, g);
            }
        var tutorial = new RetainedGrantFixture();
        using var begin = tutorial.Governments.Begin(1, AdvanceIds.Republic);
        using var restored = tutorial.Governments.Restore(begin.Capture());
        tutorial.World.Globals.GameOptions.Tutorial = true;
        Equal(null, restored.Resume()); Equal(true, restored.Completed);
        Sequence(new[] { ResearchTutorial.Republic }, tutorial.G.Tutorials);
    }
    private static void ResearchGrantGovernmentCheckpoint()
    {
        foreach (int reply in new[] { 0, 1 })
        {
            var f = new RetainedGrantFixture(); f.World.Civilizations[1].Researching = AdvanceIds.Monarchy;
            using var original = f.Begin(); var question = original.Resume(); var saved = original.Capture();
            Equal(ResearchGrantPhase.Government, saved.Phase); Equal(true, saved.FirstDiscovery);
            // Later effects use the captured first-discovery flag, not a reconstructed known-by test.
            f.World.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = CivilizationSet.Only(1).With(2);
            f.World.Globals.FirstDiscoverer[AdvanceIds.Monarchy] = 4;
            f.World.Civilizations[1].Government = Government.Monarchy;
            var g = RestoreGrantFixture(f); var before = g.G.Random.Capture();
            using var restored = g.Grants.Restore(saved);
            Equal(saved, restored.Capture()); Equal(question, restored.Pending); Equal(question, restored.Resume());
            Equal(before, g.G.Random.Capture()); Equal(0, g.G.Acquisitions.Count); EqualGrantWorld(f, g);
            original.Resume(reply); restored.Resume(reply); f.Complete(original); g.Complete(restored);
            EqualGrantWorld(f, g); Equal(original.Capture(), restored.Capture());
            Equal((byte)1, g.World.Civilizations[1].NumAdvances); Equal((short)-1, g.World.Civilizations[1].Researching);
            Equal((byte)5, g.World.Globals.FirstDiscoverer[AdvanceIds.Monarchy]);
            using var terminal = g.Grants.Restore(restored.Capture()); Equal(null, terminal.Resume(1)); EqualGrantWorld(f, g);
        }
        // An initial continuation has no committed prefix, including on the turn-zero path.
        var zero = new RetainedGrantFixture(); zero.World.Globals.Turn = 0;
        using var op = zero.Begin(); var clone = RestoreGrantFixture(zero);
        using var copy = clone.Grants.Restore(op.Capture()); op.Resume(); copy.Resume();
        EqualGrantWorld(zero, clone); Equal((byte)0, clone.World.Civilizations[1].NumAdvances);
    }
    private static void ResearchGrantLibraryCheckpoint()
    {
        foreach (int reply in new[] { 0, 1 })
        {
            var f = new RetainedGrantFixture(data: WorkingFixture()); var w = f.World;
            w.Civilizations[1].CityCount = 1;
            w.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
            w.Civilizations[3].Advances = w.Civilizations[3].Advances.With(AdvanceIds.Monarchy);
            w.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = CivilizationSet.Only(3);
            using var original = f.Begin(2, source: 0); var question = original.Resume(); var saved = original.Capture();
            Equal(ResearchGrantPhase.Library, saved.Phase); Equal(ResearchGrantPhase.Government, saved.Library!.Phase);
            Equal(-2, saved.Library.Source); Equal("grant/library/1", saved.Library.Call);
            foreach (var child in new[]
            {
                saved.Library with { Source = 0 }, saved.Library with { SkipPedia = true },
                saved.Library with { Call = "different" }, saved.Library with { Advance = AdvanceIds.Republic }
            }) Throws<ArgumentException>(() => f.Grants.Restore(saved with { Library = child }));
            // Losing the wonder after child entry does not cancel or rerun that already-started grant.
            w.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
            var g = RestoreGrantFixture(f); using var resumed = g.Grants.Restore(saved);
            Equal(question, resumed.Resume()); Equal(saved, resumed.Capture());
            Equal(0, g.G.Acquisitions.Count); original.Resume(reply); resumed.Resume(reply);
            f.Complete(original); g.Complete(resumed); EqualGrantWorld(f, g);
            Equal((byte)1, g.World.Civilizations[1].NumAdvances); Equal((byte)1, g.World.Civilizations[2].NumAdvances);
            Equal((byte)254, g.World.Civilizations[1].AdvanceSource[AdvanceIds.Monarchy]);
        }
    }
    private static void ResearchGrantEmissaryCheckpoint()
    {
        foreach (bool intelligence in new[] { false, true })
            foreach (int reply in new[] { 0, 1 })
            {
                var choices = new List<Choice> { RetainedGrantEmissary() };
                if (reply == 0) choices.Add(GreetingChoice("grant/emissary/greet"));
                var f = new RetainedGrantFixture(choices) { FailClose = true };
                using var original = f.Begin(2, source: 0);
                Equal(true, original.Resume() is ResearchGrantDecision.Emissary { Decision: EmissaryDecision.Receive });
                if (intelligence)
                {
                    // Direct core reply semantics; session admission separately restricts offered options.
                    Equal(true, original.Resume(2) is ResearchGrantDecision.Emissary { Decision: EmissaryDecision.Intelligence });
                }
                var saved = original.Capture(); var g = RestoreGrantFixture(f); g.FailClose = true;
                using var resumed = g.Grants.Restore(saved);
                Equal(original.Pending, resumed.Pending); Equal(saved, resumed.Capture()); EqualGrantWorld(f, g);
                if (intelligence)
                {
                    f.World.Civilizations[1].Treaties[2].Embassy = g.World.Civilizations[1].Treaties[2].Embassy = true;
                    var retry = original.Resume(0); Equal(retry, resumed.Resume(0));
                    Equal(true, retry is ResearchGrantDecision.Emissary { Decision: EmissaryDecision.Receive { Offer.AllowIntelligence: true } });
                    Equal(2, resumed.Capture().Emissary!.Attempt);
                }
                original.Resume(reply); resumed.Resume(reply); f.Complete(original); g.Complete(resumed);
                EqualGrantWorld(f, g); Equal(original.Capture(), resumed.Capture());
                Sequence(f.EmissaryNotices, g.EmissaryNotices); Sequence(f.G.Order, g.G.Order);
                Equal(1, g.Closed); Equal(1, resumed.PresentationFailures.Count);
                Equal((byte)1, g.World.Civilizations[2].NumAdvances);
                using var complete = g.Grants.Restore(resumed.Capture()); Equal(null, complete.Resume());
                Equal(resumed.Capture(), complete.Capture()); Equal(1, g.Closed);
            }
    }
    private static void EmissaryCheckpointDiagnostics()
    {
        var f = new RetainedGrantFixture([GreetingChoice("reception/greet")]);
        EmissaryReception.Operation? original = null;
        f.OnEnsureVisible = () =>
        {
            Equal(false, original!.CanCapture); Throws<InvalidOperationException>(() => original.Capture());
            throw new InvalidOperationException("Focus unavailable");
        };
        original = f.Services.Emissaries.Begin(1, 2, new(10, 8), "reception");
        using (original)
        {
            original.Resume(); var saved = original.Capture();
            Sequence(new[] { "Focus unavailable" }, saved.PresentationFailures);
            f.World.Names[2].Leader = "Changed after offer";
            var g = RestoreGrantFixture(f); using var resumed = g.Services.Emissaries.Restore(saved);
            Equal(saved.Pending, resumed.Resume()); Equal(saved, resumed.Capture()); EqualGrantWorld(f, g);
            // Required greeting callbacks can change the live response before the return predicate.
            f.OnEmissaryNotice = _ => f.World.Diplomacy.EmissaryResponse = -1;
            g.OnEmissaryNotice = _ => g.World.Diplomacy.EmissaryResponse = -1;
            original.Resume(0); resumed.Resume(0); Equal(false, resumed.Accepted); EqualGrantWorld(f, g);
            Sequence(f.EmissaryNotices, g.EmissaryNotices); Equal(original.Capture(), resumed.Capture());
            using var completed = g.Services.Emissaries.Restore(resumed.Capture());
            Equal(null, completed.Resume(0)); Equal(1, g.EmissaryNotices.Count); Equal(resumed.Capture(), completed.Capture());
        }
    }
    private static void ResearchGrantCheckpointGuards()
    {
        var f = new RetainedGrantFixture(); ResearchGrants.Operation? active = null;
        f.G.OnAcquired = _ =>
        {
            Equal(false, active!.CanCapture); Throws<InvalidOperationException>(() => active.Capture());
            Throws<InvalidOperationException>(() => active.Resume());
        };
        active = f.Begin(); active.Resume(); Equal(true, active.CanCapture); active.Dispose();
        Equal(false, active.CanCapture); Throws<InvalidOperationException>(() => active.Capture());
        f = new() { FailRevolution = true }; using var failed = f.Begin(); failed.Resume();
        Throws<InvalidOperationException>(() => failed.Resume(1)); Equal(false, failed.CanCapture);
        Throws<InvalidOperationException>(() => failed.Capture()); Equal((byte)1, f.World.Civilizations[1].NumAdvances);
        using var government = f.Governments.Begin(1, AdvanceIds.Monarchy); government.Resume();
        Throws<InvalidOperationException>(() => government.Resume(1)); Equal(false, government.CanCapture);
        Throws<InvalidOperationException>(() => government.Capture());
        f = new([GreetingChoice("guard/greet")]);
        f.OnEmissaryNotice = _ => throw new InvalidOperationException("Required greeting failed");
        using var emissary = f.Services.Emissaries.Begin(1, 2, null, "guard"); emissary.Resume();
        Throws<InvalidOperationException>(() => emissary.Resume(0)); Equal(false, emissary.CanCapture);
        Throws<InvalidOperationException>(() => emissary.Capture());
    }
    private static void ResearchGrantCheckpointValidation()
    {
        var f = new RetainedGrantFixture(); using var active = f.Begin(); active.Resume(); var saved = active.Capture();
        var before = NativeWorldCodec.Encode(f.World, f.G.Data.Process); var random = f.G.Random.Capture();
        foreach (var bad in new[]
        {
            saved with { Civilization = 8 }, saved with { Advance = -1 }, saved with { Call = "" },
            saved with { Phase = (ResearchGrantPhase)99 }, saved with { Phase = ResearchGrantPhase.Effects },
            saved with { Phase = ResearchGrantPhase.GovernmentEntry }, saved with { Phase = ResearchGrantPhase.Completed },
            saved with { Government = null }, saved with { Retained = false }, saved with { PresentationFailures = null! },
            saved with { PresentationFailures = new([null!]) }, saved with { Government = saved.Government! with { Completed = true } },
            saved with { Government = saved.Government! with { Civilization = 2 } },
            saved with { Government = saved.Government! with { Pending = saved.Government.Pending! with { Proposed = Government.Republic } } }
        }) Throws<ArgumentException>(() => f.Grants.Restore(bad));
        Sequence(before, NativeWorldCodec.Encode(f.World, f.G.Data.Process)); Equal(random, f.G.Random.Capture());
        var e = new RetainedGrantFixture([RetainedGrantEmissary()]); using var offer = e.Begin(2, source: 0); offer.Resume();
        var reception = offer.Capture().Emissary!;
        foreach (var bad in new[]
        {
            reception with { Phase = EmissaryPhase.Intelligence }, reception with { Attempt = 0 },
            reception with { Accepted = false }, reception with { Forced = true }, reception with { Pending = null },
            reception with { Actor = 2 }, reception with { Counterpart = 1 }, reception with { PresentationFailures = null! }
        }) Throws<ArgumentException>(() => e.Services.Emissaries.Restore(bad));
        using var initial = f.Begin(); var entry = initial.Capture();
        Throws<ArgumentException>(() => f.Grants.Restore(entry with { FirstDiscovery = true }));
        Throws<ArgumentException>(() => f.Grants.Restore(entry with { Retained = false }));
    }
}
