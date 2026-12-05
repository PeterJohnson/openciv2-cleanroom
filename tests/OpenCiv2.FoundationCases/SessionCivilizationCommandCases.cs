using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandRequest SessionRates(int tax, int science) => new(SinglePlayerSession.Rates,
        new([new("tax", new CommandValue.Integer(tax)), new("science", new CommandValue.Integer(science))]));

    private static void SessionCivilizationRates()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var step = f.Run(SinglePlayerSession.EditRates); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal((byte)7, f.World.Civilizations[1].TaxRate); Equal((byte)3, f.World.Civilizations[1].ScienceRate);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 1).Accepted);
        step = ReplyOrder(f, ReplyOrder(f, step, 5), 3);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("Hold: Luxury", StringComparison.Ordinal));
        Equal(true, f.Player.Cancel(step.Correlation.Command).Accepted);
        Equal(CommandStatus.Cancelled, f.Drive(step.Correlation.Command).Status);
        Equal((byte)7, f.World.Civilizations[1].TaxRate); Equal(0, f.Preferences.Capture().Length);
        f.World.Civilizations[1].Government = Government.Despotism; // V02 saves startup rates below Monarchy at turn < 11.
        Equal(CommandStatus.Completed, f.Run(SessionRates(6, 4)).Status);
        Equal((byte)6, f.World.Civilizations[1].TaxRate); Equal((byte)4, f.World.Civilizations[1].ScienceRate);
        Equal(true, f.Preferences.Capture().Length > 0);
        Equal("rates_not_available", f.Run(SessionRates(8, 2)).Code);
        Equal((byte)6, f.World.Civilizations[1].TaxRate);
        step = f.Run(SinglePlayerSession.EditRates);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("Hold: Luxury", StringComparison.Ordinal));
        step = ReplyOrder(f, ReplyOrder(f, step, 2), 5);
        step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
        Equal((byte)5, f.World.Civilizations[1].TaxRate); Equal((byte)5, f.World.Civilizations[1].ScienceRate); f.Done();
    }

    private static void SessionCivilizationRateFailureAndAdmission()
    {
        using var f = new PlaySessionFixture([], preferences: new FailedRatePreferences());
        Equal("player_input_required", f.Run(SessionRates(6, 4)).Code); BeginOrders(f);
        Equal("local_player_required", f.Other.Submit(SessionRates(6, 4)).Code);
        f.World.Civilizations[1].Government = Government.Despotism;
        var step = f.Run(SessionRates(6, 4)); Equal(CommandStatus.Failed, step.Status);
        Equal("preferences_output_failed", step.Code); Equal((byte)6, f.World.Civilizations[1].TaxRate);
        Equal((byte)4, f.World.Civilizations[1].ScienceRate);
        Equal(true, step.Committed.Any(e => e.Name == "civilization.rates"));
        var queued = f.Player.Submit(SessionRates(5, 5)); f.World.PlayerPhaseActive = false;
        Equal("player_phase_required", f.Drive(queued.Correlation.Command).Code);
        Equal((byte)6, f.World.Civilizations[1].TaxRate); f.World.PlayerPhaseActive = true; f.Done();
    }

    private static void SessionCivilizationRevolution()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.World.Civilizations[2].Treaties[1].Vendetta = true;
        f.World.Entities.Cities.Storage[0].Production = UnitTypeIds.Fanatics;
        var step = f.Run(SinglePlayerSession.Revolution); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 0).Accepted);
        step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
        Equal(Government.Monarchy, f.World.Civilizations[1].Government);
        step = f.Run(SinglePlayerSession.Revolution); step = ReplyOrder(f, step, 0);
        Equal(CommandStatus.Completed, step.Status); Equal(Government.Anarchy, f.World.Civilizations[1].Government);
        Equal(false, f.World.Civilizations[1].Flags.Revolution);
        Equal(false, f.World.Civilizations[2].Treaties[1].Vendetta);
        Equal((sbyte)UnitTypeIds.Riflemen, f.World.Entities.Cities.Storage[0].Production);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Revolution).Status);
        f.World.Civilizations[1].Government = Government.Monarchy;
        f.World.Globals.Status.ScenarioExport = true; f.World.Scenario.Flags.GovernmentLock = true;
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Revolution).Status);
        Equal(Government.Monarchy, f.World.Civilizations[1].Government); f.Done();
    }

    private static void SessionCivilizationGovernmentSelection()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.World.Civilizations[1].Government = Government.Anarchy;
        f.World.Civilizations[1].Flags.GovernmentChanged = true;
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Monarchy);
        var step = f.Run(SinglePlayerSession.Revolution); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Sequence(new[] { (int)Government.Despotism, (int)Government.Monarchy }, step.Interaction!.Spec.Choices);
        f.World.Civilizations[1].Advances = default;
        step = ReplyOrder(f, step, (int)Government.Monarchy);
        Equal(CommandStatus.AwaitingInteraction, step.Status); Equal(Government.Monarchy, f.World.Civilizations[1].Government);
        Equal(true, step.Interaction!.Spec.Options.Any(o => o.Label == "Apply rates"));
        Equal(true, f.Player.Cancel(step.Correlation.Command).Accepted); step = f.Drive(step.Correlation.Command);
        Equal(CommandStatus.Completed, step.Status); Equal(Government.Monarchy, f.World.Civilizations[1].Government);
        Equal(1, step.Committed.Count(e => e.Name == "civilization.government.established")); f.Done();
    }

    private static void SessionCivilizationResearchGoals()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var rules = f.F.Data.Rules;
        foreach (int a in new[] { 0, 1, 2, CivilizationKnowledge.FutureTechnology })
        {
            rules.Advances[a] = new()
            {
                Identity = new("advance", a == CivilizationKnowledge.FutureTechnology ? "Future Technology" : $"Study {a}"),
                Enabled = true,
                Prerequisites = new([AdvanceReference.None, AdvanceReference.None])
            };
        }
        rules.Advances[2] = rules.Advances[2] with { Prerequisites = new([(AdvanceReference)0, AdvanceReference.None]) };
        rules.Units[5] = rules.Units[4] with { Identity = new("unit", "Scholars"), Prerequisite = (AdvanceReference)2 };
        f.World.Civilizations[1].Researching = 1; f.World.Civilizations[1].ResearchProgress = 37;
        f.World.Civilizations[1].FutureTechs = 3;
        var random = f.F.Game.F.Life.Random; ulong draws = random.Draws;
        var step = f.Run(SinglePlayerSession.ResearchGoal); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(false, step.Interaction!.Spec.Choices.Contains(1));
        Equal(true, step.Interaction.Spec.Options.Any(o => o.Label == "Future Technology 4"));
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 2).Accepted);
        step = ReplyOrder(f, step, 1000); Equal(true, step.Interaction!.Spec.Prompt.Contains("Study 0", StringComparison.Ordinal));
        step = ReplyOrder(f, step, 0); step = ReplyOrder(f, step, 200); // Browse units.
        Equal(true, step.Interaction!.Spec.Options.Any(o => o.Value == 5 && o.Label.Contains("Scholars", StringComparison.Ordinal)));
        step = ReplyOrder(f, step, 5); Equal(true, step.Interaction!.Spec.Prompt.Contains("Study 0", StringComparison.Ordinal));
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Completed, step.Status);
        Equal((short)1, f.World.Civilizations[1].Researching); Equal((short)37, f.World.Civilizations[1].ResearchProgress);
        Equal((byte)3, f.World.Civilizations[1].FutureTechs); Equal(draws, random.Draws);
        step = f.Run(SinglePlayerSession.ResearchGoal); Equal(true, f.Player.Cancel(step.Correlation.Command).Accepted);
        Equal(CommandStatus.Completed, f.Drive(step.Correlation.Command).Status); Equal(draws, random.Draws); f.Done();
    }

    private static void SessionCivilizationReportCommands()
    {
        using var f = new PlaySessionFixture([], values: CustomReportValues()); BeginOrders(f); PrepareCustomReports(f);
        var step = f.Run(SinglePlayerSession.ViewScore); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(106, f.World.Score.Total); Equal(38, f.World.Score.FutureTechs); Equal(265, f.World.Score.Rating);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 0).Accepted);
        var retained = step.Interaction!.Spec.Prompt;
        f.World.Civilizations[1].FutureTechs = 9;
        Equal(retained, RequiredResult(f.Player, step.Correlation.Command).Interaction!.Spec.Prompt);
        step = ReplyOrder(f, step, 0); Equal(new CommandValue.Integer(106), step.Result.Single(v => v.Name == "score").Value);
        step = f.Run(SinglePlayerSession.History); var history = step.Interaction!.Spec.PowerHistory!;
        Sequence(new[] { 1000, 1008 }, history.Dates.Select(d => d.Year));
        Equal(CommandStatus.Completed, ReplyOrder(f, step, 0).Status);
        step = f.Run(SinglePlayerSession.Hall); Sequence(new[] { 0 }, step.Interaction!.Spec.Choices);
        step = ReplyOrder(f, step, 0); Equal(new CommandValue.Integer(-1), step.Result.Single(v => v.Name == "rank").Value); f.Done();
    }

    private static void SessionCivilizationSpaceshipCommand()
    {
        using var f = new PlaySessionFixture([], values: CustomReportValues()); BeginOrders(f);
        f.World.Globals.Year = 1018;
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { SpaceshipMassThrustParadigm = 75 };
        short[] parts = [39, 8, 8, 4, 4, 4];
        for (int i = 0; i < 6; ++i) { f.World.Civilizations[1].SpaceshipParts[i] = parts[i]; }
        f.World.Civilizations[1].SpaceshipFlags.Exists = true;
        f.World.Civilizations[2].SpaceshipFlags.Exists = true;
        f.World.Globals.CivsAlive = CivilizationSet.Only(1); // Selection retains every existing ship.
        var step = f.Run(SinglePlayerSession.Spaceship); Sequence(new[] { 1, 2, -1 }, step.Interaction!.Spec.Choices);
        step = ReplyOrder(f, step, 1); Equal(true, step.Interaction!.Spec.Choices.Contains(1));
        Equal((short)1033, f.World.Civilizations[1].SpaceshipArrivalYear);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 1).Accepted);
        step = ReplyOrder(f, step, 1); Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
        step = ReplyOrder(f, step, 1); Equal(new CivilizationSlot(1), step.Interaction!.Spec.SpaceshipLaunch);
        Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Completed, step.Status);
        Equal(true, f.World.Civilizations[1].SpaceshipFlags.Launched); Equal((short)10, f.World.Globals.FirstLaunchTurn);
        Equal((short)1033, f.World.Civilizations[1].SpaceshipArrivalYear); f.Done();
    }

    private static void SessionCivilizationCommodityCommand()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Commodities).Status);
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Trade);
        CargoNames(f.F.Data);
        f.World.Entities.Cities.Storage[0].Supplies[0] = 3;
        f.World.Entities.Cities.Storage[1].Supplies[0] = 3;
        f.World.Entities.Cities.Storage[1].KnownTo = default;
        var step = f.Run(SinglePlayerSession.Commodities); step = ReplyOrder(f, step, 3);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("City 0", StringComparison.Ordinal));
        Equal(false, step.Interaction.Spec.Prompt.Contains("City 1", StringComparison.Ordinal));
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 0).Accepted);
        step = ReplyOrder(f, step, -1); Equal(CommandStatus.Completed, step.Status); f.Done();
    }

    private static void SessionCivilizationQuitAndRetire()
    {
        foreach (bool retire in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], values: CustomReportValues()); BeginOrders(f); PrepareCustomReports(f);
            string command = retire ? SinglePlayerSession.Retire : SinglePlayerSession.Quit;
            var step = f.Run(command); step = ReplyOrder(f, step, 0); Equal(CommandStatus.Cancelled, step.Status);
            Equal(true, f.World.TurnLoopActive);
            step = f.Run(command); step = ReplyOrder(f, step, 1);
            if (retire) { step = ReadCustomSessionReports(f, step, 106); }
            Equal(CommandStatus.Completed, step.Status); Equal(false, f.World.TurnLoopActive); Equal(false, f.World.PlayerPhaseActive);
            Equal(false, f.World.Globals.Status.Scored); Equal(EndReason.None, f.World.PendingEndReason);
            Equal("player_phase_required", f.Run(SessionRates(5, 5)).Code); f.Done();
        }
    }
}
