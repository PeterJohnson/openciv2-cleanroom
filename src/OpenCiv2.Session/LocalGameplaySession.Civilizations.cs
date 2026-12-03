using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public abstract partial class LocalGameplaySession
{
    public const string Rates = "civilization.rates", EditRates = "civilization.rates.edit",
        Revolution = "civilization.revolution", ResearchGoal = "research.goal",
        ViewScore = "civilization.score", History = "civilization.history", Hall = "civilization.hall", Foreign = "civilization.foreign",
        Spaceship = "spaceship.view", Commodities = "trade.commodities", Retire = "game.retire", Quit = "game.quit";

    private void RegisterCivilizationCommands(IPreferenceWriter preferences, RateDecisionPreferences rateChoices,
        HallOfFame hall, Func<int, ParticipantId> recipient, SinglePlayerGameplayContent content)
    {
        Register(Rates, "Set tax and science in tenths; the remainder is luxury.", [new("tax"), new("science")],
            [new("tax"), new("science"), new("luxury")], (context, request) => Immediate(() =>
            {
                int tax = Number(request, "tax"), science = Number(request, "science");
                return CivilizationRateDecision.Accept(context, context.Actor.Civilization.Value,
                    new(tax, science, unchecked(10 - tax - science)), preferences);
            }));
        runtime.RegisterCommand(new(RateEditDescriptor, (actor, _, _) => new(PlayerAdmission(actor)), _ => RateEditCommand()));
        Register(Revolution, "Request revolution or choose an available new government.", [], [new("government")],
            (_, _) => new PlayerRevolutionOperation(preferences, rateChoices));
        Register(ResearchGoal, "Browse research goals and prerequisite paths without changing research.", [], [], (context, _) =>
            new PlayerResearchGoalOperation(new ResearchGoals(context.World, context.Process.Rules.Definitions,
                presentation.Gameplay.Research).Begin(context.Actor.Civilization.Value, excludeCurrent: 1), recipient));
        Register(ViewScore, "Prepare the civilization score and rating using selected content.", [],
            [new("score", Required: false), new("rating", Required: false), new("title", Required: false)],
            (_, _) => new CivilizationScoreOperation(scoreService: Score));
        Register(History, "View retained civilization power history.", [], [], (_, _) => new PowerHistoryOperation(content.Values.Calendar));
        Register(Hall, "View recorded Hall of Fame games.", [], [new("rank")], (_, _) => new HallOfFameOperation(hall));
        Register(Foreign, "View foreign reports, set attitudes and contact a known civilization.", [], [],
            (context, _) =>
            {
                int actor = context.Actor.Civilization.Value;
                return new ForeignMinisterOperation(Gameplay.Research.Reports, (target, call) => new ForeignContactOperation(
                    actor, target, new(runtime.World, () => Gameplay.Lifecycle.Events), Gameplay.Diplomacy.Audience,
                    recipient, presentation.Intelligence, call));
            });
        Register(Spaceship, "View existing spaceships and confirm an eligible launch.", [], [], (_, _) =>
            new SpaceshipSelectionOperation(_ => Cities.Spaceship, (_, _) => null, content.Values.Spaceship, content.Values.Calendar));
        Register(Commodities, "Search known commodity supply and demand after discovering Trade.", [], [],
            (context, _) => new CommoditySearchOperation(context.Actor.Civilization.Value, context.Actor.Participant));
        // V08's multiplayer departure has a distinct roster/elimination tail. Do not
        // expose the single-player close-game operation through a hotseat binding.
        if (runtime.World.Globals.Multiplayer == GameMode.SinglePlayer)
        {
            Register(Retire, "Retire after reviewing the game reports.", [], [], (_, _) => new RetireGameOperation(true, hall, Reports));
            Register(Quit, "Quit the current game after confirmation.", [], [], (_, _) => new RetireGameOperation(false, hall, Reports));
        }

        void Register(string name, string help, ValueSchema[] arguments, ValueSchema[] result,
            Func<OperationContext, CommandRequest, IContinuation> create) =>
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player, new(arguments), new(result)),
                (actor, _, _) => new(PlayerAdmission(actor)), request => new Scoped(this,
                    context => PlayerAdmission(context.Actor), context => new PlayerActionTail(create(context, request), hall, Reports), true)));
    }
}
