using System.Security.Cryptography;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>A newly owned world/process pair. It has no session authority, random context,
/// event media binding or active operation until the enclosing owner installs those.</summary>
public sealed record NativeWorldState(ProcessContext Process, GameState World);

/// <summary>Stages all logical world/process components as one coherent pair. Never runs F06
/// completion, setup, event dispatch, census or rule transformations while restoring.</summary>
public static class NativeWorldCodec
{
    public const int MaximumBytes = 64 + NativeProcessCodec.MaximumBytes + NativeWorldRecordCodec.MaximumBytes
        + NativeEntityCodec.MaximumBytes + NativeMapCodec.MaximumBytes + NativeWorkspaceCodec.MaximumBytes
        + NativeEventStateCodec.MaximumBytes + 4 + NativeScenarioVariableCodec.MaximumBytes;
    private static ReadOnlySpan<byte> Magic => "OC2WLD01"u8;

    public static byte[] Encode(GameState world, ProcessContext process)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(process);
        var output = new ByteWriter();
        var variables = world.ScenarioVariables.Capture();
        if (variables?.Schema != process.Rules.Definitions.Behaviors?.Scenario)
        { throw new InvalidDataException("World scenario variables do not match the installed declarations"); }
        output.Append(variables is null ? Magic : "OC2WLD02"u8);
        void Block(byte[] bytes)
        { output.I32(bytes.Length); output.Append(bytes); }
        Block(NativeProcessCodec.Encode(process));
        Block(NativeWorldRecordCodec.Encode(world));
        Block(NativeEntityCodec.Encode(world.Entities));
        Block(NativeMapCodec.Encode(world.Map));
        Block(NativeWorkspaceCodec.Encode(world));
        Block(NativeEventStateCodec.Encode(world.Events));
        if (variables is not null)
        { Block(NativeScenarioVariableCodec.Encode(variables)); }
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Native world exceeds its byte budget"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static NativeWorldState Decode(ReadOnlySpan<byte> bytes, RuleHookBindings? hooks = null,
        RuleCalculationBindings? calculations = null, Func<RuleDefinitions, NativeRuleBindings>? bind = null)
    {
        bool extended = bytes.StartsWith("OC2WLD02"u8);
        if (bytes.Length is < 64 or > MaximumBytes || !(bytes.StartsWith(Magic) || extended))
        { throw new InvalidDataException("Unsupported native world container"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native world integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var process = NativeProcessCodec.Decode(Block(ref input, NativeProcessCodec.MaximumBytes), hooks, calculations, bind);
            var world = new GameState(process);
            NativeWorldRecordCodec.Decode(Block(ref input, NativeWorldRecordCodec.MaximumBytes)).Apply(world);
            NativeEntityCodec.Decode(Block(ref input, NativeEntityCodec.MaximumBytes)).Apply(world.Entities);
            world.Map.Restore(NativeMapCodec.Decode(Block(ref input, NativeMapCodec.MaximumBytes)));
            NativeWorkspaceCodec.Decode(Block(ref input, NativeWorkspaceCodec.MaximumBytes)).Apply(world);
            NativeEventStateCodec.Decode(Block(ref input, NativeEventStateCodec.MaximumBytes)).Apply(world.Events);
            if (extended)
            { world.ScenarioVariables.Restore(NativeScenarioVariableCodec.Decode(Block(ref input, NativeScenarioVariableCodec.MaximumBytes))); }
            if (world.ScenarioVariables.Schema != process.Rules.Definitions.Behaviors?.Scenario)
            { throw new InvalidDataException("Native world scenario declarations do not match"); }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native world bytes"); }
            return new(process, world);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native world container", error); }
    }

    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int length = input.I32();
        if (length < 1 || length > maximum)
        { throw new InvalidDataException("Invalid native world component length"); }
        return input.Take(length);
    }
}
