using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerSession
{
    public const string Production = "city.production", ChooseProduction = "city.production.choose",
        ProductionAdvice = "city.production.advice", AutomateProduction = "city.production.automate",
        Buy = "city.buy", Sell = "city.sell";

    private void RegisterCityCommands(Func<int, ParticipantId> recipient, HallOfFame hall, WonderBuildRestrictions? restrictions)
    {
        Register(Production, "Choose an eligible production item for an owned city.", PlayerProductionAction.Set, "type");
        Register(ChooseProduction, "Open the full production list with retained switching confirmation.", PlayerProductionAction.Choose);
        Register(Buy, "Confirm purchasing shields; completion occurs during the city turn.", PlayerProductionAction.Buy);
        Register(Sell, "Confirm selling an owned city improvement.", PlayerProductionAction.Sell, "improvement");
        Register(ProductionAdvice, "Prepare actual military/domestic production advice, including its gameplay effects.", PlayerProductionAction.Advice);
        Register(AutomateProduction, "Automate production: mode 0 all, 1 units, 2 improvements.", PlayerProductionAction.Automate, "mode");

        void Register(string name, string help, PlayerProductionAction action, string? argument = null)
        {
            string? Check(CommandActor actor, CommandRequest request) => CityAdmission(actor, request)
                ?? (action == PlayerProductionAction.Automate && (Number(request, "mode") is < 0 or > 2) ? "automation_mode_not_available" : null);
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player,
                new([new("city", ValueKind.City), .. argument is null ? Array.Empty<ValueSchema>() : [new ValueSchema(argument)]]),
                new([new("city", ValueKind.City), .. action == PlayerProductionAction.Advice
                    ? new ValueSchema[] { new("choice"), new("unit"), new("building") } : []])),
                (actor, request, _) => new(Check(actor, request)), request => new Scoped(this,
                    context => Check(context.Actor, request), _ => new PlayerActionTail(new PlayerProductionOperation(Gameplay,
                        CityArgument(request), action, argument is null ? 0 : Number(request, argument), recipient, restrictions), hall, Reports), true)));
        }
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
