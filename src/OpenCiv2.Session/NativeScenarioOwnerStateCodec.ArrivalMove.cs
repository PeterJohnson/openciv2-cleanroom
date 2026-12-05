using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    internal static void ValidateArrivalWorld(GameState world, SinglePlayerOwnerState owner)
    {
        int human = owner.Frontend.Observer.Value;
        if (owner.ArrivalMove is { } arrivalMove)
        {
            var finish = arrivalMove.Move.Movement.Finish;
            var target = ((CommandValue.Unit)CommandDescriptor.Value(arrivalMove.Request.Arguments, "unit")).Value;
            if (!world.UnitMovementActive || !world.PlayerPhaseActive
                || !world.Entities.Units.Live(target.Slot)
                || world.Entities.Units.At(target.Slot).Token != target.Token
                || world.Entities.Units.At(target.Slot).Owner.Value != human
                || world.Entities.Units.At(target.Slot).Position != finish.Step.To
                || !world.Map.Geometry.InBounds(finish.Step.To))
            { throw new InvalidDataException("Saved movement arrival does not match its committed world"); }
            if (finish.Hut is { } hut && (!world.Civilizations[human].Advances.Contains(hut.Grant!.Advance)
                || world.Map.Hut(finish.Step.To)))
            { throw new InvalidDataException("Saved hut grant does not match its committed world"); }
            if (finish.Capture?.Production?.Window is { } window && (!world.Entities.Cities.Live(window.City.Slot)
                || world.Entities.Cities.At(window.City.Slot).Token != window.City.Token
                || world.Entities.Cities.At(window.City.Slot).Owner.Value != human
                || world.Entities.Cities.At(window.City.Slot).Position != finish.Step.To))
            { throw new InvalidDataException("Saved captured city does not match its committed world"); }
        }
    }

    private static void WriteArrivalMoveExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        var command = owner.ArrivalMove!;
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        var saved = command.Move;
        var finish = saved.Movement.Finish;
        var movement = finish.Movement;
        Write(output, saved.Call);
        Write(output, saved.Prompt);
        Write(output, saved.Movement.PresentationFailures);
        Write(output, movement.Unit);
        output.I32(movement.UnitBound);
        output.I32(movement.Answer);
        Write(output, movement.Origin);
        Flag(output, movement.LocalHuman);
        Flag(output, movement.WorkFlag);
        Flag(output, movement.AttackDone);
        Flag(output, movement.Options.Prompt);
        Flag(output, movement.Options.Execute);
        var step = finish.Step;
        output.I32(step.Owner);
        Write(output, step.From);
        Write(output, step.To);
        output.U8((byte)step.DestinationTerrain);
        output.I32(step.Direction);
        Write(output, step.DestinationOwner);
        if (finish.Capture is not null)
        {
            Write(output, step.City!.Value);
        }

        var inputs = finish.Inputs;
        Flag(output, inputs.Boarding);
        output.I32(inputs.PriorResult);
        Flag(output, inputs.LocalSeen);
        Flag(output, inputs.Unanimated);
        output.I32(inputs.CaptureNumber);
        Write(output, finish.Finishing!.Value);
        Write(output, finish.PresentationFailures);
        if (finish.Capture is { } capture)
        {
            WriteCaptureWindow(output, capture);
            Budget(output);
            return;
        }
        var hut = finish.Hut!;
        output.I32(hut.Actor);
        Write(output, hut.Point);
        output.I32(hut.Near);
        output.I32(hut.Redirect);
        WriteGrant(output, hut.Grant, 0);
        Write(output, hut.PresentationFailures);
        Budget(output);
    }
    private static SinglePlayerOwnerState ReadArrivalMoveExtension(ref ByteReader input, SinglePlayerOwnerState owner, bool captureMove)
    {
        var holds = ReadHolds(ref input);
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var reply = ReadOperationInput(ref input);
        string call = Required(ReadString(ref input));
        var prompt = Required(ReadInteractionSpec(ref input));
        var errors = Required(ReadOwnedListString(ref input));
        var movement = new MovementContinuationState(ReadUnitSlot(ref input), input.I32(), input.I32(), ReadMapPoint(ref input),
            Flag(ref input), Flag(ref input), Flag(ref input), new(Flag(ref input), Flag(ref input)));
        var step = new MovementStep(input.I32(), RuleDomain.Land, ReadMapPoint(ref input), ReadMapPoint(ref input),
            (Terrain)input.U8(), input.I32(), null, ReadNullableInt32(ref input), null);
        if (captureMove)
        {
            step = step with { City = ReadCitySlot(ref input) };
        }

        var inputs = new MovementFinishInputs(true, false, !captureMove, Flag(ref input), input.I32(), Flag(ref input), Flag(ref input), input.I32());
        var finishing = ReadUnitSlot(ref input);
        var finishErrors = Required(ReadOwnedListString(ref input));
        if (captureMove)
        {
            var capture = ReadCaptureWindow(ref input, step, call + "/0/finish/capture");
            var captured = new MovementCompletionState(movement, step, inputs, call + "/0/finish", MovementCompletionPhase.Capture, finishing, null, finishErrors) { Capture = capture };
            return owner with { RateHolds = holds, ArrivalMove = new(actor, request, descriptor, update, reply, new(call, new(captured, errors), prompt)) };
        }
        var hut = new HutState(finishing, movement, call + "/0/finish/hut", HutPhase.Scroll, input.I32(), ReadMapPoint(ref input),
            input.I32(), 4, input.I32(), false, 0, default, null, null, ReadGrant(ref input, 0), null, Required(ReadOwnedListString(ref input)));
        var finish = new MovementCompletionState(movement, step, inputs, call + "/0/finish", MovementCompletionPhase.Hut, finishing, null, finishErrors) { Hut = hut };
        return owner with { RateHolds = holds, ArrivalMove = new(actor, request, descriptor, update, reply, new(call, new(finish, errors), prompt)) };
    }
    internal static void ValidateArrivalMoveCommand(PendingArrivalMoveCommand command)
    {
        PlayerMovementCommands.ValidateArrivalMove(command.Move);
        Require(command.Descriptor == PlayerMovementCommands.MoveDescriptor && command.Request.Name == PlayerMovementCommands.Move
            && command.Request.Arguments.Count == 2 && command.Update.Code.Length == 0 && command.Update.Result.Count == 0,
            "invalid arrival movement command");
        var unit = CommandDescriptor.Value(command.Request.Arguments, "unit") as CommandValue.Unit;
        var direction = CommandDescriptor.Value(command.Request.Arguments, "direction") as CommandValue.Integer;
        var finish = command.Move.Movement.Finish;
        Require(unit is not null && unit.Value.Slot == finish.Movement.Unit && finish.Finishing == unit.Value.Slot
            && direction is not null && direction.Value == finish.Step.Direction && finish.Step.Owner == command.Actor.Civilization.Value
            && command.Move.Call == FormattableString.Invariant($"move/{command.Update.Correlation.Session.Value}/{command.Update.Correlation.Command.Value}"),
            "arrival movement command identity disagrees");
        var prompt = command.Move.Prompt;
        var update = command.Update;
        var reply = command.Input;
        Require(prompt.Recipient == command.Actor.Participant && prompt.Deadline is null
            && prompt.DefaultChoice is null && prompt.TextInput is null && prompt.PowerHistory is null && prompt.Cancellable,
            "invalid retained arrival prompt");
        if (finish.Capture?.Production?.Window is { } window)
        {
            Require(prompt.Target is CommandValue.City city && city.Value == window.City
                && prompt.CityReport is { } report && report.City == window.City && report.Owner.Value == window.Owner
                && prompt.Choices.Equals(new OwnedList<int>([0])) && prompt.Options is { Count: 1 } && prompt.Options[0].Value == 0,
                "capture city report disagrees with retained window");
        }
        else
        {
            Require(prompt.Target is null && prompt.CityReport is null && prompt.Choices.Equals(new OwnedList<int>([0, 1]))
                && prompt.Options is { Count: 2 } && prompt.Options[0].Value == 0 && prompt.Options[1].Value == 1,
                "invalid retained hut government prompt");
        }
        if (reply is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prompt,
                "arrival movement prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && reply.Text is null,
            "invalid pending arrival response");
        Require(reply.Kind == OperationInputKind.Choice && reply.Source is not null && reply.Choice is { } selected && prompt.Choices.Contains(selected)
            || reply.Kind == OperationInputKind.Cancel && reply.Choice is null, "invalid accepted arrival response");
    }
    private static void ValidateArrivalMoveOwner(SinglePlayerOwnerState owner, PendingArrivalMoveCommand command)
    {
        ValidateArrivalMoveCommand(command);
        var front = owner.Frontend;
        Require(owner.Automations.Count == 0 && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "arrival movement owner mismatch");
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Controller == front.Controller
                && source.Access == front.Access && source.Source is null, "arrival movement response authority mismatch");
        }
    }
}
