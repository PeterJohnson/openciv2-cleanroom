using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.Session;

internal static class DesktopReplayTimerCodec
{
    internal const int MaximumBytes = 32 * 1024 * 1024;
    internal static byte[] Initial(DesktopTimerInitial value)
    {
        if (value.NextId > DesktopReplayTimer.MaximumRegistrations || value.Registrations.Count > DesktopReplayTimer.MaximumRegistrations)
        { throw new InvalidDataException("Timer initial state exceeds its limits"); }
        var w = new ByteWriter();
        w.Append("OC2TMI01"u8);
        Boundary(w, value.Boundary);
        w.U64(value.NextId);
        w.I32(value.Registrations.Count);
        ulong previous = 0;
        foreach (var r in value.Registrations)
        {
            if (r.Id <= previous || r.Id > value.NextId || r.Delay is < 0 or > 500)
            { throw new InvalidDataException("Invalid timer registration identity or delay"); }
            previous = r.Id;
            w.U64(r.Id);
            w.I32(r.Delay);
            Flag(w, r.Cancelled);
            Flag(w, r.Delivered);
        }
        return w.ToArray();
    }
    internal static DesktopTimerInitial Initial(ReadOnlySpan<byte> bytes)
    {
        try
        {
            var r = Reader(bytes, "OC2TMI01"u8);
            var boundary = Boundary(ref r);
            ulong next = r.U64();
            int count = Count(ref r, DesktopReplayTimer.MaximumRegistrations);
            var registrations = new DesktopTimerRegistration[count];
            for (int i = 0; i < count; ++i)
            { registrations[i] = new(r.U64(), r.I32(), Flag(ref r), Flag(ref r)); }
            var value = new DesktopTimerInitial(boundary, next, new(registrations));
            if (!r.Remaining.IsEmpty || !Initial(value).AsSpan().SequenceEqual(bytes))
            { throw new InvalidDataException("Noncanonical timer initial state"); }
            return value;
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated timer initial state", e); }
    }
    internal static byte[] Frames(OwnedList<DesktopTimerFrame> frames)
    {
        if (frames.Count > DesktopReplayTimer.MaximumFrames)
        { throw new InvalidDataException("Too many timer frames"); }
        var w = new ByteWriter();
        w.Append("OC2TMR01"u8);
        w.I32(frames.Count);
        int total = 0;
        foreach (var frame in frames)
        {
            if (frame.Calls.Count > DesktopReplayTimer.MaximumCalls - total)
            { throw new InvalidDataException("Too many timer service calls"); }
            total += frame.Calls.Count;
            w.I32(frame.Calls.Count);
            foreach (var call in frame.Calls)
            {
                Validate(call);
                w.U8(call.Kind);
                w.U64(call.Id);
                w.U32(call.Value);
                Flag(w, call.Success);
            }
            Boundary(w, frame.After);
        }
        var bytes = w.ToArray();
        if (bytes.Length > MaximumBytes)
        { throw new InvalidDataException("Timer transcript exceeds its byte limit"); }
        return bytes;
    }
    internal static OwnedList<DesktopTimerFrame> Frames(ReadOnlySpan<byte> bytes)
    {
        try
        {
            var r = Reader(bytes, "OC2TMR01"u8);
            int count = Count(ref r, DesktopReplayTimer.MaximumFrames), total = 0;
            var frames = new DesktopTimerFrame[count];
            for (int i = 0; i < count; ++i)
            {
                int length = Count(ref r, DesktopReplayTimer.MaximumCalls - total);
                total += length;
                var calls = new DesktopTimerCall[length];
                for (int j = 0; j < length; ++j)
                { calls[j] = new(r.U8(), r.U64(), r.U32(), Flag(ref r)); Validate(calls[j]); }
                frames[i] = new(new(calls), Boundary(ref r));
            }
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing timer transcript bytes"); }
            return new(frames);
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated timer transcript", e); }
    }
    private static ByteReader Reader(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> magic)
    {
        if (bytes.Length > MaximumBytes || !bytes.StartsWith(magic))
        { throw new InvalidDataException("Invalid timer transcript header or length"); }
        return new(bytes[8..]);
    }
    private static void Validate(DesktopTimerCall call)
    {
        bool valid = call.Kind switch
        {
            0 => call.Id == 0 && !call.Success,
            1 => call.Id is > 0 and <= DesktopReplayTimer.MaximumRegistrations && call.Value <= 500,
            2 => call.Id is > 0 and <= DesktopReplayTimer.MaximumRegistrations && call.Value == 0 && !call.Success,
            _ => false
        };
        if (!valid)
        { throw new InvalidDataException("Invalid timer service record"); }
    }
    private static int Count(ref ByteReader r, int maximum)
    {
        int count = r.I32();
        return count is >= 0 && count <= maximum ? count : throw new InvalidDataException("Invalid timer transcript count");
    }
    private static void Boundary(ByteWriter w, DesktopTimerBoundary value)
    {
        var timer = value.Timer;
        if (timer.CallbackPending && !timer.Registered)
        { throw new InvalidDataException("Invalid timer callback state"); }
        w.I32(timer.Seconds);
        w.U32(timer.Blink);
        w.U32(timer.LastTick);
        Flag(w, timer.Shown);
        Flag(w, timer.Registered);
        Flag(w, timer.CallbackPending);
        Flag(w, value.Suspended);
    }
    private static DesktopTimerBoundary Boundary(ref ByteReader r)
    {
        var timer = new TurnTimerReplayState(r.I32(), r.U32(), r.U32(), Flag(ref r), Flag(ref r), Flag(ref r));
        if (timer.CallbackPending && !timer.Registered)
        { throw new InvalidDataException("Invalid timer callback state"); }
        return new(timer, Flag(ref r));
    }
    private static void Flag(ByteWriter w, bool value) => w.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader r) => r.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid timer flag") };
}
