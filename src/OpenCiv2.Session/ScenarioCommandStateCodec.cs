using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Bounded OC2CMD01/02/03 authority/command component. Integrity is not authorization.
/// Decode creates inert owned data; the Session host must independently approve restoration.</summary>
public static partial class ScenarioCommandStateCodec
{
    public const int MaximumBytes = 32 * 1024 * 1024, MaximumBindings = 256, MaximumParticipants = 256,
        MaximumCommands = MaximumBindings * 64, MaximumTextUnits = 32768;
    private static ReadOnlySpan<byte> Magic => "OC2CMD01"u8;
    private static ReadOnlySpan<byte> TechnologyMagic => "OC2CMD02"u8;
    private static ReadOnlySpan<byte> CreationMagic => "OC2CMD03"u8;
    private static void Require(bool valid, string message)
    {
        if (!valid)
        { throw new InvalidDataException("Scenario command state: " + message); }
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException("Scenario command state: invalid flag")
    };
    private static void Text(ByteWriter output, string value)
    {
        Require(value.Length <= MaximumTextUnits && output.Count <= MaximumBytes - 36 - value.Length * 2, "text budget exceeded");
        output.I32(value.Length);
        foreach (char unit in value)
        { output.U16(unit); }
    }
    private static string Text(ref ByteReader input)
    {
        int length = input.I32();
        Require(length is >= 0 and <= MaximumTextUnits, "invalid text length");
        var text = new ByteReader(input.Take(length * 2));
        var chars = new char[length];
        for (int i = 0; i < chars.Length; ++i)
        { chars[i] = (char)text.U16(); }
        return new(chars);
    }
    private static int Count(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        Require(count >= 0 && count <= maximum && count <= input.Remaining.Length, "invalid collection count");
        return count;
    }
    private static void OptionalId(ByteWriter output, ulong? value)
    {
        Flag(output, value is not null);
        if (value is { } present)
        { output.U64(present); }
    }
    private static ulong? OptionalId(ref ByteReader input) => Flag(ref input) ? input.U64() : null;
    private static void OptionalChoice(ByteWriter output, int? value)
    {
        Flag(output, value is not null);
        if (value is { } present)
        { output.I32(present); }
    }
    private static int? OptionalChoice(ref ByteReader input) => Flag(ref input) ? input.I32() : null;
    private static void Values(ByteWriter output, OwnedList<NamedValue> values)
    {
        output.I32(values.Count);
        foreach (var named in values)
        {
            Text(output, named.Name);
            output.U8((byte)named.Value.Kind);
            switch (named.Value)
            {
                case CommandValue.Integer value:
                    output.I32(value.Value);
                    break;
                case CommandValue.Boolean value:
                    Flag(output, value.Value);
                    break;
                case CommandValue.Text value:
                    Text(output, value.Value);
                    break;
                case CommandValue.Civilization value:
                    output.U8(value.Value.Value);
                    break;
                case CommandValue.Unit value:
                    output.U16(value.Value.Slot.Value);
                    output.U32(value.Value.Token.Value);
                    break;
                case CommandValue.City value:
                    output.U16(value.Value.Slot.Value);
                    output.U32(value.Value.Token.Value);
                    break;
                default:
                    throw new InvalidDataException("Scenario command state: unsupported value");
            }
        }
    }
    private static OwnedList<NamedValue> Values(ref ByteReader input)
    {
        var values = new NamedValue[Count(ref input, 32)];
        for (int i = 0; i < values.Length; ++i)
        {
            string name = Text(ref input);
            CommandValue value = (ValueKind)input.U8() switch
            {
                ValueKind.Integer => new CommandValue.Integer(input.I32()),
                ValueKind.Boolean => new CommandValue.Boolean(Flag(ref input)),
                ValueKind.Text => new CommandValue.Text(Text(ref input)),
                ValueKind.Civilization => new CommandValue.Civilization(new(input.U8())),
                ValueKind.Unit => new CommandValue.Unit(new(new(input.U16()), new(input.U32()))),
                ValueKind.City => new CommandValue.City(new(new(input.U16()), new(input.U32()))),
                _ => throw new InvalidDataException("Scenario command state: invalid value tag")
            };
            values[i] = new(name, value);
        }
        return new(values);
    }

