using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN02/03/05 extensions. Base value encodings remain the OC2OWN01 schema.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void Write(ByteWriter output, PendingRoundCommand? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Actor));
        Write(output, Required(value.Request));
        Write(output, Required(value.Descriptor));
        Write(output, Required(value.Update));
        Write(output, value.Input);
        Write(output, Required(value.Round));
        Budget(output);
    }
    private static PendingRoundCommand ReadPendingRoundCommand(ref ByteReader input) => !Flag(ref input) ? null! : new(
        Required(ReadCommandActor(ref input)), Required(ReadCommandRequest(ref input)), Required(ReadCommandDescriptor(ref input)),
        Required(ReadCommandUpdate(ref input)), ReadOperationInput(ref input), Required(ReadSinglePlayerRoundEventState(ref input)));
    private static void Write(ByteWriter output, OperationInput? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U8((byte)value.Kind);
        Write(output, value.Choice);
        Write(output, value.Source);
        Write(output, value.Text);
        Budget(output);
    }
    private static OperationInput ReadOperationInput(ref ByteReader input) => !Flag(ref input) ? null! : new(
        (OperationInputKind)input.U8(), ReadNullableInt32(ref input), ReadCommandActor(ref input), ReadString(ref input));
    private static void Write(ByteWriter output, SinglePlayerRoundEventState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.CompletedRounds);
        Write(output, value.Civilization);
        Write(output, Required(value.Failure));
        Write(output, value.InputHandled);
        Write(output, Required(value.Entry));
        Budget(output);
    }
    private static SinglePlayerRoundEventState ReadSinglePlayerRoundEventState(ref ByteReader input) => !Flag(ref input) ? null! : new(
        ReadInt64(ref input), input.I32(), Required(ReadString(ref input)), Flag(ref input), Required(ReadSinglePlayerTurnEntryState(ref input)));
    private static void Write(ByteWriter output, SinglePlayerTurnEntryState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I16(value.AccelerationSelection);
        Write(output, Required(value.Call));
        Write(output, value.Stage);
        Write(output, Required(value.Failure));
        Write(output, value.Quit);
        Write(output, value.Completed);
        Write(output, value.Trigger);
        Budget(output);
    }
    private static SinglePlayerTurnEntryState ReadSinglePlayerTurnEntryState(ref ByteReader input) => !Flag(ref input) ? null! : new(
        input.I16(), Required(ReadString(ref input)), input.I32(), Required(ReadString(ref input)), Flag(ref input), Flag(ref input),
        ReadScenarioTriggerOperationState(ref input));
    private static void Write(ByteWriter output, ScenarioTriggerOperationState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Trigger));
        Write(output, value.CompletionPublished);
        if (value.Trigger.Dispatch?.Phase is ScenarioDispatchPhase.Technology or ScenarioDispatchPhase.Creation)
        { Write(output, value.PreparedInteraction); }
        Budget(output);
    }
    private static ScenarioTriggerOperationState ReadScenarioTriggerOperationState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var value = new ScenarioTriggerOperationState(Required(ReadScenarioTriggerState(ref input)), Flag(ref input));
        return value.Trigger.Dispatch?.Phase is ScenarioDispatchPhase.Technology or ScenarioDispatchPhase.Creation
            ? value with { PreparedInteraction = ReadInteractionSpec(ref input) } : value;
    }
    private static void Write(ByteWriter output, ScenarioTriggerState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32((int)value.Trigger);
        Write(output, value.Value);
        Write(output, value.Who);
        Write(output, value.Whom);
        Write(output, value.City);
        Write(output, Required(value.Call));
        Write(output, value.Matched);
        Write(output, value.Result);
        Write(output, value.Wildcard);
        Write(output, value.Civilization);
        Write(output, value.Dispatch);
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static ScenarioTriggerState ReadScenarioTriggerState(ref ByteReader input) => !Flag(ref input) ? null! : new(
        (EventTrigger)input.I32(), input.I32(), input.I32(), input.I32(), ReadNullableCitySlot(ref input), Required(ReadString(ref input)),
        Flag(ref input), ReadNullableInt32(ref input), Flag(ref input), input.I32(), ReadScenarioDispatchState(ref input), Required(ReadOwnedListString(ref input)));
    private static void Write(ByteWriter output, ScenarioDispatchState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U64(value.EventIdentity);
        Write(output, Required(value.Call));
        output.U8((byte)value.Phase);
        Write(output, value.Text);
        if (value.Phase == ScenarioDispatchPhase.Technology)
        { Write(output, value.Technology); }
        if (value.Phase == ScenarioDispatchPhase.Creation)
        { Block(output, NativeContactStateCodec.Encode(Required(value.Creation)), NativeContactStateCodec.MaximumBytes); }
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static ScenarioDispatchState ReadScenarioDispatchState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        ulong identity = input.U64();
        string call = Required(ReadString(ref input));
        var phase = (ScenarioDispatchPhase)input.U8();
        var text = ReadScenarioText(ref input);
        var technology = phase == ScenarioDispatchPhase.Technology ? ReadScenarioGrantState(ref input) : null;
        var creation = phase == ScenarioDispatchPhase.Creation
            ? NativeContactStateCodec.DecodeScenarioCreation(Block(ref input, NativeContactStateCodec.MaximumBytes)) : null;
        return new(identity, call, phase, text, Required(ReadOwnedListString(ref input))) { Technology = technology, Creation = creation };
    }
    private static void Write(ByteWriter output, ScenarioText? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Recipient);
        Write(output, Required(value.Lines));
        Budget(output);
    }
    private static ScenarioText ReadScenarioText(ref ByteReader input) => !Flag(ref input) ? null! : new(input.I32(), Required(ReadOwnedListString(ref input)));
}
