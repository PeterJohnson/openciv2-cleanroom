using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static TheftFixture CloneTheft(TheftFixture f) => new(new CityDamageFixture(CloneElimination(f.Damage.Lifecycle)), f.Retained is not null);
    private static void ClearTheftEffects(TheftFixture f)
    {
        f.Order.Clear(); f.Notices.Clear(); f.Taken.Clear(); f.Damage.Lifecycle.Order.Clear();
        f.Damage.Incidents.Notices.Clear(); f.Damage.Incidents.WarNotices.Notices.Clear();
        f.Grant.Order.Clear(); f.Grant.Acquisitions.Clear(); f.Grant.Sales.Clear(); f.Grant.GovernmentChoices.Clear();
    }
    private static void EqualTheft(TheftFixture f, TheftFixture clone)
    {
        EqualEliminationWorld(f.Damage.Lifecycle, clone.Damage.Lifecycle);
        Sequence(f.Order, clone.Order); Sequence(f.Notices, clone.Notices); Sequence(f.Taken, clone.Taken);
        Sequence(f.Grant.Order, clone.Grant.Order); Sequence(f.Grant.Acquisitions, clone.Grant.Acquisitions); Sequence(f.Grant.Sales, clone.Grant.Sales);
        Sequence(f.Damage.Incidents.Notices, clone.Damage.Incidents.Notices); Sequence(f.Damage.Incidents.WarNotices.Notices, clone.Damage.Incidents.WarNotices.Notices);
    }
    private static void CompleteTheftPair(TheftFixture f, CityTechnologyTheft.Operation op, TheftFixture clone, CityTechnologyTheft.Operation restored)
    {
        for (int i = 0; i < 100 && !op.Completed; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualTheft(f, clone); }
        Equal(true, op.Completed && restored.Completed); Equal(op.Capture(), restored.Capture()); EqualTheft(f, clone);
        f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
    }
    // V06 §5 authored checkpoints over independently decoded worlds, not original-game observations.
    private static void TheftCheckpointEntry()
    {
        foreach (bool human in new[] { false, true }) foreach (bool peaceful in new[] { false, true })
        {
            var f = new TheftFixture([TheftStart()]); f.World.Globals.HumanPlayers = human ? CivilizationSet.Only(1) : default;
            f.World.Civilizations[1].Treaties[2].Peace = peaceful;
            using var op = f.Begin(); var clone = CloneTheft(f); using var restored = clone.Theft.Restore(op.Capture());
            Equal(op.Capture(), restored.Capture()); EqualTheft(f, clone);
            Equal(op.Resume(), restored.Resume());
            if (op.Pending is CityEspionageDecision.Question) Equal(op.Resume(new(1)), restored.Resume(new(1)));
            CompleteTheftPair(f, op, clone, restored);
            Equal(human ? null : (CityMission?)(peaceful ? CityMission.Embassy : CityMission.Sabotage), restored.Fallback);
            var done = restored.Capture(); clone.Data.Unit(0).MovesUsed = 77; clone.City.Flags.TechnologyStolen = true;
            var bytes = NativeWorldCodec.Encode(clone.World, clone.Data.Process);
            using var terminal = clone.Theft.Restore(done); Equal(null, terminal.Resume(new(1))); Equal(done, terminal.Capture());
            Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Data.Process));
        }
        var cancel = new TheftFixture(); cancel.World.Civilizations[1].Treaties[2].Peace = true;
        using var prompt = cancel.Begin(); prompt.Resume(); var copy = CloneTheft(cancel); using var cancelled = copy.Theft.Restore(prompt.Capture());
        Equal(prompt.Resume(new(0)), cancelled.Resume(new(0))); CompleteTheftPair(cancel, prompt, copy, cancelled);
    }
    private static void TheftCheckpointQuestions()
    {
        var f = new TheftFixture([TheftStart(90)]); f.Known(90, 91);
        using var op = f.Begin(); var question = DamageQuestion(op.Resume(), CityEspionageQuestion.SpecificTheft);
        // Retain the chosen advance and displayed city, while subsequent grant/escape inputs remain live.
        f.World.Civilizations[2].Advances = new AdvanceSet().With(91); f.City.Name = "Changed city";
        f.City.Flags.TechnologyStolen = true; f.Data.Unit(0).Type = new(46); f.World.Multiplayer.LocalHuman = 2;
        var clone = CloneTheft(f); using var restored = clone.Theft.Restore(op.Capture());
        Equal(question, restored.Resume()); Equal(90, restored.Capture().Candidate); EqualTheft(f, clone);
        Equal(op.Resume(new(0)), restored.Resume(new(0))); CompleteTheftPair(f, op, clone, restored);
        Equal(true, clone.World.Civilizations[1].Advances.Contains(90)); Equal(false, clone.World.Civilizations[1].Advances.Contains(91));
        Equal("Changed city", clone.Notices.Single().CityName); Equal(false, clone.Data.Unit(0).Token.Occupied);
        var hard = new TheftFixture([TheftStart()]); hard.Known(90); hard.City.Flags.TechnologyStolen = true;
        using var declined = hard.Begin(); declined.Resume(); var hardCopy = CloneTheft(hard); using var held = hardCopy.Theft.Restore(declined.Capture());
        hard.City.Flags.TechnologyStolen = hardCopy.City.Flags.TechnologyStolen = false;
        Equal(declined.Resume(new(0)), held.Resume(new(0))); CompleteTheftPair(hard, declined, hardCopy, held);
        Equal(false, hardCopy.World.Civilizations[1].Advances.Contains(90));
        var detected = new TheftFixture([TheftStart(90), TheftDetect(1, 19)]); detected.Known(90);
        using var detect = detected.Begin(); detect.Resume();
        detected.City.Position = new(20, 10); detected.Data.AddUnit(1, 3, 46, detected.City.Position);
        ClearTheftEffects(detected); var detectionCopy = CloneTheft(detected); using var scan = detectionCopy.Theft.Restore(detect.Capture());
        Equal(detect.Resume(new(0)), scan.Resume(new(0))); CompleteTheftPair(detected, detect, detectionCopy, scan);
        Equal(TechnologyTheftNoticeKind.Detected, detectionCopy.Notices.Single().Kind);
        Equal(false, detectionCopy.World.Civilizations[1].Advances.Contains(90)); Equal(true, detectionCopy.Data.Unit(0).Token.Occupied);
    }
    private static void TheftCheckpointGrant()
    {
        foreach (bool targeted in new[] { false, true })
        {
            var choices = new List<Choice> { TheftStart() }; if (targeted) choices.Add(EscapeChoice("theft/capture", 3, 1));
            var f = new TheftFixture(choices, retainGrants: true); f.Known(AdvanceIds.Monarchy);
            using var op = f.Begin(); op.Resume(); var next = op.Resume(new(targeted ? 1 : 0));
            if (targeted) next = op.Resume(new(AdvanceIds.Monarchy));
            Equal(true, next is CityEspionageDecision.Grant { Decision: ResearchGrantDecision.Government });
            Equal(true, f.World.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal(false, f.City.Flags.TechnologyStolen);
            f.Data.Unit(0).Type = new(46); f.City.Owner = new(3); f.World.Civilizations[1].Government = Government.Monarchy;
            ClearTheftEffects(f); var clone = CloneTheft(f); using var restored = clone.Theft.Restore(op.Capture());
            Equal(op.Capture(), restored.Capture()); Equal(op.Pending, restored.Resume()); EqualTheft(f, clone);
            Equal(op.Resume(new(1, 8)), restored.Resume(new(1, 8))); CompleteTheftPair(f, op, clone, restored);
            Equal(Government.Anarchy, clone.World.Civilizations[1].Government); Equal((byte)1, clone.World.Civilizations[1].NumAdvances);
            Equal(true, clone.City.Flags.TechnologyStolen); Equal(0, clone.Grant.Acquisitions.Count); Equal(0, clone.Order.Count);
        }
    }
    private static void TheftCheckpointSelection()
    {
        var f = new TheftFixture([TheftStart(), EscapeChoice("theft/capture", 3, 1)], retainGrants: true); f.Known(90, 91);
        using var op = f.Begin(); op.Resume(); Equal(true, op.Resume(new(1)) is CityEspionageDecision.Technology);
        f.World.Multiplayer.LocalHuman = 2; f.Rules.Advances[90] = f.Rules.Advances[90] with { Enabled = true };
        f.Data.Unit(0).Type = new(46); ClearTheftEffects(f); var clone = CloneTheft(f);
        var restored = clone.Theft.Restore(op.Capture());
        var selecting = restored.Capture();
        foreach (var bad in new[] { selecting with { Selection = null }, selecting with { Targeted = false },
            selecting with { Selection = selecting.Selection! with { Call = "wrong" } }, selecting with { Mission = selecting.Mission with { Victim = 3 } } })
            Throws<ArgumentException>(() => clone.Theft.Restore(bad));
        foreach (var reply in new[] { new ResearchReply(0, 9), new(90), new(0), new(88) })
        {
            Equal(op.Capture(), restored.Capture()); Equal(op.Pending, restored.Resume()); EqualTheft(f, clone);
            Equal(op.Resume(reply), restored.Resume(reply)); Equal(op.Capture(), restored.Capture()); EqualTheft(f, clone);
            var saved = restored.Capture(); restored.Dispose(); restored = clone.Theft.Restore(saved);
        }
        using (restored) CompleteTheftPair(f, op, clone, restored);
        Equal(true, clone.World.Civilizations[1].Advances.Contains(88)); Equal(true, clone.City.Flags.TechnologyStolen);
        Equal(false, clone.World.Civilizations[1].Advances.Contains(90)); Equal(0, clone.GoalNotices.Count + clone.Paths.Count);
    }
    private static void TheftCheckpointLoss()
    {
        foreach (bool targeted in new[] { false, true })
        {
            var choices = new List<Choice> { TheftStart() };
            if (targeted) choices.Add(EscapeChoice("theft/capture", 3, 1));
            choices.Add(EscapeChoice("theft/escape", 2, targeted ? 1 : 0, targeted));
            choices.Add(IncidentChoice(0, call: "theft/escape/incident"));
            var f = new TheftFixture(choices); f.Known(90); f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
            f.World.Civilizations[2].Treaties[1].Peace = true;
            using var op = f.Begin(); op.Resume(); var next = op.Resume(new(targeted ? 1 : 0));
            if (targeted) next = op.Resume(new(90));
            Equal(true, next is CityEspionageDecision.Lifecycle); Equal(!targeted, f.City.Flags.TechnologyStolen);
            Equal(false, f.Data.Unit(0).Token.Occupied); Equal(true, f.World.Civilizations[1].Advances.Contains(90));
            f.City.Flags.TechnologyStolen = false; f.City.Name = "After escape"; ClearTheftEffects(f);
            var clone = CloneTheft(f); using var restored = clone.Theft.Restore(op.Capture());
            var escaping = restored.Capture();
            foreach (var bad in new[] { escaping with { Loss = null }, escaping with { EscapeMode = 1 - escaping.EscapeMode },
                escaping with { Mission = escaping.Mission with { Unit = 1 } }, escaping with { Call = "other" },
                escaping with { Phase = CityTechnologyTheftPhase.Capture } }) Throws<ArgumentException>(() => clone.Theft.Restore(bad));
            Equal(op.Pending, restored.Resume()); EqualTheft(f, clone);
            Equal(op.Resume(new(0)), restored.Resume(new(0))); CompleteTheftPair(f, op, clone, restored);
            Equal(targeted, clone.City.Flags.TechnologyStolen); Equal(0, clone.Grant.Acquisitions.Count); Equal(0, clone.Order.Count);
        }
        var caught = new TheftFixture([TheftStart()]); caught.Known(90); caught.City.Flags.TechnologyStolen = true;
        caught.Data.Unit(0).Type = new(46); caught.Rules.Units[46] = caught.Rules.Units[46] with { Role = RuleRole.Settle };
        caught.World.Civilizations[1].UnitsActive[46] = 1; caught.Data.AddUnit(1, 3, 4, new(14, 8));
        caught.Data.Unit(1).Flags.SpyMission = true; caught.Data.Unit(1).Counter = 1; caught.World.Civilizations[1].Treaties[3].Peace = true;
        using var capture = caught.Begin(); capture.Resume(); Equal(true, capture.Resume(new(1)) is CityEspionageDecision.Lifecycle);
        ClearTheftEffects(caught); var copy = CloneTheft(caught); using var captured = copy.Theft.Restore(capture.Capture());
        Equal(CityTechnologyTheftPhase.Capture, captured.Capture().Phase);
        Equal(capture.Resume(new(0)), captured.Resume(new(0))); CompleteTheftPair(caught, capture, copy, captured);
        Equal(false, copy.World.Civilizations[1].Advances.Contains(90));
    }
    private static void TheftCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var checkpoint = research.Random.Capture(); var choices = checkpoint.Controlled!.Records.Append(TheftStart()).ToArray();
        research.Random.Restore(checkpoint with { Controlled = new(new(choices)), Trace = new(choices.Length, OwnedList<Choice>.Empty) }, 1_000_000);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        var f = new TheftFixture(new CityDamageFixture(life)); f.Data.AddUnit(0, 2, 47, new(32, 20));
        f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2); f.City.Flags.TechnologyStolen = true;
        f.Rules.Advances[90] = f.Rules.Advances[90] with { Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) };
        f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(90);
        using var op = f.Theft.Begin(new(0, new(0), 2, 1, new(47), true), "theft");
        Equal(true, op.Resume() is CityEspionageDecision.Question { Kind: CityEspionageQuestion.HardTheft });
        f.Data.Unit(0).Type = new(0); f.World.Civilizations[2].UnitsActive[0] = 1; f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(4);
        Equal(true, op.Resume(new(1)) is CityEspionageDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
        var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
        var clone = new TheftFixture(new CityDamageFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false)));
        Throws<ArgumentException>(() => clone.Theft.Restore(saved));
        using var restored = clone.Theft.Restore(saved, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Random, grants: grants.Grants); return factory.Restore(child); });
        ClearTheftEffects(f); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualTheft(f, clone);
        Equal(op.Resume(new(1)), restored.Resume(new(1))); CompleteTheftPair(f, op, clone, restored);
        Equal(0, clone.Damage.Lifecycle.Restarts); Equal(1, clone.Damage.Lifecycle.MapRefreshes);
        Equal(false, clone.World.Civilizations[2].Advances.Contains(90));
    }
    private static void TheftCheckpointAdmission()
    {
        var f = new TheftFixture([TheftStart()]); f.Known(AdvanceIds.Monarchy);
        using var op = f.Begin(); var initial = op.Capture();
        foreach (var bad in new[] { initial with { Call = "" }, initial with { Candidate = 100 }, initial with { Targeted = true },
            initial with { Phase = CityTechnologyTheftPhase.Scan }, initial with { EscapeMode = 1 }, initial with { Mission = initial.Mission with { Unit = -1 } },
            initial with { Fallback = CityMission.Embassy }, initial with { PresentationFailures = new(["unexpected"]) } })
            Throws<ArgumentException>(() => f.Theft.Restore(bad));
        op.Resume(); var ask = op.Capture();
        foreach (var bad in new[] { ask with { Question = null }, ask with { Candidate = -1 }, ask with { Question = ask.Question! with { Actor = 2 } },
            ask with { Question = ask.Question! with { Kind = CityEspionageQuestion.HardTheft } }, ask with { Mission = ask.Mission with { IsSpy = false } } })
            Throws<ArgumentException>(() => f.Theft.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume());
        var failure = new TheftFixture([TheftStart()]) { FailNotice = true }; failure.Known(90); failure.Data.Unit(0).Type = new(46);
        using var fault = failure.Begin(); Throws<InvalidOperationException>(() => fault.Resume()); Equal(false, fault.CanCapture);
        Throws<InvalidOperationException>(() => fault.Capture()); Throws<InvalidOperationException>(() => fault.Resume());
        var callback = new TheftFixture([TheftStart()], retainGrants: true); callback.Known(AdvanceIds.Monarchy); callback.Data.Unit(0).Type = new(46);
        using var running = callback.Begin(); int observed = 0;
        callback.Observe = () => { ++observed; Equal(false, running.CanCapture); Throws<InvalidOperationException>(() => running.Capture()); Throws<InvalidOperationException>(() => running.Resume()); };
        Equal(true, running.Resume() is CityEspionageDecision.Grant); Equal(1, observed); Equal(true, running.CanCapture); var giving = running.Capture();
        foreach (var bad in new[] { giving with { Grant = null }, giving with { Candidate = 90 }, giving with { Targeted = true },
            giving with { Grant = giving.Grant! with { Source = 3 } }, giving with { Call = "other" } }) Throws<ArgumentException>(() => callback.Theft.Restore(bad));
    }
}
