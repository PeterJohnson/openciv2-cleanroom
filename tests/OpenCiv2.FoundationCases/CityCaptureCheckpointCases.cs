using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CityCapture.Operation ReplaceCapture(CityCaptureFixture f, CityCapture.Operation operation)
    {
        var saved = operation.Capture(); var pending = operation.Pending;
        var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Life.Random.Capture();
        int notices = f.Notices.Count, effects = f.Order.Count; operation.Dispose();
        var restored = f.Capture.Restore(saved, child =>
        { using var factory = Creation(f.Data, child.Civilization, f.Life.Random); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture());
        Equal(notices, f.Notices.Count); Equal(effects, f.Order.Count); return restored;
    }
    // C09 full parent: retain the original presentation operands and completed effects through the mandatory P06 visit.
    private static void CityCaptureCheckpointWindowAndModes()
    {
        foreach (var (mode, incited) in new[] { (0, false), (1, false), (2, false), (1, true) })
        {
            byte[]? expected = null; string[]? order = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new CityCaptureFixture(mode == 0 ? [CaptureParity(0)] : []); f.City.TurnsCaptured = 99;
                f.World.Events.Loaded = true; f.OnTaken = (_, _, _) => { f.City.Name = "Renamed"; f.World.Globals.Turn = 300; };
                var op = f.Begin(mode, incited: incited); if (restore) op = ReplaceCapture(f, op);
                Equal(true, op.Resume() is CityCaptureDecision.Window); var saved = op.Capture();
                Equal(CityCapturePhase.Production, saved.Phase); Equal("Birch", saved.Name); Equal("Renamed", saved.Production!.Window!.Name);
                Equal((byte)99, f.City.TurnsCaptured); Equal(true, f.World.Calculation.Processing);
                if (restore) op = ReplaceCapture(f, op);
                using (op)
                {
                    f.Complete(op); Equal((byte)44, f.City.TurnsCaptured); Equal(false, f.World.Calculation.Processing);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Life.Random.Capture();
                    using var terminal = f.Capture.Restore(op.Capture()); terminal.Resume(new(0)); Equal(op.Capture(), terminal.Capture());
                    Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture());
                    if (expected is null) { expected = bytes; order = f.Order.ToArray(); }
                    else { Sequence(expected, bytes); Sequence(order!, f.Order); }
                }
            }
        }
        var none = new CityCaptureFixture(); var ignored = none.Begin(owner: -2, incited: true);
        ignored = ReplaceCapture(none, ignored); ignored.Resume(); Equal(true, ignored.Completed);
        using var completed = ReplaceCapture(none, ignored); Equal(null, completed.Resume()); Equal(0, none.Order.Count);
    }
    private static void CityCaptureCheckpointPalace()
    {
        foreach (int reply in new[] { 0, 1, 2 })
        {
            var f = new CityCaptureFixture(); var w = f.World;
            w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); w.Multiplayer.LocalHuman = 2;
            f.City.Size = 10; f.Theft.Damage.Install(BuildingIds.Palace); w.Entities.Cities.Storage[1].Size = 9;
            w.Entities.Cities.Storage[1].Name = "Refuge"; w.Civilizations[2].Gold = 1500; w.Civilizations[2].TotalCitySize = 19;
            var op = f.Begin(); var question = (CityCaptureDecision.Palace)op.Resume()!;
            Equal(CityCapturePhase.Palace, op.Capture().Phase); Equal(750, op.Capture().Plunder);
            w.Entities.Cities.Storage[1].Name = "Changed refuge"; w.Civilizations[2].Gold = 900;
            op = ReplaceCapture(f, op);
            using (op)
            {
                Equal(question, op.Resume()); Equal("Refuge", ((CityCaptureDecision.Palace)op.Pending!).Choice.CityName);
                Equal(true, op.Resume(new(reply)) is CityCaptureDecision.Window); f.Complete(op);
                Equal(reply == 1 ? -90 : 760, w.Civilizations[1].Gold); Equal(reply == 1 ? 0 : 150, w.Civilizations[2].Gold);
                Equal(reply == 1, BuildingQueries.HasBuilding(w, new(1), BuildingIds.Palace));
                Equal(reply == 1 ? 1 : 0, f.Notices.Count(n => n.Kind == CaptureNoticeKind.PalaceEscape));
            }
        }
    }
    private static void CityCaptureCheckpointPopulation()
    {
        var f = new CityCaptureFixture([CaptureParity(0)]); var w = f.World; f.City.Size = 1;
        w.Globals.HumanPlayers = CivilizationSet.Only(1).With(3);
        f.Data.Rules.Units[46] = f.Data.Rules.Units[4] with { Role = RuleRole.Settle };
        f.Data.AddUnit(1, 3, 46, new(14, 10)); f.Data.Unit(1).Home = new(0); w.Civilizations[3].UnitsActive[46] = 1;
        f.Data.AddUnit(2, 4, 4, new(24, 10)); f.Data.Unit(2).Flags.SpyMission = true; f.Data.Unit(2).Counter = 3;
        w.Civilizations[3].Treaties[4].Peace = true; f.Life.Recreate = c => Creation(f.Data, c, f.Life.Random);
        var op = f.Begin(0); op.Resume(); Equal(CityCapturePhase.Population, op.Capture().Phase);
        Equal((sbyte)0, f.City.Size); Equal(true, w.CityDeletionActive); op = ReplaceCapture(f, op);
        using (op)
        {
            op.Resume(new(0)); f.Complete(op); Equal(null, op.RemainingCity); Equal(false, f.City.Token.Occupied);
            Equal(1, f.Order.Count(e => e == "removed")); Equal(1, f.Notices.Count(n => n.Kind == CaptureNoticeKind.Capture));
            Equal(false, w.CityDeletionActive); Equal((byte?)1, w.Map.Owner(new(12, 8)));
        }
    }
    private static void CityCaptureCheckpointTechnologyAndEvent()
    {
        var f = new CityCaptureFixture(retainGrants: true); f.Theft.Known(AdvanceIds.Monarchy);
        var op = f.Begin(); Equal(true, op.Resume() is CityCaptureDecision.Technology);
        Equal(CityCapturePhase.Technology, op.Capture().Phase); op = ReplaceCapture(f, op);
        Equal(true, op.Resume(new(AdvanceIds.Monarchy)) is CityCaptureDecision.Grant);
        Equal(CapturedTechnologyPhase.Grant, op.Capture().Technology!.Phase); op = ReplaceCapture(f, op);
        using (op)
        { op.Resume(new(0)); f.Complete(op); Equal((byte)1, f.World.Civilizations[1].NumAdvances); }

        var events = new EventFixture(); var capture = new CityCaptureFixture(data: events.Data, events: events.Triggers);
        var e = CaptureTrigger(events); var center = capture.City.Position; op = capture.Begin();
        Equal(true, op.Resume() is CityCaptureDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
        Equal(CityCapturePhase.Event, op.Capture().Phase); op = ReplaceCapture(capture, op);
        Equal((byte?)2, capture.World.Map.Owner(center)); Equal(false, e.Values.Actions.Consumed);
        Equal(true, op.Resume(new(0)) is CityCaptureDecision.Lifecycle { Decision: ScenarioText }); op = ReplaceCapture(capture, op);
        using (op)
        {
            op.Resume(new(0)); capture.Complete(op); Equal(true, e.Values.Actions.Consumed); Equal((byte?)1, capture.World.Map.Owner(center));
            Equal(1, capture.Notices.Count(n => n.Kind == CaptureNoticeKind.Capture)); events.Consumed();
        }
    }
    private static void CityCaptureCheckpointLifecycle()
    {
        foreach (bool support in new[] { false, true })
        {
            var f = new CityCaptureFixture(); var w = f.World; int victim = support ? 3 : 2;
            f.City.Owner = new((byte)victim); w.Civilizations[victim].CityCount = 0;
            if (!support) w.Entities.Cities.Storage[1].Owner = new(5); // Elimination scans live cities, not the stored count.
            w.Globals.HumanPlayers = CivilizationSet.Only(1).With(victim); w.Globals.CivsAlive = w.Globals.CivsAlive.With(victim);
            if (support)
            {
                f.Data.Rules.Units[46] = f.Data.Rules.Units[4] with { Role = RuleRole.Settle };
                f.Data.AddUnit(1, victim, 46, new(14, 10)); f.Data.Unit(1).Home = new(0); w.Civilizations[victim].UnitsActive[46] = 1;
            }
            f.Data.AddUnit(2, 4, 4, new(24, 10)); f.Data.Unit(2).Flags.SpyMission = true; f.Data.Unit(2).Counter = (byte)victim;
            w.Civilizations[victim].Treaties[4].Peace = true; f.Life.Recreate = c => Creation(f.Data, c, f.Life.Random);
            var op = f.Begin(); var pending = op.Resume();
            if (!support)
            {
                if (pending is not CityCaptureDecision.Window)
                    throw new InvalidOperationException($"Expected capture window before elimination; got {pending} at {op.Capture().Phase}");
                pending = op.Resume(new(0));
            }
            Equal(true, pending is CityCaptureDecision.Lifecycle);
            Equal(support ? CityCapturePhase.Production : CityCapturePhase.Lifecycle, op.Capture().Phase);
            op = ReplaceCapture(f, op);
            using (op)
            { op.Resume(new(0)); f.Complete(op); Equal(1, f.Notices.Count(n => n.Kind == CaptureNoticeKind.Capture)); }
        }
    }
    private static void CityCaptureCheckpointSchism()
    {
        var choices = CreationAttitudes(); CreationChoice(choices, "gender", 3, 1);
        var f = new CityCaptureFixture(choices); var w = f.World; f.Theft.Damage.Install(BuildingIds.Palace);
        for (int c = 1; c < 8; ++c) w.Civilizations[c].CityCount = 1;
        w.Civilizations[2].CityCount = 5; w.Civilizations[7].CityCount = 0; w.Civilizations[2].TotalCitySize = 30;
        w.Globals.PowerRank[2] = 4; w.Globals.Turn = 20; f.Data.Process.Rules.Leaders[7].Color = 7;
        f.Data.AddCity(2, 2, new(4, 4), 3); f.Data.AddCity(3, 2, new(30, 20), 3); f.Data.AddCity(4, 2, new(16, 20), 3);
        for (int i = 0; i < 5; ++i) w.Map.TileAt(w.Entities.Cities.Storage[i].Position).Region = 1;
        var op = f.Begin(); Equal(null, op.Resume()); Equal(CityCapturePhase.Schism, op.Capture().Phase);
        Equal(CivilWarPhase.Transfer, op.Capture().Schism!.Phase); op = ReplaceCapture(f, op);
        using (op)
        { f.Complete(op); Equal(1, f.Order.Count(e => e == "schism")); Equal(1, f.Order.Count(e => e == "maps")); }
    }
    private static void CityCaptureCheckpointPartisans()
    {
        var diplomacy = new SinglePlayerDiplomacyFixture(); var data = diplomacy.Data; var w = data.World;
        var creation = new UnitCreation(w, data.Process, data.Stacks, new UnitRevelation(w, data.Rules, data.Stacks, diplomacy.Services.Contact, data), data);
        var f = new CityCaptureFixture([CaptureParity(0)], data, true, diplomacy.Events.Triggers, creation); f.City.Size = 12; f.City.TurnsCaptured = 99;
        w.Civilizations[1].Government = w.Civilizations[2].Government = Government.Despotism; w.Globals.PowerRank[1] = w.Globals.PowerRank[2] = 0;
        w.Civilizations[2].Advances = default(AdvanceSet).With(AdvanceIds.Conscription).With(AdvanceIds.GuerrillaWarfare);
        w.Globals.FirstDiscoverer[AdvanceIds.GuerrillaWarfare] = 2; w.Globals.Status.Scenario = true; w.Scenario.Flags.NoConquestTechnology = true;
        w.Multiplayer.LocalHuman = 3; w.Civilizations[2].Treaties[3].Contact = false;
        data.Rules.Units[UnitTypeIds.Partisans] = data.Rules.Units[0] with { Role = RuleRole.Attack, Domain = RuleDomain.Land };
        var center = f.City.Position; data.AddCity(2, 3, new(center.X + 2, center.Y - 2)); PartisanPermission(w, 3);
        var op = f.Begin(0); Equal(true, op.Resume() is CityCaptureDecision.Window);
        Equal(true, op.Resume(new(0)) is CityCaptureDecision.Lifecycle { Decision: LifecycleContact });
        Equal(CityCapturePhase.Partisans, op.Capture().Phase); Equal((byte)99, f.City.TurnsCaptured); op = ReplaceCapture(f, op);
        using (op)
        { op.Resume(new(0)); f.Complete(op); Equal(unchecked((byte)w.Globals.Turn), f.City.TurnsCaptured); diplomacy.Events.Consumed(); }
    }
    private static void CityCaptureCheckpointAdmission()
    {
        var f = new CityCaptureFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var window = op.Capture();
        foreach (var invalid in new[] { initial with { City = new(ushort.MaxValue) }, initial with { NewOwner = 8 }, initial with { OldOwner = -1 },
            initial with { NewOwner = -1 }, initial with { Call = "" }, initial with { Name = "started" }, initial with { RetainedEvents = true },
            window with { Phase = CityCapturePhase.Completed }, window with { Production = null }, window with { RemainingCity = null },
            window with { Production = window.Production! with { Call = "other" } }, window with { Center = new(10, 10) } })
        { Throws<ArgumentException>(() => f.Capture.Restore(invalid)); }
        Throws<ArgumentNullException>(() => f.Capture.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        Equal(true, f.World.Calculation.Processing);
        var broken = new CityCaptureFixture(); broken.OnNotice = _ => throw new IOException("Capture notice unavailable");
        using var fault = broken.Begin(); Throws<IOException>(() => fault.Resume()); Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
        var reentry = new CityCaptureFixture(); CityCapture.Operation? current = null;
        reentry.OnNotice = _ => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = reentry.Begin()) { reentry.Complete(current); Equal(true, current.CanCapture); }
    }
}
