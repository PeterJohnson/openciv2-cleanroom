using OpenCiv2.Formats.Classic;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkWorldImage
{
    internal NetworkRuleTables? Rules { get; set; }

    internal static bool SendOptions(SessionRuntime runtime, MessageInbox inbox, ushort destination) =>
        inbox.Send(destination, OptionsPacket(runtime));

    internal static byte[] OptionsPacket(SessionRuntime runtime)
    {
        var saved = runtime.World.Multiplayer.Saved;
        return Messages.EncodeArguments(51, [saved.DoubleProductionWord,
            saved.DoubleMovementWord, saved.SimultaneousWord, 0, 0, 0], [], 0);
    }

    internal bool SendRules(SessionRuntime runtime, MessageInbox inbox, ushort destination)
    {
        if (Rules == null)
        { throw new InvalidOperationException("Missing network rule tables."); }
        foreach (uint kind in Rules.Kinds)
        {
            if (!inbox.Send(destination, Messages.EncodeArguments(kind, [0, 0, 0, 0, 0, 0],
                Rules.Encode(kind, runtime.Process.Rules.Definitions), 0)))
            { return false; }
        }
        return true;
    }

    internal void ReceiveRules(SessionRuntime runtime, Message message)
    {
        var packet = Messages.DecodeArguments(Messages.Encode(message));
        var state = runtime.Process.Rules;
        if (packet.Header.Kind == 51)
        {
            ref var settings = ref runtime.World.Multiplayer.Saved;
            settings.DoubleProductionWord = unchecked((short)packet.Arguments[0]);
            settings.DoubleMovementWord = unchecked((short)packet.Arguments[1]);
            settings.SimultaneousWord = unchecked((sbyte)packet.Arguments[2]);
            return;
        }
        if (Rules == null)
        { throw new InvalidOperationException("Missing network rule tables."); }
        Rules.Receive(packet.Header.Kind, packet.Payload.ToArray(), state.Definitions);
        if (packet.Header.Kind == 27)
        {
            state.DoubleMovementApplied = runtime.World.Multiplayer.Saved.DoubleMovement;
        }
    }
}
