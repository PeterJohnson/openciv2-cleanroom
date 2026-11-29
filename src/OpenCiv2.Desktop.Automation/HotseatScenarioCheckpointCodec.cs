using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Session;

internal sealed record HotseatScenarioCheckpoint(bool Started, int Next, bool PlayerTurn,
    OwnedList<DeclaredTaskState> Tasks, HotseatPlayerCheckpoint? Players);

/// <summary>OC2HST01: explicit scenario steps and optional per-seat player tasks, joined to OC2HOT05.</summary>
internal static class HotseatScenarioCheckpointCodec
{
    internal const int MaximumBytes = 16 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static byte[] Encode(HotseatScenarioCheckpoint saved, NativeHotseatOwnerState engine)
    {
        Validate(saved, engine);
        var output = new ByteWriter();
        output.Append("OC2HST01"u8);
        output.U8(saved.Started ? (byte)1 : (byte)0);
        output.I32(saved.Next);
        output.U8(saved.PlayerTurn ? (byte)1 : (byte)0);
        output.I32(saved.Tasks.Count);
        foreach (var task in saved.Tasks)
        { Block(output, Utf8.GetBytes(task.Id), 1024); Block(output, ScenarioStepCheckpointCodec.Encode(task.State), ScenarioStepCheckpointCodec.MaximumBytes); }
        Block(output, saved.Players is null ? [] : HotseatPlayerCheckpointCodec.Encode(saved.Players, engine), HotseatPlayerCheckpointCodec.MaximumBytes);
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Hotseat scenario task archive exceeds its budget"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    internal static HotseatScenarioCheckpoint Decode(ReadOnlySpan<byte> bytes, NativeHotseatOwnerState engine)
    {
        if (bytes.Length is < 54 or > MaximumBytes || !bytes.StartsWith("OC2HST01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid hotseat scenario task archive"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            bool started = Flag(ref input);
            int next = input.I32();
            bool playerTurn = Flag(ref input);
            int count = input.I32();
            if (count is < 0 or > ScenarioScripts.MaximumTasks)
            { throw new InvalidDataException("Invalid hotseat scenario task count"); }
            var tasks = new DeclaredTaskState[count];
            for (int i = 0; i < count; ++i)
            { tasks[i] = new(Utf8.GetString(Block(ref input, 1024)), ScenarioStepCheckpointCodec.Decode(Block(ref input, ScenarioStepCheckpointCodec.MaximumBytes))); }
            var players = Block(ref input, HotseatPlayerCheckpointCodec.MaximumBytes);
            var saved = new HotseatScenarioCheckpoint(started, next, playerTurn, new(tasks), players.IsEmpty ? null : HotseatPlayerCheckpointCodec.Decode(players, engine));
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing hotseat scenario task bytes"); }
            Validate(saved, engine);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated hotseat scenario tasks", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid hotseat scenario tasks", error); }
    }
    internal static void Validate(HotseatScenarioCheckpoint saved, NativeHotseatOwnerState engine)
    {
        var definitions = engine.ReadScenarioContent()?.Load().Scenarios.Single(s => s.Id == engine.NativeScenarioId).Scripts;
        if (!engine.ScenarioScriptsEnabled || definitions is null || saved.Tasks.Count > ScenarioScripts.MaximumTasks
            || saved.Next < 0 || saved.Next >= Math.Max(saved.Tasks.Count, 1)
            || (saved.Started ? saved.Tasks.Count != definitions.Count : saved.Tasks.Count != 0)
            || !engine.ActivatedScenarioScripts.SequenceEqual(saved.Tasks.Select(t => t.Id).Order(StringComparer.Ordinal))
            || engine.ScenarioAuthorizations.Count != saved.Tasks.Count)
        { throw new InvalidDataException("Incomplete hotseat scenario task set"); }
        for (int i = 0; i < saved.Tasks.Count; ++i)
        {
            var task = saved.Tasks[i];
            var definition = definitions[i];
            _ = ScenarioStepCheckpointCodec.Encode(task.State);
            if (task.Id != definition.Id || definition.Execution != ScenarioScriptExecution.Steps
                || task.State.StateVersion != definition.StateVersion || task.State.Identity.ScriptSha256 != definition.File.Receipt.Sha256
                || task.State.Identity.ApiVersion != definition.ApiVersion)
            { throw new InvalidDataException("Hotseat scenario task source or schema changed"); }
            engine.ValidateScenarioTask(task.Id, task.State.Identity, task.State.SubmissionCursor, task.State.Commands, task.State.Pending);
        }
        if (saved.Players is { } players)
        { HotseatPlayerCheckpointCodec.Validate(players, engine); }
        else if (engine.PlayerAuthorizations.Count != 0 || engine.PendingPlayerCommand is not null)
        { throw new InvalidDataException("Missing hotseat player task archive"); }
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid hotseat scenario task flag") };
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        if (bytes.Length > maximum)
        { throw new InvalidDataException("Hotseat scenario task block exceeds its budget"); }
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int length = input.I32();
        if (length < 0 || length > maximum)
        { throw new InvalidDataException("Invalid hotseat scenario task block length"); }
        return input.Take(length);
    }
}
