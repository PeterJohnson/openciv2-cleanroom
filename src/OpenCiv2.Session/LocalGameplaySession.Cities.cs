using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Session;

public abstract partial class LocalGameplaySession
{
    public const string Production = "city.production", ChooseProduction = "city.production.choose",
        ProductionAdvice = "city.production.advice", AutomateProduction = "city.production.automate",
        Buy = "city.buy", Sell = "city.sell";
    public const string Worker = "city.worker", Citizen = "city.citizen", RenameCity = "city.rename", PrepareCity = "city.prepare";

    public const string InspectScoredCity = "city.inspect.scored";

    public const string InspectMapCity = "city.inspect.map";
    // P05 and P01 have different entry gates. Neither visit is published as
    // an owned report. Neither target authorizes ordinary city commands.
    private sealed class ForeignVisit(SinglePlayerGameplay game, ParticipantId seat, CityTarget target) : IContinuation
    {
        private InteractionSpec? question;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (question is not null && input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout)
            {
                return new();
            }

            question ??= SinglePlayerWindows.Visit(context, game, seat, context.Actor.Civilization.Value,
                context.World.Entities.Cities.At(target.Slot).Owner.Value, target);
            return new(CommandStatus.AwaitingInteraction, Interaction: question);
        }
    }

    private void RegisterCityCommands(Func<int, ParticipantId> recipient, HallOfFame hall)
    {
        string? InspectionAdmission(CommandActor actor, CommandRequest request)
        {
            if (PlayerAdmission(actor) is { } error)
            {
                return error;
            }

            var target = CityArgument(request);
            var cities = runtime.World.Entities.Cities;
            return runtime.World.Globals.Status.Scored && cities.Live(target.Slot)
                && cities.At(target.Slot).Token == target.Token && cities.At(target.Slot).Owner != actor.Civilization
                ? null : "city_not_available";
        }
        runtime.RegisterCommand(new(new(1, InspectScoredCity, "Visit a foreign city after scoring.", AccessClass.Player,
            new([new("city", ValueKind.City)]), new([])), (actor, request, _) => new(InspectionAdmission(actor, request)),
            request => new Scoped(this, context => InspectionAdmission(context.Actor, request),
                context => new ForeignVisit(Gameplay, recipient(context.Actor.Civilization.Value), CityArgument(request)), true, consumesInput: false)));

        string? MapAdmission(CommandActor actor, CommandRequest request)
        {
            if (PlayerAdmission(actor) is { } error)
            {
                return error;
            }

            var target = CityArgument(request);
            var cities = runtime.World.Entities.Cities;
            return cities.Live(target.Slot) && cities.At(target.Slot).Token == target.Token &&
                InspectMap(actor.Civilization, cities.At(target.Slot).Position)?.Visit == target
                ? null : "city_not_available";
        }
        runtime.RegisterCommand(new(new(1, InspectMapCity, "Visit an authorized foreign city from the map.", AccessClass.Player,
            new([new("city", ValueKind.City)]), new([])), (actor, request, _) => new(MapAdmission(actor, request)),
            request => new Scoped(this, context => MapAdmission(context.Actor, request),
                context => new ForeignVisit(Gameplay, recipient(context.Actor.Civilization.Value), CityArgument(request)), true, consumesInput: false)));

        Register(Production, "Choose an eligible production item for an owned city.", PlayerProductionAction.Set, "type");
        Register(ChooseProduction, "Open the full production list with retained switching confirmation.", PlayerProductionAction.Choose);
        Register(Buy, "Confirm purchasing shields; completion occurs during the city turn.", PlayerProductionAction.Buy);
        Register(Sell, "Confirm selling an owned city improvement.", PlayerProductionAction.Sell, "improvement");
        Register(ProductionAdvice, "Prepare actual military/domestic production advice, including its gameplay effects.", PlayerProductionAction.Advice);
        Register(AutomateProduction, "Automate production: mode 0 all, 1 units, 2 improvements.", PlayerProductionAction.Automate, "mode");

        var working = new CityWorking(runtime.World, runtime.Process.Rules.Definitions, Gameplay.Stacks);
        var assignment = new PlayerCityAssignments(runtime.World, working, Gameplay.Economy);
        RegisterAction(Worker, "Toggle a resource tile (0–19); 20 requests default worker placement.", [new("tile")],
            (context, request) => Assignment(context, CityArgument(request), assignment.Tile(CityArgument(request).Slot, Number(request, "tile"))));
        RegisterAction(Citizen, "Cycle the specialist at a citizen index after the ordinary worker prefix.", [new("citizen")],
            (context, request) => Assignment(context, CityArgument(request), assignment.Citizen(CityArgument(request).Slot, Number(request, "citizen"))));
        RegisterAction(RenameCity, "Apply an accepted city name.", [new("name", ValueKind.Text)], (context, request) =>
        {
            string name = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "name")).Value;
            if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl))
            { return new(CommandStatus.Failed, Code: "invalid_city_name"); }
            var target = CityArgument(request);
            runtime.World.Entities.Cities.At(target.Slot).Name = name;
            Gameplay.Economy.Calculate(target.Slot);
            return CityResult(context, target, "city.renamed");
        });
        // Preparation keeps player-command admission/failure handling, but does
        // not request a turn segment that would immediately invalidate its report.
        RegisterAction(PrepareCity, "Explicitly calculate and publish owned-city information for read-only display.", [], (context, request) =>
        {
            var target = CityArgument(request);
            var report = CityInformation.Prepare(context.World, context.Process.Rules.Definitions, Gameplay, target.Slot);
            var result = CityResult(context, target, "city.prepared");
            if (presentation.CityWindowOpen() && context.World.PlayerPhaseActive && presentation.View().SelectedCity == target.Slot)
            {
                context.World.Globals.TransientFlags.CityWindowOpened = true;
            }

            runtime.PublishCityReport(report);
            return result;
        }, outcome: false, consumesInput: false);

        void RegisterAction(string name, string help, ValueSchema[] arguments,
            Func<OperationContext, CommandRequest, OperationStep> execute, bool outcome = true, bool consumesInput = true) =>
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player,
                new([new("city", ValueKind.City), .. arguments]), new([new("city", ValueKind.City)])),
                (actor, request, _) => new(CityAdmission(actor, request)), request => new Scoped(this,
                    context => CityAdmission(context.Actor, request), context =>
                    {
                        var action = Immediate(() => execute(context, request));
                        return outcome ? new PlayerActionTail(action, hall, Reports) : action;
                    }, true, consumesInput: consumesInput)));

        OperationStep Assignment(OperationContext context, CityTarget target, CityAssignmentResult result)
        {
            if (result == CityAssignmentResult.CityTooSmall)
            { context.Notify?.Invoke(context.Actor.Civilization, "The city must reach size 5 before entertainers can become tax collectors or scientists."); }
            if (result == CityAssignmentResult.Changed)
            { return CityResult(context, target, "city.workers"); }
            context.Publish();
            return new(CommandStatus.Failed, Code: result switch
            {
                CityAssignmentResult.NotControlled => "city_not_available",
                CityAssignmentResult.NotSpecialist => "citizen_not_specialist",
                CityAssignmentResult.CityTooSmall => "city_too_small",
                _ => "worker_not_available"
            });
        }

        void Register(string name, string help, PlayerProductionAction action, string? argument = null)
        {
            string? Check(CommandActor actor, CommandRequest request) => CityAdmission(actor, request)
                ?? (action == PlayerProductionAction.Automate && (Number(request, "mode") is < 0 or > 2) ? "automation_mode_not_available" : null);
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player,
                new([new("city", ValueKind.City), .. argument is null ? Array.Empty<ValueSchema>() : [new ValueSchema(argument)]]),
                new([new("city", ValueKind.City), .. action == PlayerProductionAction.Advice
                    ? new ValueSchema[] { new("choice"), new("unit"), new("building") } : [],
                    .. action is PlayerProductionAction.Set or PlayerProductionAction.Choose ? RuleRejectionPresentation.Fields : OwnedList<ValueSchema>.Empty])),
                (actor, request, _) => new(Check(actor, request)), request => new Scoped(this,
                    context => Check(context.Actor, request), _ => new PlayerActionTail(new PlayerProductionOperation(Gameplay,
                        CityArgument(request), action, argument is null ? 0 : Number(request, argument), recipient, Cities, presentation.Intelligence), hall, Reports), true)));
        }
    }
    private static OperationStep CityResult(OperationContext context, CityTarget target, string effect)
    {
        var values = new OwnedList<NamedValue>([new("city", new CommandValue.City(target))]);
        context.Effect(effect, values);
        return new(Result: values);
    }
    private static CityTarget CityArgument(CommandRequest request) =>
        ((CommandValue.City)CommandDescriptor.Value(request.Arguments, "city")).Value;
    private string? CityAdmission(CommandActor actor, CommandRequest request)
    {
        if (PlayerAdmission(actor) is { } error)
        { return error; }
        var target = CityArgument(request);
        var cities = runtime.World.Entities.Cities;
        return !cities.Live(target.Slot) || cities.At(target.Slot).Token != target.Token
            || cities.At(target.Slot).Owner != actor.Civilization ? "city_not_available" : null;
    }
}
