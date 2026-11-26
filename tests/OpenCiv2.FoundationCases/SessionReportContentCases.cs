using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // gameplay-format §§2,7 and V08: selected operands flow through actual session children.
    private static GameplayValues CustomReportValues()
    {
        var stock = GameplayContent.Builtin.Values;
        return stock with
        {
            Calendar = new(new(Enumerable.Range(0, 4).Select(_ => new OwnedList<CalendarPeriod>([new(1000, 100, 2)]))), 1030, 1050, 3),
            Scoring = stock.Scoring with
            {
                PerCitizen = 17,
                PerHappyCitizen = 0,
                PerUnhappyCitizen = 0,
                FutureTechnologyPoints = 19,
                Barbarians = new(0, 0),
                Peace = new(0, 0, 0),
                RatingDifficultyFactors = new([250, 250, 250, 250, 250, 250])
            }
        };
    }
    private static void PrepareCustomReports(PlaySessionFixture f)
    {
        f.World.Civilizations[1].FutureTechs = 2; f.World.Score.Rating = 777;
        f.World.Eliminations.Count = 1; f.World.Eliminations.Killers[0] = 1; f.World.Eliminations.Turns[0] = 2;
        var names = f.World.Eliminations.Names.ToArray(); names[0] = "Fallen civilization"; f.World.Eliminations.Names = new(names);
        Equal(true, ReferenceEquals(f.Session.Score, f.Session.Reports.Score));
    }
    private static CommandUpdate ReadCustomSessionReports(PlaySessionFixture f, CommandUpdate step, int total)
    {
        Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal("Power history", step.Interaction!.Spec.Prompt.Split('\n')[0]);
        var dates = step.Interaction.Spec.PowerHistory!.Dates;
        Equal(1000, dates[0].Year); Equal(1008, dates[1].Year);
        step = ReplyOrder(f, step, 0);
        Equal("Civilization score", step.Interaction!.Spec.Prompt.Split('\n')[0]);
        Equal(total, f.World.Score.Total); Equal(38, f.World.Score.FutureTechs); Equal(777, f.World.Score.Rating);
        // Retained report reads do not recalculate; rating is a distinct later child.
        Equal(step, RequiredResult(f.Player, step.Correlation.Command)); Equal(777, f.World.Score.Rating);
        step = ReplyOrder(f, step, 0);
        Equal("Civilization rating", step.Interaction!.Spec.Prompt.Split('\n')[0]);
        Equal(total * 250 / 100, f.World.Score.Rating);
        step = ReplyOrder(f, step, 0);
        Equal("Hall of Fame", step.Interaction!.Spec.Prompt.Split('\n')[0]);
        Equal(true, step.Interaction.Spec.Prompt.Contains($"Score {total} · Rating {total * 250 / 100}%", StringComparison.Ordinal));
        return ReplyOrder(f, step, 0);
    }
    private static CommandUpdate ReadCustomConquest(PlaySessionFixture f, CommandUpdate step)
    {
        Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("Fallen civilization · 1002 AD", StringComparison.Ordinal));
        return ReadCustomSessionReports(f, ReplyOrder(f, step, 0), 106);
    }

    private static void SessionCustomCommandReports()
    {
        foreach (string command in new[] { PlayerMovementCommands.Move, PlayerMovementCommands.Skip, SinglePlayerSession.Fortify })
        {
            using var f = new PlaySessionFixture([], values: CustomReportValues()); BeginOrders(f); PrepareCustomReports(f);
            f.World.PendingEndReason = EndReason.Conquest;
            var step = f.Run(f.UnitRequest(command, direction: command == PlayerMovementCommands.Move ? 1 : null));
            step = ReadCustomConquest(f, step); Equal("Keep playing?", step.Interaction!.Spec.Prompt);
            step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
            Equal(true, step.Result.Any(v => v.Name == "unit")); Equal(true, f.World.Globals.Status.Scored);
            Equal(EndReason.None, f.World.PendingEndReason); Equal(true, f.World.TurnLoopActive); f.Done();
        }
    }

    private static void SessionCustomDefeatReports()
    {
        using var f = new PlaySessionFixture([], prepare: setup =>
        {
            setup.Game.Services.Lifecycle.Cities.Delete(2); setup.Game.Services.Lifecycle.Cities.Delete(0);
            setup.Data.Rules.Units[4] = setup.Data.Rules.Units[4] with { Role = RuleRole.Settle };
            setup.World.Civilizations[1].MilitaryCount = 0;
        }, values: CustomReportValues());
        BeginOrders(f); PrepareCustomReports(f);
        var step = f.Run(f.UnitRequest(SinglePlayerSession.Disband)); step = ReplyOrder(f, step, 1);
        Equal("Defeat", step.Interaction!.Spec.Prompt.Split('\n')[0]);
        step = ReadCustomSessionReports(f, ReplyOrder(f, step, 0), 38);
        Equal(CommandStatus.Completed, step.Status); Equal(new CommandValue.Boolean(true), step.Result.Single().Value);
        Equal(false, f.World.TurnLoopActive); Equal(true, f.World.Globals.Status.Scored); f.Done();
    }

    private static void SessionCustomRoundReports()
    {
        using (var f = new PlaySessionFixture([], values: CustomReportValues()))
        {
            BeginOrders(f); PrepareCustomReports(f);
            f.World.PendingEndReason = EndReason.Conquest;
            var step = ReadCustomConquest(f, f.Run(SinglePlayerSession.EndTurn));
            Equal("Keep playing?", step.Interaction!.Spec.Prompt);
            step = ReplyOrder(f, step, 0); Equal(CommandStatus.Completed, step.Status);
            Equal(true, f.Session.Stopped); Equal(false, f.World.TurnLoopActive); f.Done();
        }
        using var retirement = new PlaySessionFixture([], prepare: f => f.World.Globals.Year = 1050, values: CustomReportValues());
        PrepareCustomReports(retirement);
        var result = retirement.Run(SinglePlayerSession.Advance);
        Equal(true, result.Interaction!.Spec.Prompt.Contains("The year is 1050.", StringComparison.Ordinal));
        Equal(false, retirement.World.Globals.Status.Won);
        result = ReplyOrder(retirement, result, 0); Equal(true, retirement.World.Globals.Status.Won);
        result = ReadCustomSessionReports(retirement, result, 106);
        Equal("Keep playing?", result.Interaction!.Spec.Prompt);
        result = ReplyOrder(retirement, result, 0); Equal(CommandStatus.Completed, result.Status);
        Equal(true, retirement.Session.Stopped); Equal(true, retirement.World.Globals.Status.Scored); retirement.Done();
    }

    private static void CustomRetirementCalendarBoundaries()
    {
        var f = WorkingFixture(); var context = OutcomeContext(f); var calendar = CustomReportValues().Calendar;
        foreach (short year in new short[] { 1029, 1031, 1049, 1051, 2000, 2020 })
        {
            f.World.Globals.Year = year;
            Equal(CommandStatus.Completed, new ScheduledRetirementOperation(calendar).Resume(context, new()).Status);
        }
        f.World.Globals.Year = 1030;
        using var warning = new ScheduledRetirementOperation(calendar);
        var step = warning.Resume(context, new()); Equal(true, step.Interaction!.Prompt.Contains("scheduled for 1050", StringComparison.Ordinal));
        Equal(CommandStatus.Completed, warning.Resume(context, AcknowledgeOutcome).Status); Equal(false, f.World.Globals.Status.Won);
        f.World.Globals.Status.Scenario = true; f.World.Scenario.MaximumTurns = 10;
        f.World.Globals.Turn = 5;
        Equal(CommandStatus.Completed, new ScheduledRetirementOperation(calendar).Resume(context, new()).Status);
        f.World.Globals.Turn = 7;
        using var scenario = new ScheduledRetirementOperation(calendar);
        Equal(true, scenario.Resume(context, new()).Interaction!.Prompt.Contains("ends in 3 turns", StringComparison.Ordinal));
        Equal(CommandStatus.Completed, scenario.Resume(context, AcknowledgeOutcome).Status);
        f.World.Globals.Turn = 10;
        using var end = new ScheduledRetirementOperation(calendar);
        Equal(CommandStatus.AwaitingInteraction, end.Resume(context, new()).Status);
        Equal(CommandStatus.Completed, end.Resume(context, AcknowledgeOutcome).Status);
        Equal(EndReason.Retirement, f.World.PendingEndReason); Equal(true, f.World.Globals.Status.Won);
    }

    private static void CustomReportFailureRetention()
    {
        var f = WorkingFixture(); var context = OutcomeContext(f); var values = CustomReportValues();
        f.World.Civilizations[1].FutureTechs = 2; f.World.Globals.Year = 1050;
        var services = new GameReportServices(ScoreFor(f, values.Scoring), values.Calendar);
        using var retire = new RetireGameOperation(true, new(new CallbackStorage()), services);
        Equal(CommandStatus.AwaitingInteraction, retire.Resume(context, new()).Status);
        var step = retire.Resume(context, new(OperationInputKind.Choice, 1));
        foreach (string heading in new[] { "Power history", "Civilization score", "Civilization rating", "Hall of Fame" })
        {
            Equal(true, step.Interaction!.Prompt.StartsWith(heading, StringComparison.Ordinal));
            step = retire.Resume(context, AcknowledgeOutcome);
        }
        Equal(CommandStatus.Failed, step.Status); Equal("hall_output_failed", step.Code);
        Equal(38, f.World.Score.FutureTechs); Equal(Math.Max(f.World.Score.Total, f.World.Score.ConquestBonus) * 250 / 100, f.World.Score.Rating);
        Equal(false, f.World.TurnLoopActive); Equal(false, f.World.Globals.Status.Scored);
    }
}
