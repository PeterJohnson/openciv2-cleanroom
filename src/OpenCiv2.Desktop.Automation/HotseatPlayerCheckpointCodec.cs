using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Session;

internal sealed record HotseatPlayerSeat(ParticipantId Participant, string Status, string? Detail,
    PlayerStepCheckpoint? Task = null, bool Suspended = false);
internal sealed record HotseatPlayerCheckpoint(PlayerStepSource Definition, OwnedList<HotseatPlayerSeat> Seats);

/// <summary>Inert archived source and per-seat explicit state, joined to an exact native owner.
/// Reading or validating this image neither approves scripts nor creates player capabilities.</summary>
internal static class HotseatPlayerCheckpointCodec
{
    internal const int MaximumBytes = 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] Statuses = ["Ready", "Running", "Paused", "Completed", "Failed", "Cancelled", "Stopped"];

    internal static byte[] Encode(HotseatPlayerCheckpoint saved, NativeHotseatOwnerState engine)
    {
        Validate(saved, engine);
        var output = new ByteWriter();
        output.Append("OC2HPT01"u8);
        Text(output, saved.Definition.Name, 1024);
        Text(output, saved.Definition.Source, 65536);
        output.U32(saved.Definition.StateVersion);
        output.U8(checked((byte)saved.Seats.Count));
        foreach (var seat in saved.Seats)
        {
            output.U64(seat.Participant.Value);
            output.U8(checked((byte)Array.IndexOf(Statuses, seat.Status)));
            output.U8(seat.Detail is null ? (byte)0 : (byte)1);
            if (seat.Detail is { } detail)
            { Text(output, detail, 16384); }
            output.U8(seat.Suspended ? (byte)1 : (byte)0);
            output.U8(seat.Task is null ? (byte)0 : (byte)1);
            if (seat.Task is { } task)
            { Block(output, PlayerStepCheckpointCodec.Encode(task), PlayerStepCheckpointCodec.MaximumBytes); }
        }
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Hotseat task archive exceeds its budget"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    internal static HotseatPlayerCheckpoint Decode(ReadOnlySpan<byte> bytes, NativeHotseatOwnerState engine)
    {
        if (bytes.Length is < 53 or > MaximumBytes || !bytes.StartsWith("OC2HPT01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid hotseat task archive"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            var definition = new PlayerStepSource(Text(ref input, 1024), Text(ref input, 65536), input.U32());
            int count = input.U8();
            if (count > 8)
            { throw new InvalidDataException("Too many hotseat task seats"); }
            var seats = new HotseatPlayerSeat[count];
            for (int i = 0; i < count; ++i)
            {
                var participant = new ParticipantId(input.U64());
                int status = input.U8();
                if (status >= Statuses.Length)
                { throw new InvalidDataException("Unknown hotseat task status"); }
                string? detail = Flag(ref input) ? Text(ref input, 16384) : null;
                bool suspended = Flag(ref input);
                var task = Flag(ref input) ? PlayerStepCheckpointCodec.Decode(Block(ref input, PlayerStepCheckpointCodec.MaximumBytes)) : null;
                seats[i] = new(participant, Statuses[status], detail, task, suspended);
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing hotseat task archive bytes"); }
            var saved = new HotseatPlayerCheckpoint(definition, new(seats));
            Validate(saved, engine);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated hotseat task archive", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid hotseat task metadata", error); }
    }

    internal static void Validate(HotseatPlayerCheckpoint saved, NativeHotseatOwnerState engine)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(engine);
        PlayerScenarioCheckpointCodec.ValidateSource(saved.Definition);
        if (saved.Seats.Count > 8)
        { throw new InvalidDataException("Too many hotseat task seats"); }
        ulong last = 0;
        var active = new List<ClientIdentity>();
        var controllers = new HashSet<ControllerId>();
        string hash = ContentIdentity.Sha256(Utf8.GetBytes(saved.Definition.Source));
        foreach (var seat in saved.Seats)
        {
            if (seat.Participant.Value <= last || !engine.Participants.Any(p => p.Id == seat.Participant)
                || !Statuses.Contains(seat.Status) || seat.Detail is { } detail && Utf8.GetByteCount(detail) > 16384)
            { throw new InvalidDataException("Invalid hotseat task seat"); }
            last = seat.Participant.Value;
            if (seat.Task is not { } task)
            {
                if (seat.Suspended || seat.Status is "Running" or "Paused")
                { throw new InvalidDataException("Hotseat task state is missing"); }
                continue;
            }
            _ = PlayerStepCheckpointCodec.Encode(task);
            if (task.Identity.Participant != seat.Participant || task.ScriptSha256 != hash
                || task.StateVersion != saved.Definition.StateVersion || !controllers.Add(task.Identity.Controller)
                || (seat.Status == "Stopped" ? task.Status != ScriptStatus.Cancelled : seat.Status != task.Status.ToString()))
            { throw new InvalidDataException("Hotseat task source, schema, seat or status changed"); }
            engine.ValidatePlayerTask(task.Identity, task.SubmissionCursor, task.InheritedSubmissionCursor,
                task.Commands, task.Pending, seat.Suspended);
            if (!seat.Suspended)
            { active.Add(task.Identity); }
        }
        if (!active.OrderBy(a => a.Controller.Value).SequenceEqual(engine.PlayerAuthorizations.OrderBy(a => a.Controller.Value)))
        { throw new InvalidDataException("Hotseat task authority does not match its engine"); }
    }

    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid hotseat task flag") };
    private static void Text(ByteWriter output, string text, int maximum) => Block(output, Utf8.GetBytes(text), maximum);
    private static string Text(ref ByteReader input, int maximum) => Utf8.GetString(Block(ref input, maximum));
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        if (bytes.Length > maximum)
        { throw new InvalidDataException("Hotseat task block exceeds its budget"); }
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid hotseat task block length"); }
        return input.Take(count);
    }
}
