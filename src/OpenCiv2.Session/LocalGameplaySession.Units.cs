using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public abstract partial class LocalGameplaySession
{
    public const string DisbandCity = "city.disband";
    public const string FocusPieces = "unit.focus", ViewPieces = "unit.view";
    public const string Fortify = "unit.fortify", Sleep = "unit.sleep", Home = "unit.home", Wait = "unit.wait",
        Automate = "unit.automate", Work = "unit.work", Goto = "unit.goto", GotoCity = "unit.goto-city", Found = "city.found",
        Pillage = "unit.pillage", Disband = "unit.disband", Unload = "unit.unload",
        Airlift = "unit.airlift", Paradrop = "unit.paradrop", BeginParadrop = "unit.begin-paradrop";

    public const string CitySleep = "city.unit.sleep", CityFortify = "city.unit.fortify",
        CityClear = "city.unit.clear", CityHome = "city.unit.home", CityRecall = "city.unit.recall";

    public const string AcceptWait = "turn.accept-wait";

    private void RegisterUnitCommands(MovementDispatchInputs inputs, Func<int, ParticipantId> recipient, HallOfFame hall)
    {
        var world = runtime.World;
        var rules = runtime.Process.Rules.Definitions;
        // VIEW 301 can activate a different unit and enter diplomatic contact.
        // Neither command takes a target supplied by an old map selection.
        runtime.RegisterCommand(new(new(1, FocusPieces, "Focus the active unit or activate the next selectable unit.",
            AccessClass.Player, new([]), new([])), (actor, _, _) => new(PlayerAdmission(actor)),
            _ => new Scoped(this, context => PlayerAdmission(context.Actor), context =>
                new UnitFocusOperation(Gameplay.Focus.Begin(presentation.View().Cursor, 1,
                    world.Multiplayer.LocalHuman, Call(context, "focus")), recipient, presentation.Intelligence), true)));
        runtime.RegisterCommand(new(new(1, ViewPieces, "Inspect the map without moving the active unit.",
            AccessClass.Player, new([]), new([])), (actor, _, _) => new(PlayerAdmission(actor)),
            _ => new Scoped(this, context => PlayerAdmission(context.Actor), _ => Immediate(() =>
            {
                world.MovementMode = MovementMode.View;
                return new();
            }), true, consumesInput: false)));
        string? CanAcceptWait(CommandActor actor) => PlayerAdmission(actor) ??
            (world.MovementMode == MovementMode.View && world.Globals.TransientFlags.EndOfTurn ? null : "not_waiting");
        runtime.RegisterCommand(new(new(1, AcceptWait, "Clear the end-of-turn wait in View mode.", AccessClass.Player, new([]), new([])),
            (actor, _, _) => new(CanAcceptWait(actor)), _ => new Scoped(this, context => CanAcceptWait(context.Actor), _ => Immediate(() =>
            {
                world.Globals.TransientFlags.EndOfTurn = false;
                return new();
            }), true, consumesInput: false)));
        var orders = new UnitPlayerOrders(world, rules, Gameplay.Stacks, presentation.Units);
        var pillage = new PillageCommand(world, rules, Gameplay.Diplomacy.Attacks, Gameplay.Diplomacy.War, Units.Pillage);
        var life = Gameplay.Lifecycle;
        var disband = new UnitDisband(world, rules, Gameplay.Stacks, Gameplay.Production, life.Loss, life.Cities,
            life.Elimination, life.Incidents, presentation.Units);
        // A city order is neither a map activation nor an immediate movement command.
        // Revalidate both handles and membership when admitted and when resumed.
        RegisterCityOrder(CityClear, "Clear a present unit's orders.");
        RegisterCityOrder(CitySleep, "Put a present unit to sleep.");
        RegisterCityOrder(CityFortify, "Fortify a present unit.");
        RegisterCityOrder(CityHome, "Make the current city the present unit's home.");
        RegisterCityOrder(CityRecall, "Order a supported unit home without moving it now.");

        void RegisterCityOrder(string name, string help)
        {
            string? Check(CommandActor actor, CommandRequest request)
            {
                if ((CityAdmission(actor, request) ?? SelectionAdmission(actor, request)) is { } reason)
                { return reason; }

                var city = CityArgument(request).Slot;
                ref var member = ref world.Entities.Units.At(Target(request).Slot);
                bool present = member.Position == world.Entities.Cities.At(city).Position;
                bool allowed = name switch
                {
                    CityRecall => member.Home == city && !present,
                    CityClear => present && member.Orders != UnitOrder.None,
                    CitySleep => present && member.Orders != UnitOrder.Sleeping,
                    CityFortify => present && member.Orders is not (UnitOrder.Fortified or UnitOrder.Fortifying),
                    CityHome => present && member.Home != city,
                    _ => false
                };
                return allowed ? null : "order_not_available";
            }
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player,
                new([new("city", ValueKind.City), new("unit", ValueKind.Unit)]), new([new("unit", ValueKind.Unit)])),
                (actor, request, _) => new(Check(actor, request)), request => new Scoped(this,
                context => Check(context.Actor, request), context => new PlayerActionTail(Immediate(() =>
                {
                    var target = Target(request);
                    var slot = target.Slot;
                    ref var member = ref world.Entities.Units.At(slot);
                    switch (name)
                    {
                        case CityRecall:
                            member.Orders = UnitOrder.GoTo;
                            member.Destination = world.Entities.Cities.At(CityArgument(request).Slot).Position;
                            break;
                        case CityClear:
                            member.Orders = UnitOrder.None;
                            break;
                        case CitySleep:
                            return OrderResult(context, target, orders.Sleep(slot), "unit.sleeping");
                        case CityFortify:
                            return OrderResult(context, target, orders.Fortify(slot), "unit.fortifying");
                        case CityHome:
                            return OrderResult(context, target, orders.Home(slot), "unit.home_changed");
                    }
                    return UnitResult(context, target, name);
                }), hall, Reports), true)));
        }
        Register(Fortify, "Fortify the unit and spend its movement.", [], [new("unit", ValueKind.Unit)],
            (context, request) => Immediate(() => OrderResult(context, Target(request), orders.Fortify(Target(request).Slot), "unit.fortifying")));
        Register(Sleep, "Put the unit to sleep without spending movement.", [], [new("unit", ValueKind.Unit)],
            (context, request) => Immediate(() => OrderResult(context, Target(request), orders.Sleep(Target(request).Slot), "unit.sleeping")));
        Register(Home, "Set home at a city, or return toward a recovery location.", [], [new("unit", ValueKind.Unit)],
            (context, request) => Immediate(() => OrderResult(context, Target(request), orders.Home(Target(request).Slot), "unit.home_changed")));
        Register(Wait, "Wait without spending movement and activate the next unit.", [], [],
            (context, _) => new UnitSelectionOperation(orders.Wait(Gameplay.Selection, presentation.View().Cursor, Call(context, "wait")),
                recipient, presentation.Intelligence));
        Register(Automate, "Begin settler automation without clearing its current orders.", [], [new("unit", ValueKind.Unit)],
            (context, request) => Immediate(() =>
            {
                orders.BeginAutomation();
                return UnitResult(context, Target(request), "unit.automation_requested");
            }));
        Register(Work, "Request terrain work using its order ID.", [new("job")],
            [new("unit", ValueKind.Unit), new("reason", ValueKind.Text, false), new("rule", ValueKind.Text, false),
                new("reference_kind", ValueKind.Text, false), new("reference", Required: false), new("message", ValueKind.Text, false)],
            (context, request) => Immediate(() => Units.Work.Request(Target(request).Slot, (UnitOrder)Number(request, "job"), out var rejection)
                ? UnitResult(context, Target(request), "unit.work_started")
                : new(CommandStatus.Failed, RuleRejectionPresentation.Values(rejection!, context.Process.Rules.Definitions, context.UnitActionText), "work_not_available")),
            request => Number(request, "job") is < (int)UnitOrder.Fortress or > (int)UnitOrder.Airbase ? "work_not_available" : null);
        Register(GotoCity, "Choose an eligible destination city for this unit.", [], [],
            (context, request) => new UnitGotoCityOperation(context, Target(request), recipient));
        Register(Goto, "Move toward an accepted map coordinate, beginning with one actual Goto step.",
            [new("x"), new("y")], [new("result")], (context, request) =>
            {
                var target = Target(request);
                ref var unit = ref world.Entities.Units.At(target.Slot);
                // P01/U04 accepted-coordinate order: coordinates, full Goto, immediate execution.
                // Preserve timer, task and automation; this is not the SetGoto helper.
                unit.Destination = new(Number(request, "x"), Number(request, "y"));
                unit.Orders = UnitOrder.GoTo;
                return new UnitOrderOperation(Units.Orders.Begin(target.Slot, inputs, Call(context, "goto")), recipient,
                    presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut);
            }, request => world.Map.Geometry.InBounds(new(Number(request, "x"), Number(request, "y"))) ? null : "destination_not_available");
        Register(Found, "Build or join a city with retained naming and city presentation.", [], [new("outcome", ValueKind.Text)],
            (context, request) => new CityFoundingOperation(Units.Founding.BeginPlayer(Target(request).Slot, Call(context, "found")),
                recipient, presentation.Capture, presentation.Intelligence, Target(request)));
        Register(Pillage, "Choose an improvement to pillage, including diplomatic confirmation.", [], [new("outcome", ValueKind.Text)],
            (_, request) => new PillageCommandOperation(pillage.Begin(Target(request).Slot), recipient));
        Register(Disband, "Confirm unit disbanding, including city credit and civilization outcomes.", [], [new("disbanded", ValueKind.Boolean)],
            (context, _) => new UnitDisbandOperation(disband.Begin(presentation.View().Cursor, Call(context, "disband")),
                recipient, presentation.Intelligence), requiresSelectable: false);
        if (world.Globals.Multiplayer == GameMode.SinglePlayer)
        {
            // U04's city branch is a cursor command. The unit registration below
            // always selects a unit and switches to MoveUnits before executing.
            string? CheckCity(CommandActor actor, CommandRequest request)
            {
                if (PlayerAdmission(actor) is { } error)
                { return error; }
                var cursor = presentation.View().Cursor;
                var target = CityArgument(request);
                if (!world.Globals.GameOptions.CheatMode || world.MovementMode != MovementMode.View ||
                    !world.Map.Geometry.InBounds(cursor) || !world.Entities.Cities.Live(target.Slot) ||
                    world.Entities.Cities.At(target.Slot).Token != target.Token ||
                    Core.City.CityQueries.At(world, cursor) != target.Slot || Gameplay.Stacks.FirstAt(cursor) >= 0)
                { return "city_not_available"; }
                return null;
            }
            runtime.RegisterCommand(new(new(1, DisbandCity, "Confirm disbanding an unoccupied city at the cursor in cheat mode.",
                AccessClass.Player, new([new("city", ValueKind.City)]), new([new("disbanded", ValueKind.Boolean)])),
                (actor, request, _) => new(CheckCity(actor, request)), request => new Scoped(this,
                    context => CheckCity(context.Actor, request), context => new PlayerActionTail(
                        new UnitDisbandOperation(disband.Begin(presentation.View().Cursor, Call(context, "disband")),
                            recipient, presentation.Intelligence), hall, Reports), true)));
        }
        Register(Unload, "Wake land passengers and focus the last selectable unit in the stack.", [], [new("unit", ValueKind.Unit)],
            (context, request) => Immediate(() =>
            {
                Gameplay.Movement.Transport.Unload();
                return UnitResult(context, Target(request), "unit.unloaded");
            }), requiresSelectable: false);
        Register(Airlift, "Choose a destination airport and resolve any enemy fighter threat.", [],
            [new("transferred", ValueKind.Boolean), new("shotDown", ValueKind.Boolean)],
            (context, _) => new PlayerAirliftOperation(new PlayerAirlift(world, context.Process.Rules, Gameplay.Stacks, context.Gameplay,
                life.Elimination, life.Incidents, presentation.Units).Begin(Call(context, "airlift")),
                recipient, presentation.Intelligence), requiresSelectable: false);
        // A targeting request performs U05's origin checks, but spends no
        // movement and does not release the input boundary.
        string? DropAdmission(CommandActor actor, CommandRequest request)
        {
            if (SelectionAdmission(actor, request) is { } reason)
            {
                return reason;
            }

            var slot = Target(request).Slot;
            return world.Globals.ActiveUnit == slot && world.MovementMode == MovementMode.MoveUnits &&
                rules.Units[world.Entities.Units.At(slot).Type.Value].Abilities.Paradrop ? null : "paradrop_not_available";
        }
        runtime.RegisterCommand(new(new(1, BeginParadrop, "Check the active unit and arm the paradrop cursor.",
            AccessClass.Player, new([new("unit", ValueKind.Unit)]), new([])),
            (actor, request, _) => new(DropAdmission(actor, request)), request => new Scoped(this,
                context => DropAdmission(context.Actor, request), _ => Immediate(() =>
                {
                    Gameplay.Combat.Paradrop.Enter();
                    return new();
                }), true, consumesInput: false)));
        Register(Paradrop, "Paradrop to an accepted coordinate after checking player entry conditions.",
            [new("x"), new("y")], [new("landed", ValueKind.Boolean)],
            (context, request) => new ParadropOperation(Gameplay.Combat.Paradrop.BeginPlayer(Target(request).Slot,
                new(Number(request, "x"), Number(request, "y")), Call(context, "paradrop")), recipient,
                presentation.Capture, presentation.Intelligence),
            request => world.Map.Geometry.InBounds(new(Number(request, "x"), Number(request, "y"))) ? null : "destination_not_available",
            requiresSelectable: false);

        var skip = PlayerMovementCommands.DefineSkip(_ => new(Gameplay.Movement, Gameplay.Focus, inputs,
            () => presentation.View().Cursor, hall, recipient, presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut)
        { Reports = Reports, DeferSkipFocus = this is NetworkTurns { WaitingForUnit: true } });
        runtime.RegisterCommand(skip with
        {
            Admit = (actor, request, _) => new(UnitOrderAdmission(actor, request)),
            Execute = request => new Scoped(this, context => UnitOrderAdmission(context.Actor, request), _ => skip.Execute(request), true)
        });

        void Register(string name, string help, ValueSchema[] arguments, ValueSchema[] result,
            Func<OperationContext, CommandRequest, IContinuation> create, Func<CommandRequest, string?>? validate = null,
            bool requiresSelectable = true)
        {
            string? Check(CommandActor actor, CommandRequest request) =>
                (requiresSelectable ? UnitOrderAdmission(actor, request) : SelectionAdmission(actor, request)) ?? validate?.Invoke(request);
            runtime.RegisterCommand(new(new(1, name, help, AccessClass.Player,
                new([new("unit", ValueKind.Unit), .. arguments]), new(result)),
                (actor, request, _) => new(Check(actor, request)), request => new Scoped(this,
                    context => Check(context.Actor, request), context =>
                    {
                        world.Globals.ActiveUnit = Target(request).Slot;
                        world.MovementMode = MovementMode.MoveUnits;
                        return new PlayerActionTail(create(context, request), hall, Reports);
                    }, true)));
        }
    }

    // U04's active-unit input boundary admits ordinary orders only for a selectable actor.
    // Disband/Activate and U05 commands retain their distinct admission and entry checks.
    private string? UnitOrderAdmission(CommandActor actor, CommandRequest request) => SelectionAdmission(actor, request)
        ?? (UnitActivation.Selectable(runtime.World, runtime.Process.Rules.Definitions, Target(request).Slot.Value) ? null : "unit_not_selectable");

    private static int Number(CommandRequest request, string name) => ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, name)).Value;
    private static string Call(OperationContext context, string action) =>
        FormattableString.Invariant($"{action}/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}");
    protected static IContinuation Immediate(Func<OperationStep> execute) => new ImmediateUnitAction(execute);
    private sealed class ImmediateUnitAction(Func<OperationStep> execute) : IContinuation
    {
        private OperationStep? completed;
        public OperationStep Resume(OperationContext context, OperationInput input) => completed ??= execute();
    }
    private static OperationStep UnitResult(OperationContext context, UnitTarget target, string effect)
    {
        var values = new OwnedList<NamedValue>([new("unit", new CommandValue.Unit(target))]);
        context.Effect(effect, values);
        return new(Result: values);
    }
    private static OperationStep OrderResult(OperationContext context, UnitTarget target, UnitPlayerOrderResult result, string effect)
    {
        if (!result.Accepted)
        { return new(CommandStatus.Failed, Code: result.Refusal == UnitOrderRefusal.CaravanHome ? "caravan_home_fixed" : "order_not_available"); }
        var step = UnitResult(context, target, effect);
        return result.PresentationFailures.Count == 0 ? step : step with { Status = CommandStatus.Failed, Code = "unit_order_presentation_failed" };
    }

    internal CityFoundingOperation? RetainedFounding(IContinuation? value) =>
        value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerActionTail tail
            ? tail.RetainedAction as CityFoundingOperation : null;

    // Single-player commands retain their immediate outcome tail and typed result.
    // Hotseat leaves the pending reason for N04 after the complete movement phase.
    private sealed class PlayerActionTail(IContinuation action, HallOfFame hall, GameReportServices reports) : IContinuation
    {
        private OperationStep? actionResult, completed;
        private PendingOutcomeOperation? outcome;
        internal IContinuation? RetainedAction => actionResult is null && completed is null ? action : null;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (completed is not null)
            { return completed; }
            if (actionResult is null)
            {
                var step = action.Resume(context, input);
                if (!step.Status.Terminal())
                { return step; }
                actionResult = step;
                action.Dispose();
                input = new();
                if (context.World.Globals.Multiplayer != GameMode.Hotseat && context.World.PendingEndReason != EndReason.None)
                { outcome = new(hall, reports); }
            }
            if (outcome is not null)
            {
                var step = outcome.Resume(context, input);
                if (!step.Status.Terminal())
                { return step; }
                if (step.Status == CommandStatus.Failed && actionResult.Status != CommandStatus.Failed)
                { actionResult = actionResult with { Status = CommandStatus.Failed, Code = step.Code }; }
                if (outcome.Quit)
                {
                    context.World.PlayerPhaseActive = context.World.TurnLoopActive = false;
                    context.Effect("game.closed", OwnedList<NamedValue>.Empty);
                }
            }
            context.Publish();
            return completed = actionResult;
        }
        public void Dispose() { action.Dispose(); outcome?.Dispose(); }
    }
}
