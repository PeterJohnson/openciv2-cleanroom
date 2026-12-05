using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CivilWar.Operation ReplaceCivilWar(CivilWar service, CivilWar.Operation operation, RevelationFixture data,
        Func<CivilizationCreationState, CivilizationCreation>? creation = null)
    {
        var saved = operation.Capture(); var bytes = NativeWorldCodec.Encode(data.World, data.Process);
        operation.Dispose(); var restored = service.Restore(saved, creation);
        Equal(saved, restored.Capture()); Sequence(bytes, NativeWorldCodec.Encode(data.World, data.Process));
        return restored;
    }
    // V01 §§9–11: preserve entry, raw pre-creation region sums, accepted transfers and the captured fallback target.
    private static void CivilWarCheckpointTransfers()
    {
        foreach (bool regional in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new CivilWarFixture();
                f.City(0, new(2, 2), regional ? 12 : 8, palace: true);
                f.City(1, new(18, 2), regional ? 8 : 3, regional ? 2 : 1);
                f.City(2, new(2, 18), 3, regional ? 2 : 1); f.City(3, new(4, 2), 1);
                if (!regional) f.World.Civilizations[2].TotalCitySize = 30;
                var op = f.War.Begin(2);
                if (restore) op = ReplaceCivilWar(f.War, op, f.Data);
                Equal(-1, f.Created); Equal(0, f.Notices.Count);
                if (regional)
                { Equal(1, op.Advance()); }
                else
                {
                    Equal(null, op.Advance()); var saved = op.Capture(); Equal(CivilWarPhase.Transfer, saved.Phase);
                    Equal(30, saved.Target); Equal(3, saved.Transferred); Equal(new CitySlot(0), saved.Selection!.Capital);
                    Equal(new CivilizationSlot(7), f.World.Entities.Cities.Storage[1].Owner);
                    if (restore) op = ReplaceCivilWar(f.War, op, f.Data);
                    // Later summary edits must not replace the retained target or rescan the original capital.
                    f.World.Civilizations[2].TotalCitySize = 0; f.World.Civilizations[2].CapitalX = 18;
                    Equal(null, op.Advance()); Equal(6, op.Capture().Transferred);
                    Equal(new CivilizationSlot(7), f.World.Entities.Cities.Storage[2].Owner);
                    if (restore) op = ReplaceCivilWar(f.War, op, f.Data);
                    Equal(1, op.Advance());
                }
                using (op)
                {
                    Equal(1, f.Notices.Count); Equal(1, f.Redraws); f.Random.RequireChoicesConsumed();
                    var random = f.Random.Capture(); using var terminal = f.War.Restore(op.Capture()); Equal(1, terminal.Advance(answer: 1));
                    Equal(op.Capture(), terminal.Capture()); Equal(random, f.Random.Capture()); Equal(1, f.Notices.Count); Equal(1, f.Redraws);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
                }
            }
        }
        var denied = new CivilWarFixture(false); using var missing = denied.War.Begin(2); Equal(0, missing.Advance());
        using var refused = denied.War.Restore(missing.Capture()); Equal(0, refused.Advance()); Equal(-1, denied.Created);
    }
    private static void CivilWarCheckpointGrant()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new RestartGrantFixture(owner: 7); var w = f.World;
            for (int c = 1; c < 7; ++c) w.Civilizations[c].CityCount = 1;
            f.Data.AddCity(1, 2, new(4, 4), 9); w.Map.TileAt(new(4, 4)).Region = 1;
            f.Data.AddCity(2, 2, new(18, 4), 6); w.Map.TileAt(new(18, 4)).Region = 2;
            w.Civilizations[2].CityCount = 2; w.Civilizations[2].TotalCitySize = 15; w.Civilizations[2].Gold = 101;
            BuildingQueries.SetBuilding(w, new(1), BuildingIds.Palace, true);
            var effects = new RestartWarEffects(); int entries = 0;
            var war = new CivilWar(w, f.Data.Process.Rules, f.Data.Stacks, _ => { ++entries; return f.Create(); },
                _ => throw new InvalidOperationException("No matching event"), effects);
            var op = war.Begin(2); Equal(null, op.Advance()); f.Pending(op.Pending);
            var saved = op.Capture(); Equal(CivilWarPhase.Creation, saved.Phase); Equal(1, entries);
            Equal(9, saved.Selection!.RegionPopulations[1]); Equal(6, saved.Selection.RegionPopulations[2]);
            Throws<ArgumentException>(() => war.Restore(saved));
            Throws<ArgumentException>(() => war.Restore(saved, _ => null!));
            Throws<ArgumentException>(() => war.Restore(saved, _ => f.Create()));
            CivilizationCreation Restore(CivilizationCreationState child)
            { using var factory = f.Create(); return factory.Restore(child); }
            if (restore) op = ReplaceCivilWar(war, op, f.Data, Restore);
            Equal(1, entries); Equal(1, f.Research.G.Acquisitions.Count); Equal(0, effects.Notices);
            // Force a different result if raw region sums or the original capital were recomputed after loading.
            w.Entities.Cities.Storage[1].Size = 100; w.Entities.Cities.Storage[2].Size = 1;
            BuildingQueries.SetBuilding(w, new(2), BuildingIds.Palace, true); w.Civilizations[2].CapitalX = 18;
            w.Civilizations[2].Gold = 103;
            using (op)
            {
                Equal(null, op.Advance()); Equal(saved, op.Capture());
                Equal(1, op.Advance(answer: 1)); Equal(new CivilizationSlot(7), w.Entities.Cities.Storage[2].Owner);
                Equal(new CivilizationSlot(2), w.Entities.Cities.Storage[1].Owner); Equal(52, w.Civilizations[2].Gold); Equal(51, w.Civilizations[7].Gold);
                Equal(1, entries); Equal(1, effects.Notices); Equal(1, effects.Redraws); f.Random.RequireChoicesConsumed();
                var bytes = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
            }
        }
    }
    private static void CivilWarCheckpointColdTransfer()
    {
        var f = new CivilWarFixture(); f.City(0, new(2, 2), 8, palace: true);
        f.City(1, new(18, 2), 3); f.City(2, new(2, 18), 3); f.World.Civilizations[2].TotalCitySize = 30;
        using var op = f.War.Begin(2); Equal(null, op.Advance()); var saved = op.Capture();
        var clone = CloneRecreation(f.Data, f.Random); var effects = new RestartWarEffects();
        var war = new CivilWar(clone.Data.World, clone.Data.Process.Rules, clone.Data.Stacks,
            (_, _) => throw new InvalidOperationException("Restore must not restart creation"),
            _ => throw new InvalidOperationException("Restore must not repeat permissions"), effects);
        using var restored = war.Restore(saved); Equal(saved, restored.Capture());
        for (int step = 0; step < 3; ++step)
        {
            Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.Data.World, clone.Data.Process));
            Equal(f.Random.Capture(), clone.Random.Capture()); Equal(op.Capture(), restored.Capture());
            if (op.Result is not null) break;
            Equal(op.Advance(), restored.Advance());
        }
        Equal(1, restored.Result); Equal(0, effects.Notices); Equal(1, effects.Redraws); Equal(1, f.Notices.Count);
        f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
    }
    private static void CivilWarCheckpointPermission()
    {
        var f = new EventFixture(); f.World.Events.Loaded = false;
        Event first = f.Text("First veto"), second = f.Text("Second veto");
        foreach (var e in new[] { first, second })
        { e.Values.Trigger = EventTrigger.NoSchism; e.Values.WhomCiv = -2; e.Values.Actions.JustOnce = true; }
        var op = f.CivilWar.Begin(2); Equal(null, op.Advance()); Equal(CivilWarPhase.Permission, op.Capture().Phase);
        var question = op.Pending; op = ReplaceCivilWar(f.CivilWar, op, f.Data);
        Equal(question, op.Pending); Equal(null, op.Advance()); Equal(1, f.Texts.Count); Equal(0, f.Created);
        Equal(null, op.Advance(answer: 0)); Equal(true, first.Values.Actions.Consumed);
        Equal(false, second.Values.Actions.Consumed); var saved = op.Capture(); op.Dispose();
        f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
        using var restored = f.CivilWar.Restore(saved); Equal(saved, restored.Capture());
        Equal("Second veto", ((ScenarioText)restored.Pending!).Lines[0]); Equal(2, f.Texts.Count);
        Equal(0, restored.Advance(answer: 0)); Equal(0, f.Created); Equal(0, f.MapRedraws);
        using var terminal = f.CivilWar.Restore(restored.Capture()); Equal(0, terminal.Advance()); Equal(2, f.Texts.Count); f.Consumed();
        Throws<ArgumentException>(() => f.CivilWar.Restore(saved with { Permission = saved.Permission! with { First = 3 } }));
        Throws<ArgumentException>(() => f.CivilWar.Restore(saved with { Permission = saved.Permission! with { Call = "other" } }));
    }
    private sealed class CivilWarCheckpointEffects(ICivilWarEffects target, Action entry) : ICivilWarEffects
    {
        public void Schism(CivilWarNotice notice) { entry(); target.Schism(notice); }
        public void RedrawMaps() => target.RedrawMaps();
    }
    private static void CivilWarCheckpointAdmission()
    {
        var f = new CivilWarFixture(); f.City(0, new(2, 2), 9, palace: true); f.City(1, new(18, 2), 9);
        using var op = f.War.Begin(2); var initial = op.Capture(); op.Advance(); var transfer = op.Capture();
        foreach (var invalid in new[] { initial with { Parent = 8 }, initial with { Call = "" }, initial with { Phase = (CivilWarPhase)99 },
            initial with { RetainedEvents = true }, initial with { Result = 0 }, initial with { Transferred = 1 },
            transfer with { Selection = null }, transfer with { Target = int.MaxValue }, transfer with { Target = 0 },
            transfer with { Phase = CivilWarPhase.Creation },
            transfer with { Selection = transfer.Selection! with { Rebel = 0 } },
            transfer with { Selection = transfer.Selection! with { Capital = new(ushort.MaxValue) } },
            transfer with { Selection = transfer.Selection! with { CapitalRegion = 64 } },
            transfer with { Selection = transfer.Selection! with { RegionPopulations = OwnedList<int>.Empty } } })
        { Throws<ArgumentException>(() => f.War.Restore(invalid)); }
        Throws<ArgumentNullException>(() => f.War.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Equal(0, f.Redraws);
        var broken = new CivilWarFixture { FailNotice = true }; broken.City(0, new(2, 2), 9, palace: true);
        using var fault = broken.War.Begin(2); Throws<InvalidOperationException>(() => fault.Advance());
        Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
        var reentry = new CivilWarFixture(); reentry.City(0, new(2, 2), 9, palace: true); CivilWar.Operation? current = null;
        var effects = new CivilWarCheckpointEffects(reentry, () =>
        {
            Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture());
            Throws<InvalidOperationException>(() => current.Advance());
        });
        var war = new CivilWar(reentry.World, reentry.Data.Process.Rules, reentry.Data.Stacks,
            c => Creation(reentry.Data, c, reentry.Random), _ => throw new InvalidOperationException("No matching event"), effects);
        using (current = war.Begin(2))
        { Equal(1, current.Advance()); Equal(true, current.CanCapture); Equal(1, reentry.Notices.Count); reentry.Random.RequireChoicesConsumed(); }
    }
}
