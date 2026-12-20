using OpenCiv2.Formats.Classic;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkWorldImage
{
    internal NetworkRuleTables? Rules { get; init; }

    internal static void SendOptions(SessionRuntime runtime, MessageInbox inbox, ushort destination)
    {
        var saved = runtime.World.Multiplayer.Saved;
        inbox.Send(destination, Messages.EncodeArguments(51, [saved.DoubleProduction ? 1 : 0,
            saved.DoubleMovement ? 1 : 0, saved.Simultaneous ? 1 : 0, 0, 0, 0], [], 0));
    }

    internal void SendRules(SessionRuntime runtime, MessageInbox inbox, ushort destination)
    {
        if (Rules == null)
        { throw new InvalidOperationException("Missing network rule tables."); }
        foreach (uint kind in Rules.Kinds)
        {
            inbox.Send(destination, Messages.EncodeArguments(kind, [0, 0, 0, 0, 0, 0],
                Rules.Encode(kind, runtime.Process.Rules.Definitions), 0));
        }
    }

    internal void ReceiveRules(SessionRuntime runtime, Message message)
    {
        var packet = Messages.DecodeArguments(Messages.Encode(message));
        var state = runtime.Process.Rules;
        if (packet.Header.Kind == 51)
        {
            ref var settings = ref runtime.World.Multiplayer.Saved;
            settings.DoubleProduction = unchecked((short)packet.Arguments[0]) != 0;
            settings.DoubleMovement = unchecked((short)packet.Arguments[1]) != 0;
            settings.Simultaneous = unchecked((byte)packet.Arguments[2]) != 0;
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
