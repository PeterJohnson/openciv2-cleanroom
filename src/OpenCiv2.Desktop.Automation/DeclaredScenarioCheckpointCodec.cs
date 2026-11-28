using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Session;

internal sealed record DeclaredTaskState(string Id, ScenarioStepCheckpoint State);
internal sealed record DeclaredScenarioCheckpoint(NativeScenarioOwnerState Owner, int Next, OwnedList<DeclaredTaskState> Tasks);

/// <summary>One durable engine/task image. Neither decode nor task reconciliation starts Lua.
/// Desktop presentation state and atomic candidate installation remain host responsibilities.</summary>
internal static class DeclaredScenarioCheckpointCodec
{
    internal const int MaximumBytes = NativeScenarioOwnerStateCodec.MaximumBytes + ScenarioScripts.MaximumTasks * (ScenarioStepCheckpointCodec.MaximumBytes + 1032) + 52;
    private static ReadOnlySpan<byte> Magic => "OC2TASK1"u8;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static byte[] Encode(DeclaredScenarioCheckpoint saved)
    {
        Validate(saved);
        var output = new ByteWriter();
        output.Append(Magic);
        Block(output, NativeScenarioOwnerStateCodec.Encode(saved.Owner), NativeScenarioOwnerStateCodec.MaximumBytes);
        output.I32(saved.Next);
        output.I32(saved.Tasks.Count);
        foreach (var task in saved.Tasks)
        {
            Block(output, Utf8.GetBytes(task.Id), 1024);
            Block(output, ScenarioStepCheckpointCodec.Encode(task.State), ScenarioStepCheckpointCodec.MaximumBytes);
        }
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Scenario task image exceeds its budget"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    internal static DeclaredScenarioCheckpoint Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 52 or > MaximumBytes || !bytes.StartsWith(Magic)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid scenario task image"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var owner = NativeScenarioOwnerStateCodec.Decode(Block(ref input, NativeScenarioOwnerStateCodec.MaximumBytes));
            int next = input.I32(), count = input.I32();
            if (count is < 0 or > ScenarioScripts.MaximumTasks)
            { throw new InvalidDataException("Invalid scenario task count"); }
            var tasks = new DeclaredTaskState[count];
            for (int i = 0; i < count; ++i)
            { tasks[i] = new(Utf8.GetString(Block(ref input, 1024)), ScenarioStepCheckpointCodec.Decode(Block(ref input, ScenarioStepCheckpointCodec.MaximumBytes))); }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing scenario task image bytes"); }
            var saved = new DeclaredScenarioCheckpoint(owner, next, new(tasks));
            Validate(saved);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated scenario task image", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid scenario task metadata", error); }
    }
    internal static void Validate(DeclaredScenarioCheckpoint saved)
    {
        if (saved.Tasks.Count > ScenarioScripts.MaximumTasks || saved.Next < 0 || saved.Next >= Math.Max(saved.Tasks.Count, 1)
            || saved.Tasks.Any(t => string.IsNullOrWhiteSpace(t.Id)) || saved.Tasks.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count() != saved.Tasks.Count
            || saved.Tasks.Select(t => t.State.Identity.Controller).Distinct().Count() != saved.Tasks.Count
            || saved.Owner.Authorizations.Count != saved.Tasks.Count
            || saved.Tasks.Any(t => !saved.Owner.Authorizations.Any(a => a.Identity == t.State.Identity)))
        { throw new InvalidDataException("Scenario task image is incomplete or inconsistent"); }
    }
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        if (bytes.Length > maximum)
        { throw new InvalidDataException("Scenario task block exceeds its budget"); }
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid scenario task block length"); }
        return input.Take(count);
    }
}
