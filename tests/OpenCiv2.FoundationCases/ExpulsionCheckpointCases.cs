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
    private sealed class ExpulsionCheckpointEffects : IUnitExpulsionEffects
    {
        public List<ExpulsionNotice> Notices { get; } = [];
        public List<ExpulsionEntry> Entries { get; } = [];
        public List<MapPoint> Draws { get; } = [];
        public Action? OnEnter;
        public bool FailDraw;
        public void Notice(ExpulsionNotice notice) => Notices.Add(notice);
        public void Enter(ExpulsionEntry entry) { Entries.Add(entry); OnEnter?.Invoke(); }
        public void Redraw(MapPoint point) { Draws.Add(point); if (FailDraw) throw new InvalidOperationException("No redraw"); }
    }
    private static UnitExpulsion CheckpointExpulsion(RevelationFixture data, GameplayRandom random, IUnitExpulsionEffects effects) =>
        new(data.World, data.Process.Rules, data.Stacks, new(data.World, data.Rules, data.Stacks), random, effects);
    // U02 Expulsion: no repeated qualification; accepted text survives, while role/city/human/race reads stay live.
    private static void ExpulsionCheckpointOffer()
    {
        foreach (int answer in new[] { 0, 1, 2, -1 })
            foreach (bool liveRole in new[] { false, true })
            {
                var f = new ForeignFixture(answer == 0 ? [ExpulsionRoll()] : []); f.Diplomat(); var effects = new ExpulsionCheckpointEffects() { FailDraw = true };
                var service = CheckpointExpulsion(f.Data, f.E.F.Life.Random, effects);
                using var op = service.Begin(new(0), new(1), f.Movement, f.Step, 2, "retained city", "Diplomat", "expel");
                var offer = op.Resume(); var saved = op.Capture();
                f.World.Civilizations[1].Treaties[2].Peace = false; f.World.Multiplayer.Saved.AutoplayActive = true;
                f.World.Entities.Cities.Storage[1].Name = "Live destination";
                f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Role = liveRole ? RuleRole.Attack : RuleRole.Diplomacy, Identity = new("changed", "Live unit name") };
                var clone = CloneRecreation(f.Data, f.E.F.Life.Random); var movement = MovementContinuation.Restore(saved.Movement);
                var copiedEffects = new ExpulsionCheckpointEffects() { FailDraw = true }; var copied = CheckpointExpulsion(clone.Data, clone.Random, copiedEffects);
                using var restored = copied.Restore(saved, movement); Equal(saved, restored.Capture()); Equal(offer, restored.Resume());
                Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
                Equal(f.E.F.Life.Random.Capture(), clone.Random.Capture()); Equal(0, copiedEffects.Entries.Count);
                op.Resume(answer); restored.Resume(answer); Equal(op.Capture(), restored.Capture()); Equal(answer, movement.Answer);
                Equal(answer == 0, restored.Expelled); Equal(answer is 0 or 2, restored.Stopped); Equal(answer == 0 ? 1 : 0, restored.PresentationFailures.Count);
                Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
                Equal(f.E.F.Life.Random.Capture(), clone.Random.Capture()); Sequence(effects.Notices, copiedEffects.Notices); Sequence(effects.Entries, copiedEffects.Entries); Sequence(effects.Draws, copiedEffects.Draws);
                f.E.F.Life.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
                using var terminal = copied.Restore(restored.Capture(), movement); Equal(null, terminal.Resume(0)); Equal(restored.Capture(), terminal.Capture());
            }
    }
    private static void ExpulsionCheckpointAdmission()
    {
        foreach (bool admitted in new[] { false, true })
        {
            var f = new ForeignFixture(); if (admitted) f.Diplomat(); using var op = f.Expel(); var initial = op.Capture();
            using var restored = f.Expulsion.Restore(initial, f.Movement); Equal(initial, restored.Capture()); restored.Resume(); var saved = restored.Capture();
            foreach (var invalid in new[] { initial with { Target = new(ushort.MaxValue) }, initial with { Victim = -1 }, initial with { Call = "" },
                initial with { Started = true }, initial with { Stopped = true }, initial with { Choice = 0 }, saved with { Completed = false, Expelled = true } })
            { Throws<ArgumentException>(() => f.Expulsion.Restore(invalid, f.Movement)); }
        }
        var held = new ForeignFixture(); held.Diplomat(); using var pending = held.Expel(); pending.Resume(); var state = pending.Capture();
        foreach (var invalid in new[] { state with { Offer = null }, state with { Choice = 2 }, state with { Offer = state.Offer! with { Victim = 1 } } })
        { Throws<ArgumentException>(() => held.Expulsion.Restore(invalid, held.Movement)); }
        var wrong = MovementContinuation.Restore(state.Movement); wrong.Answer++;
        Throws<ArgumentException>(() => held.Expulsion.Restore(state, wrong)); Throws<ArgumentNullException>(() => UnitExpulsion.ValidateState(null!));
        pending.Dispose(); Equal(false, pending.CanCapture); Throws<InvalidOperationException>(() => pending.Capture());
        var broken = new ForeignFixture() { FailNotice = true }; broken.Diplomat(); using var failed = broken.Expel(); failed.Resume();
        Throws<InvalidOperationException>(() => failed.Resume(0)); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        Equal(broken.World.Entities.Cities.Storage[1].Position, broken.Data.Unit(1).Position);
        var guarded = new ForeignFixture(); guarded.Diplomat(); UnitExpulsion.Operation? current = null; var effects = new ExpulsionCheckpointEffects();
        effects.OnEnter = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        var service = CheckpointExpulsion(guarded.Data, guarded.E.F.Life.Random, effects);
        using (current = service.Begin(new(0), new(1), guarded.Movement, guarded.Step, 2, "city", "Diplomat", "expel"))
        { current.Resume(); current.Resume(0); Equal(true, current.CanCapture); }
    }
}
