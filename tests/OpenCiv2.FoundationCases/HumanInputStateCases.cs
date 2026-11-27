using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ActiveUnitCycle.Operation RestoreActiveInput(ActiveFixture f, ActiveUnitInputState saved) =>
        new ActiveUnitCycle(f.World, f.Data.Rules, f.Execute.Orders, f.Active)
            .RestoreInput(f.Choose.Starts, f.Execute.Move.Inputs, "cycle", saved);

    // U04: a saved yield follows already executed orders, retaining the captured actor/bound.
    // Authored continuation comparisons, not independent original-game observations or saved worlds.
    private static void ActiveCycleInputState()
    {
        foreach (bool restore in new[] { false, true })
            foreach (bool grow in new[] { false, true })
            {
                var f = new ActiveFixture(); f.Data.Unit(0).Orders = UnitOrder.None;
                f.Data.AddUnit(1, 1, 4, new(4, 4));
                using var initial = BeginActiveCycle(f);
                Throws<InvalidOperationException>(() => initial.CaptureInput());
                Equal(true, initial.Resume() is ActiveUnitDecision.PlayerInput);
                f.World.Globals.ActiveUnit = new(1); f.Data.Unit(0).Orders = UnitOrder.Clean;
                if (grow) { f.Data.Create(4, 1, new(4, 4)); }
                var saved = initial.CaptureInput(); Equal(new UnitSlot(0), saved.Actor); Equal(2, saved.Bound);
                using var restored = restore ? RestoreActiveInput(f, saved) : null;
                var op = restored ?? initial;
                if (restore) { initial.Dispose(); }
                Equal(saved, op.CaptureInput()); Equal(true, op.Resume() is ActiveUnitDecision.PlayerInput);
                Equal((byte)0, f.Data.Unit(0).MovesUsed); Equal(0, f.Execute.Effects.Count);
                Equal(null, op.Resume(new ActiveUnitReply.InputHandled()));
                // The first resume passes the saved yield; it must not execute another order yet.
                Equal((byte)0, f.Data.Unit(0).MovesUsed);
                Equal(null, op.Resume()); Equal((byte)(grow ? 0 : 6), f.Data.Unit(0).MovesUsed);
                Equal((byte)0, f.Data.Unit(1).MovesUsed); Equal((UnitSlot?)new UnitSlot(1), f.World.Globals.ActiveUnit);
                op.RequestStop(); CompleteActiveCycle(op);
                Throws<InvalidOperationException>(() => op.CaptureInput()); f.Consumed();
                Throws<ArgumentException>(() => RestoreActiveInput(f, saved with { Bound = 0 }));
                Throws<ArgumentException>(() => RestoreActiveInput(f, saved with { Actor = new(2) }));
                Throws<ArgumentException>(() => RestoreActiveInput(f, saved with { Observer = 8 }));
            }
        var moving = new ActiveFixture(); moving.Data.Unit(0).Orders = UnitOrder.GoTo;
        moving.Data.Unit(0).Destination = new(20, 12); moving.Data.Unit(0).AuxiliaryTimer = 47;
        moving.World.Multiplayer.LocalHuman = 1; moving.World.Globals.HumanPlayers = CivilizationSet.Only(1);
        using var busy = BeginActiveCycle(moving); Equal(true, busy.Resume() is ActiveUnitDecision.Movement);
        Throws<InvalidOperationException>(() => busy.CaptureInput()); busy.Dispose();
        Throws<ObjectDisposedException>(() => busy.CaptureInput());
    }

    private static void ActiveCycleInputStateBudget()
    {
        var f = new ActiveFixture(); f.Data.Stacks.Relocate(0, new(0, 0), false);
        foreach (ref var tile in f.World.Map.Tiles) { tile.Features |= MapFeatures.Road | MapFeatures.Railroad; }
        f.World.Multiplayer.LocalHuman = 2; f.World.Globals.HumanPlayers = CivilizationSet.Only(2);
        f.Data.Unit(0).Orders = UnitOrder.None;
        using var initial = BeginActiveCycle(f); Equal(true, initial.Resume() is ActiveUnitDecision.PlayerInput);
        f.Data.Unit(0).Flags.Automated = true; f.Data.Unit(0).Orders = UnitOrder.GoTo;
        f.Data.Unit(0).Destination = new(38, 22); f.Data.Unit(0).MovesUsed = 1;
        initial.Resume(new ActiveUnitReply.InputHandled());
        for (int i = 0; i < 1000 && initial.AutomatedIterations < 10; ++i) { Equal(null, initial.Resume()); }
        Equal(10, initial.AutomatedIterations);
        f.Data.Unit(0).Flags.Automated = false; f.Data.Unit(0).Orders = UnitOrder.None;
        Equal(true, initial.Resume() is ActiveUnitDecision.PlayerInput);
        var saved = initial.CaptureInput(); initial.Dispose();
        using var restored = RestoreActiveInput(f, saved);
        Equal(10, restored.AutomatedIterations); Equal(saved, restored.CaptureInput());
        f.Data.Unit(0).Flags.Automated = true; f.Data.Unit(0).Orders = UnitOrder.GoTo;
        restored.Resume(new ActiveUnitReply.InputHandled());
        for (int i = 0; i < 1000 && restored.AutomatedIterations < 21; ++i) { Equal(null, restored.Resume()); }
        Equal(21, restored.AutomatedIterations); Equal((byte)6, f.Data.Unit(0).MovesUsed);
        restored.RequestStop(); CompleteActiveCycle(restored); f.Consumed();
    }

    // F04 §7: restoration must pass the original yield before rereading live city/stop/selection gates.
    private static void HumanPhaseInputState()
    {
        foreach (bool restore in new[] { false, true })
            foreach (int mode in Enumerable.Range(0, 6))
            {
                var f = new HumanPhaseFixture { Fail = "focus" };
                bool idle = mode == 1;
                if (idle) { f.F.Data.Unit(0).Orders = UnitOrder.Fortified; }
                using var initial = f.Begin(); Throws<InvalidOperationException>(() => initial.CaptureInput());
                f.Advance(initial);
                if (mode == 2)
                {
                    f.F.Data.AddCity(0, 1, new(4, 4)); f.View = f.View with { SelectedCity = new CitySlot(0) };
                    f.World.Globals.TransientFlags.CityWindowOpened = true;
                }
                if (mode == 3)
                {
                    f.F.Data.Unit(0).Flags.Waiting = true;
                    f.F.Data.Create(4, 1, new(20, 12)); f.F.Data.Unit(1).AuxiliaryTimer = 19;
                }
                else if (!idle) { f.Fortify(); }
                if (mode == 4) { f.World.TurnLoopActive = false; }
                if (mode == 5) { initial.RequestStop(); }
                var saved = initial.CaptureInput(); Equal(idle, saved.Active is null);
                Sequence(["focus"], saved.PresentationFailures);
                using var restored = restore ? f.Begin(saved: saved) : null;
                var op = restored ?? initial;
                if (restore) { initial.Dispose(); }
                Equal(saved, op.CaptureInput()); Equal(1, f.Calls.Count(c => c == "focus"));
                if (mode != 5)
                {
                    int calls = f.Calls.Count;
                    Equal(initial.Pending, op.Resume(f.View)); Equal(calls, f.Calls.Count);
                }
                var next = f.Advance(op, idle ? new HumanMovementReply.InputHandled() : ActiveInputHandled());
                Equal(mode is 0 or 4 or 5, op.Completed); Equal(mode == 0, op.AutomaticallyEnded);
                Equal(mode is not (1 or 2), op.WaitedForInput);
                if (mode == 3)
                {
                    Equal(true, next is HumanMovementDecision.Active { Value: ActiveUnitDecision.PlayerInput });
                    Equal((UnitSlot?)new UnitSlot(1), f.World.Globals.ActiveUnit); Equal((byte)0, f.F.Data.Unit(1).AuxiliaryTimer);
                }
                if (!op.Completed) { op.RequestStop(); Equal(null, f.Advance(op)); }
                Equal(1, f.Calls.Count(c => c == "focus"));
                Sequence(["focus"], op.PresentationFailures.Select(e => e.Message));
                Equal(mode != 4, f.Calls.Contains("flush")); f.F.Consumed();
                Throws<InvalidOperationException>(() => op.CaptureInput());
                Throws<ArgumentException>(() => f.Begin(saved: saved with { PreviousBound = -1 }));
                Throws<ArgumentException>(() => f.Begin(saved: saved with { Observer = 8 }));
            }
    }

    private static void SinglePlayerRoundInputState()
    {
        foreach (bool restore in new[] { false, true })
            foreach (bool fallback in new[] { false, true })
            {
                using var f = new RoundFixture(fallback ? [] : [(0, 2)]);
                f.Units.FailFocus = true;
                if (fallback) { f.World.Globals.CivsAlive = default; f.World.Entities.Units.SetEnd(0); }
                Throws<InvalidOperationException>(() => f.Host.CaptureInput());
                using (var segment = f.Host.BeginSegment(false))
                {
                    Throws<InvalidOperationException>(() => f.Host.CaptureInput());
                    Equal(CommandStatus.Failed, f.Advance(segment).Status);
                    Throws<InvalidOperationException>(() => f.Host.CaptureInput());
                }
                var saved = f.Host.CaptureInput(); Equal(fallback, saved.Fallback);
                Equal("human_movement_presentation_failed", saved.Failure);
                Throws<InvalidOperationException>(() => f.Host.RestoreInput(saved));
                // Invalid metadata must leave a fresh target available for a valid restore.
                using (var candidate = f.CreateHost())
                {
                    Throws<ArgumentException>(() => candidate.RestoreInput(saved with { NextCivilization = 9 }));
                    Throws<ArgumentException>(() => candidate.RestoreInput(saved with { Human = saved.Human with { PreviousBound = -1 } }));
                }
                f.EndPhase();
                int calls = f.Units.Calls.Count, entered = f.Entered, indicators = f.Indicators.Count;
                if (restore) { f.RestoreInput(saved); }
                Equal(saved, f.Host.CaptureInput()); Equal(calls, f.Units.Calls.Count);
                Equal(entered, f.Entered); Equal(indicators, f.Indicators.Count);
                Equal(CommandStatus.Failed, f.Segment().Status); // No accepted input: do not consume the yield.
                Equal(calls, f.Units.Calls.Count); Equal(0L, f.Host.CompletedRounds);
                var result = f.Segment(true);
                Equal(CommandStatus.Failed, result.Status); Equal(saved.Failure, result.Code);
                Equal(1L, f.Host.CompletedRounds); Equal(1, f.Entered);
                Sequence(fallback ? Array.Empty<int>() : [1, 2], f.Indicators);
                Sequence(fallback ? Array.Empty<int>() : [2], f.Saves);
                Equal(1, f.Units.Calls.Count(c => c == "focus"));
                Throws<InvalidOperationException>(() => f.Host.CaptureInput()); f.Consumed();
            }
    }
}
