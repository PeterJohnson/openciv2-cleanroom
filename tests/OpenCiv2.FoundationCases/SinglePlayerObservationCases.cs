using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static SinglePlayerObservation ObservePlay(PlaySessionFixture f) =>
        f.Player.ObserveSinglePlayer() ?? throw new InvalidOperationException("Missing general single-player observation");

    private static void SinglePlayerObservationPhaseAndDecision()
    {
        using var f = new PlaySessionFixture([]);
        var before = ObservePlay(f); Equal(true, before.GameActive); Equal(true, before.CanAdvance); Equal(false, before.CanAct);
        Equal(false, before.InputRequired); Equal(false, before.CommandPending); Equal(true, before.LocalPlayer);
        BeginOrders(f);
        var ready = ObservePlay(f); Equal(true, ready.InputRequired); Equal(true, ready.PlayerPhase);
        Equal(true, ready.CanAct); Equal(true, ready.CanAdvance);
        Equal(new UnitTarget(new(0), f.World.Entities.Units.Storage[0].Token), ready.ActiveUnit!.Value);
        var submitted = f.Player.Submit(new(SinglePlayerSession.Revolution, new([])));
        var queued = ObservePlay(f); Equal(true, queued.CommandPending); Equal(false, queued.CanAct); Equal(false, queued.CanAdvance);
        var step = f.Drive(submitted.Correlation.Command); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(true, ObservePlay(f).CommandPending); Equal(false, ObservePlay(f).CanAct);
        var foreign = f.Other.ObserveSinglePlayer()!;
        Equal(false, foreign.LocalPlayer); Equal(false, foreign.InputRequired); Equal(false, foreign.PlayerPhase);
        Equal(false, foreign.CanAct); Equal(false, foreign.CanAdvance); Equal((UnitTarget?)null, foreign.ActiveUnit);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 0).Accepted);
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Completed, step.Status);
        var after = ObservePlay(f); Equal(false, after.CommandPending); Equal(true, after.CanAct);
        Equal((int)Government.Anarchy, after.Government.Id); Equal(false, after.CanRevolt);
        f.World.Civilizations[1].Flags.GovernmentChanged = true;
        Equal(true, ObservePlay(f).CanRevolt);
        f.World.Globals.Status.ScenarioExport = true; f.World.Scenario.Flags.GovernmentLock = true;
        Equal(false, ObservePlay(f).CanRevolt); f.Done();
    }

    private static void SinglePlayerObservationOwnedFactsAndPurity()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.World.Names[1].Tribe = "Custom Republic"; f.World.Names[1].Leader = "Test Ruler";
        f.World.Names[1].Titles = new(Enumerable.Repeat("Custom title", RuleLimits.Governments));
        var leader = f.Runtime.Process.Rules.Leaders[f.World.Civilizations[1].Tribe];
        leader.Plural = leader.Plural with { Custom = true }; leader.LeaderName = leader.LeaderName with { Custom = true };
        foreach (var pair in leader.Titles)
        { for (int i = 0; i < pair.Length; ++i) { pair[i] = pair[i] with { Custom = true }; } }
        f.World.Civilizations[1].Gold = 999; f.World.Civilizations[2].Gold = 12;
        f.World.Civilizations[1].TaxRate = 6; f.World.Civilizations[1].ScienceRate = 4;
        f.World.Civilizations[1].Researching = 2; f.World.Civilizations[1].ResearchProgress = 7;
        f.World.Civilizations[1].NumAdvances = 1; f.World.Civilizations[1].ResearchCostAdvances = 0;
        f.World.Civilizations[1].FutureTechs = 3;
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(1).With(2).With(CivilizationKnowledge.FutureTechnology);
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { TechnologyCostParadigm = 10 };
        f.F.Data.Rules.Advances[2] = new() { Identity = new("custom", "Custom Research") };
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Identity = new("custom", "Custom Guard") };
        ref var unit = ref f.World.Entities.Units.Storage[0]; unit.Damage = 5; unit.MovesUsed = 2; unit.Flags.Veteran = true;
        f.World.Globals.Rules.NormalCombat = false;
        NoAdvisorCalculation(f); f.World.Calculation.JobPriority = 57;
        var game = f.Runtime.GameplayRandom.Capture(); var presentation = f.Runtime.PresentationRandom.Capture();
        var snapshot = SinglePlayerSnapshot.Capture(f.Player); var play = snapshot.Play;
        Equal("Custom Republic", play.Civilization); Equal("Custom title", play.RulerTitle); Equal("Test Ruler", play.Ruler);
        Equal(999, play.Gold); Equal(12, f.Other.ObserveSinglePlayer()!.Gold);
        Equal(new PlayRates(6, 4, 0, 7), play.Rates); Equal(10, play.Research.Cost); Equal(7, play.Research.Progress);
        Equal(3, play.Research.FutureTechnologies); Equal("Custom Research", play.Research.Name);
        Sequence(new[] { 1, 2 }, play.Research.Discovered.Select(a => a.Id));
        var own = play.Units.Single(); Equal("Custom Guard", own.Name);
        Equal((9, 7, 10, 10), (own.MovementAllowance, own.MovesLeft, own.MaximumHitPoints, own.HitPoints));
        Equal((byte)5, own.Unit.Damage); Equal(true, own.Veteran); Equal(2, snapshot.Cities.Records.Count);
        for (int i = 0; i < 4; ++i) { Equal(snapshot, SinglePlayerSnapshot.Capture(f.Player)); }
        Equal((byte)5, unit.Damage); Equal((CitySlot?)null, f.World.Mood.City); Equal(57, f.World.Calculation.JobPriority);
        Equal(game, f.Runtime.GameplayRandom.Capture()); Equal(presentation, f.Runtime.PresentationRandom.Capture());
        Equal(null, f.Player.ObserveCity(ManagedCity(f))); Equal(null, f.Player.ObserveAdvisor(AdvisorKind.Science));
        f.World.Civilizations[1].Researching = -1;
        Equal((int?)null, ObservePlay(f).Research.Advance); Equal((string?)null, ObservePlay(f).Research.Name);
        Equal("Custom Research", snapshot.Play.Research.Name); f.Done();
    }

    // C06 eligibility is a pure, revisioned own-city query; changing production still uses
    // the normal command lane, including economy/advice and any retained confirmation.
    private static void SinglePlayerProductionChoices()
    {
        using var f = new PlaySessionFixture([]);
        var own = f.Player.OwnCities().Records.First();
        var target = new CityTarget(own.Slot, own.Token);
        Equal(false, f.Player.ObserveProductionChoices(target)!.Ready);
        BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 40);
        var terrain = f.F.Data.Rules.Terrain[(int)Terrain.Plains];
        NoAdvisorCalculation(f);
        f.World.Calculation.JobPriority = 57;
        f.World.Production.SavedStock = 123;
        var snapshot = SinglePlayerSnapshot.Capture(f.Player);
        var random = f.Runtime.GameplayRandom.Capture();
        var presentation = f.Runtime.PresentationRandom.Capture();
        var choices = f.Player.ObserveProductionChoices(target)!;
        Equal(true, choices.Ready); Equal(target, choices.City);
        Equal(snapshot.Cities.Observation, choices.Observation);
        Equal(true, choices.Options.Count > 0);
        for (int i = 0; i < 4; ++i) { Equal(choices, f.Player.ObserveProductionChoices(target)); }
        Equal(null, f.Other.ObserveProductionChoices(target));
        Equal(null, f.Player.ObserveProductionChoices(new(target.Slot, new(99999))));
        Equal(null, f.Player.ObserveProductionChoices(new(new(65535), target.Token)));
        var foreign = f.Other.OwnCities().Records.First();
        Equal(null, f.Player.ObserveProductionChoices(new(foreign.Slot, foreign.Token)));
        Equal(snapshot, SinglePlayerSnapshot.Capture(f.Player));
        Equal((CitySlot?)null, f.World.Mood.City); Equal(57, f.World.Calculation.JobPriority);
        Equal(123, f.World.Production.SavedStock);
        Equal(random, f.Runtime.GameplayRandom.Capture()); Equal(presentation, f.Runtime.PresentationRandom.Capture());
        // Restore the fixture's calculation inputs before the actual production command.
        f.F.Data.Rules.Terrain[(int)Terrain.Plains] = terrain;
        var pending = f.Player.Submit(new(SinglePlayerSession.ChooseProduction, new([new("city", new CommandValue.City(target))])));
        Equal(false, f.Player.ObserveProductionChoices(target)!.Ready);
        var menu = f.Drive(pending.Correlation.Command);
        Equal(CommandStatus.AwaitingInteraction, menu.Status);
        Sequence(choices.Options.Select(o => o.Id), menu.Interaction!.Spec.Choices);
        Sequence(choices.Options.Select(o => o.Name), menu.Interaction.Spec.Options!.Select(o => o.Label));
        Equal(true, f.Player.Cancel(menu.Correlation.Command).Accepted);
        Equal(CommandStatus.Cancelled, f.Drive(menu.Correlation.Command).Status);
        var client = f.Player; f.Runtime.Dispose();
        Throws<AccessException>(() => client.ObserveProductionChoices(target));
    }

    private static void SinglePlayerObservationMovementAndTargets()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.World.Globals.Rules.NormalCombat = true;
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { RoadMovementMultiplier = 3 };
        f.F.Data.Rules.Units[35] = new() { Domain = RuleDomain.Sea, Movement = 6, HitPoints = 10, Identity = new("ship", "Custom ship") };
        f.F.Data.Rules.Units[27] = new() { Domain = RuleDomain.Air, Movement = 12, HitPoints = 20, Identity = new("air", "Custom plane") };
        f.F.Data.AddUnit(1, 1, 35, new(10, 8)); f.F.Data.AddUnit(2, 1, 27, new(12, 8)); f.F.Data.AddUnit(3, 2, 35, new(14, 8));
        f.World.Entities.Units.Storage[0].Damage = 5; f.World.Entities.Units.Storage[0].MovesUsed = 2;
        f.World.Entities.Units.Storage[1].Damage = 5; f.World.Entities.Units.Storage[1].MovesUsed = 4;
        f.World.Entities.Units.Storage[2].Damage = 19;
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.NuclearPower);
        foreach (int wonder in new[] { WonderIds.Lighthouse, WonderIds.Magellan })
        { f.World.Globals.WonderCity[wonder] = 0; f.F.Data.Rules.WonderObsolescence[wonder] = AdvanceReference.None; }
        var play = ObservePlay(f); Equal(3, play.Units.Count);
        Sequence(new[] { 6, 9, 12 }, play.Units.Select(u => u.MovementAllowance));
        Sequence(new[] { 4, 5, 12 }, play.Units.Select(u => u.MovesLeft));
        Sequence(new[] { 5, 5, 1 }, play.Units.Select(u => u.HitPoints));
        var old = f.UnitRequest(SinglePlayerSession.Select);
        f.World.Entities.Units.Storage[0].Token = new(99999);
        Equal((uint)99999, ObservePlay(f).ActiveUnit!.Value.Token.Value);
        Equal("unit_not_available", f.Run(old).Code);
        f.World.Globals.ActiveUnit = new(3);
        Equal((UnitTarget?)null, ObservePlay(f).ActiveUnit);
        Equal(new UnitTarget(new(3), f.World.Entities.Units.Storage[3].Token), f.Other.ObserveSinglePlayer()!.ActiveUnit!.Value);
        f.World.Entities.Units.Storage[3].Token = default;
        Equal((UnitTarget?)null, f.Other.ObserveSinglePlayer()!.ActiveUnit); f.Done();
    }

    private static void SinglePlayerObservationRoundAndStop()
    {
        using var f = new PlaySessionFixture([(0, 2)]); BeginOrders(f);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.EndTurn).Status);
        var boundary = ObservePlay(f); Equal(1L, boundary.CompletedRounds); Equal(false, boundary.InputRequired);
        Equal(false, boundary.CanAct); Equal(true, boundary.CanAdvance); Equal(true, boundary.GameActive);
        f.Session.RequestStop(); Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        var stopped = ObservePlay(f); Equal(true, stopped.Stopped); Equal(false, stopped.GameActive);
        Equal(false, stopped.CanAct); Equal(false, stopped.CanAdvance); f.Done();
        f.Session.Dispose(); Equal(null, f.Player.ObserveSinglePlayer());
        f.Runtime.EndClientSession(); Throws<AccessException>(() => f.Player.ObserveSinglePlayer());
    }

    private static void SinglePlayerObservationFailureAndViewModel()
    {
        using var f = new PlaySessionFixture([(0, 2)]);
        var panel = new SessionPanel(observeMap: true); panel.Bind(f.Player);
        Equal(ObservePlay(f), panel.View.SinglePlayer); Equal(null, panel.View.Play);
        BeginOrders(f); panel.Refresh(); Equal(true, panel.View.SinglePlayer!.CanAct);
        f.FailSave = true;
        Equal(true, panel.Submit(new(SinglePlayerSession.EndTurn, new([]))));
        Equal(true, panel.View.SinglePlayer!.CommandPending);
        var step = f.Drive(panel.View.Command!.Correlation.Command); Equal(CommandStatus.Failed, step.Status);
        panel.Refresh(); Equal(true, panel.View.SinglePlayer!.Stopped); Equal(false, panel.View.SinglePlayer.CanAct);
        Equal(false, panel.View.SinglePlayer.CanAdvance); Equal(0L, panel.View.SinglePlayer.CompletedRounds);
        panel.Bind(f.Other); Equal(2, panel.View.SinglePlayer!.Observation.Observer.Value); Equal(false, panel.View.SinglePlayer.LocalPlayer);
        f.Runtime.Revoke(f.Other.Identity.Controller); panel.Refresh(); Equal(null, panel.View.SinglePlayer); Equal(null, panel.View.Identity);
        f.Done();
    }

    private static void SinglePlayerObservationHostBoundary()
    {
        using var local = new LocalUnitCommandFixture(); Equal(null, local.Client.ObserveSinglePlayer());
        Throws<ArgumentException>(() => SinglePlayerSnapshot.Capture(local.Client));
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var old = ObservePlay(f); f.Session.Dispose(); Equal(null, f.Player.ObserveSinglePlayer());
        Equal(true, old.GameActive); Equal(1, old.Observation.Observer.Value);
        f.Runtime.PrepareNewGame(); Throws<AccessException>(() => f.Player.ObserveSinglePlayer());
        f.Runtime.BeginClientSession(new Seeds());
        var next = SessionClient(f.Runtime); Equal(null, next.ObserveSinglePlayer());
    }
}
