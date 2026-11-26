using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Actual generated founding enters P06 before its retained operation can finish.
    private static void GeneratedOwnerCityWindow()
    {
        using var f = new GeneratedOwnerFixture(4); using var game = f.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var player = game.Bind(ControllerKind.Automation);
        var unit = player.OwnUnits().Records.First(u => u.Type.Value == 0);
        var step = DriveOwnedGame(game, player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])), true);
        var naming = step.Interaction!;
        Equal(true, player.Reply(naming.Id, naming.Spec.TextInput!.SubmitChoice, "Harbor").Accepted);
        for (int i = 0; i < 1000 && step.Interaction?.Spec.CityReport is null; ++i)
        {
            Equal(true, game.AdvanceOne()); step = RequiredResult(player, step.Correlation.Command);
            if (step.Status.Terminal()) { throw new InvalidOperationException("Founding ended before its city window: " + step.Code); }
        }
        var window = step.Interaction ?? throw new InvalidOperationException("Missing city window");
        var report = window.Spec.CityReport ?? throw new InvalidOperationException("Missing city information");
        Equal("Harbor", report.Name); Equal(new CivilizationSlot(4), report.Owner);
        Equal(player.Identity.Participant, window.Recipient); Equal(21, report.Tiles.Count);
        Equal(report, RequiredResult(game.Player, step.Correlation.Command).Interaction!.Spec.CityReport);
        Equal(null, player.ObserveCity(report.City));
        var world = f.Loaded!.World; int jobs = world.Calculation.JobPriority;
        ulong revision = player.OwnCities().Observation.Revision;
        for (int i = 0; i < 4; ++i)
        {
            Equal(false, game.AdvanceOne()); Equal(window, RequiredResult(player, step.Correlation.Command).Interaction);
            Equal(revision, player.OwnCities().Observation.Revision); Equal(jobs, world.Calculation.JobPriority);
        }
        Equal(true, player.Reply(window.Id, 0).Accepted);
        for (int i = 0; i < 1000 && !step.Status.Terminal(); ++i)
        { Equal(true, game.AdvanceOne()); step = RequiredResult(player, step.Correlation.Command); }
        Equal(CommandStatus.Completed, step.Status); Equal("Harbor", player.OwnCities().Records.Single().Name);
        Equal(false, player.Reply(window.Id, 0).Accepted);
        game.Dispose(); Equal("Harbor", report.Name); Equal(21, report.Tiles.Count);
    }

    // Explicit investigation authorizes P06 information privately, without turning foreign
    // units into owned records, revealing the map or publishing an owned-city query result.
    private static void SinglePlayerInvestigationWindow()
    {
        OperationContext? current = null;
        SinglePlayerWindows? windows = null;
        CityTarget target = default;
        int declaredOwner = 2;
        using var f = new PlaySessionFixture([], register: runtime => runtime.RegisterCommand(new(new(1, "test.window", "Authorized investigation", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => new TestContinuation((context, input) =>
            {
                current = context;
                try
                {
                    return input.Kind == OperationInputKind.Choice ? new() : new(CommandStatus.AwaitingInteraction,
                        Interaction: windows!.Espionage(new(CityEspionageVisitKind.City, 1, declaredOwner, target, "Ignored stale name")));
                }
                finally { current = null; }
            }))));
        BeginOrders(f);
        var world = f.World;
        ref var city = ref world.Entities.Cities.Storage[1];
        target = new(new(1), city.Token);
        f.F.Data.AddUnit(1, 2, 4, city.Position); f.F.Data.Unit(1).Home = new(1);
        f.F.Data.AddUnit(2, 2, 4, new(12, 8)); f.F.Data.Unit(2).Home = new(1);
        world.Map.TileAt(city.Position).RevealedTo = CivilizationSet.Only(2);
        world.Civilizations[2].Advances = world.Civilizations[2].Advances.With(AdvanceIds.Trade);
        f.F.Data.Rules.Commodities[0] = new("custom", "Authored commodity");
        windows = new(() => current ?? throw new InvalidOperationException("Outside operation"),
            () => f.Session.Gameplay, owner => owner == 1 ? f.Player.Identity.Participant : f.Other.Identity.Participant);
        var step = f.Run("test.window"); Equal(CommandStatus.AwaitingInteraction, step.Status);
        var interaction = step.Interaction!; var report = interaction.Spec.CityReport!;
        Equal(city.Name, report.Name); Equal(new CivilizationSlot(2), report.Owner);
        Equal("Authored commodity", report.CommodityNames[0]); Equal(3, report.Supplies.Count);
        Equal(1, report.PresentUnits.Count); Equal((OwnUnit?)null, report.PresentUnits[0].Owned);
        Equal((UnitTarget?)null, report.PresentUnits[0].Target);
        Equal(2, report.SupportedUnits.Count); Equal(true, report.SupportedUnits.All(u => u.Owned is null));
        Equal(new MapPoint(12, 8), report.SupportedUnits.Single(u => u.Target.Slot.Value == 2).Position);
        Equal(null, f.Other.Result(step.Correlation.Command)); Equal(null, f.Player.ObserveCity(target));
        Equal(false, world.Map.IsRevealedTo(city.Position, 1));
        Equal(false, f.Other.Reply(interaction.Id, 0).Accepted);
        int jobs = world.Calculation.JobPriority;
        for (int i = 0; i < 3; ++i)
        { Equal(false, f.Runtime.AdvanceOne()); Equal(report, RequiredResult(f.Player, step.Correlation.Command).Interaction!.Spec.CityReport); }
        Equal(jobs, world.Calculation.JobPriority);
        Equal(true, f.Player.Reply(interaction.Id, 0).Accepted); Equal(CommandStatus.Completed, f.Drive(step.Correlation.Command).Status);
        declaredOwner = 1;
        Equal(CommandStatus.Failed, f.Run("test.window").Status); Equal(jobs, world.Calculation.JobPriority);
        declaredOwner = 2; city.Token = new(target.Token.Value + 1);
        Equal(CommandStatus.Failed, f.Run("test.window").Status); Equal(jobs, world.Calculation.JobPriority);
        city.Name = "Changed later"; Equal(false, report.Name == city.Name);
        Throws<InvalidOperationException>(() => windows.Hut(new(1, target, "Stale")));
        f.Done();
    }
}
