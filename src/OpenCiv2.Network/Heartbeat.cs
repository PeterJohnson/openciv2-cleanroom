using OpenCiv2.Base;

namespace OpenCiv2.Network;

/// <summary>N03 §9. A single shared ack count and a 60 Hz game-clock deadline per process.</summary>
public sealed class Heartbeat(MessageInbox inbox, Func<uint> milliseconds)
{
    private uint start;
    public bool Held { get; set; }
    public void Begin(ushort connection)
    {
        inbox.ResetCount(44);
        if (Held)
        {
            inbox.Increment(44);
        }
        else
        {
            inbox.Header(connection, 43);
        }
        start = Arithmetic.GameTicksFromMilliseconds(milliseconds());
    }

    public bool Missed(ushort connection)
    {
        uint ticks = Arithmetic.GameTicksFromMilliseconds(milliseconds());
        if (unchecked((int)(ticks - start)) <= 3599)
        {
            return false;
        }
        if (inbox.Received(44) == 0)
        {
            return true;
        }
        Begin(connection);
        return false;
    }
}
