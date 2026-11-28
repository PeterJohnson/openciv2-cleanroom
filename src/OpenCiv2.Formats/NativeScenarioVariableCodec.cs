using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Owned native scenario declarations and current values. Never executes script or mechanic code.</summary>
public static class NativeScenarioVariableCodec
{
    public const int MaximumBytes = 256 * 1024;
    public static byte[] Encode(ScenarioVariableState state)
    {
        ScenarioVariables.Validate(state);
        var w = new ByteWriter();
        w.Append("OC2VAR01"u8);
        w.U32(state.Schema.Version);
        w.I32(state.Schema.Definitions.Count);
        foreach (var definition in state.Schema.Definitions)
        { Text(w, definition.Id); WriteValue(w, definition.Initial); }
        w.U64(state.Revision);
        foreach (var value in state.Values)
        { WriteValue(w, value); }
        if (w.Count + 32 > MaximumBytes)
        { throw new InvalidDataException("Scenario variable image exceeds its budget"); }
        w.Append(SHA256.HashData(w.ToArray()));
        return w.ToArray();
    }
    public static ScenarioVariableState Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 56 or > MaximumBytes || !bytes.StartsWith("OC2VAR01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid native scenario variable image"); }
        try
        {
            var r = new ByteReader(bytes[8..^32]);
            uint version = r.U32();
            int count = r.I32();
            if (count is < 1 or > ScenarioVariableSchema.MaximumVariables)
            { throw new InvalidDataException("Invalid scenario variable count"); }
            var definitions = new ScenarioVariableDefinition[count];
            for (int i = 0; i < count; ++i)
            { definitions[i] = new(Text(ref r, ScenarioVariableSchema.MaximumIdLength), ReadValue(ref r)); }
            ulong revision = r.U64();
            var values = new ScenarioValue[count];
            for (int i = 0; i < count; ++i)
            { values[i] = ReadValue(ref r); }
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing scenario variable bytes"); }
            var result = new ScenarioVariableState(new(version, new(definitions)), revision, new(values));
            ScenarioVariables.Validate(result);
            return result;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated scenario variable image", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid scenario variable state", error); }
    }
    private static void Text(ByteWriter w, string text)
    { w.I32(text.Length); foreach (char value in text) { w.U16(value); } }
    private static string Text(ref ByteReader r, int maximum)
    {
        int count = r.I32();
        if (count < 0 || count > maximum || count > r.Remaining.Length / 2)
        { throw new InvalidDataException("Invalid scenario text length"); }
        char[] value = new char[count];
        for (int i = 0; i < count; ++i)
        { value[i] = (char)r.U16(); }
        return new(value);
    }
    internal static void WriteValue(ByteWriter w, ScenarioValue value)
    {
        if (value.Integer is { } integer)
        { w.U8(0); w.I32(integer); }
        else if (value.Boolean is { } boolean)
        { w.U8(1); w.U8(boolean ? (byte)1 : (byte)0); }
        else
        { w.U8(2); Text(w, value.Text!); }
    }
    internal static ScenarioValue ReadValue(ref ByteReader r) => r.U8() switch
    {
        0 => new(Integer: r.I32()),
        1 => new(Boolean: r.U8() switch { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid scenario Boolean") }),
        2 => new(Text: Text(ref r, ScenarioValue.MaximumTextLength)),
        _ => throw new InvalidDataException("Invalid scenario scalar kind")
    };
}
