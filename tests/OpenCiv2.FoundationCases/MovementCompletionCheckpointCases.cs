using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static MovementCompletion.Operation ReplaceFinish(CompletionFixture f, MovementCompletion.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending;
        var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Life.Random.Capture();
        int effects = f.Effects.Count, notices = f.Capture.Notices.Count, losses = f.Losses.Count, huts = f.Huts.Count;
        op.Dispose();
        var result = f.Completion.Restore(saved, f.Movement, child =>
        { using var factory = Creation(f.Data, child.Civilization, f.Life.Random); return factory.Restore(child); });
        Equal(saved, result.Capture()); Equal(pending, result.Pending); Equal(pending, result.Resume());
        Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture());
        Equal(effects, f.Effects.Count); Equal(notices, f.Capture.Notices.Count); Equal(losses, f.Losses.Count); Equal(huts, f.Huts.Count);
        return result;
    }
    // U02 Ordinary arrival/Common finish/Cleanup: restored parents compared to uninterrupted execution.
    private static void MovementFinishCheckpointEntryCompletion()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new CompletionFixture() { FailDisplay = true };
                f.Inputs = f.Inputs with { OrdinaryArrival = variant == 0, OriginOcean = true, LocalSeen = true };
                f.World.Multiplayer.LocalHuman = 2;
                if (variant == 1) f.Step = f.Step with { Direction = -1 };
                if (variant >= 2)
                {
                    f.Sea(); f.Data.Unit(0).MovesUsed = 6; f.Inputs = f.Inputs with { PriorResult = 7 };
                    if (variant == 2)
                    { f.Data.Unit(0).Type = new(2); f.Data.Rules.Units[2] = f.Data.Rules.Units[4] with { Domain = RuleDomain.Air, Range = 1 }; }
                    else f.Data.Rules.Units[1] = f.Data.Rules.Units[1] with { Abilities = new() { CoastBound = true } };
                }
                var op = f.Begin();
                if (restore)
                {
                    var saved = op.Capture(); op.Dispose(); op = f.Completion.Restore(saved, f.Movement); Equal(saved, op.Capture());
                }
                using (op)
                {
                    f.Complete(op); Equal(MovementCompletionPhase.Completed, op.Capture().Phase);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Life.Random.Capture();
                    using var terminal = f.Completion.Restore(op.Capture(), f.Movement); Equal(null, terminal.Resume(new(1)));
                    Equal(op.Capture(), terminal.Capture()); Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture());
                    if (expected is null) expected = bytes; else Sequence(expected, bytes);
                }
            }
        }
    }
    private static void MovementFinishCheckpointCaptureAndLongMove()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new CompletionFixture([CompletionCaptureParity()]); f.AtCity(true); f.Inputs = f.Inputs with { OriginOcean = true };
            f.Data.AddUnit(1, 1, 4, f.Step.To); f.Movement.UnitBound = 2;
            f.Data.Unit(0).Damage = 7; f.Data.Unit(0).LastDirection = 44;
            f.Data.Unit(1).Orders = UnitOrder.GoTo; f.Data.Unit(1).AuxiliaryTimer = 47; f.Data.Unit(1).LastDirection = 1;
            int region = f.World.Map.TileAt(f.Step.To).Region; f.World.Civilizations[1].ContinentMilitary[region] = ushort.MaxValue;
            var op = f.Begin(); Equal(true, op.Resume() is MovementCompletionDecision.Capture);
            Equal(MovementCompletionPhase.Capture, op.Capture().Phase); Equal((byte)0, f.Data.Unit(0).Damage);
            f.World.Globals.MovingUnit = new(1);
            if (restore) op = ReplaceFinish(f, op);
            Equal(true, op.Resume(new(0)) is MovementCompletionDecision.LongMove);
            Equal(MovementCompletionPhase.LongMove, op.Capture().Phase); Equal((UnitSlot?)new UnitSlot(1), op.Capture().Finishing);
            var warningState = op.Capture();
            Throws<ArgumentException>(() => MovementCompletion.ValidateState(warningState with { Step = warningState.Step with { Direction = 5 } }));
            Equal((ushort)0, f.World.Civilizations[1].ContinentMilitary[region]); Equal((byte)48, f.Data.Unit(1).AuxiliaryTimer);
            Equal((byte)44, f.Data.Unit(0).LastDirection); Equal(1, f.OldPositions.Count);
            if (restore) op = ReplaceFinish(f, op);
            using (op)
            {
                op.Resume(new(1)); f.Complete(op); Equal(1, op.Result); Equal((byte)1, f.Data.Unit(1).LastDirection);
                Equal(UnitOrder.None, f.Data.Unit(1).Orders); Equal(new UnitSlot(1), f.Movement.Unit);
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
            }
        }
    }
    private static void MovementFinishCheckpointRevelation()
    {
        var diplomacy = new SinglePlayerDiplomacyFixture();
        var f = new CompletionFixture(data: diplomacy.Data, revelation: d => new(d.World, d.Rules, d.Stacks, diplomacy.Services.Contact, d));
        f.Data.AddUnit(10, 2, 4, new(f.Step.To.X + 1, f.Step.To.Y - 1)); f.Movement.UnitBound = 11;
        f.World.Civilizations[1].Treaties[2].Contact = false; f.World.Events.Loaded = true;
        var permission = NegotiationEvent(f.World, 1, 2); permission.Values.Actions = new() { Text = true, JustOnce = true };
        permission.SetString(Event.TextBegin, new("Movement contact"));
        var op = f.Begin(); var question = op.Resume(); Equal(true, question is MovementCompletionDecision.Contact);
        Equal(MovementCompletionPhase.Revelation, op.Capture().Phase); Equal(0, f.OldPositions.Count);
        var revealState = op.Capture();
        Throws<ArgumentException>(() => MovementCompletion.ValidateState(revealState with { Finishing = new(10) }));
        op = ReplaceFinish(f, op);
        using (op)
        {
            Equal(question, op.Resume()); op.Resume(new(0)); f.Complete(op);
            Equal(1, f.OldPositions.Count); Equal(true, permission.Values.Actions.Consumed); diplomacy.Events.Consumed();
        }
    }
    private static void MovementFinishCheckpointLoss()
    {
        foreach (bool coast in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new CompletionFixture(); f.Sea(); f.Inputs = f.Inputs with { PriorResult = 7 };
                int type = coast ? 1 : 2; f.Data.Unit(0).Type = new((byte)type);
                f.Data.Rules.Units[type] = f.Data.Rules.Units[4] with
                {
                    Domain = coast ? RuleDomain.Sea : RuleDomain.Air,
                    Range = 1,
                    Role = RuleRole.Settle,
                    Abilities = new() { CoastBound = coast }
                };
                f.Data.Unit(0).MovesUsed = 6; f.Data.Unit(0).LastDirection = 99; f.World.Civilizations[1].CityCount = 0;
                f.Data.AddUnit(1, 3, 4, new(24, 10)); f.Data.Unit(1).Flags.SpyMission = true; f.Data.Unit(1).Counter = 1;
                f.World.Civilizations[1].Treaties[3].Peace = true; f.Movement.UnitBound = 2;
                var op = f.Begin(); Equal(true, op.Resume() is MovementCompletionDecision.Lifecycle);
                Equal(coast ? MovementCompletionPhase.Coast : MovementCompletionPhase.Aircraft, op.Capture().Phase);
                var lossState = op.Capture();
                Throws<ArgumentException>(() => MovementCompletion.ValidateState(lossState with { Step = lossState.Step with { To = new(4, 4) } }));
                Equal(false, f.Data.Unit(0).Token.Occupied); Equal(0, f.Losses.Count); Equal((byte)99, f.Data.Unit(0).LastDirection);
                f.Data.Rules.Units[type] = f.Data.Rules.Units[type] with { Identity = new("loss", "Live loss name") };
                if (restore) op = ReplaceFinish(f, op);
                using (op)
                {
                    op.Resume(new(0)); f.Complete(op); Equal(false, f.World.Entities.Units.End == f.Movement.UnitBound);
                    Equal(0, op.Result); Equal("Live loss name", f.Losses.Single().Name);
                    Equal((byte)99, f.Data.Unit(0).LastDirection); Equal(f.Step.To, f.Movement.Origin);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
                }
            }
        }
    }
    private static void MovementFinishCheckpointHuts()
    {
        var f = new CompletionFixture(CompletionHut(0, HutDraw("scroll-start", 100, 99, 2), HutDraw("scroll-start", 100, 0, 5)));
        f.Inputs = f.Inputs with { HasHut = true }; f.World.Globals.Turn = 100; f.World.Globals.Year = 0;
        f.World.Map.TileAt(f.Step.To).Fertility = 0; f.Data.AddUnit(1, 1, 0, new(4, 4)); f.Movement.UnitBound = 2;
        var op = f.Begin();
        for (int i = 0; i < 6; ++i)
        {
            Equal(null, op.Resume()); Equal(MovementCompletionPhase.Hut, op.Capture().Phase);
            Equal(i + 1, op.Capture().Hut!.Redirect); var saved = op.Capture(); var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
            op.Dispose(); op = f.Completion.Restore(saved, f.Movement); Equal(saved, op.Capture()); Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process));
        }
        f.World.Map.TileAt(f.Step.To).Fertility = 15; var visit = (MovementCompletionDecision.Hut)op.Resume()!;
        Equal(HutPhase.Window, op.Capture().Hut!.Phase); f.World.Entities.Cities.At(visit.Visit.City.Slot).Name = "Changed city";
        var hutState = op.Capture();
        Throws<ArgumentException>(() => MovementCompletion.ValidateState(hutState with { Inputs = hutState.Inputs with { HasHut = false } }));
        op = ReplaceFinish(f, op);
        using (op) { op.Resume(new(0)); f.Complete(op); Equal(1, f.OldPositions.Count); Equal(1, f.Huts.Count); }

        var contact = new RetainedHutFixture(CompletionHut(1, HutDraw("mercenary-type", 2, 0)));
        f = new(data: contact.Data, retainedHuts: contact.F.Huts); f.Data.Stacks.Relocate(0, contact.F.Point, false); contact.F.Known(AdvanceIds.Chivalry);
        f.World.Multiplayer.LocalHuman = 2; f.Step = f.Step with { To = contact.F.Point }; f.Inputs = f.Inputs with { HasHut = true, OrdinaryArrival = false };
        op = f.Begin(); Equal(true, op.Resume() is MovementCompletionDecision.Contact); Equal(HutPhase.Mercenary, op.Capture().Hut!.Phase);
        op = ReplaceFinish(f, op);
        using (op) { op.Resume(new(0)); f.Complete(op); contact.Consumed(); Equal(1, contact.F.NeighborDraws); }

        var capture = new CityCaptureFixture(CompletionHut(4, HutDraw("scroll-start", 100, 54)), retainGrants: true);
        f = new(capture: capture); f.Inputs = f.Inputs with { HasHut = true, OrdinaryArrival = false };
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1); f.World.Civilizations[1].Government = Government.Despotism;
        f.Data.Rules.Advances[54] = f.Data.Rules.Advances[54] with { Enabled = true };
        op = f.Begin(); Equal(true, op.Resume() is MovementCompletionDecision.Grant); Equal(HutPhase.Scroll, op.Capture().Hut!.Phase);
        op = ReplaceFinish(f, op);
        using (op) { op.Resume(new(1)); f.Complete(op); Equal((byte)1, f.World.Civilizations[1].NumAdvances); Equal(Government.Anarchy, f.World.Civilizations[1].Government); }
    }
    private static void MovementFinishCheckpointAdmission()
    {
        var f = new CompletionFixture([CompletionCaptureParity()]); f.AtCity(true); using var op = f.Begin(); var initial = op.Capture();
        op.Resume(); var capture = op.Capture();
        foreach (var invalid in new[] { initial with { Finishing = new(0) }, initial with { Phase = MovementCompletionPhase.Completed },
            initial with { Step = initial.Step with { Owner = 8 } }, initial with { Call = "" }, capture with { Capture = null },
            capture with { Capture = capture.Capture! with { Mode = 1 } }, capture with { Inputs = capture.Inputs with { OrdinaryArrival = false } },
            capture with { Capture = capture.Capture! with { Call = "other" } }, capture with { Finishing = new(ushort.MaxValue) },
            capture with { Revelation = new(0, true, "finish/revelation", false, UnitRevelationPhase.Initial, null, null, null, new([])) } })
        { Throws<ArgumentException>(() => f.Completion.Restore(invalid, f.Movement)); }
        var changed = MovementContinuation.Restore(capture.Movement); changed.UnitBound++;
        Throws<ArgumentException>(() => f.Completion.Restore(capture, changed)); Throws<ArgumentNullException>(() => MovementCompletion.ValidateState(null!));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var broken = new CompletionFixture([CompletionCaptureParity()]); broken.AtCity(true); broken.Capture.OnNotice = _ => throw new InvalidOperationException("Required notice failed");
        using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
        Throws<InvalidOperationException>(() => failed.Capture()); Equal(new CivilizationSlot(1), broken.Capture.City.Owner);
        var guarded = new CompletionFixture(); MovementCompletion.Operation? current = null;
        guarded.Data.OnReveal = _ => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Begin()) { guarded.Complete(current); Equal(true, current.CanCapture); }
    }
}