    public static byte[] Encode(ScenarioCommandState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        Validate(saved);
        var output = new ByteWriter();
        bool creation = saved.Commands.Any(c => c.Request.Name == SessionRuntime.ScenarioCreateUnit);
        bool technology = creation || saved.Commands.Any(c => c.Request.Name == SessionRuntime.ScenarioTechnology);
        output.Append(creation ? CreationMagic : technology ? TechnologyMagic : Magic);
        output.U64(saved.Runtime.Value);
        output.U64(saved.Session.Value);
        output.U64(saved.NextSession);
        output.U64(saved.NextParticipant);
        output.U64(saved.NextController);
        output.U64(saved.NextCommand);
        output.U64(saved.NextInteraction);
        output.U64(saved.Revision);
        output.U64(saved.Clock);
        output.I32(saved.Participants.Count);
        foreach (var participant in saved.Participants)
        { output.U64(participant.Id.Value); output.U8(participant.Civilization.Value); }
        output.I32(saved.Bindings.Count);
        foreach (var binding in saved.Bindings)
        {
            var identity = binding.Authorization.Identity;
            var grant = binding.Authorization.Grant;
            output.U64(identity.Controller.Value);
            Text(output, identity.ScenarioId);
            Text(output, identity.ScriptSha256);
            output.U32(identity.ApiVersion);
            Flag(output, binding.Active);
            output.U64(binding.SubmissionCursor);
            output.I32((int)grant.Read);
            output.I32(grant.Operations.Count);
            foreach (var operation in grant.Operations)
            { Text(output, operation); }
            output.I32(grant.Recipients.Count);
            foreach (var recipient in grant.Recipients)
            { output.U64(recipient.Participant.Value); output.U8(recipient.Civilization.Value); }
        }
        output.I32(saved.Commands.Count);
        foreach (var command in saved.Commands)
        {
            var update = command.Update;
            output.U64(command.Controller.Value);
            output.U64(update.Correlation.Command.Value);
            Text(output, command.Request.Name);
            Values(output, command.Request.Arguments);
            output.U8((byte)update.Status);
            Text(output, update.Code);
            Values(output, update.Result);
            output.I32(update.Committed.Count);
            foreach (var effect in update.Committed)
            { output.U64(effect.Index); Text(output, effect.Name); Values(output, effect.Values); }
            Flag(output, command.DialogStarted);
            if (technology)
            { NativeScenarioOwnerStateCodec.WriteScenarioTechnology(output, command.Technology); }
            if (creation)
            { NativeScenarioOwnerStateCodec.WriteScenarioCreation(output, command.Creation); }
            Flag(output, update.Interaction is not null);
            if (update.Interaction is { } interaction)
            {
                output.U64(interaction.Id.Value);
                output.U64(interaction.Recipient.Value);
                output.U8(interaction.Observer.Value);
                OptionalId(output, interaction.Spec.Deadline);
            }
        }
        output.I32(saved.Ready.Count);
        foreach (var work in saved.Ready)
        {
            output.U64(work.Command.Value);
            output.U8((byte)work.Input.Kind);
            OptionalChoice(output, work.Input.Choice);
            Flag(output, work.Input.Source is not null);
            if (work.Input.Source is { } source)
            {
                output.U64(source.Participant.Value);
                output.U8(source.Civilization.Value);
                OptionalId(output, source.Controller?.Value);
                output.U8((byte)source.Access);
            }
            Flag(output, work.Input.Text is not null);
            if (work.Input.Text is { } text)
            { Text(output, text); }
        }
        Require(output.Count <= MaximumBytes - 32, "byte budget exceeded");
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static ScenarioCommandState Decode(ReadOnlySpan<byte> bytes)
    {
        Require(bytes.Length is >= 128 and <= MaximumBytes
            && (bytes.StartsWith(Magic) || bytes.StartsWith(TechnologyMagic) || bytes.StartsWith(CreationMagic)), "unsupported framing");
        Require(SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "integrity failure");
        try
        {
            bool creation = bytes.StartsWith(CreationMagic);
            bool technology = creation || bytes.StartsWith(TechnologyMagic);
            var input = new ByteReader(bytes[8..^32]);
            var runtime = new RuntimeId(input.U64());
            var session = new SessionId(input.U64());
            ulong nextSession = input.U64(), nextParticipant = input.U64(), nextController = input.U64(), nextCommand = input.U64(),
                nextInteraction = input.U64(), revision = input.U64(), clock = input.U64();
            var participants = new Participant[Count(ref input, MaximumParticipants)];
            for (int i = 0; i < participants.Length; ++i)
            { participants[i] = new(new(input.U64()), new(input.U8())); }
            var bindings = new ScenarioCommandState.Binding[Count(ref input, MaximumBindings)];
            for (int i = 0; i < bindings.Length; ++i)
            {
                var identity = new ScenarioIdentity(runtime, session, new(input.U64()), Text(ref input), Text(ref input), input.U32());
                bool active = Flag(ref input);
                ulong cursor = input.U64();
                var read = (ScenarioReadScope)input.I32();
                var operations = new string[Count(ref input, SessionRuntime.ScenarioDescriptors.Count)];
                for (int j = 0; j < operations.Length; ++j)
                { operations[j] = Text(ref input); }
                var recipients = new ScenarioRecipient[Count(ref input, MaximumParticipants)];
                for (int j = 0; j < recipients.Length; ++j)
                { recipients[j] = new(new(input.U64()), new(input.U8())); }
                bindings[i] = new(new(identity, new(read, new(operations), new(recipients))), active, cursor);
            }
            var commands = new ScenarioCommandState.Command[Count(ref input, MaximumCommands)];
            for (int i = 0; i < commands.Length; ++i)
            {
                var controller = new ControllerId(input.U64());
                var command = new CommandId(input.U64());
                var request = new CommandRequest(Text(ref input), Values(ref input));
                var status = (CommandStatus)input.U8();
                string code = Text(ref input);
                var result = Values(ref input);
                var effects = new Effect[Count(ref input, creation ? MaximumCreationEffects : technology ? MaximumTechnologyEffects : 1)];
                for (int j = 0; j < effects.Length; ++j)
                { effects[j] = new(input.U64(), Text(ref input), Values(ref input)); }
                bool started = Flag(ref input);
                var grantState = technology ? NativeScenarioOwnerStateCodec.ReadScenarioTechnology(ref input) : null;
                var creationState = creation ? NativeScenarioOwnerStateCodec.ReadScenarioCreation(ref input) : null;
                Require(technology || request.Name != SessionRuntime.ScenarioTechnology, "technology requires OC2CMD02");
                Interaction? interaction = null;
                if (Flag(ref input))
                {
                    var id = new InteractionId(input.U64());
                    var recipient = new ParticipantId(input.U64());
                    var observer = new CivilizationSlot(input.U8());
                    ulong? deadline = OptionalId(ref input);
                    Require(request.Name == SessionRuntime.ScenarioDialog || grantState is not null || creationState is not null, "unsupported interaction");
                    var spec = creationState?.Prepared ?? grantState?.Prepared ?? AuthoredDialogOperation.Specification(Dialog(request), recipient, deadline, scenario: true);
                    Require(grantState is null && creationState is null || deadline is null, "gameplay decision deadline");
                    interaction = new(id, recipient, observer, spec);
                }
                commands[i] = new(controller, request, new(new(runtime, session, command), status, code, result, interaction, new(effects)), started, grantState, creationState);
            }
            var ready = new Work[Count(ref input, MaximumCommands)];
            for (int i = 0; i < ready.Length; ++i)
            {
                var command = new CommandId(input.U64());
                var kind = (OperationInputKind)input.U8();
                int? choice = OptionalChoice(ref input);
                CommandActor? source = null;
                if (Flag(ref input))
                {
                    var participant = new ParticipantId(input.U64());
                    var civilization = new CivilizationSlot(input.U8());
                    ulong? controller = OptionalId(ref input);
                    var access = (AccessClass)input.U8();
                    source = new(participant, civilization, controller is { } present ? new ControllerId(present) : null, access);
                }
                ready[i] = new(command, new(kind, choice, source, Flag(ref input) ? Text(ref input) : null));
            }
            Require(input.Remaining.IsEmpty, "trailing bytes");
            var saved = new ScenarioCommandState(runtime, session, nextSession, nextParticipant, nextController, nextCommand,
                nextInteraction, revision, clock, new(participants), new(bindings), new(commands), new(ready));
            Validate(saved);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated scenario command state", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid scenario command state", error); }
        catch (KeyNotFoundException error) { throw new InvalidDataException("Invalid scenario command reference", error); }
    }
}
