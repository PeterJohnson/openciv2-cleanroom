using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class CaptureCheckpointEffects : ICaptureProductionEffects
    {
        public int Neighbors, Tiles;
        public Action? OnNeighbors;
        public void RedrawNeighbors(MapPoint point) { ++Neighbors; OnNeighbors?.Invoke(); }
        public void Redraw(MapPoint point) => ++Tiles;
    }
    private static CaptureProduction CaptureCheckpointService(EliminationFixture f, IncidentFixture incidents,
        ICaptureProductionEffects effects) => new(f.World, f.Data.Rules, f.Data.Stacks, EliminationCities(f),
            f.Elimination, incidents.Incidents,
            new(f.World, f.Data.Process.Rules, _ => throw new InvalidOperationException("Unexpected AI production"), _ => { }), effects);

    // C09 supported units/production and F05 retained operations. These are core state tests, not owner/file admission.
    private static void CaptureProductionCheckpointWindow()
    {
        foreach (bool opened in new[] { false, true })
        {
            var f = new CaptureContinuationFixture(); var life = f.Loss.Lifecycle;
            ref var city = ref f.World.Entities.Cities.Storage[0]; city.Name = "Captured name"; city.Production = 61;
            f.Data.Rules.Units[60] = new() { Prerequisite = AdvanceReference.None, Role = RuleRole.Defend, Defense = 2, CostRows = 1 };
            using var op = f.Production();
            if (opened) op.Resume();
            var saved = op.Capture(); Equal(opened ? CaptureProductionPhase.Window : CaptureProductionPhase.Initial, saved.Phase);
            var clone = CloneElimination(life); var incidents = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            var effects = new CaptureCheckpointEffects(); var service = CaptureCheckpointService(clone, incidents, effects);
            using var restored = service.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualEliminationWorld(life, clone);
            Equal(0, effects.Neighbors + effects.Tiles);
            // An already opened window keeps its captured name and target.
            var pending = op.Resume(); Equal(pending, restored.Resume()); Equal(op.Capture(), restored.Capture());
            Equal(CaptureProductionPhase.Window, restored.Capture().Phase); Equal(true, clone.World.Calculation.Processing);
            Equal((sbyte)60, clone.World.Entities.Cities.Storage[0].Production);
            Equal(opened ? 0 : 1, effects.Neighbors); EqualEliminationWorld(life, clone);
            int draws = effects.Tiles; Equal(pending, restored.Resume()); Equal(draws, effects.Tiles);
            op.Resume(-1); restored.Resume(-1); Equal(true, restored.Completed); Equal(false, clone.World.Calculation.Processing);
            EqualEliminationWorld(life, clone); Equal(op.Capture(), restored.Capture());
            var final = restored.Capture(); using var terminal = service.Restore(final);
            Equal(null, terminal.Resume(0)); Equal(final, terminal.Capture()); Equal(draws, effects.Tiles);
            EqualEliminationWorld(life, clone); life.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static void CaptureProductionCheckpointSupport()
    {
        var f = new CaptureContinuationFixture(); var life = f.Loss.Lifecycle; var w = f.World;
        w.Globals.HumanPlayers = CivilizationSet.Only(1).With(3);
        f.Data.Rules.Units[46] = f.Data.Rules.Units[4] with { Role = RuleRole.Settle };
        f.Data.AddUnit(0, 3, 46, new(14, 10)); f.Data.Unit(0).Home = new(0); w.Civilizations[3].UnitsActive[46] = 1;
        f.Data.AddUnit(1, 4, 4, new(24, 10)); f.Data.Unit(1).Flags.SpyMission = true; f.Data.Unit(1).Counter = 3;
        w.Civilizations[3].Treaties[4].Peace = true; life.Recreate = c => Creation(f.Data, c, life.Random);
        using var op = f.Production(3); var question = op.Resume(); var saved = op.Capture();
        Equal(CaptureProductionPhase.Support, saved.Phase); Equal(true, question is CaptureProductionDecision.Lifecycle);
        Equal(false, w.Entities.Units.Storage[0].Token.Occupied); life.Order.Clear();
        var clone = CloneElimination(life); clone.Recreate = c => Creation(clone.Data, c, clone.Random);
        var incidents = new IncidentFixture(clone.Random, clone.Data, initialize: false); var effects = new CaptureCheckpointEffects();
        using var restored = CaptureCheckpointService(clone, incidents, effects).Restore(saved);
        Equal(saved, restored.Capture()); Equal(question, restored.Pending); Equal(question, restored.Resume());
        EqualEliminationWorld(life, clone); Equal(0, effects.Neighbors + effects.Tiles); Equal(0, clone.Destructions.Count);
        Equal(op.Resume(0), restored.Resume(0)); Equal(CaptureProductionPhase.Window, restored.Capture().Phase);
        EqualEliminationWorld(life, clone); Equal(op.Capture(), restored.Capture()); Equal(1, effects.Neighbors);
        op.Resume(0); restored.Resume(0); EqualEliminationWorld(life, clone);
        life.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();

        var root = (EliminationCityFrame)saved.Support!.Frames[0];
        foreach (var changed in new[] { root with { Call = "other" }, root with { City = root.City with { OldOwner = 2 } },
            root with { City = root.City with { Slot = 1 } } })
        {
            var frames = saved.Support.Frames.ToArray(); frames[0] = changed;
            Throws<ArgumentException>(() => CaptureProduction.ValidateState(saved with { Support = saved.Support with { Frames = new(frames) } }));
        }
    }
    private static void CaptureProductionCheckpointAdmission()
    {
        var f = new CaptureContinuationFixture(); var life = f.Loss.Lifecycle; var effects = new CaptureCheckpointEffects();
        var service = CaptureCheckpointService(life, f.Loss.Incidents, effects);
        using var op = service.Begin(new(0), 1, 2, new(10, 10), "checkpoint"); var initial = op.Capture();
        effects.OnNeighbors = () =>
        {
            Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
            Throws<InvalidOperationException>(() => op.Resume());
        };
        op.Resume(); var window = op.Capture(); Equal(true, op.CanCapture);
        foreach (var invalid in new[] { initial with { City = new(ushort.MaxValue) }, initial with { NewOwner = 8 }, initial with { OldOwner = -1 },
            initial with { Call = "" }, initial with { Phase = (CaptureProductionPhase)99 }, initial with { Phase = CaptureProductionPhase.Support },
            initial with { Phase = CaptureProductionPhase.Window }, window with { Phase = CaptureProductionPhase.Completed },
            window with { Window = window.Window! with { Owner = 2 } },
            window with { Window = window.Window! with { City = new(new(1), window.Window.City.Token) } },
            window with { Window = window.Window! with { City = new(new(0), default) } }, window with { Window = window.Window! with { Name = null! } } })
        { Throws<ArgumentException>(() => service.Restore(invalid)); }
        Throws<ArgumentNullException>(() => service.Restore(null!));
        Equal(1, effects.Neighbors); Equal(true, f.World.Calculation.Processing);
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        Equal(true, f.World.Calculation.Processing);

        var broken = new CaptureContinuationFixture(); broken.World.Entities.Cities.Storage[0].Production = 61;
        broken.Data.Rules.Units[60] = new() { Role = RuleRole.Defend, Prerequisite = AdvanceReference.None };
        using var fault = broken.Production(); Throws<DivideByZeroException>(() => fault.Resume());
        Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
    }
}
