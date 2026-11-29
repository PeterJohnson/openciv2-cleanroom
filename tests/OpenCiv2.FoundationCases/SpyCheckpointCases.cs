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
    private const string SpyCheckpointCall = "checkpoint/escape";
    private static LossCheckpointFixture SpyCheckpointFixture(int mode, int roll, bool veteran = false)
    {
        int bound = (mode < 0 ? 3 : 2) * (veteran ? 2 : 1);
        if (mode > 0) bound /= 2;
        List<Choice> choices = [];
        if (bound < 2) { choices.Add(EscapeChoice(SpyCheckpointCall, 2, 0, adjust: true)); ++bound; }
        choices.Add(EscapeChoice(SpyCheckpointCall, bound, roll));
        var random = new GameplayRandom(new ControlledChoices(new(choices)), "spy-checkpoint");
        var f = new LossCheckpointFixture(random: random);
        // A custom settlement role makes actual U01 loss reach a V01 check.
        f.Data.Rules.Units[UnitTypeIds.Spy] = f.Data.Rules.Units[0] with { Role = RuleRole.Settle };
        f.Data.AddUnit(1, 1, 0, new(12, 8)); f.Data.AddUnit(0, 1, UnitTypeIds.Spy, new(10, 8));
        f.Data.Unit(0).MovesUsed = 254; f.Data.Unit(0).Flags.Veteran = veteran;
        f.World.Civilizations[1].UnitsActive[UnitTypeIds.Spy] = 1;
        f.Data.AddCity(0, 1, new(20, 8)); f.World.Entities.Cities.Storage[0].Name = "Safe destination";
        return f;
    }
    private static void SpyCheckpointLoss()
    {
        foreach (var (mode, caught) in new[] { (-1, false), (0, false), (1, false), (-1, true) })
            foreach (int victim in new[] { -5, 0, 2, 8 })
            {
                var f = SpyCheckpointFixture(mode, 0);
                using var original = caught ? f.Escape.BeginCaught(0, victim, SpyCheckpointCall)
                    : f.Escape.BeginResolve(0, mode, victim, SpyCheckpointCall);
                var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var initial = original.Capture();
                using var initialCopy = f.Escape.Restore(initial); Equal(initial, initialCopy.Capture());
                BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
                var check = original.Advance()!.Value; Equal(new CivilizationCheck(1, -1, 0), check);
                Equal(false, f.Data.Unit(0).Token.Occupied); Equal(mode < 0 ? (byte)254 : (byte)1, f.Data.Unit(0).MovesUsed);
                Equal(mode >= 0 ? 1 : 0, f.SpyNotices.Count); f.Random.RequireChoicesConsumed();
                var saved = original.Capture(); f.Effects.Clear(); f.SpyNotices.Clear();
                var clone = f.Clone(); using var restored = clone.Escape.Restore(saved);
                Equal(saved, restored.Capture()); Equal(check, restored.Pending!.Value);
                f.Check(check); clone.Check(check); original.Advance(); restored.Advance();
                SameLossCheckpoint(f, clone); Sequence(f.SpyNotices, clone.SpyNotices);
                Equal(caught ? 1 : 0, f.SpyNotices.Count);
                if (caught) Equal(new SpyNotice(new(new(0), new(1)), new(UnitTypeIds.Spy), 1, SpyFate.Caught), f.SpyNotices.Single());
                Equal(new SpyEscapeResult(true, mode >= 0 && victim > 0 ? new(1, victim) : null), original.Result);
                Equal(original.Result, restored.Result); Equal(true, original.Completed && restored.Completed);
                Equal(original.Capture(), restored.Capture()); f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
                f.Effects.Clear(); clone.Effects.Clear(); f.SpyNotices.Clear(); clone.SpyNotices.Clear();
                using var completed = clone.Escape.Restore(original.Capture()); completed.Advance(); SameLossCheckpoint(f, clone);
                Throws<ArgumentException>(() => SpyEscape.ValidateState(saved with { Loss = null }));
                Throws<ArgumentException>(() => SpyEscape.ValidateState(saved with { Identity = saved.Identity! with { Unit = new(new(1), new(1)) } }));
                Throws<ArgumentException>(() => SpyEscape.ValidateState(saved with { Loss = saved.Loss! with { Sync = false } }));
                if (caught) Throws<ArgumentException>(() => SpyEscape.ValidateState(saved with { Mode = 0 }));
                var done = original.Capture();
                Throws<ArgumentException>(() => SpyEscape.ValidateState(done with { Result = done.Result! with { Incident = new(7, 7) } }));
            }
    }
    private static void SpyCheckpointSurvival()
    {
        foreach (bool caught in new[] { false, true }) foreach (bool veteran in new[] { false, true })
        {
            int mode = caught ? -1 : 0; var f = SpyCheckpointFixture(mode, 1, veteran);
            using var original = caught ? f.Escape.BeginCaught(0, 999, SpyCheckpointCall) : f.Escape.BeginResolve(0, mode, 999, SpyCheckpointCall);
            var clone = f.Clone(); using var restored = clone.Escape.Restore(original.Capture());
            Equal(null, original.Advance()); Equal(null, restored.Advance()); SameLossCheckpoint(f, clone);
            Equal(new SpyEscapeResult(false), original.Result); Equal(original.Result, restored.Result);
            Equal(new MapPoint(20, 8), f.Data.Unit(0).Position); Equal(veteran || !caught, f.Data.Unit(0).Flags.Veteran);
            Equal(caught ? 0 : 1, f.SpyNotices.Count); Sequence(f.SpyNotices, clone.SpyNotices);
            var saved = original.Capture(); var after = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture();
            Throws<ArgumentException>(() => SpyEscape.ValidateState(saved with { Identity = saved.Identity! with { Type = new(0) } }));
            using var terminal = f.Escape.Restore(saved); terminal.Advance();
            BytesEqual(after, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Random.Capture());
            f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static IncidentFixture CloneIncident(IncidentFixture original)
    {
        var saved = NativeWorldCodec.Decode(NativeWorldCodec.Encode(original.World, original.Data.Process));
        var random = new GameplayRandom(1, original.Random.Context); random.Restore(original.Random.Capture(), 100_000);
        return new(random, new(saved.Process, saved.World, initialize: false), initialize: false);
    }
    private static void SameIncident(IncidentFixture expected, IncidentFixture actual)
    {
        BytesEqual(NativeWorldCodec.Encode(expected.World, expected.Data.Process), NativeWorldCodec.Encode(actual.World, actual.Data.Process));
        Equal(expected.Random.Capture(), actual.Random.Capture()); Sequence(expected.Notices, actual.Notices);
        Sequence(expected.WarNotices.Notices, actual.WarNotices.Notices);
    }
    private static void IncidentCheckpointPretext()
    {
        foreach (bool allied in new[] { false, true }) foreach (int answer in new[] { 0, 1, 2 })
            foreach (bool senate in new[] { false, true })
            {
                var f = new IncidentFixture(); f.Treaty(allied);
                f.World.Globals.HumanPlayers = CivilizationSet.Only(2).With(1, senate);
                f.World.Civilizations[1].Government = Government.Democracy;
                var original = f.Incidents.Begin(1, 2, "checkpoint/incident");
                var initial = original.Capture(); Equal(initial, f.Incidents.Restore(initial).Capture());
                var pending = original.Resume()!; Equal(pending, original.Pending);
                var saved = original.Capture(); var clone = CloneIncident(f); var restored = clone.Incidents.Restore(saved);
                Equal(saved, restored.Capture()); Equal(pending, restored.Pending); var world = NativeWorldCodec.Encode(clone.World, clone.Data.Process);
                Equal(pending, restored.Resume()); BytesEqual(world, NativeWorldCodec.Encode(clone.World, clone.Data.Process));
                original.Resume(answer); restored.Resume(answer); SameIncident(f, clone);
                Equal(allied && answer != 1, f.World.Civilizations[1].Treaties[2].Alliance);
                Equal(!allied && answer == 1, f.World.Civilizations[2].Treaties[1].War);
                Equal((short)(answer == 1 ? 100 : 0), f.World.Civilizations[2].LastContactTurn[1]);
                Equal(senate ? Government.Anarchy : Government.Democracy, f.World.Civilizations[1].Government);
                Equal(true, original.Completed && restored.Completed); Equal(original.Capture(), restored.Capture());
                clone.Incidents.Restore(restored.Capture()).Resume(1); SameIncident(f, clone);
                f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
                Throws<ArgumentException>(() => EspionageIncidents.ValidateState(saved with { Pretext = null }));
                Throws<ArgumentException>(() => EspionageIncidents.ValidateState(saved with { Actor = 3 }));
                Throws<ArgumentException>(() => EspionageIncidents.ValidateState(initial with { Pretext = pending }));
            }
    }
    private static void IncidentCheckpointAutomatic()
    {
        foreach (bool leniency in new[] { false, true })
        {
            var f = new IncidentFixture(leniency ? WarRandom(IncidentChoice(14, true, "checkpoint/incident"))
                : WarRandom(IncidentChoice(1, call: "checkpoint/incident")));
            f.Treaty(leniency); f.World.Civilizations[1].Government = Government.Republic;
            f.World.Espionage.LastMission = CityMission.Steal; f.World.Civilizations[2].NumAdvances = 10;
            var operation = f.Incidents.Begin(1, 2, "checkpoint/incident"); var clone = CloneIncident(f);
            var restored = clone.Incidents.Restore(operation.Capture());
            operation.Resume(); restored.Resume(); SameIncident(f, clone);
            Equal(true, operation.Completed && restored.Completed); Equal(operation.Capture(), restored.Capture());
            Equal(leniency ? Government.Republic : Government.Anarchy, f.World.Civilizations[1].Government);
            f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static void SpyCheckpointFailures()
    {
        var f = SpyCheckpointFixture(-1, 0); using var operation = f.Escape.BeginCaught(0, 2, SpyCheckpointCall);
        var check = operation.Advance()!.Value; f.Check(check); f.FailSpy = true;
        Throws<IOException>(() => operation.Advance()); Equal(false, operation.CanCapture);
        Equal(false, f.Data.Unit(0).Token.Occupied); Throws<InvalidOperationException>(() => operation.Capture());
        Throws<InvalidOperationException>(() => operation.Advance());
        using var disposed = f.Escape.BeginResolve(0, 0, 2, SpyCheckpointCall); disposed.Dispose();
        Equal(false, disposed.CanCapture); Throws<ObjectDisposedException>(() => disposed.Advance());
        var incident = new IncidentFixture(); incident.Treaty(); incident.World.Civilizations[1].Government = Government.Democracy;
        incident.FailScandal = true; var failed = incident.Incidents.Begin(1, 2, "checkpoint/incident");
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(true, failed.Completed); Equal(false, failed.CanCapture);
        Equal(null, failed.Pending);
        Equal(true, incident.World.Civilizations[1].Treaties[2].War); Equal(null, failed.Resume());
        Throws<InvalidOperationException>(() => failed.Capture());
        Throws<ArgumentException>(() => SpyEscape.ValidateState(new(-1, 0, 2, SpyCheckpointCall)));
        Throws<ArgumentException>(() => EspionageIncidents.ValidateState(new(1, 8, "checkpoint/incident")));
    }
}
