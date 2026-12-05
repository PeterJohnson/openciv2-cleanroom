using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // U06 final effects and V05 §5. Authored core continuation checks, with actual diplomacy children.
    private sealed class AftermathFixture : ICombatAftermathEffects, IEmissaryEffects, IAllyHelpEffects
    {
        public EliminationFixture Life { get; }
        public RevelationFixture Data => Life.Data;
        public GameState World => Data.World;
        public CombatWorkspace State { get; }
        public PreparedCombat Combat { get; }
        public CombatAftermath Service { get; }
        public List<string> Calls { get; } = [];
        public List<CombatFinalNotice> Notices { get; } = [];
        public List<EmissaryNotice> Emissaries { get; } = [];
        public WarNotices WarEffects { get; } = new();
        public string? Failure;
        public Action? Observe;
        public AftermathFixture(ExecutionFixture seed) : this(seed.F.Life, seed.State, seed.F.Prepared) { }
        public AftermathFixture(EliminationFixture life, CombatWorkspace state, PreparedCombat combat)
        {
            Life = life; State = state; Combat = combat;
            var government = new GovernmentChanges(World, Data.Process.Rules, Data.Stacks,
                _ => throw new InvalidOperationException("Unexpected government choice"), _ => throw new InvalidOperationException("Unexpected rate choice"), _ => { });
            var policy = new GovernmentPolicy(World, Data.Process.Rules, government, Life.Random);
            var war = War(Data, WarEffects, Life.Random);
            var reception = new EmissaryReception(World, Data.Process.Rules, Life.Random, new(World, Data.Process.Rules, policy), this);
            Service = new(World, Data.Process.Rules, State, war, new(World, Data.Process.Rules, reception, war, this), () => Effect("publish"), this);
        }
        private void Effect(string call) { Calls.Add(call); Observe?.Invoke(); if (Failure == call) throw new InvalidOperationException("Unavailable " + call); }
        public void Notice(CombatFinalNotice notice) { Notices.Add(notice); Effect("notice:" + notice.Kind); }
        public void Notice(EmissaryNotice notice) { Emissaries.Add(notice); Effect("emissary:" + notice.Kind); }
        public void Redraw(MapPoint origin, MapPoint target) => Effect("redraw");
        public void RefreshInfo() => Effect("info");
        public void RefreshMilitaryAdvisor() => Effect("advisor");
        public void OpenLeader(int counterpart) => Effect("leader");
        public void CloseLeader() => Effect("close-leader");
        public void EnsureVisible(MapPoint point, int observer) => Effect("focus");
        public void DidNotHelp(AllyHelpRequest request) => Effect("did-not-help");
        public void RefreshStatus() => Effect("status");
        public CombatAftermath.Operation Begin(bool ransom = false, bool force = false, bool won = true) =>
            Service.Begin(Combat, new(won ? 1 : 2, won ? 2 : 1, ransom, new(0)), force, "after");
    }
    private static AftermathFixture CloneAftermath(AftermathFixture f, CombatAftermathState saved) =>
        new(CloneElimination(f.Life), CombatWorkspace.Restore(saved.Workspace), saved.Combat) { Failure = f.Failure };
    private static void EqualAftermathWorld(AftermathFixture first, AftermathFixture second)
    {
        Sequence(NativeWorldCodec.Encode(first.World, first.Data.Process), NativeWorldCodec.Encode(second.World, second.Data.Process));
        Equal(first.Life.Random.Capture(), second.Life.Random.Capture()); Equal(first.State.Capture(), second.State.Capture());
    }
    private static void EqualAftermathEffects(AftermathFixture first, AftermathFixture second)
    {
        Sequence(first.Calls, second.Calls); Sequence(first.Notices, second.Notices); Sequence(first.Emissaries, second.Emissaries);
        Sequence(first.WarEffects.Notices, second.WarEffects.Notices); Sequence(first.WarEffects.Redraws, second.WarEffects.Redraws);
        Sequence(first.WarEffects.Cursors, second.WarEffects.Cursors);
    }
    private static void ClearAftermathEffects(AftermathFixture f)
    {
        f.Calls.Clear(); f.Notices.Clear(); f.Emissaries.Clear(); f.WarEffects.Notices.Clear(); f.WarEffects.Redraws.Clear(); f.WarEffects.Cursors.Clear();
    }
    private static void AftermathCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 5))
        {
            var f = new AftermathFixture(new ExecutionFixture()); f.State.AnyViewer = true; f.State.KillCount = 3;
            f.State.AggregateTreatyNotice = variant < 2; f.State.AggregateAllyWarning = variant == 4 ? 1 : 2;
            f.World.Multiplayer.Saved.AutoplayActive = variant == 1; f.World.Multiplayer.LocalHuman = (sbyte)(variant == 2 ? 2 : 1);
            f.World.Globals.BarbarianActivity = 255; f.World.Civilizations[1].Gold = int.MaxValue;
            f.World.Civilizations[2].Treaties[1].Contact = true; f.World.Civilizations[2].Treaties[4].Alliance = true;
            f.World.Civilizations[4].Treaties[1].Contact = true; f.Failure = variant == 3 ? "info" : "redraw";
            using var op = f.Begin(ransom: true, force: true, won: variant != 2); var saved = op.Capture(); var clone = CloneAftermath(f, saved);
            using var restored = clone.Service.Restore(saved); Equal(saved, restored.Capture()); EqualAftermathWorld(f, clone); Equal(0, clone.Calls.Count);
            Equal(null, op.Resume(99)); Equal(null, restored.Resume(99)); Equal(true, restored.Completed);
            Equal(op.Capture(), restored.Capture()); EqualAftermathWorld(f, clone); EqualAftermathEffects(f, clone);
            Equal(unchecked(int.MaxValue + 12750), clone.World.Civilizations[1].Gold); Equal(true, clone.World.Civilizations[4].Treaties[1].War);
            Equal(1, restored.PresentationFailures.Count); int count = clone.Calls.Count;
            using var done = clone.Service.Restore(restored.Capture()); done.Resume(0); Equal(restored.Capture(), done.Capture()); Equal(count, clone.Calls.Count);
            f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void AftermathCheckpointHelp()
    {
        foreach (int stage in Enumerable.Range(0, 3))
            foreach (bool accept in new[] { false, true })
            {
                var seed = new ExecutionFixture([GreetingChoice("after/help/emissary/greet")]); seed.AllySituation();
                var f = new AftermathFixture(seed) { Failure = stage == 1 ? "leader" : "redraw" };
                f.State.AnyViewer = true; f.State.KillCount = 3; f.World.Globals.BarbarianActivity = 2; f.World.Globals.GameOptions.Diplomacy = true;
                f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(1);
                f.World.Civilizations[2].Treaties[1].Contact = true; f.World.Civilizations[2].Treaties[4].Alliance = true;
                f.World.Civilizations[4].Treaties[1].Contact = true;
                using var op = f.Begin(ransom: true, force: true); Equal(true, op.Resume() is AllyHelpDecision.Emissary);
                Equal(true, f.World.Civilizations[4].Treaties[1].War);
                if (stage >= 1) Equal(true, op.Resume(0) is AllyHelpDecision.Demand);
                if (stage == 2) Equal(500, ((AllyHelpDecision.Bonus)op.Resume(0)!).Request.Payment);
                Equal(110, f.World.Civilizations[1].Gold);
                // The admitted child and its recipient survive changes to the report/local state and prefix gates.
                f.World.Multiplayer.LocalHuman = 4; f.World.Multiplayer.Saved.AutoplayActive = true;
                f.State.AggregateTreatyNotice = true; f.State.AggregateAllyWarning = 2; f.State.KillCount = 99;
                f.World.Names[2].Tribe = "Changed ally"; f.World.Civilizations[2].Gold = 250;
                f.World.Civilizations[4].Treaties[1].War = false;
                var saved = op.Capture(); var clone = CloneAftermath(f, saved); using var restored = clone.Service.Restore(saved);
                Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualAftermathWorld(f, clone); Equal(0, clone.Calls.Count);
                ClearAftermathEffects(f);
                if (stage == 0) Equal(op.Resume(0), restored.Resume(0));
                if (stage < 2) Equal(op.Resume(0), restored.Resume(0));
                var bonus = (AllyHelpDecision.Bonus)restored.Pending!; Equal(stage == 2 ? 500 : 250, bonus.Request.Payment); Equal(3, bonus.Request.Recipient);
                Equal(null, op.Resume(accept ? 1 : 0)); Equal(null, restored.Resume(accept ? 1 : 0)); Equal(true, restored.Completed);
                Equal(op.Capture(), restored.Capture()); EqualAftermathWorld(f, clone); EqualAftermathEffects(f, clone);
                Equal(110, clone.World.Civilizations[1].Gold); Equal(accept ? bonus.Request.Payment : 0, clone.World.Civilizations[3].Gold);
                Equal(accept, clone.World.Civilizations[3].Treaties[1].War); Equal("advisor", clone.Calls[^1]); Equal(false, clone.Calls.Contains("publish"));
                Equal(0, clone.Notices.Count); Equal(1, restored.PresentationFailures.Count); Equal(false, clone.World.Civilizations[4].Treaties[1].War);
                f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
            }
        var refusedSeed = new ExecutionFixture(); refusedSeed.AllySituation();
        var refused = new AftermathFixture(refusedSeed) { Failure = "close-leader" };
        using var refusal = refused.Begin(); refusal.Resume(); var held = refusal.Capture(); var other = CloneAftermath(refused, held);
        using var resumed = other.Service.Restore(held); Equal(held, resumed.Capture()); EqualAftermathWorld(refused, other); ClearAftermathEffects(refused);
        Equal(null, refusal.Resume(1)); Equal(null, resumed.Resume(1)); Equal(true, resumed.Completed);
        Equal(refusal.Capture(), resumed.Capture()); EqualAftermathWorld(refused, other); EqualAftermathEffects(refused, other);
        Equal(1, resumed.PresentationFailures.Count); Equal(false, other.World.Civilizations[3].Treaties[1].War);
        Equal(false, other.World.Diplomacy.AskedEmissary); Equal("advisor", other.Calls[^1]); other.Life.Random.RequireChoicesConsumed();
    }
    private static void AftermathCheckpointIntelligence()
    {
        var seed = new ExecutionFixture([GreetingChoice("after/help/emissary/greet")]); seed.AllySituation();
        seed.World.Civilizations[3].Treaties[2].Embassy = true; var f = new AftermathFixture(seed);
        using var op = f.Begin(); Equal(true, op.Resume() is AllyHelpDecision.Emissary { Decision: EmissaryDecision.Receive { Offer.AllowIntelligence: true } });
        Equal(true, op.Resume(2) is AllyHelpDecision.Emissary { Decision: EmissaryDecision.Intelligence });
        var saved = op.Capture(); var clone = CloneAftermath(f, saved); using var restored = clone.Service.Restore(saved);
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualAftermathWorld(f, clone); Equal(0, clone.Calls.Count); ClearAftermathEffects(f);
        Equal(op.Resume(0), restored.Resume(0)); Equal(true, restored.Pending is AllyHelpDecision.Emissary { Decision: EmissaryDecision.Receive });
        var repeat = restored.Capture(); Equal(2, repeat.Help!.Emissary!.Attempt);
        restored.Dispose(); using var again = clone.Service.Restore(repeat); Equal(repeat, again.Capture()); Equal(restored.Pending, again.Pending);
        Equal(op.Resume(0), again.Resume(0)); Equal(null, op.Resume(1)); Equal(null, again.Resume(1));
        Equal(op.Capture(), again.Capture()); EqualAftermathWorld(f, clone); EqualAftermathEffects(f, clone);
        Equal(true, clone.World.Civilizations[3].Treaties[1].War); Equal(1000, clone.World.Civilizations[2].Gold);
        f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
    }
    private static void AftermathCheckpointAdmission()
    {
        var seed = new ExecutionFixture(); seed.AllySituation(); var f = new AftermathFixture(seed);
        using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Phase = (CombatAftermathPhase)99 }, initial with { Call = "" },
            initial with { Phase = CombatAftermathPhase.Help }, initial with { Resolved = initial.Resolved with { Winner = 4 } },
            initial with { Resolved = initial.Resolved with { DefendingCity = new(EntityLimits.Cities) } },
            initial with { PresentationFailures = new(["unreached"]) }, saved with { Help = null }, saved with { Call = "wrong" },
            saved with { Help = saved.Help! with { Ally = 5 } }, saved with { PresentationFailures = new([null!]) },
            saved with { Phase = CombatAftermathPhase.Completed } })
        { Throws<ArgumentException>(() => f.Service.Restore(bad)); }
        Throws<ArgumentNullException>(() => CombatAftermath.ValidateState(null!));
        Throws<ArgumentNullException>(() => f.Service.Restore(initial with { Resolved = null! }));
        f.State.KillCount++; Throws<ArgumentException>(() => f.Service.Restore(saved)); f.State.KillCount--;
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(0));
        foreach (string failure in new[] { "publish", "notice:Ransom" })
        {
            var broken = new AftermathFixture(new ExecutionFixture()) { Failure = failure }; using var failed = broken.Begin(ransom: true);
            Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
            Throws<InvalidOperationException>(() => failed.Capture()); Throws<InvalidOperationException>(() => failed.Resume());
        }
        var guardedSeed = new ExecutionFixture([GreetingChoice("after/help/emissary/greet")]); guardedSeed.AllySituation();
        var guarded = new AftermathFixture(guardedSeed); CombatAftermath.Operation? current = null;
        guarded.Observe = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Begin())
        { current.Resume(); current.Resume(0); current.Resume(0); current.Resume(1); Equal(true, current.Completed); Equal(true, current.CanCapture); }
    }
}
