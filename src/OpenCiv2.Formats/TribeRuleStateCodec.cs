using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

internal static class TribeRuleStateCodec
{
    internal const int Size = RuleLimits.Tribes * 5;
    internal static byte[] Encode(OwnedList<TribeRuleParameters> values)
    {
        if (values.Count != RuleLimits.Tribes || values.Any(v => v is null))
        { throw new InvalidDataException("Tribe continuation requires all 21 rows"); }
        var output = new ByteWriter();
        foreach (var value in values)
        { output.I16(value.CityStyle); output.U8(unchecked((byte)value.Attack)); output.U8(unchecked((byte)value.Expansion)); output.U8(unchecked((byte)value.Civilization)); }
        return output.ToArray();
    }
    internal static OwnedList<TribeRuleParameters> Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != Size)
        { throw new InvalidDataException("Invalid tribe continuation size"); }
        var input = new ByteReader(bytes);
        var rows = new TribeRuleParameters[RuleLimits.Tribes];
        for (int i = 0; i < rows.Length; ++i)
        { rows[i] = new(input.I16(), unchecked((sbyte)input.U8()), unchecked((sbyte)input.U8()), unchecked((sbyte)input.U8())); }
        return new(rows);
    }
}
